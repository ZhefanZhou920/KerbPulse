using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace KerbPulse {
internal static class HudRenderTest {
    static Color Pixel(Bitmap b,float scale,float x,float y){
        return b.GetPixel((int)(scale*x),(int)(scale*y));
    }
    static void CheckLights(Bitmap b,float scale,Sample f){
        var tc=Pixel(b,scale,273,104);
        var abs=Pixel(b,scale,273,139);
        if((tc.G>170)!=(f.TcActive==true)||(abs.R>170)!=(f.AbsActive==true))
            throw new Exception("Lit indicators must follow actual interventions");
    }
    static void CheckWheel(PaintHUD art){
        var h=new History();
        using(var b=new Bitmap(720,600,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(b)){
            foreach(int degrees in new[]{-400,-90,0,90,200,400}){
                var f=Sample.Simulate(0);
                f.Steer=degrees/400f;
                h.Push(f);
                art.Render(g,h,2,true,PaintHUD.Pedals,235);
                // The yellow centre stripe must land on the requested bearing.
                double rad=degrees*Math.PI/180;
                int hits=0;
                for(int y=-58;y<=58;y++)for(int x=-58;x<=58;x++){
                    var c=b.GetPixel(614+x,390+y);
                    if(c.R>210&&c.G>170&&c.B<125&&x*Math.Sin(rad)-y*Math.Cos(rad)>27&&
                       Math.Abs(x*Math.Cos(rad)+y*Math.Sin(rad))<6)hits++;
                }
                if(hits<12)throw new Exception("Wheel stripe at "+degrees+" degrees");
            }
        }
    }
    static void CheckSpeedRow(PaintHUD art){
        var h=new History();
        for(int i=0;i<=100;i++)h.Push(Sample.Simulate(.05*i));
        int height=PaintHUD.Height(PaintHUD.Pedals,true);
        using(var b=new Bitmap(360,height,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(b)){
            art.Render(g,h,1,true,PaintHUD.Pedals,235);
            using(var row=b.Clone(new Rectangle(0,249,360,height-249),b.PixelFormat)){
                foreach(var s in h.Items)s.AbsActive=s.TcActive=true;
                h.Assists.Clear();
                foreach(var s in h.Items)h.Assists.Push(s);
                art.Render(g,h,1,true,PaintHUD.Pedals,235);
                CheckLights(b,1,h.Last);
                for(int y=0;y<row.Height;y++)for(int x=0;x<row.Width;x++)
                    if(row.GetPixel(x,y)!=b.GetPixel(x,249+y))
                        throw new Exception("ABS/TC should not change the speed row");
            }
        }
    }
    public static void Run() {
        string output=AppDomain.CurrentDomain.BaseDirectory;
        string[] names={"preview","waiting","compact","pedals","wheels","editing"};
        using(var art=new PaintHUD()){
            CheckWheel(art);
            CheckSpeedRow(art);
            for(int i=0;i<names.Length;i++){
                var hist=new History();
                double time=i==2?2.34:i==5?3.6:5.35;
                if(i!=1)for(int t=0;t<=250;t++)hist.Push(Sample.Simulate(time-5+t*.02));
                float scale=i==0?2:i==1?1.25f:i==2?1f:1.5f;
                int panel=i==3?PaintHUD.Pedals:i==4?PaintHUD.Chassis:PaintHUD.Full;
                bool locked=i!=1&&i!=5;
                int width=(int)Math.Ceiling(PaintHUD.Width*scale);
                int height=(int)Math.Ceiling(PaintHUD.Height(panel,locked)*scale);
                using(var b=new Bitmap(width,height,PixelFormat.Format32bppPArgb)){
                    using(var g=Graphics.FromImage(b))art.Render(g,hist,scale,locked,panel,235);
                    if(b.GetPixel(width/2,height/2).A<200||b.GetPixel(0,0).A!=0)
                        throw new Exception("Unexpected HUD alpha in "+names[i]);
                    if(panel!=PaintHUD.Chassis)CheckLights(b,scale,hist.Last);
                    if(i==0){
                        // At t=5.35 the horizontal axis ranges from .35 through 5.35.
                        float xAbs=17+234*(1.55f-.35f)/5,xTc=17+234*(5.05f-.35f)/5;
                        if(Pixel(b,scale,xAbs,162).R<200||Pixel(b,scale,xTc,98).G<180)
                            throw new Exception("Intervention bars must follow the pedal time axis");
                        if(Pixel(b,scale,17+234*(3.25f-.35f)/5,215).R<170||
                           Pixel(b,scale,17+234*(4.95f-.35f)/5,180).R<170)
                            throw new Exception("Steering left/right alignment");
                    }
                    b.Save(Path.Combine(output,names[i]+".png"),ImageFormat.Png);
                }
            }
        }
        Console.WriteLine("PASS six synthetic previews including build/preview.png");
    }
}
}

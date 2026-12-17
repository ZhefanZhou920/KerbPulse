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
        var tc=Pixel(b,scale,PaintHUD.Rail+5,PaintHUD.TcY-8);
        var abs=Pixel(b,scale,PaintHUD.Rail+5,PaintHUD.AbsY-8);
        if((tc.G>170)!=(f.TcActive==true)||(abs.R>170)!=(f.AbsActive==true))
            throw new Exception("Lit indicators must follow actual interventions");
    }
    static void CheckWheel(PaintHUD art){
        var h=new History();
        using(var b=new Bitmap(2*PaintHUD.Width,2*PaintHUD.Height(PaintHUD.Pedals,true),PixelFormat.Format32bppPArgb))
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
                    var c=b.GetPixel(2*PaintHUD.WheelX+x,2*PaintHUD.WheelY+y);
                    if(c.R>210&&c.G>170&&c.B<125&&x*Math.Sin(rad)-y*Math.Cos(rad)>27&&
                       Math.Abs(x*Math.Cos(rad)+y*Math.Sin(rad))<6)hits++;
                }
                if(hits<12)throw new Exception("Wheel stripe at "+degrees+" degrees");
            }
        }
    }
    static void CheckSpeedRow(PaintHUD art){
        if(PaintHUD.SpeedDelta(185,166)!="+19"||PaintHUD.SpeedDelta(95,112)!="-17"||
           PaintHUD.SpeedDelta(118.4f,117.6f)!="0"||PaintHUD.SpeedDelta(119.6f,119.4f)!="+1")
            throw new Exception("Difference must match visible speed values");
        var h=new History();
        for(int i=0;i<=100;i++)h.Push(Sample.Simulate(.05*i));
        int height=PaintHUD.Height(PaintHUD.Pedals,true);
        using(var b=new Bitmap(PaintHUD.Width,height,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(b)){
            art.Render(g,h,1,true,PaintHUD.Pedals,235);
            using(var row=b.Clone(new Rectangle(0,PaintHUD.SpeedTop,PaintHUD.Width,PaintHUD.SpeedHeight),b.PixelFormat)){
                foreach(var s in h.Items)s.AbsActive=s.TcActive=true;
                h.Assists.Clear();
                foreach(var s in h.Items)h.Assists.Push(s);
                art.Render(g,h,1,true,PaintHUD.Pedals,235);
                CheckLights(b,1,h.Last);
                for(int y=0;y<row.Height;y++)for(int x=0;x<row.Width;x++)
                    if(row.GetPixel(x,y)!=b.GetPixel(x,PaintHUD.SpeedTop+y))
                        throw new Exception("ABS/TC should not change the speed row");
            }
        }
    }
    static void CheckTriggerLayout(PaintHUD art){
        // Check both opacity settings between the quarter ticks on each bar.
        var h=new History();var f=Sample.Simulate(0);
        f.Pedal[0]=.25f;f.Pedal[1]=.75f;f.Pedal[2]=1;
        f.AbsActive=f.TcActive=true;h.Push(f);
        using(var b=new Bitmap(PaintHUD.Width,PaintHUD.Height(PaintHUD.Pedals,true),PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(b)){
            foreach(int alpha in new[]{89,230}){
                art.Render(g,h,1,true,PaintHUD.Pedals,alpha);
                if(b.GetPixel(88,83).R<220||b.GetPixel(120,83).R>120||b.GetPixel(152,83).B<210||
                   b.GetPixel(240,83).G<200||b.GetPixel(268,83).G>100)
                    throw new Exception("Brake / clutch / throttle layout or bar length");
                CheckLights(b,1,f);
                var lamp=b.GetPixel(PaintHUD.WheelX,PaintHUD.AbsY+11);
                if(lamp.R<210||lamp.G>150)throw new Exception("Wheel tick overlaps ABS");
            }
        }
    }
    public static void Run() {
        string output=AppDomain.CurrentDomain.BaseDirectory;
        string[] names={"preview","waiting","compact","pedals","wheels","editing"};
        using(var art=new PaintHUD()){
            CheckWheel(art);
            CheckSpeedRow(art);
            CheckTriggerLayout(art);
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
                        float xAbs=TraceX(1.55f),xTc=TraceX(5.05f);
                        if(Pixel(b,scale,xAbs,PaintHUD.PedalY+PaintHUD.PedalH+4).R<200||
                           Pixel(b,scale,xTc,PaintHUD.PedalY-5).G<180)
                            throw new Exception("Intervention bars must follow the pedal time axis");
                        if(Pixel(b,scale,TraceX(3.25f),PaintHUD.SteerY+34).R<170||
                           Pixel(b,scale,TraceX(4.95f),PaintHUD.SteerY+4).R<170)
                            throw new Exception("Steering left/right alignment");
                    }
                    b.Save(Path.Combine(output,names[i]+".png"),ImageFormat.Png);
                }
            }
        }
        Console.WriteLine("PASS six synthetic previews including build/preview.png");
    }
    static float TraceX(float time){return PaintHUD.PlotLeft+PaintHUD.PlotSpan*(time-.35f)/5;}
}
}

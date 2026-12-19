using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace KerbPulse {
internal static class HudStripTest {
    static History Stint(double time){
        var h=new History();
        for(int i=0;i<=1100;i++){
            var f=Sample.Simulate(time-(1100-i)*.1);
            f.Status=Mode.Live;f.SessionKey="strip-test";f.ValidLap=true;
            f.Progress=(i%1000)/1000f;f.Lap=i/1000;
            if(i<1000)f.SpeedKmh=111;
            h.Push(f);
        }
        if(!h.Assists.Matched||h.Assists.PrevSpeedKmh!=111)throw new Exception("Mock laps not matched");
        return h;
    }
    static Bitmap Draw(PaintHUD painter,History h,int panel,bool locked,string name,int alpha=230){
        var layout=new HudLayout(true,panel,locked,h.Assists.Enabled);
        var b=new Bitmap(layout.Width,layout.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(b))painter.Render(g,h,1,layout,alpha);
        if(name!=null)b.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"),ImageFormat.Png);
        return b;
    }
    static void EqualCrop(Bitmap full,Bitmap small,int x,int offset,int width){
        // GDI+ rounds the coverage of thin, translated curves slightly differently.
        int error=0;
        for(int i=0;i<width;i++)for(int j=0;j<108;j++){
            var a=full.GetPixel(x+i,j);var b=small.GetPixel(offset+i,j);
            error+=Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)+Math.Abs(a.A-b.A);
        }
        if(error>width*12)throw new Exception("Strip moved at "+x+" (total error "+error+")");
    }
    public static void Run(){
        using(var painter=new PaintHUD()){
            painter.Steering.Curve=16;
            var h=Stint(5.35);
            using(var full=Draw(painter,h,0,true,"strip"))
            using(var drive=Draw(painter,h,1,true,"strip-pedals"))
            using(var tyres=Draw(painter,h,2,true,"strip-tyres")){
                EqualCrop(full,drive,272,8,856);
                EqualCrop(full,tyres,0,0,264);
                EqualCrop(full,tyres,1136,488,264);
                if(full.GetPixel(801,82).G<175||full.GetPixel(801,25).G>100||
                   full.GetPixel(591,82).R>100||full.GetPixel(832,80).G<175||
                   full.GetPixel(323,93).R<200||full.GetPixel(452,38).G<170)
                    throw new Exception("Throttle level, TC lamp or event traces");
            }
            using(var edit=Draw(painter,h,0,false,"strip-edit")){}
            using(var wait=Draw(painter,new History(),0,false,"strip-waiting")){}
            using(var brake=Draw(painter,Stint(1.96),0,true,"strip-brake")){
                if(brake.GetPixel(591,25).R<200||brake.GetPixel(801,82).G>100||
                   brake.GetPixel(492,80).R<200)throw new Exception("Full braking and ABS");
            }
            h.Assists.Enabled=false;
            using(var hidden=Draw(painter,h,0,true,"strip-no-speed")){}
            h.Last.BrakeTemp[0]=2000;h.Last.Travel[0]=-400;h.Last.Temp[0]=230;
            h.Last.Pressure[2]=float.NaN;h.Last.Travel[2]=float.NaN;
            h.Last.Pedal[0]=h.Last.Pedal[1]=h.Last.Pedal[2]=1;
            h.Last.AbsLevel=h.Last.TcLevel=20;
            using(var stress=Draw(painter,h,0,true,"strip-extreme",89)){}
            foreach(Mode mode in Enum.GetValues(typeof(Mode))){
                h.Push(new Sample(200,mode));
                using(var b=Draw(painter,h,0,true,null)){
                    if(!h.Last.Active&&(b.GetPixel(591,85).R>120||b.GetPixel(801,85).G>120))
                        throw new Exception("Stale trigger on "+mode);
                }
            }
        }
        Console.WriteLine("PASS horizontal render, modules, ABS/TC, trigger levels, mock lap match, missing and extreme readings");
    }
}
}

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
            f.Status=Mode.Live;f.SessionKey="strip-test";f.ValidLap=true;f.Flags=new FlagState();
            f.Progress=(i%1000)/1000f;f.Lap=i/1000;
            if(i<1000)f.SpeedKmh=111;
            h.Push(f);
        }
        if(!h.Assists.Matched||h.Assists.PrevSpeedKmh!=111)throw new Exception("Mock laps not matched");
        return h;
    }
    static Bitmap Draw(PaintHUD painter,History h,int panel,bool locked,string name,int alpha=230,bool engine=true,bool stats=false,bool travel=true){
        var layout=new HudLayout(true,panel,locked,h.Assists.Enabled,engine,stats,travel);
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
    static void CheckEngine(PaintHUD painter){
        var h=Stint(5.35);
        h.Last.Gear=-1;h.Last.Rpm=0;
        using(var reverse=Draw(painter,h,0,true,"strip-reverse"))
        using(var off=Draw(painter,h,0,true,"strip-legacy",230,false)){
            if(reverse.Size!=off.Size||reverse.GetPixel(625,12).R<200||off.GetPixel(625,12).R>150||
               reverse.GetPixel(623,68).B>125)throw new Exception("Gear tile / engine off");
            EqualCrop(reverse,off,0,0,610);EqualCrop(reverse,off,790,790,610);
        }
        h.Last.Gear=0;h.Last.Rpm=12000;h.Last.MaxRpm=12000;
        using(var high=Draw(painter,h,0,true,"strip-max")){
            if(high.GetPixel(623,68).B<200||high.GetPixel(775,68).R<200)
                throw new Exception("RPM bar full scale");
        }
        h.Last.Car=Gt3Catalog.Find("bmw_m4_gt3");
        h.Last.MaxRpm=-1;
        using(var missing=Draw(painter,h,0,true,"strip-missing-max")){
            if(missing.GetPixel(623,68).B>60||missing.GetPixel(775,68).R>60)
                throw new Exception("Unknown limit should hide the RPM bar");
        }
        h.Last.Gear=5;h.Last.Rpm=7000;h.Last.MaxRpm=8000;h.Assists.Enabled=false;
        using(var b=Draw(painter,h,0,true,null)){
            if(b.GetPixel(695,68).R<200||b.GetPixel(703,68).B>125)
                throw new Exception("RPM independent of comparison");
        }
        h.Last.Car=Gt3Catalog.Find("296_gt3");
        h.Assists.Enabled=true;
        int[] values={0,5999,6000,6500,6600,6999,7000,7147};
        int[] expected={0,9,10,15,16,19,20,20};
        for(int k=0;k<values.Length;k++){
            h.Last.Rpm=values[k];
            if(painter.Revs.Lights(h.Last)!=expected[k])throw new Exception("RPM scale "+values[k]);
        }
        using(var b=Draw(painter,h,0,true,"strip-shift",stats:true)){
            if(b.GetPixel(791,68).R<200||b.GetPixel(791,68).G>120||b.GetPixel(943,68).R<200)
                throw new Exception("Full red strip");
        }
        h.Last.Pedal[1]=.8f;
        using(var b=Draw(painter,h,0,true,null)){
            if(b.GetPixel(623,68).B<200)throw new Exception("No full red while braking");
        }
        painter.Revs.Set(h.Last.Car,7400);
        if(painter.Revs.Lights(h.Last)!=17)throw new Exception("Custom target");
        painter.Revs.Set(h.Last.Car,0);
    }
    public static void Run(){
        using(var painter=new PaintHUD()){
            painter.Steering.Curve=16;
            CheckEngine(painter);
            var flags=Stint(5.35);
            var change=Sample.Simulate(5.4);
            change.Status=Mode.Live;change.SessionKey="strip-test";change.Lap=1;change.Progress=.101f;
            change.Flags=new FlagState{Kind=RaceFlag.Yellow,Sectors=6};
            flags.Push(change);
            using(var alert=Draw(painter,flags,0,true,null,stats:true,travel:false))
            using(var banner=new Bitmap(320,52,PixelFormat.Format32bppPArgb))
            using(var preview=new Bitmap(alert.Width,170,PixelFormat.Format32bppPArgb)){
                using(var c=Graphics.FromImage(banner))painter.RenderPopup(c,banner.Size,flags.Notice);
                if(banner.GetPixel(51,21).R<220)throw new Exception("Yellow popup");
                using(var c=Graphics.FromImage(preview)){
                    c.DrawImageUnscaled(banner,(alert.Width-320)/2,0);
                    c.DrawImageUnscaled(alert,0,62);
                }
                preview.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"strip-flag.png"),ImageFormat.Png);
                flags.Notice.Reset();
                using(var plain=Draw(painter,flags,0,true,null,stats:true,travel:false))
                    EqualCrop(alert,plain,0,0,alert.Width);
            }
            var h=Stint(5.35);
            using(var full=Draw(painter,h,0,true,"strip-basic"))
            using(var drive=Draw(painter,h,1,true,"strip-pedals-basic"))
            using(var tyres=Draw(painter,h,2,true,"strip-tyres")){
                EqualCrop(full,drive,272,8,856);
                EqualCrop(full,tyres,0,0,264);
                EqualCrop(full,tyres,1136,488,264);
                if(full.GetPixel(801,82).G<175||full.GetPixel(801,25).G>100||
                   full.GetPixel(591,82).R>100||full.GetPixel(832,80).G<175||
                   full.GetPixel(323,93).R<200||full.GetPixel(452,38).G<170)
                    throw new Exception("Throttle level, TC lamp or event traces");
            }
            using(var extended=Draw(painter,h,0,true,"strip-travel",stats:true))
            using(var compact=Draw(painter,h,0,true,"strip",stats:true,travel:false))
            using(var drive=Draw(painter,h,1,true,"strip-pedals",stats:true))
            using(var basic=Draw(painter,h,0,true,null)){
                EqualCrop(extended,basic,432,264,872);
                EqualCrop(extended,compact,264,184,1208);
                EqualCrop(extended,compact,0,0,180);
                EqualCrop(extended,compact,1472,1392,178);
                EqualCrop(extended,drive,272,8,1192);
                if(extended.GetPixel(1320,40).R<200||extended.GetPixel(1440,40).R>100)
                    throw new Exception("Tank capacity bar");
            }
            using(var edit=Draw(painter,h,0,false,"strip-edit",stats:true,travel:false)){}
            using(var wait=Draw(painter,new History(),0,false,"strip-waiting",stats:true)){
                if(wait.GetPixel(1320,80).R>100)throw new Exception("Stale fuel gauge");
            }
            var high=Stint(5.35);
            high.Last.LateralG=-3;high.Last.LongitudinalG=0;high.Last.TankSize=float.NaN;
            high.Last.AccFuelLaps=float.NaN;
            using(var clipped=Draw(painter,high,0,true,"strip-high-g",stats:true)){
                if(clipped.GetPixel(278,68).B<200||clipped.GetPixel(1320,40).R>100)
                    throw new Exception("G dot clamping or unknown capacity");
            }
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

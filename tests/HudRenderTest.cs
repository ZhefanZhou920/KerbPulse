using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace KerbPulse {
internal static class HudRenderTest {
    public static void Run() {
        string output=AppDomain.CurrentDomain.BaseDirectory;
        string[] names={"preview","waiting","compact","pedals","wheels","editing"};
        using(var art=new PaintHUD()){
            for(int i=0;i<names.Length;i++){
                var hist=new History();
                double time=i==2?5.6:10.35;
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
                    b.Save(Path.Combine(output,names[i]+".png"),ImageFormat.Png);
                }
            }
        }
        Console.WriteLine("PASS six synthetic previews including build/preview.png");
    }
}
}

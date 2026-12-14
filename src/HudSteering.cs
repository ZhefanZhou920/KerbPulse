using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace KerbPulse {
// Model space is a 100-unit disc. Render the details just once at high resolution
// and rotate the whole wheel in the caller's coordinate system each frame.
internal static class HudSteering {
    static readonly Bitmap Wheel=BuildWheel();
    static readonly Bitmap Inactive=Muted(Wheel);
    static readonly Bitmap SmallWheel=Small(Wheel);
    static readonly Bitmap SmallInactive=Small(Inactive);

    public static void Draw(Graphics g,float cx,float cy,float diameter,float steer){
        if(!(diameter>0)||float.IsInfinity(diameter))return;
        bool live=!float.IsNaN(steer)&&!float.IsInfinity(steer);
        var state=g.Save();
        try {
            g.TranslateTransform(cx,cy);
            g.ScaleTransform(diameter/100f,diameter/100f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            // The fixed centre tick stays visible during opposite lock.
            using(var tick=new Pen(live?C(0xD1D8E0):C(0x535B68),2.3f)){
                g.DrawLine(tick,0,-48,0,-40);
                tick.Color=live?C(0x687382):C(0x3A424D);
                tick.Width=1.7f;
                for(int i=-3;i<=3;i++){
                    if(i==0)continue;
                    double angle=i*Math.PI/4;
                    float x=(float)Math.Sin(angle),y=-(float)Math.Cos(angle);
                    g.DrawLine(tick,x*44,y*44,x*48,y*48);
                }
            }
            // Prefer a prefiltered sprite close to the actual screen size.
            float scaleSquared;
            using(var matrix=g.Transform){
                var m=matrix.Elements;
                scaleSquared=m[0]*m[0]+m[1]*m[1];
            }
            bool small=scaleSquared<=1.21f;
            var wheel=small?(live?SmallWheel:SmallInactive):(live?Wheel:Inactive);
            if(live)g.RotateTransform(135f*Math.Max(-1,Math.Min(1,steer)));
            g.InterpolationMode=small&&scaleSquared>=.36f?InterpolationMode.Bilinear:InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(wheel,new Rectangle(-50,-50,100,100));
        } finally {g.Restore(state);}
    }

    static Color C(int rgb){return Color.FromArgb(unchecked((int)0xFF000000)|rgb);}
    static void Disc(Graphics g,int rgb,float x,float y,float r){
        using(var b=new SolidBrush(C(rgb)))g.FillEllipse(b,x-r,y-r,2*r,2*r);
    }
    static void Button(Graphics g,float x,float y,float r,int rgb){
        Disc(g,0x0B0F15,x,y,r+1.3f);
        Disc(g,rgb,x,y,r);
        using(var p=new Pen(Color.FromArgb(170,255,255,255),.9f))
            g.DrawArc(p,x-r+.7f,y-r+.7f,2*r-1.4f,2*r-1.4f,205,100);
    }
    static void Wing(Graphics g,bool right){
        // Soft grip on a rigid frame with a cutout above and below the thumb.
        using(var grip=new GraphicsPath()){
            grip.AddBezier(26,-23,38,-24,42,-13,42,0);
            grip.AddBezier(42,0,42,14,37,24,29,24);
            grip.AddBezier(29,24,22,24,20,20,23,15);
            grip.AddLine(23,15,30,12);
            grip.AddBezier(30,12,33,9,33,5,29,3);
            grip.AddBezier(29,3,26,1,26,-3,30,-5);
            grip.AddBezier(30,-5,33,-7,32,-12,29,-13);
            grip.AddLine(29,-13,23,-15);
            grip.AddBezier(23,-15,20,-17,22,-22,26,-23);
            grip.CloseFigure();
            using(var fill=new LinearGradientBrush(new PointF(25,0),new PointF(42,0),
                                                    C(0x151B25),C(0x586475)))
                g.FillPath(fill,grip);
            using(var p=new Pen(C(0xABB6C3),1.8f))g.DrawPath(p,grip);
        }
        using(var p=new Pen(C(0xA1AAB8),.8f)){
            p.DashStyle=DashStyle.Dash;
            g.DrawBezier(p,31,-18,42,-12,40,15,30,20);
        }
        Button(g,18,-9,3.8f,right?0x4AF1AD:0xFF5048);
        Button(g,23,0,2.5f,right?0xFF6458:0x62BFFF);
        // Lower rotary with index notch.
        Button(g,15,10,5.3f,right?0xFFB454:0x5AB9FF);
        Disc(g,0x121C27,15,10,3.1f);
        using(var p=new Pen(C(0xF4F8FF),1.4f))
            g.DrawLine(p,15,10,right?12:17,6.6f);
    }
    static Bitmap BuildWheel(){
        var b=new Bitmap(320,320,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(b)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(160,160);g.ScaleTransform(3.2f,3.2f);
            using(var plate=new GraphicsPath()){
                plate.AddBezier(-28,-19,-23,-25,-17,-27,-8,-27);
                plate.AddLine(-8,-27,8,-27);
                plate.AddBezier(8,-27,17,-27,23,-25,28,-19);
                plate.AddLine(28,-19,29,1);plate.AddLine(29,1,21,17);
                plate.AddLine(21,17,9,25);plate.AddLine(9,25,-9,25);
                plate.AddLine(-9,25,-21,17);plate.AddLine(-21,17,-29,1);
                plate.CloseFigure();
                using(var brush=new LinearGradientBrush(new PointF(0,-28),new PointF(0,25),
                                                      C(0x657382),C(0x232B37)))
                    g.FillPath(brush,plate);
                using(var p=new Pen(C(0xC5CFD9),1.6f))g.DrawPath(p,plate);
            }
            Wing(g,true);
            var state=g.Save();g.ScaleTransform(-1,1);Wing(g,false);g.Restore(state);
            using(var bar=new SolidBrush(C(0x0D141D)))g.FillRectangle(bar,-12,-23,24,10);
            using(var bar=new SolidBrush(C(0xFFDF50)))g.FillRectangle(bar,-4.5f,-29,9,14);
            using(var high=new Pen(C(0xFFF7B1),1.4f))g.DrawLine(high,-4,-28,4,-28);
            for(int i=0;i<3;i++){
                Disc(g,0x8A97A6,-8,-21+i*2.7f,.75f);
                Disc(g,0x8A97A6, 8,-21+i*2.7f,.75f);
            }
            Disc(g,0x0D131D,0,1,11.6f);
            Disc(g,0xAEBCCA,0,1,9.2f);
            Disc(g,0x232E3A,0,1,7.3f);
            for(int i=0;i<6;i++){
                double a=i*Math.PI/3;
                Disc(g,0x85929E,5*(float)Math.Cos(a),1+5*(float)Math.Sin(a),.95f);
            }
            using(var p=new Pen(C(0xAEB9C6),2.3f))g.DrawLine(p,-6,19,6,19);
        }
        return b;
    }
    static Bitmap Small(Bitmap original){
        var b=new Bitmap(94,94,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(b)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(original,new Rectangle(0,0,b.Width,b.Height));
        }
        return b;
    }
    static Bitmap Muted(Bitmap original){
        var b=new Bitmap(original.Width,original.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(b))
        using(var attr=new ImageAttributes()){
            var m=new ColorMatrix();
            m.Matrix00=m.Matrix01=m.Matrix02=.13f;
            m.Matrix10=m.Matrix11=m.Matrix12=.28f;
            m.Matrix20=m.Matrix21=m.Matrix22=.09f;
            m.Matrix33=.8f;attr.SetColorMatrix(m);
            g.DrawImage(original,new Rectangle(0,0,b.Width,b.Height),
                        0,0,b.Width,b.Height,GraphicsUnit.Pixel,attr);
        }
        return b;
    }
}
}

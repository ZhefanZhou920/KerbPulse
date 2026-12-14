using System;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Globalization;

namespace KerbPulse {
internal sealed class PaintHUD : IDisposable {
    public const int Width=360;
    public const int Full=0,Pedals=1,Chassis=2;
    public static readonly Rectangle UnlockArea=new Rectangle(276,5,72,31);
    public static readonly Rectangle LockArea=new Rectangle(253,5,62,31);
    public static Rectangle ButtonBounds(bool locked,float scale){
        var r=locked?UnlockArea:LockArea;
        return Rectangle.Round(new RectangleF(scale*r.Left,scale*r.Top,scale*r.Width,scale*r.Height));
    }
    public static int Height(int panel,bool locked){return 42+(panel!=Chassis?143:0)+(panel!=Pedals?162:0)+(locked?0:29);}
    static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
    readonly Color text=C(0xF4F6FA),muted=C(0xB1BCCA),dim=C(0x778292),line=Color.FromArgb(82,128,144,163);
    readonly Color amber=C(0xFFCB7C),blue=C(0x80CBFF);
    readonly Color[] accents={C(0x52EAC0),C(0xFF6155),C(0xAC9BFF)};
    readonly string[] positions={"FL","FR","RL","RR"};
    readonly string[] names={"油门","刹车","离合"};
    readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
    readonly PointF[] stroke=new PointF[700];
    readonly StringFormat sf=new StringFormat(StringFormat.GenericTypographic);
    Graphics g;
    Bitmap car;
    int carPixels;
    Font F(float size,bool bold,bool cn){
        string font=cn?"Microsoft YaHei":"Segoe UI";
        string key=font+size.ToString(CultureInfo.InvariantCulture)+(bold?"B":"R");
        Font v;
        if(!fonts.TryGetValue(key,out v)){
            v=new Font(font,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            fonts.Add(key,v);
        }
        return v;
    }
    public void Dispose(){
        foreach(Font f in fonts.Values)f.Dispose();fonts.Clear();sf.Dispose();
        if(car!=null)car.Dispose();
    }
    void Text(string value,float x,float y,float size,Color c,bool bold=false,int align=0,bool cn=false){
        sf.Alignment=align==1?StringAlignment.Center:align==2?StringAlignment.Far:StringAlignment.Near;
        sf.LineAlignment=StringAlignment.Center;
        sf.FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.NoClip;
        using(Brush b=new SolidBrush(c))g.DrawString(value,F(size,bold,cn),b,new PointF(x,y),sf);
    }
    void Line(float x,float y,float X,float Y,Color c,float w=1){
        using(Pen p=new Pen(c,w))g.DrawLine(p,x,y,X,Y);
    }
    void Rect(float x,float y,float w,float h,Color c){
        using(Brush b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);
    }
    void Dot(float x,float y,float radius,Color c){
        using(Brush b=new SolidBrush(c))g.FillEllipse(b,x-radius,y-radius,radius*2,radius*2);
    }
    static GraphicsPath Round(float x,float y,float w,float h,float r) {
        var p=new GraphicsPath();float d=r*2;
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);
        p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
    }
    public static void Mark(Graphics canvas,float x,float y,float scale){
        var saved=canvas.Save();
        canvas.TranslateTransform(x,y);canvas.ScaleTransform(scale,scale);
        using(var brush=new SolidBrush(C(0xFF5748))){
            for(int n=0;n<=10;n+=10)canvas.FillPolygon(brush,new PointF[]{new PointF(n+6,0),new PointF(n+13,0),new PointF(n+7,16),new PointF(n,16)});
        }
        canvas.Restore(saved);
    }
    void Header(Sample f,bool locked){
        Mark(g,15,13,.94f);
        Text("KerbPulse",41,20,14.5f,text,true);
        Line(115,13,115,28,line);
        Text(String.IsNullOrEmpty(f.Model)?"ACC":f.Model,122,20,11.5f,muted,true);
        Color signal=f.Status==Mode.Live?accents[0]:(f.Status==Mode.Denied||f.Status==Mode.Invalid)?accents[1]:amber;
        var button=locked?UnlockArea:LockArea;
        float end=button.Left-12;
        float dot=end-(f.Label.Length>=4?65:39);
        if(f.Status==Mode.Waiting)dot=end-69;
        Dot(dot,21,3.4f,signal);Text(f.Label,end,20.5f,13,signal,true,2,true);
        Color buttonText=locked?accents[0]:text;
        using(var box=Round(button.X,button.Y,button.Width,button.Height,7))
        using(var fill=new SolidBrush(locked?C(0x153C37):C(0x303844)))g.FillPath(fill,box);
        float lx=button.X+(locked?18:15);
        Text(locked?"解锁":"锁定",button.Right-(locked?24:21),20,13,buttonText,true,1,true);
        using(var pn=new Pen(buttonText,1.6f)){
            g.DrawArc(pn,lx-4,12,8,9,180,locked?180:145);
            g.DrawLine(pn,lx-4,16,lx-4,20);
            if(locked)g.DrawLine(pn,lx+4,16,lx+4,20);
            using(var pad=Round(lx-6,19,12,9,1.9f))g.DrawPath(pn,pad);
            Dot(lx,23.5f,1.3f,pn.Color);
        }
        if(!locked)for(int i=0;i<3;i++)Dot(326+7*i,21,1.7f,text);
        Line(14,41,346,41,line);
    }
    void Trace(History h,int idx,float x,float y,float w,float height,Color ink){
        int n=0;bool wheel=idx>2;
        float lastX=0,lastY=0;
        foreach(Sample f in h.Items){
            float value=wheel?(f.Travel[idx-3]+20)/120:f.Pedal[idx];
            if(float.IsNaN(value))continue;
            float xx=x+w*(1-(float)(h.Last.Time-f.Time)/5f),yy=y+height*(1-Math.Max(0,Math.Min(1,value)));
            if(n==stroke.Length)break;
            stroke[n++]=new PointF(xx,yy);lastX=xx;lastY=yy;
        }
        if(n>=2){
            using(var path=new GraphicsPath()){
                var pts=new PointF[n];Array.Copy(stroke,pts,n);path.AddLines(pts);
                using(Pen p=new Pen(ink,wheel?1.4f:2.1f)){
                    p.LineJoin=LineJoin.Round;p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;g.DrawPath(p,path);
                }
                if(!wheel){
                    path.AddLine(lastX,lastY,lastX,y+height);path.AddLine(lastX,y+height,pts[0].X,y+height);
                    path.CloseFigure();
                    using(var b=new LinearGradientBrush(new RectangleF(x,y-1,w,height+3),Color.FromArgb(51,ink),Color.FromArgb(1,ink),90f))g.FillPath(b,path);
                }
            }
        }
        if(n>0)Dot(lastX,lastY,wheel?1.9f:2.55f,ink);
    }
    void InputPanel(History hist){
        Sample f=hist.Last;
        for(int k=0;k<3;k++){
            int x=15+113*k;
            Text(names[k],x,63,13,accents[k],true,0,true);
            Text(f.Active?Math.Round(f.Pedal[k]*100).ToString("0")+"%":"—",x+103,62,21,text,true,2);
            Rect(x,81,103,5,C(0x363C48));if(f.Active&&f.Pedal[k]>0)Rect(x,81,103*f.Pedal[k],5,accents[k]);
        }
        float left=17,right=343,y=101,bottom=158;
        for(int i=0;i<=5;i++){float xx=left+(right-left)*i/5;Line(xx,y,xx,bottom,line,.7f);}
        for(int i=0;i<=2;i++){float yy=y+(bottom-y)*i/2;Line(left,yy,right,yy,line,.8f);}
        if(f.Active){
            for(int k=2;k>=0;k--)Trace(hist,k,left,y,right-left,bottom-y,accents[k]);
        }else{
            string msg=f.Status==Mode.Denied?"请用相同权限运行 ACC 与面板":f.Status==Mode.Replay?"游戏回放期间不显示实时输入":f.Status==Mode.Paused?"暂停中，等待恢复驾驶":f.Status==Mode.Stale?"信号中断，正在重新连接":f.Status==Mode.Invalid?"请核对 ACC 版本及通道":"进入驾驶后自动连接";
            Text(msg,180,129,14,muted,false,1,true);
        }
        Text("−5 s",15,170,11,muted,false);
        Text("现在",345,170,11,muted,false,2,true);
    }
    void Car(float scale,int y){
        int pixels=(int)Math.Ceiling(68*scale);
        if(car==null||pixels!=carPixels){
            if(car!=null)car.Dispose();carPixels=pixels;
            car=new Bitmap(pixels*2,(int)Math.Ceiling(132*scale)*2,PixelFormat.Format32bppPArgb);
            using(var ctx=Graphics.FromImage(car)){
                ctx.SmoothingMode=SmoothingMode.AntiAlias;ctx.ScaleTransform(car.Width/68f,car.Height/132f);
                HudCar.Draw(ctx);
            }
        }
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.DrawImage(car,new Rectangle(146,y,68,132));
    }
    void Wheels(History hist,int y,float scale){
        Sample f=hist.Last;
        Text("胎芯温度",16,y+12,12,amber,true,0,true);
        Text("悬挂行程",344,y+12,12,blue,true,2,true);
        Line(77,y+12,135,y+12,line);Line(225,y+12,283,y+12,line);
        Car(scale,y+19);
        for(int k=0;k<4;k++){
            bool right=k%2!=0;
            float x=right?230:16,top=y+26+66*(k/2);
            float t=f.Temp[k],travel=f.Travel[k];
            string temp=f.Active&&!float.IsNaN(t)?Math.Round(t).ToString("0")+"°C":"—";
            string mm=f.Active&&!float.IsNaN(travel)?travel.ToString("0.0",CultureInfo.InvariantCulture):"—";
            Text(positions[k],x,top+12,15,text,true);
            Text(temp,x+113,top+11,20,amber,true,2);
            float sparkWidth=mm.Length>4?30:38;
            Text(mm,x+86,top+38,mm.Length>4?14:17,blue,true,2);Text("mm",x+113,top+39,11,muted,false,2);
            Line(x,top+46,x+sparkWidth,top+46,line);
            if(f.Active)Trace(hist,k+3,x,top+27,sparkWidth,22,blue);
            if(k<2)Line(x,top+58,x+114,top+58,line);
        }
    }
    public void Render(Graphics canvas,History history,float scale,bool locked,int panel,int alpha){
        g=canvas;int height=Height(panel,locked);g.ResetTransform();g.Clear(Color.Transparent);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(scale,scale);
        using(var shape=Round(.7f,.7f,Width-1.4f,height-1.4f,13)){
            using(var b=new LinearGradientBrush(new Rectangle(0,0,Width,height),Color.FromArgb(alpha,22,26,34),Color.FromArgb(alpha,11,14,20),90f))g.FillPath(b,shape);
            using(var p=new Pen(Color.FromArgb(95,127,140,161),1))g.DrawPath(p,shape);
        }
        Header(history.Last,locked);
        if(panel!=Chassis)InputPanel(history);
        if(panel==Full)Line(15,184,345,184,line);
        if(panel!=Pedals)Wheels(history,panel==Full?185:43,scale);
        if(!locked){
            Line(15,height-29,345,height-29,line);
            Text("拖动定位  ·  右键菜单",15,height-15,12,muted,false,0,true);
            Text("Ctrl + Shift + F9  锁定",345,height-15,12,text,true,2,true);
        }
        g.Flush();
    }
}
}

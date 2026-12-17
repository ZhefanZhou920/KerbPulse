using System;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Globalization;

namespace KerbPulse {
internal sealed class PaintHUD : IDisposable {
    public SteeringMap Steering=new SteeringMap();
    public const int Width=360;
    public const int Full=0,Pedals=1,Chassis=2;
    public static readonly Rectangle UnlockArea=new Rectangle(276,5,72,31);
    public static readonly Rectangle LockArea=new Rectangle(253,5,62,31);
    public static Rectangle ButtonBounds(bool locked,float scale){
        var r=locked?UnlockArea:LockArea;
        return Rectangle.Round(new RectangleF(scale*r.Left,scale*r.Top,scale*r.Width,scale*r.Height));
    }
    const int WheelHeight=215;
    static int InputsEnd(bool compare){return compare?281:253;}
    public static int Height(int panel,bool locked,bool compare=true){
        return (panel==Chassis?42:InputsEnd(compare))+(panel==Pedals?0:WheelHeight)+(locked?0:29);
    }
    static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
    readonly Color text=C(0xF4F6FA),muted=C(0xB1BCCA),dim=C(0x778292),line=Color.FromArgb(82,128,144,163);
    readonly Color amber=C(0xFFCB7C),blue=C(0x80CBFF),gold=C(0xFFDB67),disc=C(0xFFA38F);
    readonly Color[] accents={C(0x52EAC0),C(0xFF6155),C(0xAC9BFF)};
    readonly string[] positions={"FL","FR","RL","RR"};
    readonly string[] names={"油门","刹车","离合"};
    readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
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
        Color signal=f.Status==Mode.Live?accents[0]:(f.Status==Mode.Denied||f.Status==Mode.Invalid)?accents[1]:amber;
        var button=locked?UnlockArea:LockArea;
        float end=button.Left-9;
        float statusSize=!locked&&f.Label.Length>=4?11.5f:13f;
        float dot=end-g.MeasureString(f.Label,F(statusSize,true,true),PointF.Empty,sf).Width-9;
        float modelSize=11.5f;
        while(modelSize>9&&g.MeasureString(f.Model,F(modelSize,true,false),PointF.Empty,sf).Width>dot-130)modelSize-=.5f;
        Text(f.Model,122,20,modelSize,muted,true);
        Dot(dot,21,3.4f,signal);Text(f.Label,end,20.5f,statusSize,signal,true,2,true);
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
    // All graphs use the same five-second clock. Unknown values break the line.
    static float TimeX(History h,double time,float x,float width){
        return x+width*(1f-(float)(h.Last.Time-time)/5f);
    }
    void Trace(History h,int idx,float x,float y,float w,float height,Color ink){
        bool wheel=idx>=3,steering=idx<0;
        float lastX=0,lastY=0;
        bool started=false;
        using(var path=new GraphicsPath()){
            foreach(Sample f in h.Items){
                float value=steering?(Steering.Plot(f.Steer)+1f)*.5f:wheel?(f.Travel[idx-3]+20)/120:f.Pedal[idx];
                if(float.IsNaN(value)){started=false;continue;}
                float xx=TimeX(h,f.Time,x,w),yy=y+height*(1-Math.Max(0,Math.Min(1,value)));
                if(started)path.AddLine(lastX,lastY,xx,yy);
                else path.StartFigure();
                started=true;lastX=xx;lastY=yy;
            }
            if(path.PointCount>=2){
                using(Pen p=new Pen(ink,wheel?1.4f:2f)){
                    p.LineJoin=LineJoin.Round;p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;
                    g.DrawPath(p,path);
                }
                if(!wheel&&!steering){
                    path.AddLine(lastX,lastY,lastX,y+height);path.AddLine(lastX,y+height,TimeX(h,h.Items.Peek().Time,x,w),y+height);
                    path.CloseFigure();
                    using(var b=new LinearGradientBrush(new RectangleF(x,y-1,w,height+3),Color.FromArgb(48,ink),Color.FromArgb(1,ink),90f))g.FillPath(b,path);
                }
            }
        }
        if(started)Dot(lastX,lastY,wheel?1.85f:2.55f,ink);
    }
    const float Left=17,Right=251,Span=Right-Left;
    void Highlight(float start,float end,bool tc,Color color){
        float width=Math.Max(1.6f,end-start);
        start=Math.Min(start,Right-width);
        Rect(start,101,width,57,Color.FromArgb(36,color));
        Rect(start,tc?96:160,width,3.6f,color);
    }
    void Events(History h,bool tc,Color color){
        float start=-1;
        foreach(Sample p in h.Items){
            bool on=(tc?p.TcActive:p.AbsActive)==true;
            if(on&&start<0)start=TimeX(h,p.Time,Left,Span);
            if(!on&&start>=0){
                Highlight(start,TimeX(h,p.Time,Left,Span),tc,color);start=-1;
            }
        }
        if(start>=0)Highlight(start,Right,tc,color);
    }
    void AssistLight(string name,int level,bool? on,int y,Color ink){
        bool lit=on==true;
        Color fg=lit?C(0x10151B):on.HasValue?text:dim;
        using(var box=Round(269,y-13,76,26,5))
        using(var fill=new SolidBrush(lit?ink:C(0x282E38)))g.FillPath(fill,box);
        Dot(278,y,3,lit?fg:on.HasValue?C(0x525B6B):dim);
        Text(name,286,y-.5f,13,fg,true);
        Text(level>=0?level.ToString():"—",338,y-.5f,14,fg,true,2);
    }
    static string Speed(float kmh){return float.IsNaN(kmh)?"—":Math.Round(kmh).ToString("0");}
    void Comparison(History h){
        var a=h.Assists;var f=h.Last;
        Line(15,248,345,248,line);
        Text("当前车速",15,264,12,text,true,0,true);
        Text(Speed(f.Active?f.SpeedKmh:float.NaN),122,264,16,text,true,2);
        Text("km/h",160,264,11,muted,false,2);
        Line(178,256,178,272,line);
        if(a.Matched){
            Text(a.PreviousTimed?"上圈同位置":"上圈·参考",195,264,12,muted,true,0,true);
            Text(Speed(a.PrevSpeedKmh),307,264,16,muted,true,2);
            Text("km/h",345,264,11,muted,false,2);
        }else{
            Text("上圈",195,264,12,muted,true,0,true);
            Text(a.PendingLabel(f),345,264,11.5f,muted,false,2,true);
        }
    }
    void InputPanel(History hist){
        Sample f=hist.Last;
        for(int k=0;k<3;k++){
            int x=15+113*k;
            Text(names[k],x,63,13,accents[k],true,0,true);
            Text(f.Active?Math.Round(f.Pedal[k]*100).ToString("0")+"%":"—",x+103,62,21,text,true,2);
            Rect(x,81,103,5,C(0x363C48));if(f.Active&&f.Pedal[k]>0)Rect(x,81,103*f.Pedal[k],5,accents[k]);
        }
        for(int i=0;i<=5;i++){
            float xx=Left+Span*i/5;
            Line(xx,101,xx,158,line,.7f);Line(xx,175,xx,222,line,.7f);
        }
        for(int i=0;i<=2;i++){
            Line(Left,101+28.5f*i,Right,101+28.5f*i,line,.8f);
            Line(Left,175+23.5f*i,Right,175+23.5f*i,i==1?dim:line,i==1?1:.8f);
        }
        float half=23.5f*Steering.Plot(.5f);
        using(var guide=new Pen(Color.FromArgb(70,gold),.7f)){
            guide.DashPattern=new float[]{4,5};
            g.DrawLine(guide,Left,198.5f-half,Right,198.5f-half);
            g.DrawLine(guide,Left,198.5f+half,Right,198.5f+half);
        }
        if(f.Active){
            Events(hist,true,accents[0]);Events(hist,false,accents[1]);
            for(int k=2;k>=0;k--)Trace(hist,k,Left,101,Span,57,accents[k]);
            Trace(hist,-1,Left,175,Span,47,gold);
        }else{
            string msg=f.Status==Mode.Denied?"请用相同权限运行 ACC 与面板":f.Status==Mode.Replay?"游戏回放期间不显示实时输入":f.Status==Mode.Paused?"暂停中，等待恢复驾驶":f.Status==Mode.Stale?"信号中断，正在重新连接":f.Status==Mode.Invalid?"请核对 ACC 版本及通道":"进入驾驶后自动连接";
            Text(msg,134,129,13,muted,false,1,true);
        }
        AssistLight("TC",f.TcLevel,f.TcActive,111,accents[0]);
        AssistLight("ABS",f.AbsLevel,f.AbsActive,146,accents[1]);
        float degrees=Steering.Degrees(f);
        HudSteering.Draw(g,307,195,68,degrees);
        bool hasInput=f.Active&&!float.IsNaN(f.Steer)&&!float.IsInfinity(f.Steer);
        string side=f.Steer<0?"左 ":"右 ";
        string percent=hasInput?(Math.Abs(f.Steer)*100).ToString("0.#")+"%":"—";
        string angle="—";
        if(hasInput){
            if(float.IsNaN(degrees))angle=percent=="0%"?"回正":side+percent;
            else angle=Math.Abs(degrees)<.5?"0°":side+Math.Round(Math.Abs(degrees),MidpointRounding.AwayFromZero).ToString("0")+"°";
        }
        Text(angle,307,236,13,gold,true,1,true);
        Text("−5 s",15,236,11.5f,muted);
        Text("转向",70,236,11.5f,gold,true,0,true);
        Text(percent,117,236,12,gold,true,1);
        Text("↑ 右   ↓ 左",150,236,11.5f,gold,true,0,true);
        Text("现在",253,236,11.5f,muted,false,2,true);
        if(hist.Assists.Enabled)Comparison(hist);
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
        Text("胎芯温度",16,y+15,12,amber,true,0,true);
        Text("胎压",117,y+15,12,text,true,1,true);
        Text("刹车盘温度",213,y+15,12,disc,true,1,true);
        Text("悬挂行程",344,y+15,12,blue,true,2,true);
        Car(scale,y+53);
        for(int k=0;k<4;k++){
            bool right=k%2!=0;
            float x=right?230:16,top=y+29+90*(k/2);
            float t=f.Temp[k],travel=f.Travel[k];
            string temp=f.Active&&!float.IsNaN(t)?Math.Round(t).ToString("0")+"°C":"—";
            string mm=f.Active&&!float.IsNaN(travel)?travel.ToString("0.0",CultureInfo.InvariantCulture):"—";
            string psi=f.Active&&!float.IsNaN(f.Pressure[k])?f.Pressure[k].ToString("0.0",CultureInfo.InvariantCulture):"—";
            string rotor=f.Active&&!float.IsNaN(f.BrakeTemp[k])?Math.Round(f.BrakeTemp[k]).ToString("0")+"°C":"—";
            Text(positions[k],x,top+11,15,text,true);
            Text(temp,x+113,top+10,18,amber,true,2);
            Text("胎压",x,top+31,11.5f,muted,false,0,true);
            Text(psi,x+86,top+30,15,text,true,2);
            Text("psi",x+113,top+31,11.5f,muted,false,2);
            Text("刹车盘",x,top+50,11.5f,muted,false,0,true);
            Text(rotor,x+113,top+49,15,disc,true,2);
            float sparkWidth=mm.Length>4?30:38;
            Text(mm,x+86,top+69,mm.Length>4?13:15,blue,true,2);Text("mm",x+113,top+70,11,muted,false,2);
            Line(x,top+76,x+sparkWidth,top+76,line);
            if(f.Active)Trace(hist,k+3,x,top+60,sparkWidth,18,blue);
            if(k<2)Line(x,top+85,x+114,top+85,line);
        }
    }
    public void Render(Graphics canvas,History history,float scale,bool locked,int panel,int alpha){
        bool compare=history.Assists.Enabled;
        g=canvas;int height=Height(panel,locked,compare);g.ResetTransform();g.Clear(Color.Transparent);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(scale,scale);
        using(var shape=Round(.7f,.7f,Width-1.4f,height-1.4f,13)){
            using(var b=new LinearGradientBrush(new Rectangle(0,0,Width,height),Color.FromArgb(alpha,22,26,34),Color.FromArgb(alpha,11,14,20),90f))g.FillPath(b,shape);
            using(var p=new Pen(Color.FromArgb(95,127,140,161),1))g.DrawPath(p,shape);
        }
        Header(history.Last,locked);
        if(panel!=Chassis)InputPanel(history);
        if(panel==Full)Line(15,InputsEnd(compare)-1,345,InputsEnd(compare)-1,line);
        if(panel!=Pedals)Wheels(history,panel==Full?InputsEnd(compare):42,scale);
        if(!locked){
            Line(15,height-29,345,height-29,line);
            Text("拖动定位  ·  右键菜单",15,height-15,12,muted,false,0,true);
            Text("Ctrl + Shift + F9  锁定",345,height-15,12,text,true,2,true);
        }
        g.Flush();
    }
}
}

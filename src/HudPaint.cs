using System;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Globalization;

namespace KerbPulse {
internal sealed partial class PaintHUD : IDisposable {
    public SteeringMap Steering=new SteeringMap();
    public RevScale Revs=new RevScale();
    public bool LockHot,MenuHot;

    // Single logical coordinate system for the rendered HUD and its native hit targets.
    public const int Width=360,Full=0,Pedals=1,Chassis=2;
    internal const int HeaderHeight=40,SpeedTop=236,SpeedHeight=40,AxleHeight=80;
    const int Edge=12,Gap=8,Mid=Width/2,End=Width-Edge,Footer=28;
    internal const int PlotLeft=Edge,PlotRight=256,PlotSpan=PlotRight-PlotLeft;
    internal const int PedalY=100,PedalH=52,SteerY=168,SteerH=40;
    internal const int Rail=272,RailWidth=End-Rail,WheelX=Rail+RailWidth/2,WheelY=186;
    internal const int TcY=110,AbsY=140;
    const int EngineHeight=40;
    static int InputsEnd(bool compare,bool engine){return SpeedTop+(compare?SpeedHeight:0)+(engine?EngineHeight:0);}
    static int AxleSize(bool showTravel){return showTravel?AxleHeight:68;}
    public static int Height(int panel,bool locked,bool compare=true,bool engine=true,bool gAndFuel=true,bool showTravel=false){
        return (panel==Chassis?HeaderHeight:InputsEnd(compare,engine)+(gAndFuel?HudLayout.StripHeight:0))
            +(panel==Pedals?0:2*AxleSize(showTravel))+(locked?0:Footer);
    }
    static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
    // A matte instrument face. Vivid ink is reserved for the corresponding signal.
    static readonly Color asphalt=C(0x0B1016),strip=C(0x171F29),edge=C(0x35414D),track=C(0x293541),
        white=C(0xF5F8FC),label=C(0xC4D0DC),soft=C(0xA2B3C4),quiet=C(0x8698AC),
        brake=C(0xFF7066),gas=C(0x4FE3AF),clutch=C(0xC1ACFF),gold=C(0xFFD36A),
        travel=C(0x7ECFFF),rubber=C(0xFFD29A),signalRed=C(0xFF554A),
        key=C(0x27323E),hover=C(0x405569),grid=Color.FromArgb(100,87,107,126);
    static readonly Color[] pedalInk={gas,brake,clutch};
    static readonly string[] positions={"FL","FR","RL","RR"};
    static readonly string[] pedals={"油门","刹车","离合"};
    readonly Dictionary<int,Font> fonts=new Dictionary<int,Font>();
    readonly StringFormat sf=new StringFormat(StringFormat.GenericTypographic){
        LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.NoClip};
    Graphics g;
    Bitmap car;
    int carPixels,opacity;
    const int Regular=0,Heavy=1,Chinese=2,Caption=3,Code=4;
    Font F(float size,int face){
        int token=(int)(size*2)*8+face;
        Font font;
        if(!fonts.TryGetValue(token,out font)){
            string family=face==Code?"Bahnschrift":face==Chinese||face==Caption?"Microsoft YaHei UI":"Segoe UI";
            var style=face==Regular||face==Caption?FontStyle.Regular:FontStyle.Bold;
            font=new Font(family,size,style,GraphicsUnit.Pixel);
            fonts.Add(token,font);
        }
        return font;
    }
    public void Dispose(){
        foreach(Font f in fonts.Values)f.Dispose();
        fonts.Clear();sf.Dispose();
        if(car!=null)car.Dispose();
    }
    // Segoe UI's tabular digits are right-aligned to a fixed stop. Units stay put.
    void Text(string value,float x,float y,float size,Color ink,int face=Regular,int align=0){
        sf.Alignment=(StringAlignment)align;
        Font font=F(size,face);
        if(opacity<200&&ink!=asphalt){
            // Keep glyphs readable on sunlit asphalt even at reduced panel opacity.
            using(var shadow=new SolidBrush(Color.FromArgb(220,asphalt))){
                g.DrawString(value,font,shadow,new PointF(x+1,y+1),sf);
                g.DrawString(value,font,shadow,new PointF(x-1,y),sf);
                g.DrawString(value,font,shadow,new PointF(x,y-1),sf);
            }
        }
        using(var brush=new SolidBrush(ink))g.DrawString(value,font,brush,new PointF(x,y),sf);
    }
    void Number(string s,float right,float y,float size,Color ink,float width){
        while(size>10&&g.MeasureString(s,F(size,Heavy),PointF.Empty,sf).Width>width)size--;
        Text(s,right,y,size,ink,Heavy,2);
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
    void Pad(float x,float y,float width,float height,float radius,Color c){
        using(var p=Round(x,y,width,height,radius))
        using(var b=new SolidBrush(c))g.FillPath(b,p);
    }
    void Mark(float x,float y){
        using(var brush=new SolidBrush(signalRed)){
            for(int n=0;n<=9;n+=9)g.FillPolygon(brush,new[]{
                new PointF(x+n+6,y),new PointF(x+n+12,y),new PointF(x+n+6,y+16),new PointF(x+n,y+16)});
        }
    }
    void Header(Sample f,HudLayout layout){
        bool locked=layout.Locked;
        Mark(Edge,12);
        var state=g.Save();
        g.TranslateTransform(38,20);
        using(var slant=new Matrix(1,0,-.15f,1,0,0))g.MultiplyTransform(slant);
        Text("KERBPULSE",0,0,14,white,Code);
        g.Restore(state);
        Line(124,12,124,28,edge);
        Color signal=f.Status==Mode.Live?gas:f.Status==Mode.Denied||f.Status==Mode.Invalid?brake:gold;
        var button=layout.Button;
        float end=button.Left-8;
        float statusSize=locked?12:11;
        float dot=end-g.MeasureString(f.Label,F(statusSize,Chinese),PointF.Empty,sf).Width-8;
        float modelSize=13;
        while(modelSize>9&&g.MeasureString(f.Model,F(modelSize,Code),PointF.Empty,sf).Width>dot-140)modelSize--;
        Text(f.Model,132,20,modelSize,label,Code);
        if(layout.Wide)Text("超薄横条    ·    拖动定位    ·    右键菜单    ·    Ctrl + Shift + F9 锁定",
            layout.Width/2,20,13,label,Caption,1);
        Dot(dot,20,3,signal);
        Text(f.Label,end,20,statusSize,signal,Chinese,2);
        float lx=button.Left+button.Width/2-16;
        Pad(button.X+4,6,button.Width-8,28,4,LockHot?hover:key);
        Text(locked?"解锁":"锁定",lx+10,20,13,white,Chinese);
        using(var pen=new Pen(white,1.6f)){
            g.DrawArc(pen,lx-4,12,8,9,180,locked?180:148);
            g.DrawLine(pen,lx-4,16,lx-4,19);
            if(locked)g.DrawLine(pen,lx+4,16,lx+4,19);
            using(var pad=Round(lx-6,19,12,9,1.6f))g.DrawPath(pen,pad);
            Dot(lx,23.5f,1.3f,white);
        }
        if(!locked){
            if(MenuHot||opacity<200)Pad(layout.Menu.X+4,6,32,28,4,MenuHot?hover:key);
            for(int i=-1;i<=1;i++)Dot(layout.Menu.X+20+i*7,20,1.65f,white);
        }
        Line(Edge,HeaderHeight,layout.Width-Edge,HeaderHeight,edge);
    }
    // The end caps repeat the pedal symbols, so colour is not the only key.
    void Marker(int channel,float x,float y,float r,Color ink){
        if(channel==1)Rect(x-r,y-r,2*r,2*r,ink);
        else if(channel==2)Line(x-r-1,y,x+r+1,y,ink,2);
        else Dot(x,y,r,ink);
    }
    void Pedal(Sample f,int channel,int x,int width){
        bool minor=channel==2;
        float v=f.Pedal[channel];
        Color ink=pedalInk[channel],number=minor&&v==0?label:white;
        int right=x+width,unit=minor?13:17;
        if(!minor)Marker(channel,x+4,64,3.5f,ink);
        Text(pedals[channel],minor?x:x+14,64,minor?12:14,minor?label:white,Chinese);
        Number(f.Active?Math.Round(v*100).ToString("0"):"—",right-unit,minor?63:62,minor?18:28,number,minor?37:59);
        Text("%",right,minor?65:66,minor?12:15,minor?label:ink,Heavy,2);
        Rect(x,80,width,7,track);
        if(f.Active&&v>0)Rect(x,80,width*v,7,ink);
        for(int i=1;i<4;i++)Rect(x+width*i*.25f-.5f,80,1,7,Color.FromArgb(150,asphalt));
    }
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
                using(Pen p=new Pen(ink,wheel?1.5f:idx==2?1.7f:2.3f)){
                    p.LineJoin=LineJoin.Round;p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;
                    if(opacity<200){
                        using(var under=new Pen(Color.FromArgb(185,asphalt),p.Width+2)){
                            under.LineJoin=LineJoin.Round;
                            if(idx==2)under.DashPattern=new[]{1.4f,.9f};
                            g.DrawPath(under,path);
                        }
                    }
                    if(idx==2)p.DashPattern=new[]{3f,2f};
                    g.DrawPath(p,path);
                }
                if(idx==0||idx==1){
                    path.AddLine(lastX,lastY,lastX,y+height);path.AddLine(lastX,y+height,TimeX(h,h.Items.Peek().Time,x,w),y+height);
                    path.CloseFigure();
                    using(var b=new LinearGradientBrush(new RectangleF(x,y-1,w,height+3),Color.FromArgb(44,ink),Color.FromArgb(2,ink),90f))g.FillPath(b,path);
                }
            }
        }
        if(started)Marker(idx,lastX,lastY,wheel?1.75f:2.8f,ink);
    }
    void Highlight(float start,float end,bool tc,Color color,Rectangle plot){
        float width=Math.Max(2,end-start);
        start=Math.Min(start,plot.Right-width);
        Rect(start,plot.Y,width,plot.Height,Color.FromArgb(32,color));
        float y=tc?plot.Top-6:plot.Bottom+3;
        if(opacity<200)Rect(start-1,y-1,width+2,5,asphalt);
        Rect(start,y,width,3,color);
    }
    void Events(History h,bool tc,Color color,Rectangle plot){
        float start=-1;
        foreach(Sample p in h.Items){
            bool on=(tc?p.TcActive:p.AbsActive)==true;
            if(on&&start<0)start=TimeX(h,p.Time,plot.Left,plot.Width);
            if(!on&&start>=0){
                Highlight(start,TimeX(h,p.Time,plot.Left,plot.Width),tc,color,plot);start=-1;
            }
        }
        if(start>=0)Highlight(start,plot.Right,tc,color,plot);
    }
    void AssistLight(string name,int level,bool? on,int y,Color ink,int x=Rail,int width=RailWidth){
        bool lit=on==true;
        Color fg=lit?asphalt:on.HasValue?white:soft;
        Pad(x,y-13,width,26,3,lit?ink:key);
        if(lit){
            Line(x+6,y+5,x+10,y-5,fg,2);
            Line(x+10,y+5,x+14,y-5,fg,2);
        }else{
            using(var p=new Pen(quiet,1.5f))g.DrawEllipse(p,x+7,y-3,6,6);
        }
        Text(name,x+20,y+1,14,fg,Code);
        Number(level>=0?level.ToString():"—",x+width-7,y-1,16,fg,20);
    }
    // Difference of the two displayed integers, so the values agree at rounding boundaries.
    internal static string SpeedDelta(float current,float previous){
        double delta=Math.Round(current)-Math.Round(previous);
        return delta.ToString("+0;-0;0",CultureInfo.InvariantCulture);
    }
    void GearTile(Sample f,int x,int y,int w,int h){
        bool known=f.Active&&f.Gear.HasValue;
        Pad(x,y,w,h,4,known?white:key);
        Text(f.GearLabel,x+w*.5f,y+h*.5f,h*.83f,known?asphalt:soft,Code,1);
    }
    void RpmValue(Sample f,int right,int y,int size,int width){
        Number(f.RpmLabel,right-40,y-1,size,white,width);
        Text("RPM",right,y+1,13,label,Code,2);
    }
    void Tachometer(Sample f,int x,int y,int width,int height){
        int lit=Revs.Lights(f);
        if(lit<0)return;
        const int segments=20;
        float step=width/(float)segments;
        bool highlight=lit==20&&f.Gear>0&&f.Pedal[0]>.25f&&f.Pedal[1]<.05f;
        for(int i=0;i<segments;i++)
            Rect(x+i*step,y,step-1.5f,height,i>=lit?track:highlight||i>=15?signalRed:i>=9?gold:travel);
    }
    void EngineRow(Sample f,int top){
        GearTile(f,Edge,top+4,34,32);
        Tachometer(f,58,top+15,172,10);
        RpmValue(f,End,top+20,21,70);
    }
    void Comparison(History h){
        var a=h.Assists;var f=h.Last;
        const int y=SpeedTop+SpeedHeight/2;
        Rect(0,SpeedTop,Width,SpeedHeight,Color.FromArgb(175,strip));
        Text("车速",Edge,y,13,label,Chinese);
        bool speed=f.Active&&!float.IsNaN(f.SpeedKmh);
        Number(speed?Math.Round(f.SpeedKmh).ToString("0"):"—",92,y-1,22,white,44);
        Text("km/h",100,y,12,label,Heavy);
        Line(144,y-10,144,y+10,edge);
        if(a.Matched&&speed){
            Text(a.PreviousTimed?"上圈同位置":"上圈·参考",156,y,12,label,Chinese);
            Number(Math.Round(a.PrevSpeedKmh).ToString("0"),260,y-1,19,white,40);
            Line(272,y-10,272,y+10,edge);
            Text("Δ",284,y,14,soft,Heavy);
            Number(SpeedDelta(f.SpeedKmh,a.PrevSpeedKmh),End,y-1,18,white,52);
        }else{
            Text("上圈",156,y,13,label,Chinese);
            Text(a.PendingLabel(f),End,y,13,label,Caption,2);
        }
    }
    void GraphAxes(){
        for(int i=0;i<=5;i++){
            float xx=PlotLeft+PlotSpan*i/5;
            Line(xx,PedalY,xx,PedalY+PedalH,grid,.8f);
            Line(xx,SteerY,xx,SteerY+SteerH,grid,.8f);
        }
        for(int i=0;i<=2;i++)Line(PlotLeft,PedalY+PedalH*i/2,PlotRight,PedalY+PedalH*i/2,grid,.8f);
        float zero=SteerY+SteerH/2,half=SteerH/2*Steering.Plot(.5f);
        Line(PlotLeft,zero,PlotRight,zero,quiet,.9f);
        using(var guide=new Pen(Color.FromArgb(98,gold),.8f)){
            guide.DashPattern=new float[]{4,5};
            g.DrawLine(guide,PlotLeft,zero-half,PlotRight,zero-half);
            g.DrawLine(guide,PlotLeft,zero+half,PlotRight,zero+half);
        }
        Text("右",PlotRight+10,zero-half,11,label,Chinese,1);
        Text("左",PlotRight+10,zero+half,11,label,Chinese,1);
    }
    void InputPanel(History hist){
        Sample f=hist.Last;
        // Left and right triggers flank the smaller clutch channel.
        const int outer=120,inside=Width-Edge*2-outer*2-Gap*2;
        Pedal(f,1,Edge,outer);
        Pedal(f,2,Mid-inside/2,inside);
        Pedal(f,0,End-outer,outer);
        GraphAxes();
        if(f.Active){
            var plot=new Rectangle(PlotLeft,PedalY,PlotSpan,PedalH);
            Events(hist,true,gas,plot);Events(hist,false,brake,plot);
            for(int k=2;k>=0;k--)Trace(hist,k,PlotLeft,PedalY,PlotSpan,PedalH,pedalInk[k]);
            Trace(hist,-1,PlotLeft,SteerY,PlotSpan,SteerH,gold);
        }else{
            string msg=f.Status==Mode.Denied?"请用相同权限运行 ACC 与面板":f.Status==Mode.Replay?"游戏回放期间不显示实时输入":f.Status==Mode.Paused?"暂停中，等待恢复驾驶":f.Status==Mode.Stale?"信号中断，正在重新连接":f.Status==Mode.Invalid?"请核对 ACC 版本及通道":"进入驾驶后自动连接";
            Text(msg,PlotLeft+PlotSpan/2,PedalY+PedalH/2,13,label,Caption,1);
        }
        AssistLight("TC",f.TcLevel,f.TcActive,TcY,gas);
        AssistLight("ABS",f.AbsLevel,f.AbsActive,AbsY,brake);
        float degrees=Steering.Degrees(f);
        HudSteering.Draw(g,WheelX,WheelY,60,degrees);
        string percent,angle;
        SteeringReadout(f,degrees,out percent,out angle);
        Text(angle,WheelX,222,16,gold,Chinese,1);
        Text("−5 s",Edge,222,12,soft,Heavy);
        if(hist.Notice.Visible)FlagBanner(hist.Notice,134,211);
        else{
            Text("转向",96,222,12,gold,Chinese);
            Number(percent,176,221,14,gold,52);
        }
        Text("现在",PlotRight,222,12,soft,Caption,2);
        if(hist.Assists.Enabled)Comparison(hist);
    }
    static void SteeringReadout(Sample f,float degrees,out string percent,out string angle){
        bool hasInput=f.Active&&!float.IsNaN(f.Steer)&&!float.IsInfinity(f.Steer);
        string side=f.Steer<0?"左 ":"右 ";
        percent=hasInput?(Math.Abs(f.Steer)*100).ToString("0.#")+"%":"—";
        angle="—";
        if(hasInput){
            if(float.IsNaN(degrees))angle=percent=="0%"?"回正":side.Trim();
            else angle=Math.Abs(degrees)<.5?"0°":side+Math.Round(Math.Abs(degrees),MidpointRounding.AwayFromZero).ToString("0")+"°";
        }
    }
    void Car(float scale,int centerY){
        const int width=52,height=102;
        int pixels=(int)Math.Ceiling(width*scale);
        if(car==null||pixels!=carPixels){
            if(car!=null)car.Dispose();carPixels=pixels;
            car=new Bitmap(pixels*2,(int)Math.Ceiling(height*scale)*2,PixelFormat.Format32bppPArgb);
            using(var raw=new Bitmap(car.Width,car.Height,PixelFormat.Format32bppPArgb))
            using(var ctx=Graphics.FromImage(car))
            using(var attr=new ImageAttributes()){
                using(var art=Graphics.FromImage(raw)){
                    art.ScaleTransform(raw.Width/68f,raw.Height/132f);
                    HudCar.Draw(art);
                }
                // A cool, neutral locator for the four corners. Cache it once per scale.
                attr.SetColorMatrix(new ColorMatrix(new float[][] {
                    new float[]{.36f,.42f,.48f,0,0},new float[]{.31f,.35f,.38f,0,0},
                    new float[]{.09f,.1f,.12f,0,0},new float[]{0,0,0,.88f,0},new float[]{0,0,0,0,1}
                }));
                ctx.DrawImage(raw,new Rectangle(0,0,car.Width,car.Height),0,0,raw.Width,raw.Height,GraphicsUnit.Pixel,attr);
            }
        }
        var saved=g.Save();
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.DrawImage(car,new Rectangle(Mid-width/2,centerY-height/2,width,height));
        g.Restore(saved);
        Line(Mid-5,centerY-58,Mid,centerY-63,soft,1.6f);
        Line(Mid,centerY-63,Mid+5,centerY-58,soft,1.6f);
    }
    static string Value(bool active,float value,bool tenths){
        return active&&!float.IsNaN(value)?value.ToString(tenths?"0.0":"0",CultureInfo.InvariantCulture):"—";
    }
    void Corner(History hist,int k,int x,int y,int w,bool showTravel){
        if(!showTravel)y+=3;
        Sample f=hist.Last;
        string temp=Value(f.Active,f.Temp[k],false);
        string rotor=Value(f.Active,f.BrakeTemp[k],false);
        string psi=Value(f.Active,f.Pressure[k],true);
        int end=x+w;
        Text(positions[k],x,y+19,17,label,Code);
        Number(psi,end-24,y+18,22,white,68);
        Text("psi",end,y+21,12,label,Heavy,2);
        Text("胎芯",x,y+42,11.5f,label,Caption);
        Number(temp+(temp=="—"?"":"°"),x+60,y+41,15,rubber,36);
        Text("盘温",x+68,y+42,11.5f,label,Caption);
        Number(rotor+(rotor=="—"?"":"°"),end,y+41,15,white,40);
        if(!showTravel)return;
        string mm=Value(f.Active,f.Travel[k],true);
        Text("行程",x,y+62,11.5f,label,Caption);
        Line(x+28,y+69,x+64,y+69,edge);
        if(f.Active)Trace(hist,k+3,x+28,y+52,36,17,travel);
        Number(mm,end-25,y+61,15,travel,w-94);
        Text("mm",end,y+63,12,label,Heavy,2);
    }
    void Wheels(History hist,int y,float scale,bool showTravel){
        const int width=132;
        int axle=AxleSize(showTravel);
        Car(scale,y+axle);
        for(int i=0;i<2;i++){
            int x=i==0?Edge:End-width;
            Corner(hist,i,x,y,width,showTravel);
            Line(x,y+axle,x+width,y+axle,edge);
            Corner(hist,i+2,x,y+axle,width,showTravel);
        }
    }
    public void Render(Graphics canvas,History history,float scale,bool locked,int panel,int alpha){
        Render(canvas,history,scale,new HudLayout(false,panel,locked,history.Assists.Enabled),alpha);
    }
    public void Render(Graphics canvas,History history,float scale,HudLayout layout,int alpha){
        bool compare=history.Assists.Enabled,locked=layout.Locked;
        int panel=layout.Panel;
        g=canvas;opacity=alpha;
        int height=layout.Height;
        g.ResetTransform();g.Clear(Color.Transparent);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(scale,scale);
        using(var shape=Round(.6f,.6f,layout.Width-1.2f,height-1.2f,7)){
            using(var b=new SolidBrush(Color.FromArgb(alpha,asphalt)))g.FillPath(b,shape);
            var state=g.Save();
            g.SetClip(shape);
            if(!layout.Wide||!locked)Header(history.Last,layout);
            if(layout.Wide)Strip(history,layout);
            else{
                if(panel!=Chassis)InputPanel(history);
                if(panel==Full&&!compare)Line(Edge,SpeedTop,End,SpeedTop,edge);
                if(layout.Engine)EngineRow(history.Last,InputsEnd(compare,false));
                int next=panel==Chassis?HeaderHeight:InputsEnd(compare,layout.Engine);
                if(layout.GAndFuel){
                    Line(Edge,next,End,next,edge);
                    GDisplay(history.Last,Edge,next);
                    FuelDisplay(history.Last,Mid,next);
                    next+=HudLayout.StripHeight;
                    Line(Edge,next,End,next,edge);
                }
                if(panel!=Pedals)Wheels(history,next,scale,layout.Travel);
            }
            if(!locked&&!layout.Wide){
                int y=height-Footer;
                Rect(0,y,Width,Footer,strip);
                Text("拖动定位  ·  右键菜单",Edge,y+14,12,label,Caption);
                Text("Ctrl + Shift + F9   锁定",End,y+14,12,white,Chinese,2);
            }
            g.Restore(state);
            using(var p=new Pen(Color.FromArgb(175,edge),1))g.DrawPath(p,shape);
        }
        g.Flush();
    }
}
}

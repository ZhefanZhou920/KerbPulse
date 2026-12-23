using System;
using System.Drawing;

namespace KerbPulse {
// Logical coordinates shared by the native surface, the renderer and the separate
// click-through lock window. Removing the outer tables keeps the speed on axis.
internal struct HudLayout {
    public const int Wing=264,Driver=872,TyreCentre=224,StripHeight=108;
    public const int Side=168;
    public readonly bool Wide,Locked,Engine,GAndFuel,Travel;
    public readonly int WingWidth;
    public readonly int Panel,Width,Height,CoreX,CoreWidth;
    public readonly Rectangle Button,Menu;
    public HudLayout(bool wide,int panel,bool locked,bool compare,bool engine=true,bool gAndFuel=true,bool travel=false){
        Wide=wide;Panel=panel;Locked=locked;
        Engine=engine&&panel!=PaintHUD.Chassis;
        GAndFuel=gAndFuel&&panel!=PaintHUD.Chassis;
        Travel=travel&&panel!=PaintHUD.Pedals;
        WingWidth=panel==PaintHUD.Pedals?0:Travel?Wing:184;
        CoreX=WingWidth+(GAndFuel?Side:0);
        CoreWidth=panel==PaintHUD.Chassis?TyreCentre:Driver;
        Width=wide?CoreWidth+2*CoreX:PaintHUD.Width;
        Height=wide?StripHeight+(locked?0:PaintHUD.HeaderHeight):PaintHUD.Height(panel,locked,compare,Engine,GAndFuel,Travel);
        Button=locked&&wide?new Rectangle(CoreX+CoreWidth-48,0,48,40):
            locked?new Rectangle(Width-84,0,80,40):new Rectangle(Width-112,0,68,40);
        Menu=locked?Rectangle.Empty:new Rectangle(Width-44,0,44,40);
    }
    static Rectangle Scale(Rectangle r,float s){
        return Rectangle.FromLTRB((int)Math.Round(r.Left*s),(int)Math.Round(r.Top*s),
            (int)Math.Round(r.Right*s),(int)Math.Round(r.Bottom*s));
    }
    public Rectangle ButtonBounds(float scale){return Scale(Button,scale);}
    public Rectangle MenuBounds(float scale){return Scale(Menu,scale);}
}

internal sealed partial class PaintHUD {
    static readonly Rectangle StripPedals=new Rectangle(16,43,181,46);
    static readonly Rectangle StripSteer=new Rectangle(737,43,116,49);
    void Strip(History hist,HudLayout layout){
        var state=g.Save();
        if(!layout.Locked)g.TranslateTransform(0,HeaderHeight);
        if(layout.Panel!=Pedals){
            StripTyres(hist,0,0,layout);
            StripTyres(hist,layout.Width-layout.WingWidth,1,layout);
        }
        if(layout.GAndFuel){
            GDisplay(hist.Last,layout.CoreX-HudLayout.Side,0);
            FuelDisplay(hist.Last,layout.CoreX+layout.CoreWidth,0);
        }
        g.TranslateTransform(layout.CoreX,0);
        if(layout.Panel==Chassis){
            Mark(16,12);
            Text("KERBPULSE",44,20,16,white,Code);
            StripIdentity(hist.Last,layout.CoreWidth/2,60);
        }else{
            StripHistory(hist);
            StripTrigger(hist.Last,1,225,321);
            StripSpeed(hist,layout.Engine);
            StripTrigger(hist.Last,0,563,531);
            StripWheel(hist);
        }
        g.Restore(state);
        if(layout.Locked)StripUnlock(layout.Button);
    }
    void StripUnlock(Rectangle button){
        int x=button.Left+button.Width/2;
        if(LockHot){
            Pad(button.Left+2,4,button.Width-4,32,4,hover);
            Text("解锁",x,20,14,white,Chinese,1);
            return;
        }
        Pad(x-15,6,30,28,4,key);
        using(var pen=new Pen(white,1.8f)){
            g.DrawArc(pen,x-5,12,10,10,180,180);
            g.DrawLine(pen,x-5,17,x-5,20);g.DrawLine(pen,x+5,17,x+5,20);
        }
        Pad(x-7,19,14,10,2,white);
        Rect(x-1,22,2,4,asphalt);
    }
    void StripTyres(History hist,int x,int side,HudLayout layout){
        Sample f=hist.Last;
        Rect(x,0,layout.WingWidth,HudLayout.StripHeight,Color.FromArgb(opacity*2/3,strip));
        Text("psi",x+80,19,14,label,Heavy,2);
        Text("胎芯",x+126,20,14,label,Chinese,2);
        Text("盘温",x+174,20,14,label,Chinese,2);
        if(layout.Travel)Text("行程 mm",x+254,20,14,label,Chinese,2);
        for(int row=0;row<2;row++){
            int i=side+row*2,y=50+row*35;
            Text(positions[i],x+10,y+1,16,label,Code);
            Number(Value(f.Active,f.Pressure[i],true),x+83,y,21,white,49);
            string temp=Value(f.Active,f.Temp[i],false),disc=Value(f.Active,f.BrakeTemp[i],false);
            Number(temp=="—"?temp:temp+"°",x+126,y,18,rubber,40);
            Number(disc=="—"?disc:disc+"°",x+174,y,18,white,45);
            if(!layout.Travel)continue;
            if(f.Active)Trace(hist,i+3,x+179,y-13,27,18,travel);
            Number(Value(f.Active,f.Travel[i],true),x+254,y,17,travel,44);
        }
    }
    void StripTrigger(Sample f,int channel,int x,int bar){
        bool braking=channel==1;
        Color ink=pedalInk[channel];
        Marker(channel,x+16,20,4,ink);
        Text(pedals[channel],x+26,20,16,label,Chinese);
        float v=f.Active?f.Pedal[channel]:0;
        Number(f.Active?Math.Round(100*v).ToString("0"):"—",x+61,52,35,white,61);
        Text("%",x+64,58,17,ink,Heavy);
        Rect(bar,12,20,84,track);
        if(v>0)Rect(bar,96-84*v,20,84*v,ink);
        for(int i=1;i<10;i++)Rect(bar,12+8.4f*i-.6f,20,1.2f,Color.FromArgb(175,asphalt));
        AssistLight(braking?"ABS":"TC",braking?f.AbsLevel:f.TcLevel,braking?f.AbsActive:f.TcActive,86,ink,x,78);
    }
    void StripIdentity(Sample f,int x,int y){
        Text(f.Model,x,y,18,white,Code,1);
        Text(f.Label,x,y+26,15,f.Status==Mode.Live?gas:gold,Chinese,1);
    }
    void StripSpeed(History hist,bool engine){
        const int center=HudLayout.Driver/2;
        var a=hist.Assists;var f=hist.Last;
        bool notice=hist.Notice.Visible;
        if(notice)FlagBanner(hist.Notice,center,2);
        if(!f.Active||(!a.Enabled&&!engine)){
            StripIdentity(f,center,notice?48:39);return;
        }
        bool speed=!float.IsNaN(f.SpeedKmh);
        string kmh=speed?Math.Round(f.SpeedKmh).ToString("0"):"—";
        if(notice&&engine){
            GearTile(f,center-80,26,40,42);
            if(a.Enabled){
                Number(kmh,center+40,37,29,white,68);
                Text("km/h",center+80,40,12,label,Heavy,2);
            }
            RpmValue(f,center+80,a.Enabled?60:47,18,68);
            Tachometer(f,center-80,71,160,6);
            if(!a.Enabled)return;
        }else if(notice){
            Number(kmh,center+32,49,38,white,84);
            Text("km/h",center+80,55,14,label,Heavy,2);
        }else if(engine){
            // Keep the original pedal columns and lap comparison fixed while changing gear.
            GearTile(f,center-80,7,46,53);
            if(a.Enabled){
                Number(kmh,center+40,23,36,white,68);
                Text("km/h",center+80,29,12,label,Heavy,2);
                RpmValue(f,center+80,50,20,68);
            }else{
                RpmValue(f,center+80,33,26,68);
            }
            Tachometer(f,center-80,65,160,7);
            if(!a.Enabled){
                Text(f.Model,center,89,16,label,Code,1);
                return;
            }
        }else{
            Text(kmh,center,29,46,white,Code,1);
            Text("km/h",center,59,14,label,Heavy,1);
            Line(center-80,71,center+80,71,edge);
        }
        if(notice)g.TranslateTransform(0,4);
        if(a.Matched&&speed){
            Text(a.PreviousTimed?"上圈":"参考",center-79,88,14,label,Chinese);
            Number(Math.Round(a.PrevSpeedKmh).ToString("0"),center-9,87,20,white,40);
            Text("Δ",center+6,88,16,label,Heavy);
            Number(SpeedDelta(f.SpeedKmh,a.PrevSpeedKmh),center+79,87,22,white,56);
        }else Text(a.PendingLabel(f),center,88,14,label,Chinese,1);
        if(notice)g.TranslateTransform(0,-4);
    }
    void StripGrid(Rectangle plot,bool steering){
        for(int i=0;i<=5;i++){
            float x=plot.X+i*plot.Width/5f;
            Line(x,plot.Top,x,plot.Bottom,grid);
        }
        float mid=plot.Y+.5f*plot.Height;
        Line(plot.Left,mid,plot.Right,mid,steering?quiet:grid);
        if(steering){
            float offset=.5f*plot.Height*Steering.Plot(.5f);
            using(var pen=new Pen(Color.FromArgb(102,gold),1)){
                pen.DashPattern=new[]{4f,5f};
                g.DrawLine(pen,plot.Left,mid-offset,plot.Right,mid-offset);
                g.DrawLine(pen,plot.Left,mid+offset,plot.Right,mid+offset);
            }
        }else{
            Line(plot.Left,plot.Top,plot.Right,plot.Top,grid);
            Line(plot.Left,plot.Bottom,plot.Right,plot.Bottom,grid);
        }
    }
    void StripHistory(History hist){
        var f=hist.Last;
        Mark(16,13);
        if(f.Status==Mode.Live)Text("−5 s",46,21,15,label,Heavy);
        else Text(f.Label,44,21,13,gold,Chinese);
        Text("离合",116,21,14,clutch,Chinese);
        Number(f.Active?Math.Round(f.Pedal[2]*100).ToString("0")+"%":"—",199,20,17,white,50);
        if(!f.Active){
            string hint=f.Status==Mode.Denied?"请以相同权限运行":f.Status==Mode.Replay?"等待返回驾驶":
                f.Status==Mode.Paused?"等待恢复驾驶":f.Status==Mode.Waiting?"进入驾驶后自动连接":"正在重新连接";
            Text(hint,107,65,14,label,Caption,1);return;
        }
        var r=StripPedals;
        StripGrid(r,false);Events(hist,true,gas,r);Events(hist,false,brake,r);
        for(int i=2;i>=0;i--)Trace(hist,i,r.X,r.Y,r.Width,r.Height,pedalInk[i]);
    }
    void StripWheel(History hist){
        var f=hist.Last;
        float angle=Steering.Degrees(f);
        string percent,readout;
        SteeringReadout(f,angle,out percent,out readout);
        HudSteering.Draw(g,692,35,66,angle);
        Text(readout,692,83,17,gold,Chinese,1);
        Text(percent,779,21,16,label,Heavy,1);
        var plot=StripSteer;
        StripGrid(plot,true);
        if(f.Active)Trace(hist,-1,plot.Left,plot.Top,plot.Width,plot.Height,gold);
    }
}
}

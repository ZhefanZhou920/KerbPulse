using System.IO.MemoryMappedFiles;
using System.Drawing;
using System;
using System.Windows.Forms;

namespace KerbPulse {
internal enum RaceFlag { None,Blue,Yellow,Black,White,Chequered,Penalty,Green,Orange,Red,Cleared }
internal struct FlagState {
    public RaceFlag Kind;
    public int Sectors;
    public static FlagState Read(MemoryMappedViewAccessor page){
        int local=page.ReadInt32(1224);
        var flag=new FlagState{Kind=local>=1&&local<=8?(RaceFlag)local:RaceFlag.None};
        if(page.Capacity<1532)return flag;
        // Graphics v1.8.12 exposes three independent sector bits, not yellow severity.
        int mask=0;
        for(int i=0;i<3;i++)if(page.ReadInt32(1504+4*i)==1)mask|=1<<i;
        if(page.ReadInt32(1528)==1)flag.Kind=RaceFlag.Red;
        else if(flag.Kind==RaceFlag.Black||flag.Kind==RaceFlag.Penalty||flag.Kind==RaceFlag.Orange)return flag;
        else if(page.ReadInt32(1524)==1||flag.Kind==RaceFlag.Chequered)flag.Kind=RaceFlag.Chequered;
        else if(mask!=0||page.ReadInt32(1500)==1||flag.Kind==RaceFlag.Yellow){
            flag.Kind=RaceFlag.Yellow;flag.Sectors=mask;
        }else if(flag.Kind==RaceFlag.None){
            if(page.ReadInt32(1516)==1)flag.Kind=RaceFlag.White;
            else if(page.ReadInt32(1520)==1)flag.Kind=RaceFlag.Green;
        }
        return flag;
    }
}
internal sealed class FlagNotice {
    static readonly string[] names={"","蓝旗","黄旗","黑旗","白旗","方格旗","处罚","绿旗","橙旗","红旗","黄旗解除"};
    static readonly string[] sectors={"","S1 ","S2 ","S1 / S2 ","S3 ","S1 / S3 ","S2 / S3 ","S1 / S2 / S3 "};
    public RaceFlag Kind {get;private set;}
    public string Label {get;private set;}
    public bool Visible {get{return Kind!=RaceFlag.None;}}
    double until;
    bool ready;
    public void Reset(){ready=false;Kind=RaceFlag.None;Label="";}
    public void Update(Sample last,Sample now){
        if(!now.Active){Reset();return;}
        if(!ready||now.SessionKey!=last.SessionKey||now.Model!=last.Model||
           now.Time<last.Time||now.Time-last.Time>1.1||(last.Status==Mode.Demo)!=(now.Status==Mode.Demo)){
            Reset();ready=true;return;
        }
        var prev=last.Flags;var next=now.Flags;
        if(prev.Kind==next.Kind&&prev.Sectors==next.Sectors){
            if(now.Time>=until){Kind=RaceFlag.None;Label="";}
            return;
        }
        Kind=next.Kind;
        if(Kind==RaceFlag.None&&prev.Kind==RaceFlag.Yellow)Kind=RaceFlag.Cleared;
        // A short ACC flag pulse can end before the driver has time to read it.
        if(Kind==RaceFlag.None&&prev.Kind==RaceFlag.Green&&now.Time<until&&Label==names[(int)RaceFlag.Green]){
            Kind=RaceFlag.Green;return;
        }
        Label=sectors[next.Sectors]+names[(int)Kind];
        until=now.Time+3;
    }
}
internal sealed class FlagPopup : Form {
    readonly PaintHUD art=new PaintHUD();
    Surface surface;
    RaceFlag kind;
    string label;
    public FlagPopup(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams {
        get{var cp=base.CreateParams;cp.ExStyle|=Native.Layer|Native.Tool|Native.NoActivate|Native.Through;return cp;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }
    internal static Rectangle Place(Rectangle hud,Rectangle work,float scale){
        double s=Math.Min(Math.Max(.8,scale),work.Width/320.0);
        int w=(int)Math.Round(320*s),h=(int)Math.Round(52*s),gap=(int)Math.Round(10*s);
        int x=Prefs.Clip(hud.Left+(hud.Width-w)/2,work.Left,work.Right-w);
        int y=hud.Top-gap-h;
        if(y<work.Top)y=hud.Bottom+gap;
        return new Rectangle(x,Prefs.Clip(y,work.Top,work.Bottom-h),w,h);
    }
    internal bool Present(Form owner,FlagNotice flag,float scale){
        var box=Place(owner.Bounds,Screen.FromControl(owner).WorkingArea,scale);
        bool changed=surface==null||surface.Size!=box.Size||kind!=flag.Kind||label!=flag.Label;
        if(!changed&&Visible&&Bounds==box)return true;
        if(surface==null||surface.Size!=box.Size){
            if(surface!=null)surface.Dispose();
            surface=new Surface(box.Size);
        }
        if(changed)art.RenderPopup(surface.Canvas,box.Size,flag);
        Bounds=box;
        if(!surface.Present(Handle,box.Location)){Hide();return false;}
        kind=flag.Kind;label=flag.Label;
        if(!Visible)Show(owner);
        return true;
    }
    protected override void Dispose(bool disposing){
        if(disposing){if(surface!=null){surface.Dispose();surface=null;}art.Dispose();}
        base.Dispose(disposing);
    }
}
internal sealed partial class PaintHUD {
    internal void RenderPopup(Graphics canvas,Size size,FlagNotice flag){
        g=canvas;opacity=255;
        var state=g.Save();
        g.Clear(Color.Transparent);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(size.Width/320f,size.Height/52f);
        FlagBanner(flag,160,0,true);
        g.Restore(state);g.Flush();
    }
    void FlagBanner(FlagNotice flag,int center,int top,bool popup=false){
        Color bg=white,fg=asphalt;
        switch(flag.Kind){
            case RaceFlag.Yellow:bg=gold;break;
            case RaceFlag.Green:bg=gas;break;
            case RaceFlag.Blue:bg=travel;break;
            case RaceFlag.Orange:bg=C(0xFF9944);break;
            case RaceFlag.Red:case RaceFlag.Penalty:bg=signalRed;break;
            case RaceFlag.Black:bg=Color.Black;fg=white;break;
            case RaceFlag.Cleared:bg=label;break;
        }
        if(popup){
            Pad(0,0,320,52,6,flag.Kind==RaceFlag.Black?white:asphalt);
            Pad(2,2,316,48,4,bg);
            using(var brush=new SolidBrush(fg)){
                for(int i=0;i<2;i++){
                    int x=13+i*11;
                    g.FillPolygon(brush,new[]{new Point(x,37),new Point(x+8,15),new Point(x+14,15),new Point(x+6,37)});
                    g.FillPolygon(brush,new[]{new Point(320-x,15),new Point(312-x,37),new Point(306-x,37),new Point(314-x,15)});
                }
            }
            Text(flag.Label,center,25,26,fg,Chinese,1);
            return;
        }
        Pad(center-80,top,160,21,3,bg);
        Text(flag.Label,center,top+10,14,fg,Chinese,1);
    }
}
}

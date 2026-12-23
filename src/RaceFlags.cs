using System.IO.MemoryMappedFiles;
using System.Drawing;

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
internal sealed partial class PaintHUD {
    void FlagBanner(FlagNotice flag,int center,int top){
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
        Pad(center-80,top,160,21,3,bg);
        Text(flag.Label,center,top+10,14,fg,Chinese,1);
    }
}
}

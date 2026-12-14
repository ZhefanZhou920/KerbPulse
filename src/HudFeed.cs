using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Collections.Generic;

namespace KerbPulse {
internal enum Mode { Waiting, Live, Pit, Paused, Replay, Stale, Denied, Invalid, Demo, Auto }
internal sealed class Sample {
    public readonly float[] Pedal=new float[3], Temp=new float[4], Travel=new float[4];
    public double Time;
    public Mode Status;
    public string Model="";
    public bool Active {get{return Status==Mode.Live||Status==Mode.Pit||Status==Mode.Auto||Status==Mode.Demo;}}
    public string Label {get{
        switch(Status){
            case Mode.Live:return "实时";
            case Mode.Pit:return "维修区";
            case Mode.Demo:return "模拟演示";
            case Mode.Auto:return "AI 驾驶";
            case Mode.Paused:return "已暂停";
            case Mode.Replay:return "游戏回放";
            case Mode.Stale:return "数据中断";
            case Mode.Denied:return "读取受限";
            case Mode.Invalid:return "数据异常";
            default:return "等待 ACC";
        }
    }}
    public Sample(double time,Mode status){Time=time;Status=status;}
    // Explicitly opt-in, fictitious waveform; never replaces disconnected data.
    public static Sample Simulate(double t) {
        var f=new Sample(t,Mode.Demo);f.Model="296 GT3";
        double p=(t%7+7)%7;
        double gas=p<1.55?1:p<1.78?(1.78-p)/.23:p<4.54?0:p<6.36?(p-4.54)/1.82:1;
        double brake=p<1.76?0:p<1.94?(p-1.76)/.18:p<3.02?1:p<4.52?Math.Pow((4.52-p)/1.5,1.45):0;
        f.Pedal[0]=(float)gas;f.Pedal[1]=(float)brake;f.Pedal[2]=0;
        for(int i=0;i<4;i++){
            double side=(i%2==0?1:-1),axle=i<2?1:-1;
            f.Temp[i]=(float)(82+side*2.1+axle*1.4+2.6*Math.Sin(.65*t+i));
            f.Travel[i]=(float)(28-axle*6+side*7*Math.Cos(t*1.2)+axle*(11*brake-5*gas)+3*Math.Sin(16*t+i)+1.8*Math.Cos(t*33+i));
        }
        return f;
    }
}
internal sealed class Feed : IDisposable {
    // ACC Shared Memory 1.8.12: little endian, 4 byte packing. All views read only.
    readonly string prefix;
    MemoryMappedViewAccessor phys,graph,stat;
    readonly byte[] frame=new byte[420];
    readonly byte[] name=new byte[66];
    double retryAt=-1,lastChange=-1,opened=-1,lastInfo=-10;
    int packet,autoScale,guess,count;
    string model="";
    bool moving;
    Mode idle=Mode.Waiting;
    public bool RawClutch;
    public int Units;  // 0 auto, 1 raw millimetres, 1000 raw metres
    public int Effective {get{return Units==0?autoScale:Units;}}
    public Feed(string pagePrefix){prefix=pagePrefix;}
    static MemoryMappedViewAccessor Open(string key,long length) {
        using(var map=MemoryMappedFile.OpenExisting(key,MemoryMappedFileRights.Read))
            return map.CreateViewAccessor(0,length,MemoryMappedFileAccess.Read);
    }
    public void Dispose() {
        if(phys!=null)phys.Dispose();if(graph!=null)graph.Dispose();if(stat!=null)stat.Dispose();
        phys=graph=stat=null;model="";moving=false;autoScale=guess=count=0;lastInfo=-10;
    }
    public void Reset(){Dispose();idle=Mode.Waiting;retryAt=-1;}
    static bool InRange(float n,float lo,float hi){return n>=lo&&n<=hi;}
    float Read(int index){return BitConverter.ToSingle(frame,index);}
    void GuessUnit(double maxAbs) {
        if(autoScale!=0||Units!=0)return;
        int candidate=(maxAbs>=.001&&maxAbs<=.35)?1000:(maxAbs>=1&&maxAbs<=400)?1:0;
        if(candidate==0)return;
        if(candidate!=guess){count=0;guess=candidate;}
        if(++count>=5)autoScale=candidate;
    }
    string Model(){
        stat.ReadArray<byte>(68,name,0,name.Length);
        string id=Encoding.Unicode.GetString(name).Split('\0')[0].ToLowerInvariant().Trim();
        if(id=="ferrari_296_gt3")return "296 GT3";
        if(id.StartsWith("ferrari_"))return "Ferrari";
        return "ACC";
    }
    Sample Waiting(double now,Mode state){return new Sample(now,state){Model=model};}
    Sample Disconnect(double now,Mode state){
        Dispose();idle=state;retryAt=now+.75;return Waiting(now,state);
    }
    public Sample Tick(double now) {
        if(now<retryAt)return Waiting(now,idle);
        try {
            if(phys==null){
                phys=Open(prefix+"physics",420);graph=Open(prefix+"graphics",1260);stat=Open(prefix+"static",200);
                packet=phys.ReadInt32(0);lastChange=opened=now;moving=false;
            }
            if(now-lastInfo>.9){
                string next=Model();
                if(model!=next){autoScale=guess=count=0;model=next;}
                lastInfo=now;
            }
            int status=graph.ReadInt32(4);
            if(status!=2){
                Mode paused=status==3?Mode.Paused:status==1?Mode.Replay:Mode.Waiting;
                if(now-opened>4)return Disconnect(now,paused);
                moving=false;packet=phys.ReadInt32(0);lastChange=now;
                return Waiting(now,paused);
            }
            int id=0;bool stable=false;
            for(int i=0;i<4;i++){
                id=phys.ReadInt32(0);
                phys.ReadArray<byte>(0,frame,0,frame.Length);
                if(id==BitConverter.ToInt32(frame,0)&&id==phys.ReadInt32(0)){stable=true;break;}
            }
            if(!stable)return null; // A writer was active. Never mix two frames.
            bool fresh=id!=packet;
            if(fresh){lastChange=now;packet=id;moving=true;}
            if(now-lastChange>2.8)return Disconnect(now,Mode.Stale);
            if(now-lastChange>1.1)return Waiting(now,Mode.Stale);
            if(!moving)return Waiting(now,Mode.Waiting);
            bool pit=graph.ReadInt32(160)!=0||graph.ReadInt32(1236)!=0;
            Mode mode=BitConverter.ToInt32(frame,416)!=0?Mode.Auto:pit?Mode.Pit:Mode.Live;
            var f=new Sample(now,mode){Model=model};
            f.Pedal[0]=Read(4);f.Pedal[1]=Read(8);
            // ACC reports 1 when engaged. Show pedal depression, 0 when released.
            float clutch=Read(364);
            f.Pedal[2]=RawClutch?clutch:1f-clutch;
            for(int k=0;k<3;k++){
                if(!InRange(f.Pedal[k],-.01f,1.01f))return Waiting(now,Mode.Invalid);
                f.Pedal[k]=Math.Max(0,Math.Min(1,f.Pedal[k]));
            }
            double maxAbs=0;
            for(int i=0;i<4;i++){
                float temperature=Read(152+i*4),raw=Read(184+i*4);
                f.Temp[i]=InRange(temperature,-50,230)?temperature:float.NaN;
                if(InRange(raw,-400,400))maxAbs=Math.Max(maxAbs,Math.Abs(raw));
                f.Travel[i]=raw;
            }
            if(fresh)GuessUnit(maxAbs);
            for(int i=0;i<4;i++){
                float mm=f.Travel[i]*Effective;
                f.Travel[i]=Effective>0&&InRange(mm,-400,400)?mm:float.NaN;
            }
            return f;
        }catch(UnauthorizedAccessException){return Disconnect(now,Mode.Denied);}
         catch(FileNotFoundException){return Disconnect(now,Mode.Waiting);}
         catch(IOException){return Disconnect(now,Mode.Waiting);}
         catch(ArgumentException){return Disconnect(now,Mode.Invalid);}
    }
}
internal sealed class History {
    public readonly Queue<Sample> Items=new Queue<Sample>(360);
    public Sample Last=new Sample(0,Mode.Waiting);
    public void Clear(){Items.Clear();}
    public void Push(Sample now){
        if(!now.Active||now.Time-Last.Time>.45||now.Time<Last.Time||now.Model!=Last.Model||
           (now.Status==Mode.Demo)!=(Last.Status==Mode.Demo))Clear();
        if(now.Active){
            while(Items.Count>0&&Items.Peek().Time<now.Time-5)Items.Dequeue();
            Items.Enqueue(now);
        }
        Last=now;
    }
}
}

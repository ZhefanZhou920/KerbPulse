using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Collections.Generic;

namespace KerbPulse {
internal enum Mode { Waiting, Live, Pit, Paused, Replay, Stale, Denied, Invalid, Demo, Auto }
internal sealed class Sample {
    public readonly float[] Pedal=new float[3], Temp=new float[4], Travel=new float[4];
    public readonly float[] Pressure=UnknownWheels(),BrakeTemp=UnknownWheels();
    public float RawSteer=float.NaN,Steer=float.NaN,SpeedKmh=float.NaN,Progress=float.NaN;
    public bool? AbsActive,TcActive,ValidLap;
    public bool RepeatedPacket;
    public FlagState Flags;
    public int AbsLevel=-1,TcLevel=-1,Lap=-1,LapTimeMs=-1;
    // Normalised once at the shared-memory boundary. Reverse = -1, neutral = 0.
    public int? Gear;
    public int Rpm=-1,MaxRpm=-1;
    public float LateralG=float.NaN,LongitudinalG=float.NaN;
    public float Fuel=float.NaN,TankSize=float.NaN,FuelPerLap=float.NaN,AccFuelLaps=float.NaN;
    public float PlanarG {get{
        return (float)Math.Sqrt(LateralG*LateralG+LongitudinalG*LongitudinalG);
    }}
    public float FuelLaps {get{
        if(!Active||float.IsNaN(Fuel))return float.NaN;
        if(Fuel==0)return 0;
        if(AccFuelLaps>0)return AccFuelLaps;
        float estimate=Fuel/FuelPerLap;
        return estimate>=0&&estimate<1000?estimate:float.NaN;
    }}
    public string GearLabel {get{
        if(!Active||!Gear.HasValue)return "—";
        return Gear==-1?"R":Gear==0?"N":Gear.Value.ToString();
    }}
    public string RpmLabel {get{return Active&&Rpm>=0?Rpm.ToString():"—";}}
    public float RevFraction {get{
        return Active&&MaxRpm>0&&Rpm>=0?Math.Min(1f,Rpm/(float)MaxRpm):float.NaN;
    }}
    public string SessionKey="";
    static float[] UnknownWheels(){return new[]{float.NaN,float.NaN,float.NaN,float.NaN};}
    public double Time;
    public Mode Status;
    public Gt3Car Car;
    public string Model {get{return Car==null?"ACC":Car.Label;}}
    static readonly Gt3Car DemoCar=Gt3Catalog.Find("ferrari_296_gt3");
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
    static double Smooth(double value){
        double t=Math.Max(0,Math.Min(1,value));
        return t*t*(3-2*t);
    }
    // One synthetic left-right sequence. It is opt-in and has no lap identity.
    public static Sample Simulate(double t) {
        var f=new Sample(t,Mode.Demo){Car=DemoCar};
        double p=(t%9+9)%9;
        double gas=1-Smooth((p-.85)/.24)+.19*(Smooth((p-3.25)/.52)-Smooth((p-3.90)/.46))
            +Smooth((p-4.38)/1.75);
        double brake=Smooth((p-1.08)/.23)*Math.Pow(1-Math.Max(0,Math.Min(1,(p-2.18)/1.1)),1.28);
        double steer=-.44*Smooth((p-2.12)/1.19)+.98*Smooth((p-3.52)/1.39)-.54*Smooth((p-5.09)/1.32);
        f.Pedal[0]=(float)gas;f.Pedal[1]=(float)brake;f.Pedal[2]=0;
        f.RawSteer=f.Steer=(float)steer;
        f.SpeedKmh=(float)(205+11*Smooth(p/1.1)-106*Smooth((p-1.1)/2.38)+95*Smooth((p-4.6)/4.4));
        // Demo only. Synthetic shifts illustrate rev drops without a live session.
        f.Gear=f.SpeedKmh<148?2:f.SpeedKmh<183?3:4;
        f.Rpm=(int)Math.Round(f.SpeedKmh*(f.Gear==2?49:f.Gear==3?40:33));
        f.MaxRpm=8000;
        if(t>=0)f.Flags=new FlagState{Kind=p<1?RaceFlag.None:p<5?RaceFlag.Yellow:RaceFlag.Green,
            Sectors=p<1||p>=5?0:p<3?2:6};
        f.LateralG=(float)(3.1*steer);
        f.LongitudinalG=(float)(.52*gas-1.48*brake);
        f.TankSize=110;f.FuelPerLap=3.24f;
        f.Fuel=42.6f-(float)((t%900+900)%900)*.025f;
        f.AccFuelLaps=f.Fuel/f.FuelPerLap;
        f.AbsLevel=3;f.TcLevel=4;
        f.AbsActive=(p>=1.36&&p<1.72)||(p>=1.83&&p<2.13)||(p>=2.24&&p<2.39);
        f.TcActive=(p>=4.96&&p<5.13)||(p>=5.25&&p<5.52);
        double heat=Smooth((p-1.1)/1.86)*(1-Smooth((p-3)/6));
        for(int i=0;i<4;i++){
            double side=(i%2==0?1:-1),axle=i<2?1:-1;
            f.Temp[i]=(float)(82+side*2.1+axle*1.4+2.6*Math.Sin(2*Math.PI*p/9+i));
            f.Pressure[i]=(float)(26.4+.16*side+.11*axle+.026*(f.Temp[i]-82));
            f.BrakeTemp[i]=(float)(310+axle*28+side*7+(280+axle*65)*heat);
            f.Travel[i]=(float)(28-axle*6+side*17*steer+axle*(11*brake-5*gas)+3*Math.Sin(16*t+i)+1.8*Math.Cos(t*33+i));
        }
        return f;
    }
}
internal sealed class Feed : IDisposable {
    // ACC Shared Memory 1.8.12: little endian, 4 byte packing. All views read only.
    readonly string prefix;
    MemoryMappedViewAccessor phys,graph,stat;
    readonly byte[] frame=new byte[420];
    readonly byte[] identity=new byte[132],previous=new byte[132];
    double retryAt=-1,lastChange=-1,opened=-1;
    int packet,autoScale,guess,count;
    int previousSession=-1,previousIndex=-1;
    Gt3Car carInfo;
    string venue="",sessionKey="";
    bool moving;
    Mode idle=Mode.Waiting;
    public bool RawClutch,InvertSteer;
    public float SteerRange=1f;
    public int Units;  // 0 auto, 1 raw millimetres, 1000 raw metres
    public int Effective {get{return Units==0?autoScale:Units;}}
    public Feed(string pagePrefix){prefix=pagePrefix;}
    static MemoryMappedViewAccessor Open(string key,long length) {
        using(var map=MemoryMappedFile.OpenExisting(key,MemoryMappedFileRights.Read))
            return map.CreateViewAccessor(0,length,MemoryMappedFileAccess.Read);
    }
    public void Dispose() {
        if(phys!=null)phys.Dispose();if(graph!=null)graph.Dispose();if(stat!=null)stat.Dispose();
        phys=graph=stat=null;carInfo=null;venue=sessionKey="";moving=false;autoScale=guess=count=0;
        previousSession=previousIndex=-1;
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
    static bool? Flag(int value){return value==0?false:value==1?true:(bool?)null;}
    static int Level(int value){return value>=0&&value<=20?value:-1;}
    bool? Intervention(int scalarOffset){
        // ACC fills the physics floats. The duplicate integers can remain zero.
        // Graphics-page selectors are setup levels, never intervention signals.
        float scalar=Read(scalarOffset);
        if(!InRange(scalar,0,1))return null;
        return scalar>0;
    }
    void ReadIdentity(int session,int index){
        // Only the car and track IDs, before any driver name. Decode only on change.
        stat.ReadArray<byte>(68,identity,0,identity.Length);
        bool changed=carInfo==null;
        for(int i=0;!changed&&i<identity.Length;i++)changed=identity[i]!=previous[i];
        if(changed){
            Array.Copy(identity,previous,identity.Length);
            string car=Encoding.Unicode.GetString(identity,0,66).Split('\0')[0].Trim();
            string track=Encoding.Unicode.GetString(identity,66,66).Split('\0')[0].Trim();
            carInfo=Gt3Catalog.Find(car);
            venue=car.Length==0||track.Length==0?"":car+"|"+track;
            autoScale=guess=count=0;
        }
        if(changed||session!=previousSession||index!=previousIndex){
            sessionKey=venue.Length==0?"":venue+"|"+session+"|"+index;
            previousSession=session;previousIndex=index;
        }
    }
    Sample Waiting(double now,Mode state){return new Sample(now,state){Car=carInfo};}
    Sample Disconnect(double now,Mode state){
        Dispose();idle=state;retryAt=now+.75;return Waiting(now,state);
    }
    public Sample Tick(double now) {
        if(now<retryAt)return Waiting(now,idle);
        try {
            if(phys==null){
                phys=Open(prefix+"physics",frame.Length);graph=Open(prefix+"graphics",0);
                stat=Open(prefix+"static",0); // Entire read-only views for optional trailing fields.
                packet=phys.ReadInt32(0);lastChange=opened=now;moving=false;
            }
            int graphicsPacket=graph.ReadInt32(0);
            ReadIdentity(graph.ReadInt32(8),graph.ReadInt32(1320));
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
            var f=new Sample(now,mode){Car=carInfo,RepeatedPacket=!fresh};
            f.SessionKey=sessionKey;
            int completed=graph.ReadInt32(132);
            f.Lap=completed>=0?completed:-1;
            int elapsed=graph.ReadInt32(140);
            f.LapTimeMs=elapsed>=0&&elapsed<86400000?elapsed:-1;
            float progress=graph.ReadSingle(248);
            f.Progress=InRange(progress,0,1)?progress:float.NaN;
            f.ValidLap=Flag(graph.ReadInt32(1408));
            f.TcLevel=Level(graph.ReadInt32(1268));
            f.AbsLevel=Level(graph.ReadInt32(1280));
            float perLap=graph.ReadSingle(1284);
            if(InRange(perLap,.01f,500))f.FuelPerLap=perLap;
            if(graph.Capacity>=1416){
                float laps=graph.ReadSingle(1412);
                if(laps>0&&laps<1000)f.AccFuelLaps=laps;
            }
            f.Flags=FlagState.Read(graph);
            if(graphicsPacket!=graph.ReadInt32(0))return null;
            // ACC accG is already in g. Skip vertical Y so bumps don't inflate planar G.
            float x=Read(44),z=Read(52),fuel=Read(12);
            if(InRange(x,-50,50))f.LateralG=x;
            if(InRange(z,-50,50))f.LongitudinalG=z;
            if(InRange(fuel,0,500))f.Fuel=fuel;
            // ACC physics: two int32s between fuel and steering, from the same stable packet.
            int gear=BitConverter.ToInt32(frame,16),rpm=BitConverter.ToInt32(frame,20);
            if(gear>=0&&gear<=10)f.Gear=gear-1;
            if(rpm>=0&&rpm<=20000)f.Rpm=rpm;
            // Skip driver fields. Never infer a redline from the observed peak.
            if(stat.Capacity>=416){
                int maximum=stat.ReadInt32(412);
                if(maximum>=1000&&maximum<=20000)f.MaxRpm=maximum;
            }
            if(stat.Capacity>=420){
                float capacity=stat.ReadSingle(416);
                if(InRange(capacity,1,500))f.TankSize=capacity;
            }
            float steer=Read(24),speed=Read(28);
            if(InRange(steer,-12f,12f)){
                f.RawSteer=steer;
                if(InRange(SteerRange,.01f,12f))
                    f.Steer=(InvertSteer?-1:1)*Math.Max(-1f,Math.Min(1f,steer/SteerRange));
            }
            f.SpeedKmh=InRange(speed,0,500)?speed:float.NaN;
            f.TcActive=Intervention(204);
            f.AbsActive=Intervention(252);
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
                float pressure=Read(88+i*4),disc=Read(348+i*4);
                f.Pressure[i]=InRange(pressure,0,80)?pressure:float.NaN;
                f.BrakeTemp[i]=InRange(disc,-50,2000)?disc:float.NaN;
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
    public readonly FlagNotice Notice=new FlagNotice();
    public readonly AssistWindow Assists=new AssistWindow();
    public readonly Queue<Sample> Items=new Queue<Sample>(360);
    public Sample Last=new Sample(0,Mode.Waiting);
    public void ClearTraces(){Items.Clear();}
    public void Clear(){ClearTraces();Assists.Clear();Notice.Reset();}
    public void Push(Sample now){
        Notice.Update(Last,now);
        if(!now.Active||now.Time-Last.Time>.45||now.Time<Last.Time||now.Model!=Last.Model||
           now.SessionKey!=Last.SessionKey||(now.Status==Mode.Demo)!=(Last.Status==Mode.Demo))ClearTraces();
        if(now.Active){
            while(Items.Count>0&&Items.Peek().Time<now.Time-5)Items.Dequeue();
            Items.Enqueue(now);
        }
        // Lap matching has its own continuity rules, independent of the five-second plots.
        Assists.Push(now);
        Last=now;
    }
}
}

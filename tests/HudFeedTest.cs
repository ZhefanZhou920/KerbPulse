// Offline .NET Framework test, no game process, data or configuration required.
// Run test.cmd at the repository root.
using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace KerbPulse {
internal static class HudFeedTest {
    // Even the child process accepts only a GUID. No caller-supplied page names.
    static string Prefix(Guid id) { return @"Local\KerbPulseOfflineTest_" + id.ToString("N") + "_"; }
    static int checks;
    static void Check(bool ok,string what) {
        checks++;
        if(!ok)throw new Exception(what);
    }
    static void Near(float actual,float expected,string what) {
        Check(Math.Abs(actual-expected)<.0001f,what+" expected "+expected+", got "+actual);
    }
    static Sample Expect(Feed feed,double now,Mode expected) {
        var s=feed.Tick(now);
        Check(s!=null,"missing sample at "+now);
        Check(s.Status==expected,"at "+now+" expected "+expected+", got "+s.Status);
        bool active=expected==Mode.Live||expected==Mode.Pit||expected==Mode.Auto;
        Check(s.Active==active,"active flag at "+now);
        Check(s.Time==now,"sample timestamp");
        return s;
    }
    sealed class Pages:IDisposable {
        readonly MemoryMappedFile physics,graphics,stat;
        internal readonly MemoryMappedViewAccessor P,G,S;
        int seq=105;
        public Pages(Guid id) {
            string key=Prefix(id);
            physics=MemoryMappedFile.CreateNew(key+"physics",800);
            graphics=MemoryMappedFile.CreateNew(key+"graphics",1588);
            stat=MemoryMappedFile.CreateNew(key+"static",820);
            P=physics.CreateViewAccessor();
            G=graphics.CreateViewAccessor();
            S=stat.CreateViewAccessor();
            P.Write(0,seq);
            P.Write(4,.72f);P.Write(8,.24f);P.Write(364,.17f);
            // Trap offsets displaced by one float and use distinct left/right data.
            P.Write(12,38f);P.Write(148,203f);P.Write(168,207f);
            P.Write(180,2.3f);P.Write(200,49f);P.Write(360,200f);P.Write(368,54f);
            P.Write(152,76.25f);P.Write(156,78.5f);P.Write(160,81.75f);P.Write(164,83.8f);
            P.Write(416,0);
            Travel(.001f);
            Model("ferrari_296_gt3");
            G.Write(4,2);G.Write(160,0);G.Write(1236,0);G.Write(244,1.25f);
            G.Write(1216,17);
        }
        public void Model(string model) {
            var bytes=Encoding.Unicode.GetBytes(model.PadRight(33,'\0'));
            S.WriteArray<byte>(68,bytes,0,66);
        }
        public void Track(string track) {
            var bytes=Encoding.Unicode.GetBytes(track.PadRight(33,'\0'));
            S.WriteArray<byte>(134,bytes,0,66);
        }
        public void Travel(float factor) {
            P.Write(184,-5.2f*factor);P.Write(188,14.5f*factor);
            P.Write(192,21.25f*factor);P.Write(196,38.4f*factor);
        }
        public void Next(){P.Write(0,++seq);}
        public Sample Read(Feed feed,double now,Mode expected) {
            Next();return Expect(feed,now,expected);
        }
        public void Dispose() {
            P.Dispose();G.Dispose();S.Dispose();physics.Dispose();graphics.Dispose();stat.Dispose();
        }
    }
    static void CheckWheels(Sample s) {
        var temp=new float[]{76.25f,78.5f,81.75f,83.8f};
        var travel=new float[]{-5.2f,14.5f,21.25f,38.4f};
        string[] ids={"FL","FR","RL","RR"};
        for(int i=0;i<4;i++){
            Near(s.Temp[i],temp[i],"temperature "+ids[i]);
            Near(s.Travel[i],travel[i],"signed travel "+ids[i]);
        }
    }
    static void Reading() {
        var id=Guid.NewGuid();
        using(var f=new Feed(Prefix(id))) {
            Expect(f,0,Mode.Waiting);
            using(var m=new Pages(id)) {
                Expect(f,.5,Mode.Waiting);
                Expect(f,.8,Mode.Waiting);  // must see a new packet after opening
                f.Units=1000;
                var s=m.Read(f,.81,Mode.Live);
                Near(s.Pedal[0],.72f,"gas");Near(s.Pedal[1],.24f,"brake");Near(s.Pedal[2],.83f,"clutch travel");
                Check(s.Model=="296 GT3","car model");
                CheckWheels(s);
                f.RawClutch=true;
                m.Travel(1);f.Units=1;
                s=m.Read(f,.82,Mode.Live);CheckWheels(s);
                Near(s.Pedal[0],.72f,"gas remains normal");
                Near(s.Pedal[1],.24f,"brake remains normal");Near(s.Pedal[2],.17f,"raw clutch override");
                f.RawClutch=false;
                m.P.Write(4,1f);m.P.Write(8,0f);m.P.Write(364,1f);
                s=m.Read(f,.83,Mode.Live);
                Near(s.Pedal[2],0,"Silverstone full throttle, clutch released");
                Near(s.Pedal[0],1,"full throttle");Near(s.Pedal[1],0,"brake off");
                var hist=new History();hist.Push(s);
                m.P.Write(364,.5f);hist.Push(m.Read(f,.835,Mode.Live));
                m.P.Write(364,0f);hist.Push(m.Read(f,.84,Mode.Live));
                m.P.Write(364,1f);hist.Push(m.Read(f,.845,Mode.Live));
                var trace=hist.Items.ToArray();
                Check(trace.Length==4,"clutch history length");
                Near(trace[0].Pedal[2],0,"release");Near(trace[1].Pedal[2],.5f,"half");
                Near(trace[2].Pedal[2],1,"pedal fully depressed");Near(trace[3].Pedal[2],0,"release again");
                m.P.Write(4,-.005f);m.P.Write(8,1.005f);
                s=m.Read(f,.85,Mode.Live);Near(s.Pedal[0],0,"gas clamp");Near(s.Pedal[1],1,"brake clamp");
                m.P.Write(4,float.NaN);m.Read(f,.86,Mode.Invalid);
                m.P.Write(4,.25f);m.P.Write(364,1.6f);m.Read(f,.87,Mode.Invalid);
                m.P.Write(364,.15f);m.P.Write(8,float.PositiveInfinity);m.Read(f,.88,Mode.Invalid);
                m.P.Write(8,.9f);m.P.Write(152,float.NaN);m.P.Write(160,350f);
                m.P.Write(188,-415f);m.P.Write(196,float.PositiveInfinity);
                s=m.Read(f,.89,Mode.Live);
                Check(float.IsNaN(s.Temp[0])&&float.IsNaN(s.Temp[2]),"invalid wheel temperatures");
                Check(float.IsNaN(s.Travel[1])&&float.IsNaN(s.Travel[3]),"invalid suspension samples");
                Near(s.Temp[1],78.5f,"valid temperature independent");Near(s.Travel[2],21.25f,"valid travel independent");
                m.G.Write(160,1);m.Read(f,.91,Mode.Pit);
                m.G.Write(160,0);m.G.Write(1236,1);m.Read(f,.92,Mode.Pit);
                m.P.Write(416,1);m.Read(f,.93,Mode.Auto);
                m.G.Write(1236,0);m.Read(f,.94,Mode.Auto);
                m.P.Write(416,0);m.Read(f,.95,Mode.Live);
                m.G.Write(4,1);m.Read(f,.96,Mode.Replay);
                m.G.Write(4,3);m.Read(f,.97,Mode.Paused);
                m.G.Write(4,0);m.Read(f,.98,Mode.Waiting);
                m.G.Write(4,2);Expect(f,1,Mode.Waiting);
                m.Read(f,1.1,Mode.Live);
                Expect(f,2.22,Mode.Stale);
                m.Read(f,2.23,Mode.Live);
                m.G.Write(4,3);m.Read(f,5.2,Mode.Paused);
                m.G.Write(4,2);m.Read(f,5.5,Mode.Paused);
                Expect(f,6.1,Mode.Waiting);m.Read(f,6.2,Mode.Live);
                f.Reset();Expect(f,6.3,Mode.Waiting);m.Read(f,6.4,Mode.Live);
            }
        }
    }
    static void RaceFlags(){
        var id=Guid.NewGuid();
        using(var m=new Pages(id))
        using(var f=new Feed(Prefix(id))){
            var h=new History();var n=h.Notice;
            Expect(f,0,Mode.Waiting);
            m.G.Write(1224,7);
            h.Push(m.Read(f,.1,Mode.Live));Check(!n.Visible,"baseline is silent");
            m.G.Write(1224,2);m.G.Write(1508,1);
            h.Push(m.Read(f,.2,Mode.Live));Check(n.Label=="S2 黄旗","sector yellow");
            m.G.Write(1512,1);
            h.Push(m.Read(f,.3,Mode.Live));Check(n.Label=="S2 / S3 黄旗","two sectors");
            for(int i=1;i<=31;i++)h.Push(m.Read(f,.3+i*.1,Mode.Live));
            Check(!n.Visible,"same signal does not refresh");
            m.G.Write(1224,0);m.G.Write(1508,0);m.G.Write(1512,0);
            h.Push(m.Read(f,3.5,Mode.Live));Check(n.Kind==RaceFlag.Cleared,"no invented green");
            m.G.Write(1520,1);h.Push(m.Read(f,3.6,Mode.Live));Check(n.Kind==RaceFlag.Green,"explicit green");
            m.G.Write(1520,0);m.G.Write(1500,1);
            h.Push(m.Read(f,3.7,Mode.Live));Check(n.Label=="黄旗","yellow");
            m.G.Write(1528,1);
            h.Push(m.Read(f,3.8,Mode.Live));Check(n.Kind==RaceFlag.Red,"red priority");
            m.G.Write(4,3);h.Push(m.Read(f,3.9,Mode.Paused));Check(!n.Visible,"pause clears");
            m.G.Write(4,2);h.Push(m.Read(f,4,Mode.Live));Check(!n.Visible,"resume baseline");
        }
    }
    static void DynamicsTelemetry(){
        var id=Guid.NewGuid();
        using(var m=new Pages(id))
        using(var f=new Feed(Prefix(id))){
            m.P.Write(40,19f);m.P.Write(44,-1.2f);m.P.Write(48,3.5f);m.P.Write(52,.9f);m.P.Write(56,11f);
            m.G.Write(1280,5);m.G.Write(1284,3.8f);m.G.Write(1288,1);
            m.G.Write(1408,1);m.G.Write(1412,9.6f);m.G.Write(1416,8.5f);
            m.S.Write(412,8000);m.S.Write(416,110f);m.S.Write(420,5f);
            var s=Expect(f,0,Mode.Waiting);
            Check(float.IsNaN(s.PlanarG)&&float.IsNaN(s.FuelLaps),"waiting for fuel and G");
            s=m.Read(f,.01,Mode.Live);
            Near(s.LateralG,-1.2f,"signed lateral G");Near(s.LongitudinalG,.9f,"signed longitudinal G");
            Near(s.PlanarG,1.5f,"ignore vertical G");Near(s.Fuel,38,"litres");
            Near(s.TankSize,110,"capacity");Near(s.FuelPerLap,3.8f,"per lap");
            Near(s.FuelLaps,9.6f,"prefer game estimate");
            m.G.Write(1412,0f);m.P.Write(44,float.NaN);m.P.Write(52,-1.6f);m.S.Write(416,0f);
            s=m.Read(f,.02,Mode.Live);
            Near(s.FuelLaps,10,"locally estimated laps");Near(s.LongitudinalG,-1.6f,"independent axis");
            Check(float.IsNaN(s.PlanarG)&&float.IsNaN(s.TankSize)&&float.IsNaN(s.AccFuelLaps),"optional channels absent");
            m.G.Write(1284,0f);m.G.Write(1412,float.PositiveInfinity);m.P.Write(52,float.NegativeInfinity);
            s=m.Read(f,.03,Mode.Live);
            Check(float.IsNaN(s.LongitudinalG)&&float.IsNaN(s.FuelPerLap)&&float.IsNaN(s.FuelLaps),"no invalid estimates");
            m.G.Write(1412,4f);m.P.Write(12,-1f);
            s=m.Read(f,.04,Mode.Live);
            Check(float.IsNaN(s.Fuel)&&float.IsNaN(s.FuelLaps),"invalid tank reading");
            m.P.Write(12,0f);s=m.Read(f,.05,Mode.Live);
            Near(s.Fuel,0,"empty tank");Near(s.FuelLaps,0,"ignore stale estimate when empty");
            m.G.Write(4,3);s=m.Read(f,.06,Mode.Paused);
            Check(float.IsNaN(s.Fuel)&&float.IsNaN(s.PlanarG),"pause");
            m.G.Write(4,2);m.P.Write(12,62f);m.P.Write(44,0f);m.P.Write(52,0f);
            s=m.Read(f,.07,Mode.Live);
            Near(s.Fuel,62,"refuel");Near(s.PlanarG,0,"zero G");Near(s.FuelLaps,4,"estimate without consumption");
            s=Expect(f,1.3,Mode.Stale);
            Check(float.IsNaN(s.Fuel)&&float.IsNaN(s.PlanarG),"stale");
        }
    }
    static void EngineTelemetry(){
        var id=Guid.NewGuid();
        using(var m=new Pages(id))
        using(var f=new Feed(Prefix(id))){
            m.P.Write(12,43.2f);m.P.Write(24,.14f);m.P.Write(28,120f);
            m.S.Write(408,357f);m.S.Write(412,8000);m.S.Write(416,110f);
            var s=Expect(f,0,Mode.Waiting);
            Check(s.GearLabel=="—"&&s.RpmLabel=="—"&&float.IsNaN(s.RevFraction),"startup has no engine data");
            string[] gears={"R","N","1","2","3","4","5","6","7","8","9"};
            for(int raw=0;raw<gears.Length;raw++){
                int rpm=raw==1?0:4100+raw*150;
                m.P.Write(16,raw);m.P.Write(20,rpm);
                s=m.Read(f,.01*(raw+1),Mode.Live);
                Check(s.Gear==raw-1&&s.GearLabel==gears[raw],"raw gear "+raw);
                Check(s.Rpm==rpm&&s.RpmLabel==rpm.ToString()&&s.MaxRpm==8000,"integer rpm and static limit");
                Near(s.RevFraction,rpm/8000f,"tachometer");Near(s.Steer,.14f,"adjacent steering");
                Near(s.SpeedKmh,120,"adjacent speed");
            }
            m.P.Write(16,-1);m.P.Write(20,8217);
            s=m.Read(f,.2,Mode.Live);
            Check(s.GearLabel=="—"&&s.RpmLabel=="8217"&&s.RevFraction==1,"overrun clamps only the bar");
            m.P.Write(16,3);m.P.Write(20,-1);
            s=m.Read(f,.3,Mode.Live);
            Check(s.GearLabel=="2"&&s.RpmLabel=="—"&&float.IsNaN(s.RevFraction),"negative RPM is unavailable");
            m.P.Write(16,int.MaxValue);m.P.Write(20,7900f);
            s=m.Read(f,.4,Mode.Live);
            Check(s.Gear==null&&s.Rpm<0&&s.Pedal[0]>.7f,"invalid optional channels isolated");
            m.P.Write(16,4);m.P.Write(20,6000);m.S.Write(412,0);
            s=m.Read(f,.5,Mode.Live);
            Check(s.GearLabel=="3"&&s.RpmLabel=="6000"&&float.IsNaN(s.RevFraction),"unknown max retains measured RPM");
            m.Model("bmw_m4_gt3");m.S.Write(412,7500);
            s=m.Read(f,.6,Mode.Live);
            Near(s.RevFraction,.8f,"changed car limit");
            m.S.Write(412,int.MaxValue);
            s=m.Read(f,.7,Mode.Live);Check(float.IsNaN(s.RevFraction),"bad max is not reused");
            m.S.Write(412,8000);m.G.Write(160,1);m.P.Write(16,1);m.P.Write(20,0);
            s=m.Read(f,.8,Mode.Pit);
            Check(s.GearLabel=="N"&&s.RpmLabel=="0"&&s.RevFraction==0,"stationary car, engine off");
            m.G.Write(4,3);s=m.Read(f,.9,Mode.Paused);
            Check(s.GearLabel=="—"&&s.RpmLabel=="—","paused readout");
            m.G.Write(4,2);m.G.Write(160,0);m.P.Write(16,2);m.P.Write(20,2000);
            s=m.Read(f,1,Mode.Live);Check(s.GearLabel=="1"&&s.Rpm==2000,"resume");
            s=Expect(f,2.2,Mode.Stale);
            Check(s.GearLabel=="—"&&s.RpmLabel=="—"&&float.IsNaN(s.RevFraction),"no frozen gear after signal loss");
            var brake=Sample.Simulate(1.96);var exit=Sample.Simulate(5.35);
            Check(brake.Gear>exit.Gear&&brake.Rpm>0&&exit.Rpm>0,"synthetic downshift");
        }
    }
    static void InputsAndTelemetry(){
        var id=Guid.NewGuid();
        using(var m=new Pages(id))
        using(var f=new Feed(Prefix(id))){
            m.Track("silverstone");
            m.P.Write(20,7900);m.P.Write(24,-.62f);m.P.Write(28,137.5f);m.P.Write(32,38f);
            m.P.Write(84,43f);m.P.Write(104,101f);
            m.P.Write(344,11f);
            for(int i=0;i<4;i++){
                m.P.Write(88+i*4,25.25f+.5f*i);
                m.P.Write(348+i*4,432.5f-31*i);
                m.G.Write(1540+i*4,23.75f); // MFD pressures must not leak into live values.
            }
            m.G.Write(8,2);m.G.Write(132,4);m.G.Write(140,47002);m.G.Write(144,126202);
            m.G.Write(248,.375f);m.G.Write(1320,1);
            m.G.Write(1404,22604);m.G.Write(1408,1);m.G.Write(1412,10.75f);
            m.G.Write(1264,7);m.G.Write(1268,4);m.G.Write(1272,9);m.G.Write(1276,1);m.G.Write(1280,3);
            m.P.Write(200,1f);m.P.Write(204,0f);m.P.Write(208,.55f);
            m.P.Write(248,1);m.P.Write(252,0f);m.P.Write(256,1f);
            var waiting=Expect(f,0,Mode.Waiting);
            Check(float.IsNaN(waiting.Steer)&&float.IsNaN(waiting.RawSteer)&&float.IsNaN(waiting.SpeedKmh),"no input on standby");
            Check(waiting.AbsActive==null&&waiting.TcActive==null&&waiting.TcLevel<0&&waiting.AbsLevel<0,"no aids on standby");
            var s=m.Read(f,.01,Mode.Live);
            Near(s.RawSteer,-.62f,"left raw");Near(s.Steer,-.62f,"left normalized");
            Near(s.SpeedKmh,137.5f,"speed");Near(s.Progress,.375f,"track location");
            Check(s.LapTimeMs==47002,"current lap timer independent of last lap time");
            Check(s.Lap==4&&s.ValidLap==true&&s.SessionKey.Contains("silverstone")&&s.SessionKey.Contains("ferrari_296_gt3"),"session metadata");
            Check(s.TcLevel==4&&s.AbsLevel==3&&s.AbsActive==false&&s.TcActive==false,"selectors do not trigger interventions");
            for(int i=0;i<4;i++){
                Near(s.Pressure[i],25.25f+.5f*i,"live psi "+i);
                Near(s.BrakeTemp[i],432.5f-31*i,"brake disc "+i);
            }
            m.P.Write(24,0f);m.G.Write(1268,6);m.G.Write(1280,11);
            s=m.Read(f,.02,Mode.Live);
            Near(s.Steer,0,"centre");
            Check(s.TcLevel==6&&s.AbsLevel==11&&s.AbsActive==false&&s.TcActive==false,"selector change can never be an event");
            m.P.Write(24,1f);m.P.Write(204,.75f);
            s=m.Read(f,.03,Mode.Live);
            Near(s.Steer,1,"right");Check(s.TcActive==true&&s.AbsActive==false,"TC in action");
            m.P.Write(204,0f);m.P.Write(252,1f);m.P.Write(24,-1f);
            s=m.Read(f,.04,Mode.Live);
            Near(s.Steer,-1,"opposite lock");Check(s.TcActive==false&&s.AbsActive==true,"ABS in action");
            f.InvertSteer=true;m.P.Write(24,-.47f);
            s=m.Read(f,.05,Mode.Live);Near(s.Steer,.47f,"reverse steering");Near(s.RawSteer,-.47f,"raw unaffected by direction");
            Near(s.Pedal[2],.83f,"steering calibration leaves clutch unchanged");
            m.P.Write(24,2.25f);s=m.Read(f,.06,Mode.Live);
            Near(s.RawSteer,2.25f,"peak before calibration");Near(s.Steer,-1f,"saturated display");
            f.SteerRange=4.5f;s=m.Read(f,.07,Mode.Live);Near(s.Steer,-.5f,"half calibrated lock");
            f.InvertSteer=false;f.SteerRange=1;

            // Invalid optional channels blank locally. Good channels must survive.
            m.P.Write(24,float.NaN);m.P.Write(28,float.PositiveInfinity);
            m.P.Write(88,float.NaN);m.P.Write(92,-10f);m.P.Write(96,270f);
            m.P.Write(348,3000f);m.P.Write(352,float.NegativeInfinity);m.P.Write(356,-400f);
            m.P.Write(204,float.NaN);m.P.Write(252,4f);m.G.Write(1280,-3);m.G.Write(1268,5000);
            m.G.Write(132,-100);m.G.Write(248,1.1f);m.G.Write(1408,7);
            s=m.Read(f,.08,Mode.Live);
            Check(float.IsNaN(s.SpeedKmh)&&float.IsNaN(s.Steer)&&float.IsNaN(s.RawSteer),"invalid inputs");
            Check(s.TcLevel==-1&&s.AbsLevel==-1&&s.TcActive==null&&s.AbsActive==null,"invalid electronics");
            Check(s.Lap==-1&&s.ValidLap==null&&float.IsNaN(s.Progress),"invalid track data");
            for(int i=0;i<3;i++)Check(float.IsNaN(s.BrakeTemp[i])&&float.IsNaN(s.Pressure[i]),"wheel fault "+i);
            Near(s.BrakeTemp[3],339.5f,"other brakes preserved");Near(s.Pressure[3],26.75f,"other tyres preserved");
            Near(s.Pedal[0],.72f,"pedals preserved");CheckWheels(s);
            m.P.Write(24,1300f);m.P.Write(28,-2f);m.G.Write(1408,0);m.G.Write(132,0);m.G.Write(248,0f);
            s=m.Read(f,.09,Mode.Live);
            Check(s.Lap==0&&s.Progress==0&&s.ValidLap==false&&float.IsNaN(s.RawSteer)&&float.IsNaN(s.SpeedKmh),"outlier and outlap");
            m.P.Write(24,0f);m.P.Write(28,0f);m.P.Write(204,0f);m.P.Write(252,0f);
            m.G.Write(1280,0);m.G.Write(1268,0);m.G.Write(1408,1);
            s=m.Read(f,.10,Mode.Live);
            Check(s.ValidLap==true&&s.TcLevel==0&&s.AbsLevel==0&&s.SpeedKmh==0,"zero speed and zero selectors are valid");
            var history=new History();history.Push(s);
            string key=s.SessionKey;
            m.G.Write(8,0);s=m.Read(f,.11,Mode.Live);history.Push(s);
            Check(s.SessionKey!=key&&history.Items.Count==1,"session switch clears history");
            key=s.SessionKey;m.G.Write(1320,2);s=m.Read(f,.12,Mode.Live);
            Check(s.SessionKey!=key,"session index distinguishes heats");
            var steering=new SteeringMap();
            m.P.Write(24,.25f);
            key=s.SessionKey;m.Track("spa");s=m.Read(f,.13,Mode.Live);
            Check(s.SessionKey!=key&&s.SessionKey.Contains("spa"),"track change");
            Near(steering.Degrees(s),100f,"296 quarter turn");
            m.Model("ferrari_488_gt3");s=m.Read(f,.14,Mode.Live);history.Push(s);
            Near(steering.Degrees(s),60f,"switch to 488");
            key=s.SessionKey;m.Model("ferrari_488_gt3_evo");s=m.Read(f,.15,Mode.Live);history.Push(s);
            Check(s.SessionKey!=key&&history.Items.Count==1&&s.Model=="488 Evo","different cars with identical lock");
            m.Model("mclaren_720s_gt3_evo");m.P.Write(24,-.25f);s=m.Read(f,.155,Mode.Live);
            Near(steering.Degrees(s),-60f,"McLaren left");
            m.Model("unidentified");m.Track("");s=m.Read(f,.16,Mode.Live);
            Check(float.IsNaN(steering.Degrees(s))&&s.Steer==-.25f,"unknown model keeps input only");
            Check(s.SessionKey=="","no lap comparison until track is known");
            m.G.Write(4,3);s=m.Read(f,.17,Mode.Paused);history.Push(s);
            Check(history.Items.Count==0&&float.IsNaN(s.Steer)&&!s.AbsActive.HasValue&&float.IsNaN(s.Pressure[3]),"pause blanks telemetry");
        }
    }
    static void PreviousLapFromPages() {
        // A 100-second lap at 20 Hz. The graphics counter can lag the line or stay at zero.
        const int steps=2000;
        foreach(bool stuck in new[]{false,true}) {
            var id=Guid.NewGuid();
            using(var m=new Pages(id))
            using(var feed=new Feed(Prefix(id))) {
                var history=new History();
                var comparison=history.Assists;
                m.Track("silverstone");
                Expect(feed,0,Mode.Waiting);
                for(int lap=0;lap<3;lap++) {
                    for(int i=0;i<steps;i++) {
                        // Skip ten updates. The gap between the two received samples is 0.55 s.
                        if(i>=450&&i<460)continue;
                        int frame=lap*steps+i+1;
                        int completed=stuck?0:Math.Max(0,lap-(i<7?1:0));
                        float x=i/(float)steps;
                        if(i==840)x-=.0006f; // 0.0001 behind the preceding graphics position.
                        bool valid=i<1000||i>=1150;
                        m.G.Write(0,frame);m.G.Write(132,completed);m.G.Write(248,x);
                        m.G.Write(1408,valid?1:0);
                        // Only the second lap lacks speed here. The first lap must not fill this hole.
                        m.P.Write(28,lap==1&&i==1700?float.NaN:135f+25f*lap+i*.01f);
                        var s=m.Read(feed,frame*.05,Mode.Live);
                        history.Push(s);
                        if(i==1050)Check(s.ValidLap==false,"invalid section decoded from graphics");
                        if(lap==0) {
                            Check(!comparison.Matched,"first lap has no reference");
                        }else if(lap==2&&i==1700) {
                            Check(!comparison.Matched&&float.IsNaN(comparison.PrevSpeedKmh),"no speed from two laps ago");
                        }else if(i==20||i==400||i==500||i==900||i==1200||i==1750||i==steps-1) {
                            string where="lap "+lap+" at "+i+" (completedLaps "+completed+")";
                            Check(comparison.Matched,"missing previous speed on "+where);
                            Near(comparison.PrevSpeedKmh,135f+25f*(lap-1)+i*.01f,"previous speed on "+where);
                        }
                    }
                }
                // Hold the last matched position and change only the car.
                m.Model("bmw_m4_gt3");
                history.Push(m.Read(feed,(3*steps+1)*.05,Mode.Live));
                Check(!comparison.Matched&&float.IsNaN(comparison.PrevSpeedKmh),"car change clears previous speed");
            }
        }
    }
    static void AutoUnits(int scale) {
        var id=Guid.NewGuid();
        using(var m=new Pages(id))
        using(var f=new Feed(Prefix(id))) {
            Expect(f,0,Mode.Waiting);
            m.Travel(0);
            for(int i=1;i<=6;i++)m.Read(f,.01*i,Mode.Live);
            Check(f.Effective==0,"no scale from zero");
            m.Travel(1f/scale);
            for(int i=1;i<=4;i++) {
                var reading=m.Read(f,.1*i,Mode.Live);
                Check(float.IsNaN(reading.Travel[0]),"no travel before scale identification");
                for(int n=1;n<=3;n++)Expect(f,.1*i+.01*n,Mode.Live);
                Check(f.Effective==0,"same packet must not advance scale detection");
            }
            var s=m.Read(f,.5,Mode.Live);
            Check(f.Effective==scale,"auto scale "+scale);
            CheckWheels(s);
            m.Travel(scale==1?.001f:1f);
            for(int k=1;k<7;k++)m.Read(f,.5+.01*k,Mode.Live);
            Check(f.Effective==scale,"lock scale for this session");
            m.Model("ferrari_488_gt3");s=m.Read(f,1,Mode.Live);
            Check(f.Effective==0&&s.Model=="488 GT3","recalibrate on model change");
            for(int i=1;i<=4;i++)s=m.Read(f,1+.01*i,Mode.Live);
            Check(f.Effective!=scale&&f.Effective!=0,"recalibrated opposite scale");
            CheckWheels(s);
            f.Reset();Check(f.Effective==0,"reset clears auto scale");
        }
    }
    static void HistoryAndDemo() {
        var h=new History();
        bool left=false,right=false,abs=false,tc=false;
        for(int step=35;step<=535;step++){
            var d=Sample.Simulate(step*.01);
            left|=d.Steer<-.2f;right|=d.Steer>.2f;
            abs|=d.AbsActive==true&&d.Pedal[1]>.5f;
            tc|=d.TcActive==true&&d.Pedal[0]>.2f;
        }
        Check(left&&right&&abs&&tc,"demo snapshot includes both steering directions and both interventions");
        for(int k=0;k<2000;k++) {
            var s=Sample.Simulate(k*.01);
            Check(s.Status==Mode.Demo&&s.Active,"demo status");
            foreach(float v in s.Pedal)Check(v>=0&&v<=1,"demo pedal bounds");
            h.Push(s);
        }
        // A point on the exact inclusive boundary may round to either side.
        Check(h.Items.Count>=500&&h.Items.Count<=501,"only last five seconds of history");
        Check(h.Last.Time-h.Items.Peek().Time<=5.000001,"history upper bound");
        var car=Gt3Catalog.Find("ferrari_296_gt3");
        h.Push(new Sample(20,Mode.Live){Car=car});
        Check(h.Items.Count==1,"no demo in live history");
        h.Push(new Sample(20.1,Mode.Pit){Car=car});
        Check(h.Items.Count==2,"pit continuity");
        h.Push(new Sample(21,Mode.Live){Car=car});
        Check(h.Items.Count==1,"history gap");
        h.Push(new Sample(21.1,Mode.Stale));Check(h.Items.Count==0,"stale drops history");
    }
    static void Denied() {
        var id=Guid.NewGuid();
        // Explicit denial on the test object only. Never touch any real page ACL.
        var security=new MemoryMappedFileSecurity();
        security.AddAccessRule(new AccessRule<MemoryMappedFileRights>(
            WindowsIdentity.GetCurrent().User,MemoryMappedFileRights.Read,AccessControlType.Deny));
        using(var page=MemoryMappedFile.CreateNew(Prefix(id)+"physics",800,MemoryMappedFileAccess.ReadWrite,
            MemoryMappedFileOptions.None,security,System.IO.HandleInheritability.None))
        using(var f=new Feed(Prefix(id))) {
            Expect(f,0,Mode.Denied);
        }
    }
    static void Child(Guid id,string value) {
        using(var m=new Pages(id)) {
            m.P.Write(4,value=="first"?.21f:.95f);
            Console.WriteLine("ready");
            if(Console.ReadLine()=="tick"){m.Next();Console.WriteLine("tick");}
            Console.ReadLine();
        }
    }
    static void WriterLife(Feed f,Guid id,double t,string stage,float expected) {
        var info=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                                     "--writer "+id.ToString("N")+" "+stage){
            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
            RedirectStandardInput=true,RedirectStandardOutput=true};
        using(var child=Process.Start(info)) {
            try {
                Check(child.StandardOutput.ReadLine()=="ready","mock subprocess startup");
                Expect(f,t,Mode.Waiting);child.StandardInput.WriteLine("tick");
                Check(child.StandardOutput.ReadLine()=="tick","mock published");
                Near(Expect(f,t+.1,Mode.Live).Pedal[0],expected,"writer "+stage);
            } finally {
                child.StandardInput.Close();
                if(!child.WaitForExit(5000)){child.Kill();throw new Exception("Mock writer hung");}
                Check(child.ExitCode==0,"mock writer shutdown");
            }
        }
    }
    static void Reconnect() {
        var id=Guid.NewGuid();
        using(var f=new Feed(Prefix(id))) {
            WriterLife(f,id,0,"first",.21f);
            Expect(f,1.22,Mode.Stale);
            Expect(f,3.1,Mode.Stale);
            Expect(f,4,Mode.Waiting);
            WriterLife(f,id,5,"restart",.95f);
            Expect(f,6.4,Mode.Stale);
        }
    }
    public static int Run(string[] args) {
        try {
            if(args.Length!=0){
                if(args.Length!=3||args[0]!="--writer")throw new ArgumentException("Unexpected args");
                Child(Guid.ParseExact(args[1],"N"),args[2]);return 0;
            }
            Reading();Console.WriteLine("PASS raw offsets, wheel order, inversion, invalid data, status and timeout");
            RaceFlags();Console.WriteLine("PASS flag transitions, sector masks, expiry, pause and resume");
            DynamicsTelemetry();Console.WriteLine("PASS G axes, litres, fuel estimates, empty tank, refuel and stale data");
            EngineTelemetry();Console.WriteLine("PASS reverse, neutral, forward gears, engine off, rev range, car changes and loss of signal");
            InputsAndTelemetry();Console.WriteLine("PASS steering calibration, intervention signals vs selectors, pressures, brake temperatures and lap identity");
            PreviousLapFromPages();Console.WriteLine("PASS previous speed from mapped pages across three laps, gaps, jitter and delayed or frozen lap counts");
            AutoUnits(1000);AutoUnits(1);Console.WriteLine("PASS scale detection, lock and reset");
            HistoryAndDemo();Console.WriteLine("PASS history, demo isolation");
            Denied();Console.WriteLine("PASS read access denied");
            Reconnect();Console.WriteLine("PASS mock writer exit, stale, disconnect, real writer-process restart");
            Console.WriteLine("PASS "+checks+" assertions on isolated test pages");return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
}

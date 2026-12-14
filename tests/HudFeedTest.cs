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
            Check(f.Effective==0&&s.Model=="Ferrari","recalibrate on model change");
            for(int i=1;i<=4;i++)s=m.Read(f,1+.01*i,Mode.Live);
            Check(f.Effective!=scale&&f.Effective!=0,"recalibrated opposite scale");
            CheckWheels(s);
            f.Reset();Check(f.Effective==0,"reset clears auto scale");
        }
    }
    static void HistoryAndDemo() {
        var h=new History();
        for(int k=0;k<2000;k++) {
            var s=Sample.Simulate(k*.01);
            Check(s.Status==Mode.Demo&&s.Active,"demo status");
            foreach(float v in s.Pedal)Check(v>=0&&v<=1,"demo pedal bounds");
            h.Push(s);
        }
        // A point on the exact inclusive boundary may round to either side.
        Check(h.Items.Count>=500&&h.Items.Count<=501,"only last five seconds of history");
        Check(h.Last.Time-h.Items.Peek().Time<=5.000001,"history upper bound");
        h.Push(new Sample(20,Mode.Live){Model="296 GT3"});
        Check(h.Items.Count==1,"no demo in live history");
        h.Push(new Sample(20.1,Mode.Pit){Model="296 GT3"});
        Check(h.Items.Count==2,"pit continuity");
        h.Push(new Sample(21,Mode.Live){Model="296 GT3"});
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
            AutoUnits(1000);AutoUnits(1);Console.WriteLine("PASS scale detection, lock and reset");
            HistoryAndDemo();Console.WriteLine("PASS history, demo isolation");
            Denied();Console.WriteLine("PASS read access denied");
            Reconnect();Console.WriteLine("PASS mock writer exit, stale, disconnect, real writer-process restart");
            Console.WriteLine("PASS "+checks+" assertions on isolated test pages");return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
}

using System;
using System.Globalization;
using System.IO;

namespace KerbPulse {
internal static class TestRunner {
    // Build a unique private fixture. Never read settings from beside the game or app.
    static Prefs TestMigration() {
        string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string old=Path.Combine(dir,"Apex-HUD.ini"),current=Path.Combine(dir,"KerbPulse.ini");
        try {
            var defaults=Prefs.Read(dir);
            var car=Gt3Catalog.Find("ferrari_296_gt3");
            if(defaults.Steering.Curve!=8||defaults.Steering.Total(car)!=800)throw new Exception("Steering defaults");
            if(defaults.RawClutch||defaults.Locked||!defaults.AutoLock||!defaults.Compare||defaults.InvertSteer||defaults.SteeringScale!=1000)throw new Exception("Default settings");
            if(!defaults.Wide||!defaults.ShowEngine||defaults.Current.X!=500||defaults.Current.Y!=975||defaults.Current.Zoom!=100)
                throw new Exception("New installations should open bottom centre");
            string fixture="locked=1\nmonitor=small-screen\nx=350\ny=380\nzoom=85\npanel=0\ninvert=0\nautolock=1\n";
            File.WriteAllText(old,fixture);
            var migrated=Prefs.Read(dir);
            if(!migrated.Locked||migrated.RawClutch||migrated.Classic.X!=350||migrated.Classic.Y!=380||
               !migrated.Wide||!migrated.ShowEngine||migrated.Current.Monitor!="small-screen"||migrated.Current.X!=500||
               migrated.Current.Y!=Prefs.Bottom||migrated.Current.Zoom!=100||migrated.Classic.Zoom!=85)
                throw new Exception("Legacy settings were not imported correctly");
            var copy=Prefs.Read(dir);
            copy.Current.Zoom=200;copy.Current.X=812;copy.Current.Y=940;copy.Current.Monitor="wide-screen";
            copy.Wide=false;copy.ShowEngine=false;copy.ShowGAndFuel=false;copy.Locked=false;copy.RawClutch=true;
            copy.InvertSteer=true;copy.SteeringScale=850;copy.Compare=false;
            copy.Steering.Curve=16;copy.Steering.SetLock(car,760);
            copy.Revs.Set(car,6850);
            copy.ShowTravel=true;
            if(!copy.Save()||!File.Exists(current)||File.ReadAllText(old)!=fixture)
                throw new Exception("Writing the new settings must leave the old file intact");
            var readBack=Prefs.Read(dir);
            if(defaults.ShowTravel||migrated.ShowTravel||!readBack.ShowTravel)throw new Exception("Travel setting");
            var rev=Sample.Simulate(0);
            if(readBack.Revs.Target(rev)!=6850||readBack.Revs.Target(rev,true)!=7000)throw new Exception("Saved RPM scale");
            rev.Car=Gt3Catalog.Find("bmw_m4_gt3");
            if(readBack.Revs.Target(rev)!=8000)throw new Exception("Separate RPM scales");
            if(!defaults.ShowGAndFuel||!migrated.ShowGAndFuel||readBack.ShowGAndFuel)throw new Exception("G and fuel settings");
            if(readBack.Steering.Curve!=16||readBack.Steering.Total(car)!=760)throw new Exception("Steering settings");
            File.WriteAllText(current,"steerCurve=-1\nlock.ferrari_296_gt3=4\nlock.fake=650\n");
            var invalid=Prefs.Read(dir);
            if(invalid.Steering.Curve!=8||invalid.Steering.Total(car)!=800||invalid.Steering.Total(Gt3Catalog.Find("fake"))!=0)
                throw new Exception("Ignore malformed steering settings");
            if(readBack.Wide||readBack.ShowEngine||readBack.Current.Zoom!=85||readBack.Current.Monitor!="small-screen"||
               readBack.Current.X!=350||readBack.Current.Y!=380)throw new Exception("Classic placement lost");
            readBack.Wide=true;
            if(readBack.Current.Zoom!=200||readBack.Current.Monitor!="wide-screen"||readBack.Current.X!=812||
               readBack.Current.Y!=940||readBack.Locked||!readBack.RawClutch||readBack.Compare||readBack.SteeringScale!=850||!readBack.InvertSteer)
                throw new Exception("KerbPulse.ini must take precedence");
            Console.WriteLine("PASS clean defaults, legacy settings, save, reload and precedence");
            return migrated;
        } finally {
            File.Delete(current);File.Delete(old);Directory.Delete(dir);
        }
    }
    [STAThread] public static int Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(args.Length>0&&args[0]=="--writer")return HudFeedTest.Run(args);
        if(args.Length>1||(args.Length==1&&!args[0].Equals("ui",StringComparison.OrdinalIgnoreCase))){
            Console.Error.WriteLine("Usage: test.cmd [ui]");return 2;
        }
        try {
            if(HudFeedTest.Run(new string[0])!=0)return 1;
            AssistWindowTest.Run();
            Gt3CatalogTest.Run();
            SteeringMapTest.Run();
            var settings=TestMigration();
            HudUiTest.CheckFit();
            HudRenderTest.Run();
            HudStripTest.Run();
            if(args.Length==1)return HudUiTest.Run(settings);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
}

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
            if(defaults.RawClutch||defaults.Locked||!defaults.AutoLock||!defaults.Compare||defaults.InvertSteer||defaults.SteeringScale!=1000)throw new Exception("Default settings");
            string fixture="locked=1\nx=350\ny=380\nzoom=100\npanel=0\ninvert=0\nautolock=1\n";
            File.WriteAllText(old,fixture);
            var migrated=Prefs.Read(dir);
            if(!migrated.Locked||migrated.RawClutch||migrated.X!=350||migrated.Y!=380)
                throw new Exception("Legacy settings were not imported correctly");
            var copy=Prefs.Read(dir);
            copy.Zoom=130;copy.Locked=false;copy.RawClutch=true;
            copy.InvertSteer=true;copy.SteeringScale=850;copy.Compare=false;
            if(!copy.Save()||!File.Exists(current)||File.ReadAllText(old)!=fixture)
                throw new Exception("Writing the new settings must leave the old file intact");
            var readBack=Prefs.Read(dir);
            if(readBack.Zoom!=130||readBack.Locked||!readBack.RawClutch||readBack.Compare||readBack.SteeringScale!=850||!readBack.InvertSteer)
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
            var settings=TestMigration();
            HudRenderTest.Run();
            if(args.Length==1)return HudUiTest.Run(settings);
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
}

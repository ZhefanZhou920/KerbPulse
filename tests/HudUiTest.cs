using System;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
using KerbPulse;
internal static class HudUiTest {
    public static int Run(Prefs fixture){
        Native.Dpi();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Window w=null;
        try {
            w=new Window(null,true,@"Local\KerbPulseUiMock"+Guid.NewGuid().ToString("N")+"_",fixture);
            w.Show();Application.DoEvents();w.Exercise();
            Console.WriteLine("PASS layered presentation, mouse hit tests, menu twice, demo, hotkey handling, sizing, visibility, data loss");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{if(w!=null)w.Close();}
    }
}

namespace KerbPulse {
internal sealed partial class Window {

    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point where);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    void TestButton(bool isLocked){
        Application.DoEvents();
        if(prefs.Locked!=isLocked||unlock.Visible!=isLocked)throw new Exception("Button visibility");
        var area=PaintHUD.ButtonBounds(isLocked,scale);
        var pt=new Point(Left+area.X+area.Width/2,Top+area.Y+area.Height/2);
        Form button=isLocked?(Form)unlock:this;
        var h=button.Handle;
        if(WindowFromPoint(pt)!=h)throw new Exception("Button hit test "+isLocked+" at "+pt+" actual bounds "+button.Bounds);
        var xy=button.PointToClient(pt);
        var l=new IntPtr((xy.Y<<16)|xy.X);
        // Only address this test instance. No system input or external window messages.
        SendMessage(h,0x201,new IntPtr(1),l);
        SendMessage(h,0x202,IntPtr.Zero,l);
        Application.DoEvents();
        if(prefs.Locked==isLocked||unlock.Visible==isLocked)throw new Exception("Button action "+isLocked);
        CheckHit(isLocked);
    }
    void CheckHit(bool expected){
        Point pt=new Point(Left+Width/2,Top+Height/2);
        IntPtr hit=WindowFromPoint(pt);
        if((hit==Handle)!=expected||(unlock.Visible&&hit==unlock.Handle))throw new Exception("Hit test, expected HUD = "+expected);
    }
    void TestKey(int index){
        var message=Message.Create(Handle,0x312,new IntPtr(71+index),IntPtr.Zero);
        WndProc(ref message);
    }
    void TestSteeringMenu(){
        var car=history.Last.Car;
        int before=history.Items.Count;
        var input=history.Last.Steer;
        menu.Show(new Point(Right,Top));Application.DoEvents();
        ToolStripMenuItem curve=null,rotation=null;
        foreach(ToolStripItem item in menu.Items){
            if(item.Text=="转向曲线")curve=(ToolStripMenuItem)item;
            if(item.Text.StartsWith("方向盘总转角"))rotation=(ToolStripMenuItem)item;
        }
        if(curve==null||rotation==null||!rotation.Enabled||!rotation.Text.Contains("800°"))
            throw new Exception("Missing 296 steering menu");
        rotation.ShowDropDown();Application.DoEvents();
        var items=rotation.DropDownItems;
        var custom=(NumericUpDown)((ToolStripControlHost)items[4]).Control;
        if(!custom.Visible||custom.Value!=800||!items[0].Text.Contains("296"))throw new Exception("Numeric selector");
        custom.Value=730;items[5].PerformClick();
        if(painter.Steering.Total(car)!=730||!prefs.Steering.IsManual(car))throw new Exception("Manual lock");
        items[1].PerformClick();
        if(painter.Steering.Total(car)!=800||prefs.Steering.IsManual(car))throw new Exception("Automatic lock");
        for(int i=0;i<3;i++){
            curve.DropDownItems[i].PerformClick();
            if(painter.Steering.Curve!=8*i||history.Items.Count!=before||history.Last.Steer!=input)
                throw new Exception("Changing trace scale must preserve input and history");
        }
        curve.DropDownItems[1].PerformClick();
        menu.Close();Application.DoEvents();
        Console.WriteLine("PASS steering menu, lock editor, auto restore and non-destructive curve adjustment");
    }
    internal void Exercise(){
        if(!Visible||Native.GetWindowLong(Handle,-20)==0)throw new Exception("Not visible");
        if(!prefs.Locked||prefs.RawClutch||feed.RawClutch)throw new Exception("Old INI migration");
        CheckHit(false);TestButton(true);
        gameFront=true;
        CheckAutoLock(new Sample(1,Mode.Waiting));CheckAutoLock(new Sample(2,Mode.Live));
        if(prefs.Locked)throw new Exception("Manual unlock cancelled after reconnect");
        manualEdit=false;CheckAutoLock(new Sample(3,Mode.Live));
        TestButton(true);gameFront=false;
        Console.WriteLine("PASS locked launch with old INI, click unlock, manual override, auto lock");
        ObserveSteering(new Sample(1,Mode.Live){RawSteer=1f,SpeedKmh=180,SessionKey="one"});
        if(positivePeak!=0)throw new Exception("Moving car must not set steering calibration");
        ObserveSteering(new Sample(2,Mode.Pit){RawSteer=.92f,SpeedKmh=0,SessionKey="one"});
        ObserveSteering(new Sample(3,Mode.Pit){RawSteer=-.9f,SpeedKmh=0,SessionKey="one"});
        var steer=new ToolStripMenuItem();SteeringMenu(steer.DropDownItems);
        var sub=((ToolStripMenuItem)steer.DropDownItems[0]).DropDownItems;
        sub[5].PerformClick();sub[0].PerformClick();
        if(!feed.InvertSteer||prefs.SteeringScale!=920||Math.Abs(feed.SteerRange-.92f)>.0001f)
            throw new Exception("Steering menu");
        sub[7].PerformClick();steer.Dispose();
        if(negativePeak!=0||positivePeak!=0||feed.SteerRange!=1||feed.InvertSteer)throw new Exception("Reset");
        Console.WriteLine("PASS low speed steering calibration, menu inversion and reset");
        CheckHit(true);
        for(int k=0;k<2;k++){
            menu.Show(new Point(Right,Top));Application.DoEvents();
            bool shown=menuOpen&&menu.Visible&&menu.Items.Count>12;menu.Close();Application.DoEvents();
            if(!shown||menuOpen)throw new Exception("Menu not usable");
        }
        Demo();
        for(int i=0;i<32;i++)TickHUD();
        if(history.Last.Status!=Mode.Demo||history.Items.Count<30)throw new Exception("Demo");
        TestKey(1);
        TestSteeringMenu();
        if((Native.GetWindowLong(Handle,-20)&Native.Through)==0)throw new Exception("No click through");
        CheckHit(false);
        for(int i=1;i<=3;i++){
            TestKey(2);
            if(prefs.Panel!=i%3)throw new Exception("Layout");
            foreach(int n in new[]{65,100,180}){
                prefs.Zoom=n;LayoutHud(false);CheckHit(false);
                if(!Target().WorkingArea.Contains(Bounds))throw new Exception("Bounds");
                ToggleCompare();TestButton(true);TestButton(false);
                if(history.Assists.Enabled)throw new Exception("Comparison toggle");
                ToggleCompare();
                TestButton(true);TestButton(false);
            }
        }
        Console.WriteLine("PASS click lock/unlock, 3 layouts x 3 zooms, rest click-through");
        TestKey(0);if(Visible||unlock.Visible)throw new Exception("Hide");
        TestKey(0);TestButton(true);TestKey(1);TestKey(1);CheckHit(true);
        TestKey(1);BuildMenu();menu.Items[1].PerformClick();CheckHit(true);
        TestKey(1);RestoreEdit();if((Native.GetWindowLong(Handle,-20)&Native.Through)!=0)throw new Exception("Edit");
        Console.WriteLine("PASS restored button, hotkey, tray menu, restore edit");
        CheckHit(true);Demo();if(history.Last.Active)throw new Exception("Lost signal");
        if(warned)throw new Exception("Rendering error");
    }
}
}

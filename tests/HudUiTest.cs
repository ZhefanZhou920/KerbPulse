using System;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
using KerbPulse;
internal static class HudUiTest {
    internal static void CheckFit(){
        // Physical work areas include negative origins, a side taskbar and a narrow display.
        var displays=new[]{
            new Rectangle(0,0,1280,720),new Rectangle(0,0,1366,768),
            new Rectangle(-1920,0,1920,1080),new Rectangle(0,-1440,2560,1440),
            new Rectangle(1920,0,3840,2160),new Rectangle(-1080,-300,1080,1920),
            new Rectangle(0,0,3440,1440),new Rectangle(-480,0,480,800),
            new Rectangle(0,0,2560,1080),new Rectangle(0,0,1080,2340)
        };
        foreach(var display in displays){
            Rectangle work=Rectangle.FromLTRB(display.Left+32,display.Top,display.Right,display.Bottom-32);
            foreach(float s in new[]{.5f,1f,2f}){
                var bar=new Rectangle(work.Left,work.Bottom-108,work.Width,108);
                var above=FlagPopup.Place(bar,work,s);
                bar.Y=work.Top;
                var below=FlagPopup.Place(bar,work,s);
                if(!work.Contains(above)||above.Bottom>=work.Bottom-108||!work.Contains(below)||below.Top<=bar.Bottom)
                    throw new Exception("Flag popup placement");
            }
            foreach(bool wide in new[]{true,false})
            foreach(int zoom in new[]{65,100,180,200})
            for(int panel=0;panel<3;panel++)
            foreach(bool locked in new[]{false,true})
            foreach(bool engine in new[]{true,false})
            foreach(bool stats in new[]{true,false})
            foreach(bool travel in new[]{true,false})
            foreach(bool compare in new[]{false,true}){
                float scale;
                var layout=new HudLayout(wide,panel,locked,compare,engine,stats,travel);
                if(layout.GAndFuel!=(stats&&panel!=PaintHUD.Chassis))throw new Exception("G and fuel visibility");
                if(layout.Engine!=(engine&&panel!=PaintHUD.Chassis))
                    throw new Exception("Engine panel visibility");
                if(!wide&&layout.Height!=PaintHUD.Height(panel,locked,compare,false,false)+(layout.Engine?40:0)+(layout.GAndFuel?108:0)+(layout.Travel?24:0))
                    throw new Exception("Engine row size");
                Rectangle bounds=Prefs.Fit(display,work,layout,zoom,1000,1000,out scale);
                if(scale<=0||!work.Contains(bounds)||bounds.Right!=work.Right||bounds.Bottom!=work.Bottom)
                    throw new Exception("HUD escaped work area "+work+" at "+zoom+"%: "+bounds);
                var client=new Rectangle(Point.Empty,bounds.Size);
                var button=layout.ButtonBounds(scale);
                if(button.IsEmpty||!client.Contains(button))throw new Exception("Button outside HUD at "+scale);
                if(!locked){
                    var options=layout.MenuBounds(scale);
                    if(options.IsEmpty||!client.Contains(options)||button.IntersectsWith(options))
                        throw new Exception("Menu unreachable at "+scale);
                }
                if(wide){
                    var centered=Prefs.Fit(display,work,layout,zoom,500,Prefs.Bottom,out scale);
                    if(!work.Contains(centered)||Math.Abs(centered.Left+centered.Right-work.Left-work.Right)>1)
                        throw new Exception("Not bottom centre");
                    if(display.Height==1080&&zoom==100&&locked&&
                       bounds.Size!=new Size(new[]{1240,872,592}[panel]+(layout.GAndFuel?336:0)+(layout.Travel?160:0),108))
                        throw new Exception("Strip dimensions");
                }else if(display.Height==1080&&zoom==100&&bounds.Width!=324)throw new Exception("1080p default size");
                if(!wide&&display.Height==1080&&zoom==200&&panel==PaintHUD.Pedals&&bounds.Width!=648)
                    throw new Exception("200% must double the default width when space permits");
            }
        }
        // The limiting edge must stay in bounds even after rounding a float.
        float fit;
        var small=new Rectangle(0,0,1366,736);
        if(Prefs.Fit(small,small,new HudLayout(false,0,false,true),200,0,500,out fit).Height!=736)throw new Exception("One-pixel overflow");
        Console.WriteLine("PASS HUD bounds, hit regions, display and zoom combinations, one-pixel rounding");
    }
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
    static void CheckNoActivate(IntPtr h){
        if((Native.GetWindowLong(h,-20)&Native.NoActivate)==0||
           SendMessage(h,0x21,IntPtr.Zero,IntPtr.Zero).ToInt32()!=3)throw new Exception("HUD may steal game focus");
    }
    void TestButton(bool isLocked){
        Application.DoEvents();
        if(prefs.Locked!=isLocked||unlock.Visible!=isLocked)throw new Exception("Button visibility");
        var area=layout.ButtonBounds(scale);
        var pt=new Point(Left+area.X+area.Width/2,Top+area.Y+area.Height/2);
        Form button=isLocked?(Form)unlock:this;
        var h=button.Handle;
        CheckNoActivate(h);
        Rectangle screenArea=area;screenArea.Offset(Location);
        if(isLocked&&button.Bounds!=screenArea)
            throw new Exception("Unlock window "+button.Bounds+" does not match lock graphic "+screenArea);
        // Let the compositor finish moving the layered surface after rapid layout changes.
        // Keep the same point and require the actual native button to win the hit test.
        for(int attempt=0;attempt<125&&WindowFromPoint(pt)!=h;attempt++){
            System.Threading.Thread.Sleep(16);Application.DoEvents();
        }
        if(WindowFromPoint(pt)!=h){
            throw new Exception("Button hit test "+isLocked+" at "+pt+" actual bounds "+button.Bounds+" target area="+area+
                " owner="+Bounds+" wide="+layout.Wide+" panel="+layout.Panel+" zoom="+Docking.Zoom+
                " scale="+scale+" compare="+prefs.Compare+" surface="+surface.Size+" warned="+warned+
                " pending="+layoutPending+" hit="+WindowFromPoint(pt)+" button="+h);
        }
        var xy=button.PointToClient(pt);
        var l=new IntPtr((xy.Y<<16)|xy.X);
        // Only address this test instance. No system input or external window messages.
        SendMessage(h,0x200,IntPtr.Zero,l);
        if(!painter.LockHot||painter.MenuHot)throw new Exception("Lock hover "+isLocked);
        SendMessage(h,0x2a3,IntPtr.Zero,IntPtr.Zero);
        if(painter.LockHot)throw new Exception("Lock hover stuck "+isLocked);
        SendMessage(h,0x201,new IntPtr(1),l);
        SendMessage(h,0x202,IntPtr.Zero,l);
        Application.DoEvents();
        if(prefs.Locked==isLocked||unlock.Visible==isLocked)throw new Exception("Button action "+isLocked);
        CheckHit(isLocked);
    }
    void CheckHit(bool expected){
        // The header stays opaque even when the body contains transparent gaps.
        Point pt=PointToScreen(new Point((int)(24*scale),(int)(20*scale)));
        IntPtr hit=WindowFromPoint(pt);
        if((hit==Handle)!=expected||(unlock.Visible&&hit==unlock.Handle)){
            int style=Native.GetWindowLong(Handle,-20);
            string state=" wide="+layout.Wide+" panel="+layout.Panel+" zoom="+Docking.Zoom+" locked="+prefs.Locked+
                " compare="+prefs.Compare+" hit="+hit+" self="+Handle+" unlock="+unlock.Handle+
                " bounds="+Bounds+" pt="+pt+" style="+style.ToString("X")+" warned="+warned+" visible="+Visible;
            throw new Exception("Hit test, expected HUD = "+expected+state);
        }
    }
    void TestKey(int index){
        var message=Message.Create(Handle,0x312,new IntPtr(71+index),IntPtr.Zero);
        WndProc(ref message);
    }
    void TestPositionMenu(){
        var options=layout.MenuBounds(scale);
        int x=options.Left+options.Width/2,y=options.Top+options.Height/2;
        OnMouseMove(new MouseEventArgs(MouseButtons.None,0,x,y,0));
        if(!painter.MenuHot||painter.LockHot)throw new Exception("Menu hover");
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
        Application.DoEvents();
        if(!menu.Visible||!menuOpen||editDrag||painter.MenuHot)throw new Exception("Menu button");
        CheckNoActivate(menu.Handle);
        ToolStripMenuItem positions=null,zoom=null,direction=null;
        foreach(ToolStripItem item in menu.Items){
            if(item.Text=="快速定位")positions=(ToolStripMenuItem)item;
            if(item.Text=="布局")direction=(ToolStripMenuItem)item;
            if(item.Text.StartsWith("缩放"))zoom=(ToolStripMenuItem)item;
        }
        menu.Close();Application.DoEvents();
        if(positions==null||positions.DropDownItems.Count!=7||zoom==null||direction==null)throw new Exception("Position menu");
        int oldX=Docking.X,oldY=Docking.Y,oldZoom=Docking.Zoom;
        zoom.DropDownItems[zoom.DropDownItems.Count-1].PerformClick();
        if(Docking.Zoom!=200)throw new Exception("200% zoom option");
        for(int i=0;i<6;i++){
            positions.DropDownItems[i].PerformClick();
            Point expected=Prefs.Position(Target().WorkingArea,Size,i%2*1000,i/2*500);
            if(Location!=expected||prefs.Locked||Docking.Zoom!=200)throw new Exception("Placement "+i);
        }
        positions.DropDownItems[6].PerformClick();
        if(Location!=Prefs.Position(Target().WorkingArea,Size,500,Prefs.Bottom))
            throw new Exception("Bottom-centre menu");
        direction.DropDownItems[1].PerformClick();
        if(layout.Wide||Docking.Zoom!=85||Docking.X!=350||Docking.Y!=380)
            throw new Exception("Restore saved vertical layout");
        direction.DropDownItems[0].PerformClick();
        if(!layout.Wide||Docking.Zoom!=200||Docking.X!=500||Docking.Y!=Prefs.Bottom)
            throw new Exception("Restore saved horizontal layout");
        Docking.X=oldX;Docking.Y=oldY;Docking.Zoom=oldZoom;LayoutHud(false);
    }
    void TestMatchedLapSwitch(){
        for(int i=0;i<=1100;i++){
            var f=Sample.Simulate(5.35-(1100-i)*.1);
            f.Status=Mode.Live;f.SessionKey="layout";f.Lap=i/1000;f.ValidLap=true;
            f.Progress=(i%1000)/1000f;if(i<1000)f.SpeedKmh=111;
            history.Push(f);
        }
        int points=history.Items.Count;
        foreach(bool wide in new[]{false,true}){
            SetOrientation(wide);
            BuildMenu();
            ToolStripMenuItem engine=null,stats=null;
            foreach(ToolStripItem item in menu.Items){
                if(item.Text=="显示挡位与转速")engine=(ToolStripMenuItem)item;
                if(item.Text=="显示 G 值与燃油")stats=(ToolStripMenuItem)item;
            }
            if(stats==null||!stats.Checked||!layout.GAndFuel)throw new Exception("Missing G and fuel menu");
            int w=layout.Width,h=layout.Height;
            ToolStripMenuItem travel=null;
            foreach(ToolStripItem item in menu.Items)if(item.Text=="显示悬挂行程")travel=(ToolStripMenuItem)item;
            if(travel==null||travel.Checked||layout.Travel)throw new Exception("Travel default");
            travel.PerformClick();
            if(!layout.Travel||layout.Width!=w+(wide?160:0)||layout.Height!=h+(wide?0:24))throw new Exception("Show travel");
            travel.PerformClick();
            if(layout.Travel||layout.Width!=w||layout.Height!=h)throw new Exception("Hide travel");
            foreach(ToolStripItem item in menu.Items){
                if(!item.Text.StartsWith("转速条满格"))continue;
                var controls=((ToolStripMenuItem)item).DropDownItems;
                ((NumericUpDown)((ToolStripControlHost)controls[2]).Control).Value=6800;
                controls[3].PerformClick();
                if(painter.Revs.Target(history.Last)!=6800)throw new Exception("Apply RPM threshold");
                controls[1].PerformClick();
                if(painter.Revs.Target(history.Last)!=7000)throw new Exception("Restore RPM threshold");
            }
            stats.PerformClick();
            if(layout.GAndFuel||prefs.ShowGAndFuel||layout.Width!=w-(wide?336:0)||layout.Height!=h-(wide?0:108))
                throw new Exception("Hide G and fuel");
            stats.PerformClick();
            if(!layout.GAndFuel||!prefs.ShowGAndFuel||layout.Width!=w||layout.Height!=h)
                throw new Exception("Show G and fuel");
            if(engine==null||!engine.Checked||!layout.Engine)throw new Exception("Missing engine menu");
            int original=layout.Height;
            engine.PerformClick();
            if(layout.Engine||prefs.ShowEngine||layout.Height!=original-(wide?0:40))
                throw new Exception("Toggle engine off");
            engine.PerformClick();
            if(!layout.Engine||!prefs.ShowEngine||layout.Height!=original)
                throw new Exception("Toggle engine on");
            for(int i=0;i<3;i++){
                TestKey(2);
                if(!history.Assists.Matched||history.Assists.PrevSpeedKmh!=111||
                   history.Items.Count!=points||PaintHUD.SpeedDelta(history.Last.SpeedKmh,history.Assists.PrevSpeedKmh)!="+6")
                    throw new Exception("Layout change lost the on-track reference");
            }
        }
        history.Clear();
        Console.WriteLine("PASS matched lap and five-second traces survive orientation and content changes");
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
        TestPositionMenu();
        for(int k=0;k<2;k++){
            menu.Show(new Point(Right,Top));Application.DoEvents();
            bool shown=menuOpen&&menu.Visible&&menu.Items.Count>12;menu.Close();Application.DoEvents();
            if(!shown||menuOpen)throw new Exception("Menu not usable");
        }
        TestMatchedLapSwitch();
        var before=Bounds;
        history.Push(Sample.Simulate(0));history.Push(Sample.Simulate(1.1));
        Redraw();Application.DoEvents();
        if(!popup.Visible||Bounds!=before||popup.Bounds.IntersectsWith(Bounds)||
           (Native.GetWindowLong(popup.Handle,-20)&Native.Through)==0)throw new Exception("Independent flag window");
        CheckNoActivate(popup.Handle);
        ToggleVisible();if(popup.Visible)throw new Exception("Flag left behind");
        ToggleVisible();
        history.Push(new Sample(2,Mode.Paused));Redraw();
        if(popup.Visible)throw new Exception("Flag during pause");
        Console.WriteLine("PASS separate flag popup, placement, no focus, click-through, hide and pause");
        Demo();
        for(int i=0;i<32;i++)TickHUD();
        if(history.Last.Status!=Mode.Demo||history.Items.Count<30)throw new Exception("Demo");
        TestKey(1);
        TestSteeringMenu();
        if((Native.GetWindowLong(Handle,-20)&Native.Through)==0)throw new Exception("No click through");
        CheckHit(false);
        foreach(bool wide in new[]{false,true}){
          int points=history.Items.Count;
          SetOrientation(wide);
          if(history.Items.Count!=points)throw new Exception("Orientation cleared history");
          for(int i=1;i<=3;i++){
            TestKey(2);
            if(prefs.Panel!=i%3)throw new Exception("Layout");
            foreach(int n in new[]{65,100,180,200}){
                Docking.Zoom=n;LayoutHud(false);CheckHit(false);
                if(!Target().WorkingArea.Contains(Bounds))throw new Exception("Bounds");
                ToggleCompare();TestButton(true);TestButton(false);
                if(history.Assists.Enabled)throw new Exception("Comparison toggle");
                ToggleCompare();
                TestButton(true);TestButton(false);
            }
          }
        }
        Console.WriteLine("PASS lock/unlock, independent docking, no activation, 2 orientations x 3 panels x 4 zooms, click-through");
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

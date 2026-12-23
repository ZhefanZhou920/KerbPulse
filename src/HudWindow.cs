using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.ComponentModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Reflection;

[assembly: AssemblyTitle("KerbPulse · ACC HUD")]
[assembly: AssemblyProduct("KerbPulse")]
[assembly: AssemblyDescription("Read-only ACC telemetry HUD with G-meter and fuel estimates")]
[assembly: AssemblyVersion("1.7.1.0")]
namespace KerbPulse {
internal static class Native {
    public const int Layer=0x80000, Tool=0x80, Through=0x20, NoActivate=0x08000000;
    [StructLayout(LayoutKind.Sequential)] public struct Blend {public byte Op, Flags, Alpha, Format;}
    [StructLayout(LayoutKind.Sequential)] public struct DIB {
        public uint size; public int width,height; public ushort planes,depth;
        public uint compression,bytes; public int x,y; public uint used,important;
    }
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll",SetLastError=true)] public static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dst,ref Point origin,ref Size size,IntPtr source,ref Point sourceOrigin,uint color,ref Blend blend,int flags);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h,int index,int value);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
    [DllImport("gdi32.dll",SetLastError=true)] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll",SetLastError=true)] public static extern IntPtr CreateDIBSection(IntPtr dc,ref DIB info,uint flags,out IntPtr pixels,IntPtr section,int offset);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    public static void Dpi(){
        try{if(SetProcessDpiAwarenessContext(new IntPtr(-4)))return;}catch(EntryPointNotFoundException){}
        SetProcessDPIAware();
    }
    public static bool IsGame(){
        uint id;GetWindowThreadProcessId(GetForegroundWindow(),out id);
        if(id==0)return false;
        try{
            using(var p=Process.GetProcessById((int)id)){
                string name=p.ProcessName;
                return name.Equals("AC2-Win64-Shipping",StringComparison.OrdinalIgnoreCase)||
                    name.Equals("ACC",StringComparison.OrdinalIgnoreCase)||name.Equals("AC2",StringComparison.OrdinalIgnoreCase);
            }
        }catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}catch(Win32Exception){return false;}
    }
}
// Single premultiplied BGRA surface, reused for every frame.
internal sealed class Surface : IDisposable {
    IntPtr dc,image,prev;
    Bitmap bitmap;
    public Graphics Canvas;
    public Size Size;
    public Surface(Size dims){
        Size=dims;
        var info=new Native.DIB{size=40,width=dims.Width,height=-dims.Height,planes=1,depth=32};
        IntPtr addr;dc=Native.CreateCompatibleDC(IntPtr.Zero);
        image=Native.CreateDIBSection(dc,ref info,0,out addr,IntPtr.Zero,0);
        if(image==IntPtr.Zero||dc==IntPtr.Zero||addr==IntPtr.Zero){Dispose();throw new Win32Exception();}
        prev=Native.SelectObject(dc,image);
        bitmap=new Bitmap(dims.Width,dims.Height,dims.Width*4,PixelFormat.Format32bppPArgb,addr);
        Canvas=Graphics.FromImage(bitmap);
    }
    public bool Present(IntPtr hwnd,Point point){
        return PresentRegion(hwnd,point,new Rectangle(Point.Empty,Size));
    }
    public bool PresentRegion(IntPtr hwnd,Point point,Rectangle region){
        var alpha=new Native.Blend{Alpha=255,Format=1};
        Point source=region.Location;Size extent=region.Size;
        return Native.UpdateLayeredWindow(hwnd,IntPtr.Zero,ref point,ref extent,dc,ref source,0,ref alpha,2);
    }
    public void Dispose(){
        if(Canvas!=null)Canvas.Dispose();if(bitmap!=null)bitmap.Dispose();
        if(dc!=IntPtr.Zero&&prev!=IntPtr.Zero)Native.SelectObject(dc,prev);
        if(image!=IntPtr.Zero)Native.DeleteObject(image);if(dc!=IntPtr.Zero)Native.DeleteDC(dc);
        prev=dc=image=IntPtr.Zero;Canvas=null;bitmap=null;
    }
}
internal sealed class Prefs {
    // Keep v1.3's keys for the vertical panel so reverting never loses its dock.
    internal sealed class Placement {
        public string Monitor="";
        public int X,Y,Zoom=100;
        public Placement(int x,int y){X=x;Y=y;}
    }
    public const int Bottom=975;
    public readonly Placement Classic=new Placement(18,455),Horizontal=new Placement(500,Bottom);
    public bool Wide=true;
    public Placement Current {get{return Wide?Horizontal:Classic;}}
    public int Alpha=230,Panel=0,Units=0;
    public bool Locked,RawClutch,OnlyGame;
    public bool AutoLock=true,Compare=true,ShowEngine=true,ShowGAndFuel=true,ShowTravel,InvertSteer;
    public int SteeringScale=1000; // Raw full-lock magnitude, in thousandths.
    public readonly SteeringMap Steering=new SteeringMap();
    public readonly RevScale Revs=new RevScale();
    readonly string pathName;
    Prefs(string directory){pathName=Path.Combine(directory,"KerbPulse.ini");}
    public static int Clip(int v,int lo,int hi){return Math.Max(lo,Math.Min(hi,v));}
    public static Point Position(Rectangle r,Size sz,int x,int y){
        return new Point(r.Left+(int)Math.Round(Math.Max(0,r.Width-sz.Width)*Clip(x,0,1000)/1000.0),
                         r.Top+(int)Math.Round(Math.Max(0,r.Height-sz.Height)*Clip(y,0,1000)/1000.0));
    }
    // Per-monitor awareness gives us physical pixels. Keep the HUD proportional
    // to the screen's short edge, without applying the OS text scale a second time.
    internal static Rectangle Fit(Rectangle display,Rectangle work,HudLayout layout,int zoom,int x,int y,out float scale){
        int edge=Math.Min(display.Width,display.Height);
        double baseline=layout.Wide?Math.Max(.8,Math.Min(2.5,edge/1080.0)):Math.Max(.90,Math.Min(1.65,edge/1260.0));
        double fit=Math.Min(work.Width/(double)layout.Width,work.Height/(double)layout.Height);
        scale=(float)Math.Min(baseline*Clip(zoom,65,200)/100.0,fit);
        // A rounded float multiplied by the layout height can exceed the limit by one pixel.
        var size=new Size(Math.Min(work.Width,(int)Math.Ceiling(layout.Width*scale)),
                          Math.Min(work.Height,(int)Math.Ceiling(layout.Height*scale)));
        return new Rectangle(Position(work,size,x,y),size);
    }
    public static Prefs Read(string directory){
        var a=new Prefs(directory);
        try{
            // An existing KerbPulse profile always wins. The old file is read only.
            string source=File.Exists(a.pathName)?a.pathName:Path.Combine(directory,"Apex-HUD.ini");
            if(!File.Exists(source)||new FileInfo(source).Length>16384)return a;
            bool wideMonitor=false;
            foreach(string s in File.ReadAllLines(source)){
                string[] kv=s.Split('=');if(kv.Length!=2)continue;
                if(kv[0]=="monitor"){a.Classic.Monitor=kv[1];continue;}
                if(kv[0]=="wideMonitor"){a.Horizontal.Monitor=kv[1];wideMonitor=true;continue;}
                int v;if(!int.TryParse(kv[1],out v))continue;
                if(kv[0].StartsWith("rpm.",StringComparison.Ordinal)){
                    a.Revs.Set(Gt3Catalog.Find(kv[0].Substring(4)),v);
                    continue;
                }
                if(kv[0].StartsWith("lock.",StringComparison.Ordinal)){
                    a.Steering.SetLock(Gt3Catalog.Find(kv[0].Substring(5)),v);
                    continue;
                }
                switch(kv[0]){
                    case "x":a.Classic.X=Clip(v,0,1000);break;case "y":a.Classic.Y=Clip(v,0,1000);break;
                    case "zoom":a.Classic.Zoom=Clip(v,65,200);break;case "alpha":a.Alpha=Clip(v,70,255);break;
                    case "wide":a.Wide=v!=0;break;
                    case "wideX":a.Horizontal.X=Clip(v,0,1000);break;case "wideY":a.Horizontal.Y=Clip(v,0,1000);break;
                    case "wideZoom":a.Horizontal.Zoom=Clip(v,65,200);break;
                    case "panel":a.Panel=Clip(v,0,2);break;
                    case "locked":a.Locked=v==1;break;
                    // Upgrade both legacy invert values to pedal travel. invert=1 was the v1.0 workaround.
                    case "rawClutch":a.RawClutch=v==1;break;
                    case "steerFlip":a.InvertSteer=v==1;break;
                    case "steerScale":a.SteeringScale=v>=100&&v<=12000?v:1000;break;
                    case "steerCurve":a.Steering.Curve=v;break;
                    case "compare":a.Compare=v!=0;break;
                    case "engine":a.ShowEngine=v!=0;break;
                    case "gAndFuel":a.ShowGAndFuel=v!=0;break;
                    case "travel":a.ShowTravel=v==1;break;
                    case "focus":a.OnlyGame=v==1;break;case "autolock":a.AutoLock=v==1;break;
                    case "units":a.Units=v==1000||v==1?v:0;break;
                }
            }
            if(!wideMonitor)a.Horizontal.Monitor=a.Classic.Monitor;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return a;
    }
    public bool Save(){
        try{
            var lines=new List<string>{"monitor="+Classic.Monitor,"x="+Classic.X,"y="+Classic.Y,"zoom="+Classic.Zoom,
                "wide="+(Wide?1:0),"wideMonitor="+Horizontal.Monitor,"wideX="+Horizontal.X,"wideY="+Horizontal.Y,
                "wideZoom="+Horizontal.Zoom,"alpha="+Alpha,"panel="+Panel,
                "locked="+(Locked?1:0),"rawClutch="+(RawClutch?1:0),"focus="+(OnlyGame?1:0),"autolock="+(AutoLock?1:0),"units="+Units,
                "steerFlip="+(InvertSteer?1:0),"steerScale="+SteeringScale,"compare="+(Compare?1:0),
                "engine="+(ShowEngine?1:0),"gAndFuel="+(ShowGAndFuel?1:0),"steerCurve="+Steering.Curve};
            lines.Add("travel="+(ShowTravel?1:0));
            foreach(var pair in Steering.Overrides)lines.Add("lock."+pair.Key+"="+pair.Value);
            foreach(var pair in Revs.Overrides)lines.Add("rpm."+pair.Key+"="+pair.Value);
            File.WriteAllLines(pathName,lines);
            return true;
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
}
// WS_EX_TRANSPARENT applies to the entire HUD. Keep the visible unlock button
// in its own nonactivating window, painting the matching region of the same frame.
internal sealed class UnlockButton : Form {
    readonly Action onUnlock;
    public UnlockButton(Action unlock){
        onUnlock=unlock;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        TopMost=true;AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        Text="解锁 KerbPulse";Cursor=Cursors.Hand;
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams {
        get{var cp=base.CreateParams;cp.ExStyle|=Native.Layer|Native.Tool|Native.NoActivate;return cp;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Left){Capture=false;onUnlock();}
    }
    public bool Present(Form owner,Surface surface,Rectangle area){
        var point=new Point(owner.Left+area.X,owner.Top+area.Y);
        // The owned window stays visible during layout, DPI and monitor changes.
        // Move its native hit area explicitly, even when it was already shown.
        var target=new Rectangle(point,area.Size);
        if(Bounds!=target)Bounds=target;
        if(!Visible)Show(owner);
        if(Bounds!=target&&!Native.SetWindowPos(Handle,new IntPtr(-1),point.X,point.Y,
            area.Width,area.Height,0x10|0x200))return false; // No activation or owner reordering.
        return surface.PresentRegion(Handle,point,area);
    }
}
internal sealed class HudMenu : ContextMenuStrip {
    protected override CreateParams CreateParams {
        get{var cp=base.CreateParams;cp.ExStyle|=Native.NoActivate;return cp;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }
}
internal sealed partial class Window : Form {
    readonly PaintHUD painter=new PaintHUD();
    readonly History history=new History();
    readonly Feed feed;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly EventWaitHandle bring;
    readonly bool testing;
    readonly bool[] shortcuts=new bool[4];
    readonly HudMenu menu=new HudMenu();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Icon appIcon;
    readonly UnlockButton unlock;
    readonly FlagPopup popup=new FlagPopup();
    Prefs prefs;
    HudLayout layout;
    Prefs.Placement Docking {get{return prefs.Current;}}
    Surface surface;
    bool hiddenByUser,gameFront,editDrag,sim,manualEdit,initDone,closing,menuOpen,warned,layoutPending;
    float scale;
    Point origin,dragStart;
    double nextFocus,simStart,nextTop;
    float negativePeak,positivePeak;
    string peakSource="";
    public Window(EventWaitHandle signal,bool test,string prefix,Prefs settings){
        bring=signal;testing=test;
        unlock=new UnlockButton(RestoreEdit);
        prefs=settings;feed=new Feed(prefix);
        unlock.MouseMove+=delegate{if(prefs.Locked&&unlock.Visible)SetHot(true,false);};
        unlock.MouseLeave+=delegate{if(prefs.Locked)SetHot(false,false);};
        painter.Steering=prefs.Steering;
        painter.Revs=prefs.Revs;
        feed.RawClutch=prefs.RawClutch;feed.Units=prefs.Units;
        feed.InvertSteer=prefs.InvertSteer;feed.SteerRange=prefs.SteeringScale/1000f;
        history.Assists.Enabled=prefs.Compare;
        Text="KerbPulse · ACC HUD";
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        appIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        if(appIcon!=null)Icon=appIcon;
        menu.ShowImageMargin=true;
        menu.Opening+=delegate(object sender,CancelEventArgs e){menuOpen=true;SetHot(false,false);BuildMenu();e.Cancel=false;};
        menu.Closed+=delegate{menuOpen=false;};
        tray.Icon=appIcon??SystemIcons.Application;tray.Text="KerbPulse · ACC 遥测";tray.ContextMenuStrip=menu;
        tray.MouseDoubleClick+=delegate(object o,MouseEventArgs e){if(e.Button==MouseButtons.Left)RestoreEdit();};
        timer.Interval=40;timer.Tick+=delegate{TickHUD();};
        LayoutHud(false);
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams {
        get {var cp=base.CreateParams;cp.ExStyle|=Native.Layer|Native.Tool|Native.NoActivate;
             if(prefs!=null&&prefs.Locked)cp.ExStyle|=Native.Through;return cp;}
    }
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        for(int i=0;i<shortcuts.Length;i++)
            shortcuts[i]=!testing&&Native.RegisterHotKey(Handle,71+i,0x4006,(uint)Keys.F8+(uint)i);
    }
    protected override void OnHandleDestroyed(EventArgs e){
        for(int i=0;i<shortcuts.Length;i++)if(shortcuts[i]){Native.UnregisterHotKey(Handle,71+i);shortcuts[i]=false;}
        base.OnHandleDestroyed(e);
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        initDone=true;tray.Visible=!testing;LayoutHud(false);TickHUD();
        if(!testing){
            var failed=new List<string>();for(int i=0;i<4;i++)if(!shortcuts[i])failed.Add("F"+(8+i));
            if(failed.Count>0)Notice("快捷键冲突　Ctrl + Shift + "+string.Join("、",failed.ToArray())+"。请使用托盘菜单。");
            timer.Start();
        }
    }
    protected override void OnVisibleChanged(EventArgs e){
        base.OnVisibleChanged(e);
        if(!initDone||closing)return;
        if(!Visible){SetHot(false,false,false);unlock.Hide();popup.Hide();}
        else Redraw();
    }
    void Notice(string s){if(!testing&&tray.Visible)tray.ShowBalloonTip(4000,"KerbPulse",s,ToolTipIcon.Info);}
    void Save(){if(!testing&&!prefs.Save()&&!warned){warned=true;Notice("无法保存布局，请把程序放到可写文件夹。");}}
    Screen Target(){
        foreach(Screen s in Screen.AllScreens)if(s.DeviceName==Docking.Monitor)return s;
        return Screen.PrimaryScreen;
    }
    void LayoutHud(bool persist){
        var screen=Target();Rectangle r=screen.WorkingArea;
        if(r.Width<=0||r.Height<=0)return;
        layout=new HudLayout(prefs.Wide,prefs.Panel,prefs.Locked,prefs.Compare,prefs.ShowEngine,prefs.ShowGAndFuel,prefs.ShowTravel);
        Rectangle bounds=Prefs.Fit(screen.Bounds,r,layout,Docking.Zoom,Docking.X,Docking.Y,out scale);
        Size size=bounds.Size;Point loc=bounds.Location;
        SetHot(false,false,false);
        if(surface==null||surface.Size!=size){if(surface!=null)surface.Dispose();surface=new Surface(size);}
        Bounds=bounds;
        if(IsHandleCreated){
            int style=Native.GetWindowLong(Handle,-20);
            int updated=prefs.Locked?style|Native.Through:style&~Native.Through;
            if(updated!=style)Native.SetWindowLong(Handle,-20,updated);
            Native.SetWindowPos(Handle,new IntPtr(-1),loc.X,loc.Y,size.Width,size.Height,0x10|0x20);
            Redraw();
        }
        if(persist)Save();
    }
    void RememberPosition(){
        var screen=Screen.FromRectangle(Bounds);
        Rectangle r=screen.WorkingArea;
        Docking.Monitor=screen.DeviceName;
        float nextScale;
        var size=Prefs.Fit(screen.Bounds,r,layout,Docking.Zoom,0,0,out nextScale).Size;
        if(r.Width>size.Width)Docking.X=Prefs.Clip((int)Math.Round(1000.0*(Left-r.Left)/(r.Width-size.Width)),0,1000);
        if(r.Height>size.Height)Docking.Y=Prefs.Clip((int)Math.Round(1000.0*(Top-r.Top)/(r.Height-size.Height)),0,1000);
        LayoutHud(true);
    }
    void SetHot(bool button,bool options,bool repaint=true){
        if(closing||(painter.LockHot==button&&painter.MenuHot==options))return;
        painter.LockHot=button;painter.MenuHot=options;
        Cursor=(!prefs.Locked&&(button||options))?Cursors.Hand:Cursors.Default;
        if(repaint)Redraw();
    }
    void Redraw(){
        if(closing||!IsHandleCreated||surface==null)return;
        bool showUnlock=initDone&&Visible&&prefs.Locked;
        if(!showUnlock&&unlock.Visible)unlock.Hide();
        painter.Render(surface.Canvas,history,scale,layout,prefs.Alpha);
        bool ok=surface.Present(Handle,Location);
        if(ok&&showUnlock)ok=unlock.Present(this,surface,layout.ButtonBounds(scale));
        if(ok&&initDone&&Visible&&layout.Wide&&history.Notice.Visible)
            ok=popup.Present(this,history.Notice,scale);
        else if(popup.Visible)popup.Hide();
        if(!ok&&!warned){warned=true;Notice("浮窗绘制异常。请双击托盘图标解锁，或重启面板。");}
    }
    void CheckAutoLock(Sample s){
        // Manual unlock wins over foreground changes, missing frames and ACC restarts.
        if(prefs.AutoLock&&!prefs.Locked&&!manualEdit&&!editDrag&&gameFront&&s.Active&&s.Status!=Mode.Demo)
            SetLock(true);
    }
    void TickHUD(){
        if(closing)return;
        if(bring!=null&&bring.WaitOne(0))RestoreEdit();
        double t=clock.Elapsed.TotalSeconds;
        if(t>=nextFocus){
            nextFocus=t+.48;gameFront=!testing&&Native.IsGame();
            if(gameFront&&t>=nextTop&&!menuOpen){
                nextTop=t+2;Native.SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x13);
            }
        }
        Sample s=feed.Tick(t);
        if(s==null)return;
        if(s.RepeatedPacket&&history.Last.Active&&!sim)return;
        if(sim&&s.Active){sim=false;history.Clear();}
        if(sim)s=Sample.Simulate(t-simStart);
        ObserveSteering(s);
        CheckAutoLock(s);
        var prev=history.Last;history.Push(s);
        bool view=!hiddenByUser&&(!prefs.OnlyGame||gameFront||sim||!prefs.Locked);
        bool change=view!=Visible;
        if(change){if(view)Show();else Hide();}
        int ms=!view?180:s.Active?30:200;
        if(timer.Interval!=ms)timer.Interval=ms;
        if(view&&(s.Active||s.Status!=prev.Status||prev.Model!=s.Model||change))Redraw();
    }
    void SetLock(bool value){
        editDrag=false;Capture=false;prefs.Locked=value;manualEdit=!value;
        if(!value){hiddenByUser=false;if(!Visible&&initDone)Show();}
        LayoutHud(true);
    }
    void RestoreEdit(){
        SetLock(false);
    }
    void ToggleVisible(){
        hiddenByUser=!hiddenByUser;
        if(hiddenByUser)Hide();else if(prefs.OnlyGame&&!gameFront)RestoreEdit();else{Show();Redraw();}
    }
    void SetPanel(int value){prefs.Panel=value;LayoutHud(true);}
    void SetOrientation(bool wide){
        prefs.Wide=wide;LayoutHud(true);
    }
    void ToggleCompare(){
        prefs.Compare=!prefs.Compare;history.Assists.Enabled=prefs.Compare;LayoutHud(true);
    }
    void ObserveSteering(Sample s){
        if(s.Status!=Mode.Live&&s.Status!=Mode.Pit)return;
        if(s.SessionKey!=peakSource){negativePeak=positivePeak=0;peakSource=s.SessionKey;}
        if(s.SpeedKmh<=5&&!float.IsNaN(s.RawSteer)){
            negativePeak=Math.Max(-s.RawSteer,negativePeak);
            positivePeak=Math.Max(s.RawSteer,positivePeak);
        }
    }
    void SetSteering(bool invert,int range){
        feed.InvertSteer=prefs.InvertSteer=invert;
        prefs.SteeringScale=Prefs.Clip(range,100,12000);
        feed.SteerRange=prefs.SteeringScale/1000f;
        history.ClearTraces();Save();TickHUD();Redraw();
    }
    void SteeringMenu(ToolStripItemCollection menuItems){
        var root=Entry(menuItems,"转向校准",null);
        var items=root.DropDownItems;
        Entry(items,"反转左右方向",delegate{SetSteering(!prefs.InvertSteer,prefs.SteeringScale);},prefs.InvertSteer);
        Entry(items,"当前满舵值  "+feed.SteerRange.ToString("0.000"),null).Enabled=false;
        items.Add(new ToolStripSeparator());
        Entry(items,"停车后左右打满，记录两侧峰值",null).Enabled=false;
        Entry(items,"负向  "+negativePeak.ToString("0.000")+"    正向  "+positivePeak.ToString("0.000"),null).Enabled=false;
        float peak=Math.Max(negativePeak,positivePeak);
        Entry(items,"用双向峰值设定满舵",delegate{
            SetSteering(prefs.InvertSteer,(int)Math.Round(peak*1000));
        }).Enabled=peak>=.1f&&Math.Min(negativePeak,positivePeak)>=.8f*peak;
        Entry(items,"清空峰值",delegate{negativePeak=positivePeak=0;});
        Entry(items,"恢复默认方向与满舵值",delegate{SetSteering(false,1000);negativePeak=positivePeak=0;});
    }
    void SteeringDisplayMenu(ToolStripItemCollection items){
        SteeringMap map=prefs.Steering;
        var curve=Entry(items,"转向曲线",null).DropDownItems;
        foreach(int strength in new[]{0,8,16}){
            int value=strength;
            Entry(curve,value==0?"线性":value==8?"小角度增强（默认）":"小角度增强（强）",
                delegate{map.Curve=value;Save();Redraw();},map.Curve==value);
        }
        // Capture the car shown when the menu opened, even if ACC changes session.
        Gt3Car car=history.Last.Car;
        int total=map.Total(car);
        var root=Entry(items,"方向盘总转角 · "+(total==0?"待识别":total+"°"),null);
        if(total==0){root.Enabled=false;return;}
        var locks=root.DropDownItems;
        Entry(locks,car.Name,null).Enabled=false;
        Entry(locks,"按车型自动设置 · "+car.LockDegrees+"°",delegate{
            map.SetLock(car,0);Save();Redraw();
        },!map.IsManual(car));
        locks.Add(new ToolStripSeparator());
        Entry(locks,"自定义左右总行程（度）",null).Enabled=false;
        var input=new NumericUpDown{Minimum=180,Maximum=1440,Increment=10,Value=total,Width=110};
        locks.Add(new ToolStripControlHost(input));
        Entry(locks,"仅应用到这款车",delegate{
            map.SetLock(car,(int)input.Value);Save();Redraw();
        },map.IsManual(car));
    }
    void RevMenu(ToolStripItemCollection items){
        var f=history.Last;
        var car=f.Car;
        int target=prefs.Revs.Target(f),automatic=prefs.Revs.Target(f,true);
        var root=Entry(items,"转速条满格 · "+(target>0?target+" RPM":"待识别"),null);
        if(!RevScale.CanSet(car)){root.Enabled=false;return;}
        var list=root.DropDownItems;
        Entry(list,car.Name,null).Enabled=false;
        Entry(list,"恢复默认 · "+(automatic>0?automatic+" RPM":"车型最高转速"),delegate{
            prefs.Revs.Set(car,0);Save();Redraw();
        },!prefs.Revs.Manual(car));
        int max=f.MaxRpm>=2000?f.MaxRpm:20000;
        var input=new NumericUpDown{Minimum=2000,Maximum=max,Increment=50,
            Value=Math.Min(max,target>=2000?target:7000),Width=110};
        list.Add(new ToolStripControlHost(input));
        Entry(list,"仅应用到这款车",delegate{
            prefs.Revs.Set(car,(int)input.Value);Save();Redraw();
        },prefs.Revs.Manual(car));
    }
    void Demo(){
        sim=!sim;history.Clear();simStart=clock.Elapsed.TotalSeconds;hiddenByUser=false;
        if(sim)for(int i=150;i>0;i--)history.Push(Sample.Simulate(-i/30.0));
        TickHUD();Redraw();
    }
    static ToolStripMenuItem Entry(ToolStripItemCollection items,string title,Action action,bool check=false){
        ToolStripMenuItem e=new ToolStripMenuItem(title);e.Checked=check;
        if(action!=null)e.Click+=delegate{action();};items.Add(e);return e;
    }
    void PositionEntry(ToolStripItemCollection items,string title,int x,int y){
        Entry(items,title,delegate{Docking.X=x;Docking.Y=y;LayoutHud(true);},Docking.X==x&&Docking.Y==y);
    }
    string Key(int i){return shortcuts[i]?"Ctrl+Shift+F"+(8+i):"快捷键不可用";}
    void BuildMenu(){
        while(menu.Items.Count>0){var item=menu.Items[0];menu.Items.RemoveAt(0);item.Dispose();}
        var m=menu.Items;
        Entry(m,hiddenByUser?"显示面板":"隐藏面板",ToggleVisible).ShortcutKeyDisplayString=Key(0);
        Entry(m,prefs.Locked?"解锁移动":"锁定并穿透鼠标",delegate{SetLock(!prefs.Locked);}).ShortcutKeyDisplayString=Key(1);
        Entry(m,"驾驶时自动锁定",delegate{prefs.AutoLock=!prefs.AutoLock;manualEdit=false;Save();},prefs.AutoLock);
        Entry(m,"锁定时仅在 ACC 前台显示",delegate{prefs.OnlyGame=!prefs.OnlyGame;Save();},prefs.OnlyGame);
        m.Add(new ToolStripSeparator());
        var direction=Entry(m,"布局",null).DropDownItems;
        Entry(direction,"超薄横条",delegate{SetOrientation(true);},prefs.Wide);
        Entry(direction,"经典竖版",delegate{SetOrientation(false);},!prefs.Wide);
        var modes=Entry(m,"显示内容",null);modes.ShortcutKeyDisplayString=Key(2);
        for(int i=0;i<3;i++){int k=i;Entry(modes.DropDownItems,new[]{"全部","踏板与转向","仅四轮数据"}[k],delegate{SetPanel(k);},prefs.Panel==k);}
        Entry(m,"显示当前与上圈同位置车速",ToggleCompare,prefs.Compare);
        Entry(m,"显示挡位与转速",delegate{prefs.ShowEngine=!prefs.ShowEngine;LayoutHud(true);},prefs.ShowEngine);
        RevMenu(m);
        Entry(m,"显示 G 值与燃油",delegate{prefs.ShowGAndFuel=!prefs.ShowGAndFuel;LayoutHud(true);},prefs.ShowGAndFuel);
        Entry(m,"显示悬挂行程",delegate{prefs.ShowTravel=!prefs.ShowTravel;LayoutHud(true);},prefs.ShowTravel);
        var size=Entry(m,"缩放　"+Docking.Zoom+"%",null);
        foreach(int i in new[]{65,75,85,100,115,130,155,180,200}){int k=i;Entry(size.DropDownItems,k+"%",delegate{Docking.Zoom=k;LayoutHud(true);},Docking.Zoom==k);}
        var positions=Entry(m,"快速定位",null).DropDownItems;
        PositionEntry(positions,"左上角",0,0);PositionEntry(positions,"右上角",1000,0);
        PositionEntry(positions,"左侧居中",0,500);PositionEntry(positions,"右侧居中",1000,500);
        PositionEntry(positions,"左下角",0,1000);PositionEntry(positions,"右下角",1000,1000);
        PositionEntry(positions,"底部居中",500,Prefs.Bottom);
        var opacity=Entry(m,"背景不透明度",null);
        foreach(int i in new[]{35,50,65,80,90,100}){int k=i;int a=(int)Math.Round(k*255/100.0);Entry(opacity.DropDownItems,k+"%",delegate{prefs.Alpha=a;Save();Redraw();},prefs.Alpha==a);}
        Entry(m,prefs.Wide?"重置到主屏底部":"重置到主屏左侧",delegate{
            Docking.Monitor="";Docking.X=prefs.Wide?500:18;Docking.Y=prefs.Wide?Prefs.Bottom:455;
            Docking.Zoom=100;prefs.Alpha=230;RestoreEdit();
        });
        m.Add(new ToolStripSeparator());
        string units=feed.Effective==1?"毫米":feed.Effective==1000?"米":"待识别";
        var conversions=Entry(m,"悬挂原始单位 · "+units,null);
        foreach(int num in new[]{0,1000,1}){
            int k=num;
            Entry(conversions.DropDownItems,k==0?"自动判断":k==1?"原始为毫米":"原始为米",delegate{prefs.Units=feed.Units=k;history.ClearTraces();Save();},prefs.Units==k);
        }
        Entry(m,"离合显示原始值（反向）",delegate{prefs.RawClutch=feed.RawClutch=!prefs.RawClutch;history.ClearTraces();Save();},prefs.RawClutch);
        SteeringDisplayMenu(m);
        SteeringMenu(m);
        Entry(m,"模拟演示（非实测）",Demo,sim).Enabled=sim||!history.Last.Active;
        Entry(m,"重新连接 ACC",delegate{sim=false;feed.Reset();history.Clear();TickHUD();});
        m.Add(new ToolStripSeparator());
        Entry(m,"退出 KerbPulse",Close).ShortcutKeyDisplayString=Key(3);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(prefs.Locked)return;
        if(e.Button==MouseButtons.Right){Capture=false;menu.Show(Cursor.Position);return;}
        if(e.Button!=MouseButtons.Left)return;
        if(layout.ButtonBounds(scale).Contains(e.Location)){SetLock(true);return;}
        var options=layout.MenuBounds(scale);
        if(options.Contains(e.Location)){
            Capture=false;menu.Show(PointToScreen(new Point(options.Left,options.Bottom)));return;
        }
        SetHot(false,false);
        origin=Location;dragStart=Cursor.Position;editDrag=true;Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(editDrag){
            Point pt=Cursor.Position;
            Native.SetWindowPos(Handle,IntPtr.Zero,origin.X+pt.X-dragStart.X,origin.Y+pt.Y-dragStart.Y,0,0,0x15);
            if(popup.Visible)popup.Present(this,history.Notice,scale);
        }else if(!prefs.Locked&&!menuOpen){
            bool button=layout.ButtonBounds(scale).Contains(e.Location);
            SetHot(button,!button&&layout.MenuBounds(scale).Contains(e.Location));
        }
    }
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);
        if(!prefs.Locked)SetHot(false,false);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(editDrag){editDrag=false;Capture=false;RememberPosition();}
    }
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(editDrag&&!Capture)editDrag=false;}
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        if(m.Msg==0x84&&prefs!=null&&prefs.Locked){m.Result=new IntPtr(-1);return;}
        if(m.Msg==0x312){
            switch(m.WParam.ToInt32()){
                case 71:ToggleVisible();break;case 72:SetLock(!prefs.Locked);break;
                case 73:SetPanel((prefs.Panel+1)%3);break;case 74:Close();break;
            }
            return;
        }
        // Coalesce display and DPI changes. A drag is laid out on the destination
        // monitor when released, so changing DPI cannot snap it back mid-drag.
        if((m.Msg==0x7e||m.Msg==0x2e0||(m.Msg==0x1a&&m.WParam.ToInt64()==0x2f))&&
            initDone&&!closing&&!editDrag&&!layoutPending){
            layoutPending=true;
            BeginInvoke(new Action(delegate{
                try{if(!closing&&!editDrag)LayoutHud(false);}
                finally{layoutPending=false;}
            }));
        }
        base.WndProc(ref m);
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        closing=true;timer.Stop();tray.Visible=false;unlock.Hide();base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!closing)closing=true;
        if(disposing){
            timer.Dispose();tray.Visible=false;tray.Dispose();menu.Dispose();feed.Dispose();unlock.Dispose();popup.Dispose();
            if(surface!=null)surface.Dispose();painter.Dispose();if(appIcon!=null)appIcon.Dispose();
        }
        base.Dispose(disposing);
    }

}
internal static class Program {
    [STAThread] public static void Main(){
        Native.Dpi();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        bool fresh;
        // Use one instance across the rebrand so two versions cannot claim the same hotkeys.
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\ApexEngineer_ACC_HUD_v1",out fresh)){
            if(!fresh){signal.Set();return;}
            Application.Run(new Window(signal,false,@"Local\acpmf_",Prefs.Read(AppDomain.CurrentDomain.BaseDirectory)));
        }
    }
}
}

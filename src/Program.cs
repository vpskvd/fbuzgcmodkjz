using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Retracement;
internal static class Program
{
    internal static readonly Stopwatch SinceStart=Stopwatch.StartNew();
    [STAThread]
    static void Main(string[] args)
    {
        SinceStart.Start();
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
#if QA
        if(Checks.Start(args))return;
#endif
        bool background=args.Contains("--tray");
        using var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Retracement.Show");
        using var one=new Mutex(true,@"Local\Retracement.Desktop",out var first);
        if(!first){
            try{if(!one.WaitOne(0)){if(!background)signal.Set();return;}}
            catch(AbandonedMutexException){ /* The previous process stopped without releasing ownership. */ }
        }
        try{
            Directory.CreateDirectory(Store.Home);
            Store.ImportPrevious(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Loopmark"));
            using var app=new Shell(background,background&&StartupManager.IsEnabled());
            var listener=ThreadPool.RegisterWaitForSingleObject(signal,(_,_)=>app.Dispatch(app.Raise),null,-1,false);
            Application.Run(app);
            listener.Unregister(null);
            if(app.Relaunch){
                one.ReleaseMutex();
                one.Dispose();signal.Dispose();
                Process.Start(new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false});
            }
        }catch(Exception e){MessageBox.Show("Could not start Retracement.\n"+e.Message,"Retracement");}
    }
}
internal sealed partial class Shell:Form
{
    static readonly string Ui=new Uri(Path.Combine(AppContext.BaseDirectory,"ui","index.html")).AbsoluteUri;

    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int value,ref int data,int size);
    readonly WebView2 web=new(){Dock=DockStyle.Fill,TabStop=false,DefaultBackgroundColor=Color.FromArgb(5,4,20),AllowExternalDrop=false};
    readonly System.Windows.Forms.Timer pulse=new(){Interval=500}, updates=new(){Interval=450};
    readonly NotifyIcon tray=new();
    readonly TrayPopup menu=new(){ShowImageMargin=false,Padding=new Padding(5),Font=new Font("Segoe UI",10)};
    readonly Icon normal=AssetIcon(SystemInformation.IconSize),smallIcon=AssetIcon(SystemInformation.SmallIconSize);
    static Icon AssetIcon(Size size)=>new(Path.Combine(AppContext.BaseDirectory,"assets","retracement.ico"),size);
    readonly SemaphoreSlim metadata=new(3);
    readonly AudioDeviceWatcher devices=new();
    FileSystemWatcher? watch;
    Settings config=Store.Read<Settings>("settings");
    HashSet<string> stars=Store.Read<HashSet<string>>("favorites");
    Dictionary<string,Clip> index=[];
    RecorderEngine? recorder;
    CancellationTokenSource? export;
    CoreWebView2? core;
    RowHint? hint,desktopCard;
    bool ready,quitting,busy,polling,registered,expanded,requestedExit;
    FormWindowState previous;
    Rectangle before;
    Rectangle priorWorkArea;
    int priorDpi;
    double priorZoom;
    int scanVersion;
    string? lastFile;
    long savedAt=-3000;
    string lastState="";
    string? audioWarning;
    // FormBorderStyle.None omits the capabilities Explorer uses to toggle a taskbar button.
    protected override CreateParams CreateParams{
        get{
            var p=base.CreateParams;
            p.Style|=0x00080000|0x00020000; // WS_SYSMENU | WS_MINIMIZEBOX
            return p;
        }
    }
    readonly TrimStrip trimStrip=new();
    bool inMove;
    bool startReplayOnReady;
    public Shell(bool background,bool startReplay=false){
        startReplayOnReady=background&&startReplay;
        Text="Retracement";Icon=normal; BackColor=web.DefaultBackgroundColor;
        FormBorderStyle=FormBorderStyle.None;
        Opacity=0;
        StartPosition=FormStartPosition.CenterScreen;
        MaximizeBox=false;
        Controls.Add(web);
        Controls.Add(trimStrip);
        trimStrip.Notify=data=>Send("trimDrag",data);
        web.Resize+=(_,_)=>{
            // A late host resize can arrive after the WebView's frame callback.
            // Request a new layout instead of silently abandoning native capture.
            if(!trimStrip.Visible)return;
            trimStrip.Clear();
            Send("trimLayout");
        };
        FitMenu();
        if(Environment.GetCommandLineArgs().Contains("--right")){
            var a=Screen.PrimaryScreen!.WorkingArea;
            if(a.Width>=2*Width+24){
                StartPosition=FormStartPosition.Manual;
                Location=new(a.Left+a.Width/2+12,a.Top+(a.Height-Height)/2);
            }
        }
        DpiChanged+=(_,_)=>BeginInvoke(()=>{if(!expanded)FitMenu();});
        Logger.Enabled=config.DebugLogging;
        menu.Renderer=new TrayRenderer{RoundedEdges=false};
        tray.Icon=smallIcon;tray.Text="Retracement · Capture off";tray.ContextMenuStrip=menu;
        tray.DoubleClick+=(_,_)=>Raise();
        menu.Opened+=(_,_)=>{if(menu.Renderer is TrayRenderer renderer && !renderer.Ready(menu.DeviceDpi))RequestTrayType();};
        menu.Opening+=(_,e)=>{BuildMenu();e.Cancel=false;};
        menu.HandleCreated+=(_,_)=>ApplyChrome(menu.Handle,false);
        tray.Visible=true;
        pulse.Tick+=async(_,_)=>await Safe(Poll);
        updates.Tick+=async(_,_)=>{updates.Stop();await Safe(Scan);};
        devices.DevicesChanged+=()=>Dispatch(()=>{if(ready)ScheduleHardware();});
        Shown+=async(_,_)=>{
            SetWindowChrome();
            if(background)Hide();else _=EnsureStartupVisible();
            try{await Initialize();}catch(Exception e){
                MessageBox.Show("Could not load the interface. Check Microsoft Edge WebView2 Runtime.\n"+e.Message,"Retracement");
                await Quit();
            }
        };
        Resize+=(_,_)=>OnWindowSize();
        VisibleChanged+=(_,_)=>{if(!Visible)hint?.Dismiss(true);RefreshEdge();MemoryTarget();};
        Deactivate+=(_,_)=>hint?.Dismiss(true);
        LocationChanged+=(_,_)=>{hint?.Dismiss(true);if(edge?.Visible==true)edge.MoveWith(this);};
        SizeChanged+=(_,_)=>hint?.Dismiss(true);
        FormClosing+=(_,e)=>{
            if(quitting)return;
            e.Cancel=true;
            if(config.CloseToTray && e.CloseReason==CloseReason.UserClosing)ToTray();
            else Dispatch(()=>_=Quit());
        };
        FormClosed+=(_,_)=>{
            ++motionId;edge?.Dispose();edge=null;
            updateLifetime.Cancel();updateLifetime.Dispose();
            hint?.Dispose();hint=null;desktopCard?.Dispose();desktopCard=null;
            pulse.Dispose();updates.Dispose();watch?.Dispose();devices.Dispose();
            if(registered)UnregisterHotKey(Handle,71);
            tray.Visible=false;tray.Dispose();(menu.Renderer as TrayRenderer)?.Dispose();menu.Dispose();
            normal.Dispose();smallIcon.Dispose();
        };
    }
    // DWMWA_WINDOW_CORNER_PREFERENCE and DWMWA_BORDER_COLOR, Windows SDK 26100.
    // DWMWA_COLOR_NONE suppresses only this window's system border.
    int borderResult;
    WindowEdge? edge;
    Color frameLeft=Color.FromArgb(13,12,20),frameRight=Color.FromArgb(5,4,20);
    void SetWindowChrome(){
        borderResult=ApplyChrome(Handle,true);
        RefreshEdge();
    }
    void RefreshEdge(){
        if(quitting||!IsHandleCreated||DesignMode)return;
        if(inMove)return;
        if(expanded){Region=null;edge?.ResetEdge();return;}
        if(!Visible||WindowState==FormWindowState.Minimized||Width<100||Height<100){edge?.Hide();return;}
        int radius=Math.Clamp((int)Math.Round(16d*Width/MenuWidth),4,Math.Min(Width,Height)/3);
        edge??=new WindowEdge();
        if(!edge.Fit(this,radius,frameLeft,frameRight)){
            edge.ResetEdge();Region=null;ApplyChrome(Handle,false);
        }
    }
    static int ApplyChrome(IntPtr hwnd,bool expanded){
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))return 0;
        int radius=expanded?1:2,none=unchecked((int)0xfffffffe);
        DwmSetWindowAttribute(hwnd,33,ref radius,4);
        return DwmSetWindowAttribute(hwnd,34,ref none,4);
    }
    internal bool Relaunch;
    internal void Dispatch(Action a){
        if(!IsDisposed&&IsHandleCreated&&!quitting)try{BeginInvoke(a);}catch(InvalidOperationException){}
    }
    bool BackgroundView=>!Visible||WindowState==FormWindowState.Minimized;
    void MemoryTarget(){
        if(core==null||quitting)return;
        bool low=BackgroundView;
        try{core.MemoryUsageTargetLevel=low?CoreWebView2MemoryUsageTargetLevel.Low:CoreWebView2MemoryUsageTargetLevel.Normal;}
        catch(NotImplementedException){ }
        pulse.Interval=low?1100:500;
    }
    void RequestTrayType(){
        if(menu.Renderer is TrayRenderer renderer)Send("trayType",renderer.Request(menu.DeviceDpi));
    }
    void BuildMenu(){
        menu.SuspendLayout();
        while(menu.Items.Count>0)menu.Items[0].Dispose();
        int Px(int units)=>(int)Math.Round(units*menu.DeviceDpi/96d);
        menu.Padding=new Padding(0,Px(6),0,Px(6));
        void Item(int label,Action a,bool enabled=true){
            var i=menu.Items.Add(TrayRenderer.Labels[label],null,(_,_)=>a());i.Enabled=enabled;i.AutoSize=false;i.Size=new(Px(180),Px(33));i.Margin=Padding.Empty;i.Padding=Padding.Empty;
        }
        Item(0,Raise);
        Item(1,()=>_=Safe(Save),recorder!=null && !busy);
        if(recorder!=null)Item(2,()=>{Raise();Send("askStop");},!busy);
        Item(3,()=>_=Safe(()=>{Folder();return Task.CompletedTask;}));
        menu.Items.Add(new ToolStripSeparator());
        Item(4,()=>{Raise();Send("navigate","settings");});
        Item(5,()=>_=Quit(true),!busy && export==null);
        Item(6,()=>_=Quit(),!busy&&export==null);
        menu.ResumeLayout(true);ApplyChrome(menu.Handle,false);
    }
    internal void Raise(){
        if(requestedExit)return;
        if(!Visible)Show();
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        if(Opacity<1||animating)Transition(Destination.Studio);
        Activate();BringToFront();
        if(ready){web.Focus();_=Safe(Scan);_=Safe(Poll);}
    }
    void ToTray(){
        if(expanded)Full(false);
        if(WindowState==FormWindowState.Minimized){Hide();return;}
        Transition(Destination.Tray);
    }
    async Task Quit(bool restart=false){
        if(quitting || requestedExit)return;
        if(export!=null||busy){
            Raise();Notice("Wait for the operation to finish or cancel the export.",true);return;
        }
        if(recorder!=null && MessageBox.Show("Stop capture and exit? Unsaved replay footage will be lost.","Retracement",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        requestedExit=true;pulse.Stop();updates.Stop();
        if(recorder!=null)await Stop();
        if(restart) Relaunch=true;
        quitting=true;Close();
    }
    const int MenuWidth=800,MenuHeight=638;
    void FitMenu(){
        var area=Screen.FromControl(this).WorkingArea;
        double scale=Math.Min(DeviceDpi/96.0,Math.Min((area.Width-12.0)/MenuWidth,(area.Height-12.0)/MenuHeight));
        MinimumSize=Size.Empty;MaximumSize=Size.Empty;
        ClientSize=new((int)Math.Round(MenuWidth*scale),(int)Math.Round(MenuHeight*scale));
        if(web.CoreWebView2!=null)web.ZoomFactor=scale*96/DeviceDpi;
#if !QA
        MinimumSize=MaximumSize=Size;
#endif
    }
    void Full(bool on){
        if(expanded==on)return;
        expanded=on;
        if(on){
            previous=WindowState;before=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
            priorDpi=DeviceDpi;priorWorkArea=Screen.FromControl(this).WorkingArea;priorZoom=web.ZoomFactor;
            var target=Screen.FromControl(this).Bounds;
            hint?.Dismiss(true);
#if QA
            if(ShowWithoutActivation)target.Location=before.Location;
#endif
            MinimumSize=Size.Empty;MaximumSize=Size.Empty;web.ZoomFactor=1;
            WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;Bounds=target;
        }else{
            Bounds=before;
            if(priorDpi!=DeviceDpi||priorWorkArea!=Screen.FromControl(this).WorkingArea)FitMenu();
            else{
                web.ZoomFactor=priorZoom;
#if !QA
                MinimumSize=MaximumSize=Size;
#endif
            }
            WindowState=previous;
        }
        SetWindowChrome();Send("full",expanded);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        if(expanded&&keyData==Keys.Escape){
            if(((long)msg.LParam&0x40000000)==0)Dispatch(()=>Full(false));
            return true;
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x231&&!expanded&&edge?.Visible==true){
            inMove=true;
            // Keep the same antialiased edge and region for the entire drag.
        }
        // WM_MOVING supplies a proposed screen rectangle before the shell moves us.
        if(m.Msg==0x216&&m.LParam!=IntPtr.Zero&&inMove&&edge?.Visible==true&&SystemInformation.DragFullWindows){
            var origin=Marshal.PtrToStructure<Point>(m.LParam);
            if(edge.MovePair(this,origin)){m.Result=new IntPtr(1);return;}
        }
        if(m.Msg==0x232&&inMove){inMove=false;RefreshEdge();}
        if(m.Msg==0x112&&((long)m.WParam&0xfff0)==0xF120&&animating&&destination==Destination.Taskbar){
            Transition(Destination.Studio);return;
        }
        if(m.Msg==0x112&&((long)m.WParam&0xfff0)==0xF020&&Visible&&ready&&!quitting&&WindowState==FormWindowState.Normal){
            Transition(Destination.Taskbar);return;
        }
        if(m.Msg==0xA3 && m.WParam==2 || m.Msg==0x112 && ((long)m.WParam&0xfff0)==0xF030)return;
        if(m.Msg==0x312 && m.WParam==71){if(ready&&!requestedExit)Dispatch(()=>_=Safe(Save));return;}
        base.WndProc(ref m);
    }
    bool Bind(Settings s)=> RegisterHotKey(Handle,71,s.HotkeyModifiers|0x4000,s.HotkeyVk);
}

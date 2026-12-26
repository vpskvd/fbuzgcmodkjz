using System.Diagnostics;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
namespace Retracement;
internal sealed partial class Shell
{
    async Task Initialize(){
        var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Store.Home,"WebView"),new CoreWebView2EnvironmentOptions{AdditionalBrowserArguments="--disable-lcd-text",Language="en-US"});
        await web.EnsureCoreWebView2Async(env);
        core=web.CoreWebView2;FitMenu();
        core.Settings.AreDevToolsEnabled=false;
        core.Settings.AreDefaultContextMenusEnabled=false;
        core.Settings.AreBrowserAcceleratorKeysEnabled=false;
        core.Settings.IsStatusBarEnabled=false;
        core.Settings.IsNonClientRegionSupportEnabled=true;
        core.Settings.IsZoomControlEnabled=false;
        core.Settings.AreHostObjectsAllowed=false;

        web.KeyDown+=(_,e)=>{
            if(e.KeyCode!=Keys.Escape||!expanded)return;
            e.Handled=true;
            Dispatch(()=>Full(false));
        };
        core.NavigationStarting+=(_,e)=>{e.Cancel=e.Uri!=Ui;};
        core.NewWindowRequested+=(_,e)=>e.Handled=true;
        core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
        core.DownloadStarting+=(_,e)=>e.Cancel=true;
        core.WebMessageReceived+=async(_,e)=>{
            if(e.Source!=Ui||requestedExit)return;
            await Safe(async()=>{
                using var msg=JsonDocument.Parse(e.WebMessageAsJson);
                await MessageFromPage(msg.RootElement.Clone());
            });
        };
        core.ProcessFailed+=(_,e)=>{if(e.ProcessFailedKind==CoreWebView2ProcessFailedKind.RenderProcessExited){ready=false;trimStrip.Clear();core.Reload();}};
        registered=Bind(config);
        core.Navigate(Ui);
    }
    void Send(string type,object? data=null){
        if(ready&&!quitting&&core!=null&&!IsDisposed && (!BackgroundView || type!="state"))
            core.PostWebMessageAsJson(JsonSerializer.Serialize(new{type,data},Store.Json));
    }
    void Notice(string text,bool error=false,bool saved=false){
        bool desktop=!Visible||WindowState==FormWindowState.Minimized||!ContainsFocus;
#if QA
        if(Visible&&ShowWithoutActivation)desktop=false;
#endif
        Send("notice",new{text,error,saved,desktop,show=config.Notify||error});
    }
    async Task Safe(Func<Task> action){
        try{await action();}
        catch(OperationCanceledException){Notice("Operation canceled.");}
        catch(Exception ex){
            Logger.Error("command",ex);
            Notice(ex is UnauthorizedAccessException?"Windows denied access to the file or folder.":ex.Message,true);
        }
    }
    void Snapshot()=>Send("profile",new{config,registered,startup=StartupManager.IsEnabled(),running=recorder!=null,stars,version=typeof(Program).Assembly.GetName().Version!.ToString(3)});
    int hardwareVersion;
    async void ScheduleHardware(){
        int v=++hardwareVersion;await Task.Delay(350);
        if(v==hardwareVersion&&!quitting)await Safe(Hardware);
    }
    async Task Hardware(){
        var info=await Task.Run(()=>new{monitors=ReplayEngine.EnumerateMonitors().Select(x=>x.Name).ToArray(),
           mics=ReplayEngine.EnumerateMicrophones(),dxgi=ReplayEngine.DxgiDuplicationSupported(),
           perApp=RecorderEngine.SupportsSelectedAppAudio});
        Send("hardware",info);
    }
    void Map(){
        watch?.Dispose();watch=null;

        string root=config.SaveDestination;
        if(!Directory.Exists(root))return;

        try{
            watch=new(root){IncludeSubdirectories=true,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite};
            void Change(object s,FileSystemEventArgs e){
                if(e.FullPath.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase)||e is RenamedEventArgs||Directory.Exists(e.FullPath))
                    Dispatch(()=>{updates.Stop();updates.Start();});
            }
            watch.Created+=Change;watch.Deleted+=Change;watch.Renamed+=Change;watch.Changed+=Change;
            watch.Error+=(_,_)=>Dispatch(()=>updates.Start());
            watch.EnableRaisingEvents=true;
        }catch(Exception ex){Logger.Warn(ex.Message);Notice("Automatic refresh is unavailable. Use Refresh in the library.",true);}
    }
    async Task Scan(){
        int n=++scanVersion;
        if(BackgroundView)return;
        string root=config.SaveDestination;
        var rules=config.SpecificWindows;
        var result=await Task.Run(()=>{
            var clips=Library.Scan(root);
            var titles=clips.Select(c=>c.Game).Distinct().Select(folder=>new{folder,title=GameDetector.DisplayName(folder,rules)}).ToArray();
            return (clips,free:Library.Free(root),titles);
        });
        if(n!=scanVersion || root!=config.SaveDestination || quitting || BackgroundView)return;
        index=result.clips.ToDictionary(x=>x.Id);
        Send("library",new{result.clips,result.free,result.titles});
    }
    async Task Meta(Clip clip){
        await metadata.WaitAsync();
        try{
            if(quitting||BackgroundView)return;
            if(!index.ContainsKey(clip.Id)){Send("meta",new{id=clip.Id,missing=true});return;}
            var data=await Task.Run(()=>Library.Metadata(clip));
            Send("meta",data);
        }catch{Send("meta",new{id=clip.Id,error=true});}
        finally{metadata.Release();}
    }
    void Folder(){
        if(!Directory.Exists(config.SaveDestination)){Directory.CreateDirectory(config.SaveDestination);Map();}
        Process.Start(new ProcessStartInfo(config.SaveDestination){UseShellExecute=true});
    }
    static void Reveal(string path)=>Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"/select,\""+path+"\""){UseShellExecute=false});
    string? chosen;
    async Task MessageFromPage(JsonElement m){
        string op=m.GetProperty("op").GetString()!;
#if QA
        if(Comparing && op is "apply" or "start" or "tray" or "export" or "delete" or "save"){
            Notice("Layout preview only. Capture and saving are disabled.");return;
        }
#endif
        string Str(string key)=>m.GetProperty(key).GetString()!;
        Clip Current()=>index.TryGetValue(Str("id"),out var c)?c:throw new IOException("Clip unavailable. Refresh the library.");
        switch(op){
            case "trimHide":trimStrip.Clear();break;
            case "trimShow":trimStrip.LayoutStrip(m,web);break;
            case "trimSync":trimStrip.Sync(m);break;
            case "ready":
                ready=true;MemoryTarget();Snapshot();Map();
                if(Visible&&Opacity<1&&!animating)Transition(Destination.Studio);
                if(!registered)Notice("Shortcut in use. Choose another in Application.",true);
                if(Store.Warning!=null)Notice(Store.Warning,true);
                _=Safe(Hardware);
                if(startReplayOnReady){
                    startReplayOnReady=false;
                    // A recovered default profile could target a different display.
                    if(Store.Warning==null)await Safe(Start);
                    else Notice("Automatic capture skipped. Check your saved settings.",true);
                }
                await Scan();await Poll();break;
            case "theme":int n=m.GetProperty("dark").GetBoolean()?1:0;DwmSetWindowAttribute(Handle,20,ref n,4);
                var frame=m.GetProperty("frame").Deserialize<string[]>()!;
                frameLeft=ColorTranslator.FromHtml(frame[0]);frameRight=ColorTranslator.FromHtml(frame[1]);
                BackColor=web.DefaultBackgroundColor=frameRight;
                SetWindowChrome();
                if(menu.Renderer is TrayRenderer renderer)renderer.Colors(m.GetProperty("colors").Deserialize<string[]>()!);
                RequestTrayType();
                break;
            case "trayType":
                if(menu.Renderer is TrayRenderer cache){
                    cache.Install(Str("png"),m.GetProperty("dpi").GetInt32(),m.GetProperty("revision").GetInt32());
                    if(menu.Visible)menu.Invalidate(true);
                }
                break;
            case "rowHint":
                if(Visible&&!expanded&&WindowState!=FormWindowState.Minimized){
                    hint??=new RowHint();
                    hint.Present(this,web,Str("png"),Str("title"),m.GetProperty("y").GetDouble(),
                        m.GetProperty("scale").GetDouble(),m.GetProperty("still").GetBoolean());
                }
                break;
            case "desktopNotice":
                desktopCard??=new RowHint();
                desktopCard.Present(this,web,Str("png"),"",0,m.GetProperty("scale").GetDouble(),m.GetProperty("still").GetBoolean(),true,m.GetProperty("glass").GetBoolean());
                break;
            case "hideHint":hint?.Dismiss();break;
            case "checkUpdate":await CheckUpdate();break;
            case "update":await DownloadUpdate(Str("version"),Str("capture"));break;
            case "cancelUpdate":if(download!=null){cancelByUser=true;download.Cancel();}break;
            case "hardware":await Hardware();break;
            case "apps":Send("apps",await Task.Run(GameDetector.EnumerateAudioApps));break;
            case "browse":
                using(var dialog=new FolderBrowserDialog{Description="Choose a clip folder for Retracement",UseDescriptionForTitle=true,InitialDirectory=config.SaveDestination}){
                    if(dialog.ShowDialog(this)==DialogResult.OK){chosen=dialog.SelectedPath;Send("folder",chosen);}
                }break;
            case "min":Transition(Destination.Taskbar);break;
            case "close":Dispatch(Close);break;
            case "appearance":
                var changes=m.GetProperty("config");
                var prefs=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(config,Store.Json),Store.Json)!;
                prefs.Theme=changes.GetProperty("theme").GetString()!;
                prefs.Notify=changes.GetProperty("notify").GetBoolean();
                prefs.CloseToTray=changes.GetProperty("closeToTray").GetBoolean();
                prefs.DebugLogging=changes.GetProperty("debugLogging").GetBoolean();
                prefs.Validate();
                Store.Write("settings",prefs);
                config=prefs;Logger.Enabled=config.DebugLogging;Snapshot();Send("applied");
                break;
            case "apply":
                var next=m.GetProperty("config").Deserialize<Settings>(Store.Json)!;
                if(next.SaveDestination!=chosen && next.SaveDestination!=config.SaveDestination && next.SaveDestination!=Store.DefaultLibrary)
                    throw new InvalidDataException("Choose a folder in File Explorer.");
                await Apply(next,m.GetProperty("startup").GetBoolean(),m.TryGetProperty("silent",out var quiet)&&quiet.GetBoolean(),
                    Visible&&!expanded&&m.TryGetProperty("reset",out var reset)&&reset.GetBoolean());
                if(Visible && !expanded && m.TryGetProperty("start",out var launch) && launch.GetBoolean())await Start();
                break;
            case "start":if(Visible&&!expanded)await Start();break;
            case "save":await Save();break;
            case "stop":await Stop();break;
            case "scan":Map();await Scan();Notice("Library updated.");break;
            case "meta":
                if(index.TryGetValue(Str("id"),out var c))await Meta(c);
                else Send("meta",new{id=Str("id"),missing=true});
                break;
            case "folder":Folder();break;
            case "reveal":var clip=Current();Library.Verify(clip);Reveal(clip.Path);break;
            case "star":
                var id=Current().Id;var copy=new HashSet<string>(stars);
                if(!copy.Add(id))copy.Remove(id);Store.Write("favorites",copy);stars=copy;Send("stars",stars);break;
            case "delete":
                if(export!=null||busy)throw new IOException("Wait for the current operation to finish.");
                var item=Current();
                Busy("Moving clip to the Recycle Bin");
                try{
                    await Task.Run(()=>Library.Recycle(item));
                    Send("deleted",item.Id);await Scan();Notice("Clip moved to the Recycle Bin.");
                }finally{Busy();}
                break;
            case "full":Full(!expanded);break;
            case "exitFull":Full(false);break;
            case "export":await ExportClip(Current(),m);break;
            case "cancel":export?.Cancel();break;
            case "tray":ToTray();break;
            case "exit":await Quit();break;
        }
    }
}

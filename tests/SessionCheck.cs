using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Windows.Media.Editing;
using Windows.Storage;
namespace Retracement;
internal sealed partial class Shell
{
    internal async Task RecordSession(){
        Process? pattern=null;
        async Task Until(Func<bool> ok,string name){
            for(int i=0;i<100&&!ok();i++)await Task.Delay(100);
            if(!ok())throw new Exception(name+" timeout, state="+lastState);
            Checks.Log("PASS "+name);
        }
        try{
            await Until(()=>ready&&lastState=="stopped","Page ready");
            string tester=Path.Combine(AppContext.BaseDirectory,"RetracementPattern.exe");
            var s=new Settings{HotkeyVk=122,CaptureTarget="SpecificWindows",ReplayDurationSeconds=5,
               RecordSystemAudio=true,SystemAudioMode="SelectedApps",SystemAudioApps=["retracementpattern.exe"],
               RecordMicrophone=false,SpecificWindows=[new("Test drive","RetracementPattern.exe","Retracement QA")],Notify=false};
            await Apply(s,StartupManager.IsEnabled());
            await Task.Delay(700);
            await core!.ExecuteScriptAsync("go('home');$('[data-do=start]').click()");
            await Task.Delay(800);
            Checks.Log(await core.ExecuteScriptAsync("document.querySelector('#sessionState').textContent"));
            await Until(()=>lastState=="waiting for game","armed idle");
            pattern=Process.Start(new ProcessStartInfo(tester){UseShellExecute=false,ArgumentList={"--check",Checks.Root,"--source"}})!;
            Checks.PatternPid=(uint)pattern.Id;
            bool fixture=Environment.GetCommandLineArgs().Contains("--fixture");
            if(fixture){
                await Until(()=>{pattern.Refresh();return pattern.MainWindowHandle!=IntPtr.Zero;},"test window handle");
                Checks.Log("FIXTURE own window supplied to focus provider. Real foreground transition excluded.");
                Checks.SourceWindow=pattern.MainWindowHandle;
            }
            bool observedTarget=false;
            var detector=new GameDetector(s.SpecificWindows);
            await Until(()=>{
                if(!observedTarget && detector.Foreground() is { } test && test.ProcessId==Checks.PatternPid){observedTarget=true;Checks.Log("PASS test window matches game rule");}
                if(pattern.HasExited)throw new InvalidOperationException("Pattern exited: "+pattern.ExitCode);
                return lastState=="recording"&&recorder!.ReadStats().Frames>50;
            },"window rule + capture (requires test window in foreground)");
            await Task.Delay(700);
            Checks.Log("active "+recorder!.ReadStats());
            using(var f=File.Create(Path.Combine(Checks.Root,"active.png")))await core!.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
            await core.ExecuteScriptAsync("change('theme','light');change('notify',true);change('replayDurationSeconds',18)");
            await Until(()=>config.Theme=="light"&&Store.Read<Settings>("settings").Theme=="light","theme persists during capture");
            if(config.ReplayDurationSeconds!=5||recorder.ReadStats().Frames<=50)throw new Exception("Active replay changed");
            Checks.Log("PASS capture duration deferred without buffer restart");
            var prior=recorder;
            await core.ExecuteScriptAsync("document.querySelector('.commitKey').click()");
            await Until(()=>!busy&&recorder!=null&&recorder!=prior&&config.ReplayDurationSeconds==18,"Save starts a fresh recorder");
            await Until(()=>lastState=="recording"&&recorder!.ReadStats().Frames>30,"new replay buffer receives frames");
            ToTray();
            using var self=Process.GetCurrentProcess();
            var stamp=self.TotalProcessorTime;
            var wall=Stopwatch.StartNew();
            await Task.Delay(4000);
            self.Refresh();
            Checks.Log($"Tray host CPU {(self.TotalProcessorTime-stamp).TotalMilliseconds/wall.ElapsedMilliseconds/Environment.ProcessorCount*100:F2}% total, WS {self.WorkingSet64/1048576} MiB + webviews, wall {wall.ElapsedMilliseconds} ms");
            Checks.Log("tray "+recorder.ReadStats());
            BuildMenu();
            menu.Items[1].PerformClick();
            await Until(()=>!busy&&lastFile!=null&&File.Exists(lastFile),"tray MP4");
            await Until(()=>desktopCard?.Visible==true,"desktop notification shown");
            if(await core.ExecuteScriptAsync("$('#toast').textContent.includes('Replay saved.')")=="true")throw new Exception("Duplicate notification");
            var sample=await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(lastFile!));
            Checks.Log($"video {sample.OriginalDuration.TotalSeconds} s, audio tracks {sample.EmbeddedAudioTracks.Count}, category {Path.GetFileName(Path.GetDirectoryName(lastFile))}");
            Checks.SourceWindow=IntPtr.Zero;Raise();await Task.Delay(800);
            await Until(()=>lastState=="recording","capture continues without focus");
            var saved=lastFile;
            await Task.Delay(400);
            var msg=Message.Create(Handle,0x312,(IntPtr)71,IntPtr.Zero);
            WndProc(ref msg);
            await Until(()=>saved!=lastFile&&!busy,"WM_HOTKEY dispatch");
            await core.ExecuteScriptAsync("stopBox();$('[data-do=accept]').click()");
            await Until(()=>recorder==null&&!busy,"stop and release");
            await Until(()=>Store.Read<Settings>("settings").ReplayDurationSeconds==18,"saved duration retained after stopping");
            if(sample.EmbeddedAudioTracks.Count==0)throw new Exception("no AAC track");
            Checks.Log("SESSION DONE");
        }catch(Exception e){Checks.Log("SESSION FAIL "+e);Environment.ExitCode=1;}
        finally{
            if(pattern!=null){if(!pattern.HasExited)pattern.CloseMainWindow();pattern.Dispose();}
            while(busy)await Task.Delay(100);
            if(recorder!=null)await Stop();
            await Quit();
        }
    }
}

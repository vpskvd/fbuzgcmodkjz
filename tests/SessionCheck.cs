using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Windows.Media.Editing;
using Windows.Storage;
namespace Retracement;
internal static partial class Checks
{
    internal static Settings SessionSettings()=>new Settings{HotkeyVk=122,CaptureTarget="SpecificWindows",ReplayDurationSeconds=5,
               RecordSystemAudio=true,SystemAudioMode="SelectedApps",SystemAudioApps=["retracementpattern.exe"],
               RecordMicrophone=false,SpecificWindows=[new("Test drive","RetracementPattern.exe","Retracement QA")],Notify=false};
}
internal sealed partial class Shell
{
    internal async Task RecordSession(bool signIn){
        Process? pattern=null;
        async Task Until(Func<bool> ok,string name){
            for(int i=0;i<100&&!ok();i++)await Task.Delay(100);
            if(!ok())throw new Exception(name+" timeout, state="+lastState);
            Checks.Log("PASS "+name);
        }
        try{
            string tester=Path.Combine(AppContext.BaseDirectory,"RetracementPattern.exe");
            var s=Checks.SessionSettings();
            if(signIn){
                await Until(()=>ready&&!Visible&&recorder!=null&&lastState=="waiting for game","sign-in armed from saved profile while hidden");
                var started=recorder;
                Raise();
                await Until(()=>Visible&&!animating,"open sign-in session");
                if(recorder!=started)throw new Exception("Sign-in restarted capture");
            }else{
                await Until(()=>ready&&lastState=="stopped","Page ready");
                await Apply(s,StartupManager.IsEnabled());
                await Task.Delay(700);
                await core!.ExecuteScriptAsync("go('home');$('[data-do=start]').click()");
            }
            await Task.Delay(800);
            Checks.Log(await core!.ExecuteScriptAsync("document.querySelector('#sessionState').textContent"));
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
            var live=recorder;
            var frameCount=live.ReadStats().Frames;
            await core.ExecuteScriptAsync("change('micSuppression',90);document.querySelector('.commitKey').click()");
            await Until(()=>!busy&&config.MicSuppression==90,"live suppression setting");
            if(recorder!=live||live.ReadStats().Frames<frameCount)throw new Exception("Live adjustment reset the buffer");
            await core.ExecuteScriptAsync("change('theme','light');change('notify',true);change('replayDurationSeconds',18)");
            await Until(()=>config.Theme=="light"&&Store.Read<Settings>("settings").Theme=="light","theme persists during capture");
            if(config.ReplayDurationSeconds!=5||recorder.ReadStats().Frames<=50)throw new Exception("Active replay changed");
            Checks.Log("PASS capture duration deferred without buffer restart");
            var prior=recorder;
            await core.ExecuteScriptAsync("document.querySelector('.commitKey').click()");
            await Until(()=>!busy&&recorder!=null&&recorder!=prior&&config.ReplayDurationSeconds==18,"Save starts a fresh recorder");
            await Until(()=>lastState=="recording"&&recorder!.ReadStats().Frames>30,"new replay buffer receives frames");
            await core.ExecuteScriptAsync("window.reminders=0;window.originalNotice=desktopNotice;desktopNotice=d=>{if(d.text.startsWith('Capture is on.'))reminders++;originalNotice(d)}");
            ToTray();
            await Until(()=>!Visible&&desktopCard?.Visible==true,"first tray reminder");
            desktopCard!.Dismiss(true);
            Raise();
            await Until(()=>Visible&&!animating,"restore while capturing");
            ToTray();
            await Until(()=>!Visible&&!animating,"second tray hide");
            await Task.Delay(300);
            if(await core.ExecuteScriptAsync("reminders")!="1"||desktopCard.Visible)throw new Exception("Repeated or missing tray reminder");
            Checks.Log("PASS one capture reminder across two tray hides");
            using var self=Process.GetCurrentProcess();
            var stamp=self.TotalProcessorTime;
            var wall=Stopwatch.StartNew();
            await Task.Delay(4000);
            Checks.Log("Tray WebView memory target="+core.MemoryUsageTargetLevel);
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
            if(recorder!.ReadStats().Ms>=1000)throw new Exception("Previous replay still buffered");
            await Until(()=>recorder.ReadStats().Ms>=1500,"new replay accumulates after save");
            pattern.Kill();
            await Until(()=>pattern.HasExited&&!busy&&lastState=="replay ready","retained after test process termination");
            string blocked=Path.Combine(Checks.Root,"blocked");
            File.WriteAllText(blocked,"file");
            if(recorder!.SaveReplay("",blocked).Success||!recorder.TryGetBufferStats(out _,out var ms)||ms<500)
                throw new Exception("Lost replay on failed save");
            Checks.Log($"PASS retained {ms} ms after failed save");
            await core.ExecuteScriptAsync("change('reserveGb',1);document.querySelector('.commitKey').click()");
            await Until(()=>!busy&&config.ReserveGb==1&&lastState=="replay ready","retained after changing disk reserve");
            saved=lastFile;
            await Task.Delay(1100);
            if(await core.ExecuteScriptAsync("document.querySelector('[data-do=save]').disabled")!="false")throw new Exception("Save disabled");
            WndProc(ref msg);
            await Until(()=>saved!=lastFile&&!busy&&lastState=="waiting for game","save after crash and release");
            var final=await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(lastFile!));
            if(final.EmbeddedAudioTracks.Count==0||final.OriginalDuration.TotalMilliseconds<ms-500||
                !string.Equals(Path.GetFileName(Path.GetDirectoryName(lastFile)),"test drive",StringComparison.OrdinalIgnoreCase))
                throw new Exception("Invalid retained MP4: "+lastFile);
            Checks.Log($"PASS recovered {final.OriginalDuration.TotalSeconds}s with audio");
            await core.ExecuteScriptAsync("stopBox();$('[data-do=accept]').click()");
            await Until(()=>recorder==null&&!busy,"stop and release");
            await Until(()=>Store.Read<Settings>("settings").ReplayDurationSeconds==18,"saved duration retained after stopping");
            if(sample.EmbeddedAudioTracks.Count==0)throw new Exception("no AAC track");
            var original=Library.Scan(config.SaveDestination).Single(c=>c.Path==saved);
            await core.ExecuteScriptAsync($"go('library');clipOptions('{original.Id}',100,100);document.querySelector('[data-do=\"compress:{original.Id}\"]').click()");
            await Until(()=>export==null&&lastFile!=null&&lastFile.Contains("_compressed"),"Compress from clip menu");
            var copy=lastFile;
            Library.Verify(original);
            Checks.Log("Compression "+original.Bytes+" -> "+(copy==null?"already small":new FileInfo(copy).Length.ToString()));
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

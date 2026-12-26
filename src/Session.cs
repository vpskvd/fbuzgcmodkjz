using System.Text.Json;
namespace Retracement;

internal sealed partial class Shell
{
    void Busy(string? message=null){busy=message!=null;Send("busy",message);}
    async Task Apply(Settings next,bool startup,bool silent=false,bool reset=false){
        if(busy||(recorder!=null&&!reset)||export!=null)throw new IOException("Wait for the current operation to finish.");
        var previous=recorder;
        next.Validate();
        bool old=StartupManager.IsEnabled();
        // A queued double-click can reach the host after the first commit.
        if(old==startup&&JsonSerializer.Serialize(config,Store.Json)==JsonSerializer.Serialize(next,Store.Json)){
            Send("applied");return;
        }
        // Change microphone processing without destroying the replay buffer.
        var live=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(config,Store.Json),Store.Json)!;
        live.MicSuppression=next.MicSuppression;
        live.SaveDestination=next.SaveDestination;live.ReserveGb=next.ReserveGb;
        live.HotkeyVk=next.HotkeyVk;live.HotkeyModifiers=next.HotkeyModifiers;
        live.Theme=next.Theme;live.Notify=next.Notify;live.CloseToTray=next.CloseToTray;live.DebugLogging=next.DebugLogging;
        bool restart=previous!=null && JsonSerializer.Serialize(live,Store.Json)!=JsonSerializer.Serialize(next,Store.Json);
        bool adjust=previous!=null && !restart && next.MicSuppression!=config.MicSuppression;
        bool swap=!registered||next.HotkeyVk!=config.HotkeyVk||next.HotkeyModifiers!=config.HotkeyModifiers;
        Busy("Applying settings");
        try{
            bool changedFolder=next.SaveDestination!=config.SaveDestination;
            bool changedRules=!next.SpecificWindows.SequenceEqual(config.SpecificWindows);
            if(changedFolder){
                Directory.CreateDirectory(next.SaveDestination);
                using var probe=new FileStream(Path.Combine(next.SaveDestination,".retracement-"+Guid.NewGuid()),FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);
            }
            if(restart){
                next.CheckHardware();
                Library.Space(next,0);
            }
            if(swap){
                if(registered)UnregisterHotKey(Handle,71);
                registered=Bind(next);
                if(!registered){
                    registered=Bind(config);
                    throw new IOException("Shortcut in use or reserved by Windows. Choose another.");
                }
            }
            try{
                if(old!=startup)StartupManager.SetEnabled(startup);
                if(adjust)previous!.UpdateSuppression(next.MicSuppression);
                Store.Write("settings",next);
            }catch{
                if(adjust)previous!.UpdateSuppression(config.MicSuppression);
                if(swap){UnregisterHotKey(Handle,71);registered=Bind(config);}
                if(old!=StartupManager.IsEnabled())StartupManager.SetEnabled(old);
                throw;
            }
            config=next;chosen=null;Logger.Enabled=config.DebugLogging;Snapshot();
            Send("applied");
            if(changedFolder)Map();
            if(restart){
                pulse.Stop();recorder=null;audioWarning=null;lastState="";
                try{
                    await Task.Run(previous!.Dispose);
                    await Connect();
                }catch(Exception ex){
                    Notice("Settings saved. Capture stopped. "+ex.Message,true);
                }
            }
            if(!silent && (previous==null||recorder!=null))
                Notice(!restart?"Settings saved.":"Settings saved. Replay buffer restarted.");
            if(changedFolder||changedRules)await Scan();
        }finally{Busy();if(previous!=null)await Poll();}
    }
    async Task Start(){
        if(busy||recorder!=null)return;
        Busy("Connecting to source");
        try{await Connect();}
        finally{audioWarning=null;lastState="";Busy();await Poll();}
    }
    async Task Connect(){
        tray.Text="Retracement · Connecting";
        recorder=await Task.Run(()=>{
            config.Validate();config.CheckHardware();
            Library.Space(config,0);
            var r=new RecorderEngine(config);
            try{
                if(!r.Start("")){var t=r.ReadStats();throw new IOException($"Could not start capture. Check the source and encoder. Stage {t.Stage}, code 0x{t.Hr:X8}.");}
                return r;
            }catch{r.Dispose();throw;}
        });
        pulse.Start();
    }
    async Task Stop(){
        if(busy||recorder==null)return;
        pulse.Stop();Busy("Stopping capture");
        var old=recorder;recorder=null;
        try{await Task.Run(old.Dispose);}
        finally{Busy();lastState="";await Poll();}
    }
    bool pollAgain;
    async Task Poll(){
        if(busy||quitting)return;
        // A stop or failed restart may have already disabled the timer when
        // an older sample returns. Do not lose the final stopped snapshot.
        if(polling){pollAgain=true;return;}
        polling=true;
        try{
            var r=recorder;
            var data=await Task.Run(()=>{
                if(r==null)return new{stats=new Telemetry(),state="stopped",game=""};
                r.TrackForegroundGame();
                var stats=r.ReadStats();
                var state=r.TargetState;
                if(state=="recording"&&!r.IsBufferHealthy())state="error";
                return new{stats,state,game=r.ActiveGameName};
            });
            if(recorder!=r||quitting||busy)return;
            if(data.state!=lastState){
                var label=data.state switch{
                    "stopped"=>"Capture off",
                    "recording"=>"Recording",
                    "paused"=>"Paused",
                    "waiting for game"=>"Waiting for game",
                    "replay ready"=>"Replay ready",
                    "restarting capture"=>"Reconnecting",
                    _=>"Capture error"
                };
                Text=tray.Text="Retracement · "+label;
                if(data.state=="replay ready")Notice("Replay ready. Save before the next game starts.");
                if(data.state=="error"||data.state=="capture unavailable")Notice("No frames received. Check the source and restart capture.",true);
                lastState=data.state;
            }
            string? fault=data.stats.MicHr!=0?"Microphone unavailable":data.stats.AudioHr!=0?"Application or device audio unavailable":null;
            if(fault!=audioWarning && fault!=null)Notice(fault,true);
            audioWarning=fault;
            Send("state",data);
        }finally{
            polling=false;
            if(pollAgain){pollAgain=false;Dispatch(()=>_=Safe(Poll));}
        }
    }
    async Task Save(){
        if(busy || Environment.TickCount64-savedAt<950)return;
        var r=recorder;
        if(r==null){Notice("Enable capture before saving.",true);return;}
        savedAt=Environment.TickCount64;
        Busy("Saving replay");
        try{await SaveBuffer();Notice("Replay saved.",false,true);}
        finally{Busy();await Poll();}
    }
    async Task SaveBuffer(){
            var r=recorder??throw new IOException("Capture has stopped.");
            var result=await Task.Run(()=>{
                Library.Space(config,r.ReadStats().Bytes+4*1024*1024);
                return r.SaveReplay("",config.SaveDestination);
            });
            if(!result.Success)throw new IOException(result.Outcome switch{
                SaveReplayOutcome.NoSegments=>"Wait a few seconds for the buffer to fill.",
                SaveReplayOutcome.LowMemory=>"Not enough memory to save.",
                SaveReplayOutcome.WriteBlocked=>"Cannot write to the clips folder.",
                SaveReplayOutcome.NotRecording=>"Capture has not started yet.",
                _=>"Could not create MP4. Check your disk and clips folder."
            });
            lastFile=result.Path;
            if(watch==null)Map();
            await Scan();
    }
    async Task ExportClip(Clip c,JsonElement m){
        if(export!=null||busy)throw new IOException("Wait for the current operation to finish.");
        Library.Verify(c);Library.Space(config,c.Bytes);
        var crop=m.GetProperty("crop").Deserialize<VideoCropRect?>(Store.Json);
        double start=m.GetProperty("start").GetDouble(),end=m.GetProperty("end").GetDouble();
        if(!(start>=0&&end-start>=.149))throw new IOException("Select at least 0.15 seconds.");
        var request=new VideoExportRequest(c.Path,VideoEditor.BuildOutputPath(Path.GetDirectoryName(c.Path)!,c.Path),start,end,crop);
        using var cts=export=new();
        Send("progress",0);
        try{
            var progress=new Progress<double>(p=>{if(export==cts)Send("progress",p);});
            await Task.Run(()=>VideoEditor.ExportAsync(request,progress,cts.Token));
            lastFile=request.OutputPath;
            await Scan();Send("exported");Notice("Copy saved.",false,true);
        }finally{export=null;Send("progress",null);}
    }
}

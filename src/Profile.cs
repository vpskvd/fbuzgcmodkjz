using System.Text.Json;
using System.Text.Json.Serialization;
namespace Retracement;

public record struct Telemetry(bool Active, long Frames, long Dropped, bool Error, long AudioFrames, long Heartbeat, long Bytes, long Ms, int Encoder, int Method, long AudioHr, long MicHr, int Stage, int Hr);

public sealed class Settings
{
    public string Microphone { get; set; } = "auto";
    public int ReplayDurationSeconds { get; set; } = 60;
    public int FrameRate { get; set; } = 60;
    public bool RecordSystemAudio { get; set; } = true;
    public string SystemAudioMode { get; set; } = "All";
    public List<string> SystemAudioApps { get; set; } = [];
    public bool RecordMicrophone { get; set; }
    public int MicSuppression { get; set; }
    public string QualityPreset { get; set; } = "Balanced";
    public string EncoderChoice { get; set; } = "Auto";
    public string CaptureMethod { get; set; } = "Auto";
    public string CaptureTarget { get; set; } = "Display";
    public List<GameRule> SpecificWindows { get; set; } = [];
    public int CaptureMonitorIndex { get; set; } = 0;
    public bool CaptureClientArea { get; set; } = true;
    public bool CaptureCursor { get; set; } = true;
    [JsonIgnore] public bool CaptureRoundedCorners => true;
    public bool CaptureSecondaryWindows { get; set; }
    public uint HotkeyModifiers { get; set; } = 6;
    public uint HotkeyVk { get; set; } = 119;
    public string SaveDestination { get; set; } = Store.DefaultLibrary;
    public string Theme { get; set; } = "dark";
    public bool DebugLogging { get; set; }
    public bool Notify { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public int ReserveGb { get; set; } = 2;
    public void Validate()
    {
        if(MicSuppression is <0 or >100 || ReplayDurationSeconds is <5 or >600 || FrameRate is not (30 or 60 or 120) ||
           QualityPreset is not ("Low" or "Balanced" or "High") || CaptureTarget is not ("Display" or "SpecificWindows") ||
           EncoderChoice is not ("Auto" or "Software" or "Hardware") || CaptureMethod is not ("Auto" or "Wgc" or "Dxgi") ||
           Theme is not ("dark" or "light" or "system") || ReserveGb is <0 or >1000 || CaptureMonitorIndex < 0 ||
           SystemAudioMode is not ("All" or "SelectedApps") || string.IsNullOrWhiteSpace(Microphone) ||
           !Path.IsPathFullyQualified(SaveDestination) || SaveDestination.StartsWith(@"\\") || Path.GetPathRoot(SaveDestination)==SaveDestination)
           throw new InvalidDataException("Check capture settings and the local folder.");
        if(HotkeyModifiers>15 || !(HotkeyVk is >=112 and <=135 || (HotkeyModifiers!=0 && HotkeyVk is >=48 and <=57 or >=65 and <=90)))
            throw new InvalidDataException("Choose F1–F24 or a letter or digit with a modifier.");
        if(SpecificWindows==null || SystemAudioApps==null) throw new InvalidDataException("Invalid source list.");
        static bool Exe(string s)=>RecorderEngine.IsAudioExecutable(s) && s.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && s.Length is >4 and <=240;
        if(SpecificWindows.Any(a=>a==null || string.IsNullOrWhiteSpace(a.Name) || a.Name.Length>80 || !Exe(a.Executable) || a.Keyword==null || a.Keyword.Length>200)
           || SpecificWindows.Select(a=>a.Executable+"|"+a.Keyword).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=SpecificWindows.Count)
            throw new InvalidDataException("Check game names, file names ending in .exe and duplicate rules.");
        if(SystemAudioApps.Any(a=>!Exe(a))) throw new InvalidDataException("For audio, use a file name ending in .exe without a path.");
        SystemAudioApps=SystemAudioApps.Select(a=>a.ToLowerInvariant()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if(RecordSystemAudio && SystemAudioMode=="SelectedApps" && (!RecorderEngine.SupportsSelectedAppAudio || SystemAudioApps.Count==0))
            throw new InvalidDataException("Requires Windows 20348+ and at least one audio app.");
    }
    public void CheckHardware()
    {
        if(RecordSystemAudio && CaptureTarget=="SpecificWindows" && !RecorderEngine.SupportsSelectedAppAudio)
            throw new IOException("Game audio requires Windows build 20348 or newer. Turn off game audio to record video only.");
        if(RecordSystemAudio && SystemAudioMode=="SelectedApps" && string.Join("|",SystemAudioApps).Length>8192)
            throw new IOException("Too many audio applications. Remove some entries and try again.");
        if(CaptureTarget=="Display"){
            if(ReplayEngine.EnumerateMonitors().Count<=CaptureMonitorIndex) throw new IOException("Display unavailable. Refresh the display list.");
            if(CaptureMethod=="Dxgi" && !ReplayEngine.DxgiDuplicationSupported()) throw new IOException("DXGI unavailable. Choose WGC.");
        }
        if(RecordMicrophone && !(Microphone=="auto" ? ReplayEngine.GetDefaultMicrophoneName().Length>0 : ReplayEngine.EnumerateMicrophones().Contains(Microphone.Trim(),StringComparer.OrdinalIgnoreCase)))
           throw new IOException("Microphone unavailable. Connect it or turn off microphone capture.");
    }
}

internal static class Store
{
    public static string Home {get;set;}=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Retracement");
    public static string DefaultLibrary {get;set;}=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"Retracement Clips");
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public static string? Warning;
    public static void ImportPrevious(string previous){
        // First-run import only. Never replace a current profile or relocate its media.
        if(File.Exists(Path.Combine(Home,"settings.json")))return;
        foreach(var name in new[]{"favorites.json","settings.json"}){
            var from=Path.Combine(previous,name);
            var to=Path.Combine(Home,name);
            if(!File.Exists(from)||File.Exists(to))continue;
            try{File.Copy(from,to,false);}
            catch(Exception e) when (e is IOException or UnauthorizedAccessException){
                Warning="Could not import "+name+" from the previous version.";
            }
        }
    }
    public static T Read<T>(string file) where T:new(){
        var path=Path.Combine(Home,file+".json");
        if(File.Exists(path))try{
            var value=JsonSerializer.Deserialize<T>(File.ReadAllText(path),Json)??throw new InvalidDataException();
            if(value is Settings cfg) cfg.Validate();
            return value;
        }catch{
            Warning="Could not read "+file+".json. Loaded defaults.";
            try{File.Copy(path,path+"."+DateTime.UtcNow.Ticks+".bak");}catch{ Warning+=" Backup unavailable."; }
        }
        return new();
    }
    public static void Write<T>(string name,T value){
        Directory.CreateDirectory(Home);
        var path=Path.Combine(Home,name+".json");
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                JsonSerializer.Serialize(file,value,Json);file.Flush(true);
            }
            File.Move(tmp,path,true);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}

internal static class Logger
{
    public static bool Enabled;
    static readonly object Gate=new();
    public static void Info(string s)=>Write(s);
    public static void Debug(string s)=>Write(s);
    public static void Warn(string s)=>Write(s);
    public static void Error(string s,Exception? e=null)=>Write(s+" "+e?.GetType().Name+" "+e?.HResult.ToString("X"));
    static void Write(string s){
        if(!Enabled)return;
        lock(Gate)try{
            var path=Path.Combine(Store.Home,"diagnostics.log");
            if(File.Exists(path)&&new FileInfo(path).Length>2_000_000)File.Move(path,path+".old",true);
            File.AppendAllText(path,$"{DateTime.Now:s} {s}\r\n");
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}

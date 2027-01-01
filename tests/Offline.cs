using System.Text.Json;
using Windows.Media.Editing;
using Windows.Storage;
using System.Security.Cryptography;

namespace Retracement;
// Consumes only artifacts under a test run directory. No display or audio stream is opened.
internal static class Offline
{
    static void Check(bool success,string label){
        if(!success)throw new InvalidOperationException(label);
        Checks.Log("PASS "+label);
    }
    static void Invalid(Action action,string label){
        try{action();}catch(IOException){Check(true,label);return;}catch(InvalidDataException){Check(true,label);return;}
        throw new Exception(label);
    }
    static async Task UpdateTests(){
        byte[] fixture="Local release metadata test"u8.ToArray();
        string hash=Convert.ToHexString(SHA256.HashData(fixture));
        string origin="https://github.com/"+ReleasePackage.Repository+"/releases/download/v1.3.1/";
        JsonElement Example(string? digest,string host,bool preview=false)=>JsonSerializer.SerializeToElement(new{
            draft=false,prerelease=preview,tag_name="v1.3.1",assets=new[]{new{
                name=ReleasePackage.FileName,size=fixture.Length,digest,browser_download_url=host+ReleasePackage.FileName
            }}
        });
        var current=new Version(1,3,0);
        var json=Example("sha256:"+hash,origin);
        Check(ReleasePackage.Parse(json,new Version(1,3,1))==null&&ReleasePackage.Parse(json,new Version(2,0,0))==null,"no reinstall or downgrade");
        Invalid(()=>ReleasePackage.Parse(Example(null,origin),current),"reject missing asset digest");
        Invalid(()=>ReleasePackage.Parse(Example("sha256:"+hash,origin,true),current),"reject prerelease");
        Invalid(()=>ReleasePackage.Parse(Example("sha256:"+hash,"https://invalid.example/"),current),"reject alternate asset host");
        var package=ReleasePackage.Parse(json,current)!;
        using var output=new MemoryStream();
        await package.VerifyAndSave(new MemoryStream(fixture),output,default);
        Check(Shell.UpdateAllowed(true,"save")&&!Shell.UpdateAllowed(true,"discard")&&!Shell.UpdateAllowed(true,"off")
            &&!Shell.UpdateAllowed(false,"discard")&&Shell.UpdateAllowed(false,"off"),"active capture requires preserving the replay");
        var cmd=Shell.SetupCommand(Path.Combine(Checks.Root,"folder with spaces",ReleasePackage.FileName));
        Check(cmd.UseShellExecute&&cmd.Arguments.Contains("/SILENT")&&cmd.Arguments.Contains("/SP-")&&cmd.Arguments.Contains("--update")&&cmd.Arguments.Contains("/NORESTART")&&cmd.Arguments.Contains("/NOCLOSEAPPLICATIONS"),"unattended setup with visible progress, no reboot or forced closing");
        using var cts=new CancellationTokenSource();
        cts.Cancel();
        try{await package.VerifyAndSave(new MemoryStream(fixture),Stream.Null,cts.Token);throw new Exception("cancel ignored");}
        catch(OperationCanceledException){Check(true,"download cancellation");}
        var progress=new List<int>();
        await package.VerifyAndSave(new MemoryStream(fixture),Stream.Null,default,progress.Add);
        Check(progress.Last()==100,"download progress reaches 100");
        Check(fixture.SequenceEqual(output.ToArray()),"newer package verifies and writes exact bytes");
        foreach(var bytes in new[]{fixture[..^1],new byte[fixture.Length],new byte[fixture.Length+1]}){
            Invalid(()=>package.VerifyAndSave(new MemoryStream(bytes),Stream.Null,default).GetAwaiter().GetResult(),"reject invalid download, length "+bytes.Length);
        }
    }
    internal static async Task Run(string root){
        string workspace=Path.Combine(root,"case-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workspace);
        var profile=Store.Home;
        var migration=Path.Combine(root,"migration-"+Guid.NewGuid().ToString("N"));
        var legacyProfile=Path.Combine(migration,"previous");
        Store.Home=legacyProfile;
        Store.Write("settings",new Settings{CaptureTarget="SpecificWindows",ReplayDurationSeconds=113});
        Store.Write("favorites",new[]{"first"});
        Store.Home=Path.Combine(migration,"current");Directory.CreateDirectory(Store.Home);
        Check(new Settings().CaptureTarget=="Display","Display default for a fresh profile");
        Store.ImportPrevious(legacyProfile);
        var retained=Store.Read<Settings>("settings");
        Check(retained.CaptureTarget=="SpecificWindows"&&retained.ReplayDurationSeconds==113&&Store.Read<List<string>>("favorites").Single()=="first","original settings and favorites imported");
        retained.CaptureTarget="Display";Store.Write("settings",retained);
        Store.ImportPrevious(legacyProfile);
        Check(Store.Read<Settings>("settings").CaptureTarget=="Display","upgrade preserves explicit source");
        Store.Home=legacyProfile;
        Check(Store.Read<Settings>("settings").CaptureTarget=="SpecificWindows","prior profile untouched");
        Store.Home=profile;
        await UpdateTests();
        string src=Directory.EnumerateFiles(Path.Combine(root,"clips"),"*.mp4",SearchOption.AllDirectories).First();
        byte[] digest=SHA256.HashData(File.ReadAllBytes(src));
        var compressSource=Library.Scan(Path.Combine(root,"clips")).Single(c=>c.Path==src);
        var copy=await ClipCompression.Create(compressSource,new Progress<double>(),CancellationToken.None,ff:null);
        Library.Verify(compressSource);
        Check(copy==null||new FileInfo(copy).Length<compressSource.Bytes,"Windows compression keeps original and rejects larger copies");
        if(copy!=null)File.Delete(copy);
        var s=new Settings{RecordSystemAudio=true,SystemAudioMode="SelectedApps"};
        Invalid(s.Validate,"reject empty process allowlist");
        s.SystemAudioApps=["first.exe","FIRST.exe"];
        s.Validate();Check(s.SystemAudioApps.SequenceEqual(["first.exe"]),"normalize audio duplicates");
        s.SystemAudioApps=Enumerable.Range(1,40).Select(i=>new string('a',210)+i+".exe").ToList();
        Invalid(s.CheckHardware,"reject truncation of selected apps before capture");
        s.SystemAudioApps=["first.exe"];
        s.CaptureMonitorIndex=int.MaxValue;
        Invalid(s.CheckHardware,"unavailable display blocks start before recording");
        s.RecordMicrophone=true;s.Microphone="Unavailable-"+Guid.NewGuid();s.CaptureTarget="SpecificWindows";
        Invalid(s.CheckHardware,"missing microphone blocks start without opening it");
        s.RecordMicrophone=false;s.RecordSystemAudio=false;s.Validate();
        s.MicSuppression=-1;Invalid(s.Validate,"reject negative microphone filter strength");
        s.MicSuppression=101;Invalid(s.Validate,"reject microphone filter strength above 100%");
        s.MicSuppression=0;s.Validate();
        using(var rec=new RecorderEngine(s)){
            Check(rec.SaveReplay("",workspace).Outcome==SaveReplayOutcome.NotRecording,"save while stopped");
            Check(rec.Start(""),"game wait mode");
            await Task.Delay(500);
            Check(rec.TargetState=="waiting for game"&&!rec.ReadStats().Active,"missing game never falls back to display");
            Check(rec.SaveReplay("",workspace).Outcome==SaveReplayOutcome.NoSegments && !Directory.EnumerateFileSystemEntries(workspace).Any(),"empty buffer produces no files or folders");
            rec.Stop();Check(!rec.IsRunning,"wait mode stops");
        }
        string legacy=Path.Combine(workspace,"Category","replay_20260101_102030");
        Directory.CreateDirectory(legacy);
        var path=Path.Combine(legacy,"replay.mp4");
        File.Copy(src,path);
        var clip=Library.Scan(workspace).Single();
        Check(clip.Game=="Category","legacy subfolder recognized");
        var renamed=Path.Combine(legacy,"moved.mp4");
        File.Move(path,renamed);
        Invalid(()=>Library.Verify(clip),"moved source detected");
        try{
            await VideoEditor.ExportAsync(new(path,Path.Combine(workspace,"absent.mp4"),0,1,null));
            throw new Exception("missing video accepted");
        }catch(FileNotFoundException){Check(true,"missing source export rejected");}
        File.Move(renamed,path);Library.Verify(clip);
        var destination=VideoEditor.BuildOutputPath(legacy,path);
        var req=new VideoExportRequest(path,destination,0.2,1.8,new(100,48,320,240));
        await VideoEditor.ExportAsync(req);
        var output=await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(destination));
        var input=await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(src));
        Check(input.EmbeddedAudioTracks.Count==output.EmbeddedAudioTracks.Count,"restored source trim, tracks "+output.EmbeddedAudioTracks.Count);
        Check(output.GetVideoEncodingProperties().Width==320 && Math.Abs(output.OriginalDuration.TotalSeconds-1.6)<.15,"cropped file after recovery");
        byte[] copyHash=SHA256.HashData(File.ReadAllBytes(destination));
        try{
            await VideoEditor.ExportAsync(req with{TrimEndSeconds=1.2});
            throw new Exception("export overwrite");
        }catch(IOException){
            Check(SHA256.HashData(File.ReadAllBytes(destination)).SequenceEqual(copyHash),"collision preserves previous export");
        }
        Check(SHA256.HashData(File.ReadAllBytes(path)).SequenceEqual(digest) && SHA256.HashData(File.ReadAllBytes(src)).SequenceEqual(digest),"input bytes unchanged");
        string broken=Path.Combine(workspace,"invalid.mp4");
        File.WriteAllBytes(broken,[0,1,2,3]);
        var invalidDest=Path.Combine(workspace,"broken-output.mp4");
        Exception? failure=null;
        try{await VideoEditor.ExportAsync(new(broken,invalidDest,0,.7,null));}
        catch(Exception ex){failure=ex;}
        Check(failure!=null && !File.Exists(invalidDest),"invalid MP4 fails without output");
    }
}

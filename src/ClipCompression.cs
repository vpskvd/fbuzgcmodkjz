using System.Diagnostics;
using Windows.Media.Editing;
using Windows.Storage;

namespace Retracement;

internal sealed partial class Shell
{
    async Task CompressClip(Clip clip){
        if(export!=null||busy)throw new IOException("Wait for the current operation to finish.");
        Library.Verify(clip);
        Library.Space(config,clip.Bytes);
        using var cts=export=new();
        void Meter(int percent,string label="Keeping original resolution and FPS")=>Send("compression",new{compress=true,label,percent,cancelable=true});
        Meter(-1);
        try{
            var progress=new Progress<double>(p=>{if(export==cts)Meter(Math.Clamp((int)p,0,99));});
            var downloadProgress=new Progress<int>(p=>{if(export==cts)Meter(p,"Downloading FFmpeg");});
            var tool=await Task.Run(()=>CompressionTools.Resolve(downloadProgress,cts.Token));
            Meter(-1,tool==null?"Using Windows encoder":"Keeping original resolution and FPS");
            var path=await Task.Run(()=>ClipCompression.Create(clip,progress,cts.Token,tool));
            if(path==null){Notice("No smaller copy produced. Original kept.");return;}
            lastFile=path;
            await Scan();
            Notice($"Compressed copy saved. {100.0*(1-new FileInfo(path).Length/(double)clip.Bytes):F0}% smaller.",false,true);
        }finally{export=null;Send("compression");}
    }
}

internal static class ClipCompression
{
    static async Task<MediaClip> Read(string path)=>await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(path));
    internal static async Task<string?> Create(Clip clip,IProgress<double> progress,CancellationToken ct,string? ff){
        var source=await Read(clip.Path);
        var props=source.GetVideoEncodingProperties();
        double fps=props.FrameRate.Numerator/(double)props.FrameRate.Denominator;
        double duration=source.OriginalDuration.TotalSeconds;
        if(!double.IsFinite(fps)||fps<1||fps>240||duration<.15)throw new IOException("Unsupported clip frame rate or duration.");
        var dir=Path.GetDirectoryName(clip.Path)!;
        var temp=Path.Combine(dir,$".compress_{Guid.NewGuid():N}.part");
        try{
            ct.ThrowIfCancellationRequested();
            bool encoded=false;
            if(ff!=null){
                foreach(bool gpu in new[]{true,false}){
                    ct.ThrowIfCancellationRequested();
                    try{encoded=await Encode(ff,clip.Path,temp,gpu,fps,duration,progress,ct);}
                    catch(System.ComponentModel.Win32Exception){break;}
                    if(encoded)break;
                    File.Delete(temp);
                }
            }
            if(!encoded)
                await VideoEditor.ExportAsync(new(clip.Path,temp,0,duration,null,true),progress,ct);
            ct.ThrowIfCancellationRequested();
            if(new FileInfo(temp).Length>=clip.Bytes)return null;
            // Windows media readers require an MP4 extension for the probe.
            var probe=temp+".mp4";
            File.Move(temp,probe);
            temp=probe;
            var result=await Read(probe);
            var p=result.GetVideoEncodingProperties();
            double rate=p.FrameRate.Numerator/(double)p.FrameRate.Denominator;
            if(p.Width!=props.Width||p.Height!=props.Height||!double.IsFinite(rate)||Math.Abs(rate-fps)>Math.Max(.1,1/duration)||
                Math.Abs(result.OriginalDuration.TotalSeconds-duration)>.15||
                (source.EmbeddedAudioTracks.Count>0&&result.EmbeddedAudioTracks.Count==0))
                throw new IOException($"Compressed clip failed verification ({p.Width}x{p.Height}, {fps:F3} to {rate:F3} FPS, {duration:F3} to {result.OriginalDuration.TotalSeconds:F3} s). Original kept.");
            Library.Verify(clip);
            ct.ThrowIfCancellationRequested();
            var stem=Path.Combine(dir,clip.Name+"_compressed");
            string dest=stem+".mp4";
            for(int i=2;File.Exists(dest);i++)dest=stem+"_"+i+".mp4";
            File.Move(temp,dest);
            return dest;
        }finally{try{File.Delete(temp);}catch(IOException){}}
    }

    static async Task<bool> Encode(string ff,string path,string temp,bool gpu,double fps,double duration,IProgress<double> progress,CancellationToken ct){
        var start=new ProcessStartInfo(ff){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
        void Add(params string[] args){foreach(var a in args)start.ArgumentList.Add(a);}
        Add("-nostdin","-hide_banner","-loglevel","error","-n","-progress","pipe:1","-i",path,
            "-map","0:v:0","-map","0:a:0?","-fps_mode","passthrough","-enc_time_base","demux","-pix_fmt","yuv420p");
        if(gpu)Add("-c:v","h264_nvenc","-preset","p7","-tune","hq","-rc","vbr","-cq","30","-b:v","0",
            "-multipass","fullres","-rc-lookahead","32","-spatial-aq","1","-aq-strength","8","-temporal-aq","1","-bf","3","-b_ref_mode","middle");
        else Add("-c:v","libx264","-crf","21","-preset","medium");
        Add("-maxrate","12M","-bufsize","12M","-profile:v","high","-g",((int)Math.Round(fps*2)).ToString(),
            "-c:a","copy","-movflags","+faststart","-f","mp4",temp);
        using var process=Process.Start(start)??throw new IOException("Could not start compression.");
        using var cancel=ct.Register(()=>{try{process.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
        while(await process.StandardOutput.ReadLineAsync() is string line)
            if(line.StartsWith("out_time_us=")&&long.TryParse(line.AsSpan(12),out long us))progress.Report(us/10000d/duration);
        await process.WaitForExitAsync();
        ct.ThrowIfCancellationRequested();
        return process.ExitCode==0;
    }
}

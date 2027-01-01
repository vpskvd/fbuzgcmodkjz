using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text.Json;
using Windows.Media.Editing;
using Windows.Storage;
namespace Retracement;

internal static partial class Checks
{
    internal static string Root="";
    internal static uint PatternPid;
    internal static IntPtr SourceWindow;
    internal static void Log(string value)=>File.AppendAllText(Path.Combine(Root,"report.txt"),value+Environment.NewLine);
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Log("PASS "+name);}
    internal static bool Start(string[] args){
        if(args.Length<2||args[0]!="--check")return false;
        Root=Path.GetFullPath(args[1]);
        Directory.CreateDirectory(Root);
        Store.Home=Path.Combine(Root,"qa-profile");Directory.CreateDirectory(Store.Home);
        Store.DefaultLibrary=Path.Combine(Root,"clips");Directory.CreateDirectory(Store.DefaultLibrary);
        if(args.Contains("--compare")){
            Store.Write("settings",new Settings{HotkeyVk=121,CloseToTray=false,Notify=false});
            using var shell=new Shell(false){StartPosition=FormStartPosition.Manual};
            var screen=Screen.PrimaryScreen!.WorkingArea;
            shell.Location=new(screen.Left+screen.Width/2+12,screen.Top+(screen.Height-shell.Height)/2);
            shell.Shown+=async(_,_)=>await shell.LayoutPreview();
            Application.Run(shell);return true;
        }
        if(args.Contains("--download")){
            try{
                var tool=Task.Run(()=>CompressionTools.Resolve(new Progress<int>(),CancellationToken.None,false)).GetAwaiter().GetResult();
                Check(tool!=null&&File.Exists(tool),"FFmpeg download or verified cache");
            }catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
            return true;
        }
        if(args.Contains("--offline")){
            try{Task.Run(()=>Offline.Run(Root)).GetAwaiter().GetResult();Log("OFFLINE DONE");}
            catch(Exception e){Log("OFFLINE FAIL "+e);Environment.ExitCode=1;}
            return true;
        }
        if(!args.Contains("--source")&&!File.Exists(Path.Combine(Store.Home,"settings.json")))
            Store.Write("settings",new Settings{HotkeyVk=122});
        if(args.Contains("--source")){
            using var f=new Pattern{Text="Retracement QA · this window and its synthetic audio track only"};
            using var wav=new MemoryStream();
            using var writer=new BinaryWriter(wav);
            writer.Write("RIFF"u8);writer.Write(96036);writer.Write("WAVEfmt "u8);writer.Write(16);writer.Write((short)1);
            writer.Write((short)1);writer.Write(48000);writer.Write(96000);writer.Write((short)2);writer.Write((short)16);
            writer.Write("data"u8);writer.Write(96000);
            for(int i=0;i<48000;i++)writer.Write((short)(Math.Sin(i*2*Math.PI*320/48000)*8));
            wav.Position=0;using var sound=new System.Media.SoundPlayer(wav);
            using var timeout=new System.Windows.Forms.Timer{Interval=30000};timeout.Tick+=(_,_)=>f.Close();timeout.Start();
            f.Shown+=(_,_)=>{f.Activate();sound.PlayLooping();};
            Application.Run(f);sound.Stop();
        }else if(args.Contains("--session")){
            bool signIn=args.Contains("--signin");
            if(signIn)Store.Write("settings",SessionSettings());
            using var shell=new Shell(signIn,signIn);
            shell.Shown+=async(_,_)=>await shell.RecordSession(signIn);
            Application.Run(shell);
        }else if(args.Contains("--ui")){
            using var shell=new Shell(false);
            if(args.Contains("--away")){shell.StartPosition=FormStartPosition.Manual;shell.Location=new Point(-4000,0);shell.ShowInTaskbar=false;}
            shell.Shown+=async(_,_)=>await shell.Snapshots(args.Contains("--small"));
            Application.Run(shell);
        }else{
            bool longRun=args.Contains("--long");
            using var form=new Pattern();
            if(longRun){
                form.FormBorderStyle=FormBorderStyle.None;
                form.ClientSize=new(1920,1080);
                form.StartPosition=FormStartPosition.Manual;
                form.Location=Screen.PrimaryScreen!.Bounds.Location;
                form.ShowInTaskbar=false;
                form.Shown+=(_,_)=>form.SendToBack();
            }
            form.Shown+=async(_,_)=>{
                try{await Task.Delay(350);var hwnd=form.Handle;await Task.Run(()=>Media(hwnd,longRun?60:5));Log("DONE");}
                catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
                finally{form.Close();}
            };
            Application.Run(form);
        }
        return true;
    }
    static async Task Media(IntPtr hwnd,int seconds){
        var s=new Settings{RecordSystemAudio=false,ReplayDurationSeconds=5};
        s.Validate();Store.Write("test",s);Check(Store.Read<Settings>("test").ReplayDurationSeconds==5,"JSON round trip");
        foreach(var i in new[]{4,601}){s.ReplayDurationSeconds=i;bool invalid=false;try{s.Validate();}catch(InvalidDataException){invalid=true;}Check(invalid,"duration "+i);}
        s.ReplayDurationSeconds=5;
        File.WriteAllText(Path.Combine(Store.Home,"damaged.json"),"{bad");
        Check(Store.Read<Settings>("damaged").ReplayDurationSeconds==60 && Directory.EnumerateFiles(Store.Home,"damaged.*.bak").Any(),"invalid JSON recovery");
        Store.Warning=null;
        var d=new GameDetector([new("Arena","qa.exe","track")]);
        Check(d.CatalogCount>8000 && d.ListedRule("QA.exe","track 1")?.Name=="Arena" && d.ListedRule("qa.exe","other")==null,"catalog "+d.CatalogCount+" + title match");
        Check(GameDetector.SanitizeCategoryFolder("..")=="desktop","folder sanitization");
        s.ReserveGb=1000;bool low=false;try{Library.Space(s,long.MaxValue/2);}catch(IOException){low=true;}Check(low,"disk reserve");
        Log("DXGI capability "+ReplayEngine.DxgiDuplicationSupported()+" displays "+ReplayEngine.EnumerateMonitors().Count+" mics "+ReplayEngine.EnumerateMicrophones().Count);
        var folder=Path.Combine(Store.DefaultLibrary,"Test track");Directory.CreateDirectory(folder);
        var file=Path.Combine(folder,"Run "+Guid.NewGuid().ToString("N")[..5]+".mp4");
        using var r=new ReplayEngine();
        var sw=Stopwatch.StartNew();
        Check(r.StartBuffering(0,seconds,60,20000,false,EncoderPreference.Auto,CaptureMethod.Wgc,false,null,hwnd,11|128),"WGC own window start "+sw.ElapsedMilliseconds+" ms");
        var proc=Process.GetCurrentProcess();var cpu=proc.TotalProcessorTime;
        sw.Restart();
        await Task.Delay(seconds*1000+1700);
        proc.Refresh();var t=r.ReadStats();
        Log($"wall {sw.ElapsedMilliseconds} ms, CPU {(proc.TotalProcessorTime-cpu).TotalMilliseconds/sw.ElapsedMilliseconds/Environment.ProcessorCount*100:F2}% total, ws {proc.WorkingSet64/1048576} MiB including test pattern");
        Log(JsonSerializer.Serialize(t));
        Check(t.Frames>30 && t.Bytes>0 && t.Ms>=seconds*1000-100,"ring and rollover");
        sw.Restart();int rc=r.SaveReplay(file,seconds);
        Check(rc==0,"MP4 save code "+rc+" in "+sw.ElapsedMilliseconds+" ms");
        r.SetPaused(true);await Task.Delay(300);long pts=r.ReadStats().Ms;await Task.Delay(600);
        Check(r.ReadStats().Ms==pts,"pause holds ring");
        r.SetPaused(false);await Task.Delay(400);r.StopBuffering();
        Check(!r.ReadStats().Active,"stop");
        Check(r.StartBuffering(0,5,30,5000,false,EncoderPreference.Software,CaptureMethod.Wgc,false,null,hwnd,11),"restart CPU");
        await Task.Delay(1150);var cpuStats=r.ReadStats();r.Shutdown();
        Check(cpuStats.Encoder==1 && cpuStats.Frames>0,"CPU frames "+cpuStats.Frames);
        var clip=Library.Scan(Store.DefaultLibrary).Single(a=>a.Path==file);
        Check(JsonSerializer.Serialize(await Library.Metadata(clip)).Contains("data:image/"),"thumbnail");
        var source=await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(file));
        Log("source "+source.OriginalDuration.TotalSeconds+" s "+source.GetVideoEncodingProperties().Width+"x"+source.GetVideoEncodingProperties().Height);
        Check(Math.Abs(source.OriginalDuration.TotalSeconds-seconds)<.055,$"{seconds}-second replay after ring rollover");
        if(seconds==60)Check(source.GetVideoEncodingProperties().Width==1920&&source.GetVideoEncodingProperties().Height==1080,"1080p capture");
        // A valid MP4 and a growing frame count can still hide black or frozen
        // capture. Verify the actual pattern on both sides of the clip.
        var composition=new MediaComposition();
        composition.Clips.Add(source);
        async Task<string> Probe(double second){
            using var image=await composition.GetThumbnailAsync(TimeSpan.FromSeconds(second),480,0,VideoFramePrecision.NearestFrame);
            using var stream=image.AsStreamForRead();
            using var bitmap=new Bitmap(stream);
            var sun=bitmap.GetPixel(240,60);
            Check(sun.R>190&&sun.G>130&&sun.B<180,$"decoded pattern at {second} s");
            return string.Join(",",Enumerable.Range(0,85).Select(i=>bitmap.GetPixel(240,165+i).R/32));
        }
        Check(await Probe(.4)!=await Probe(seconds-.8),"changing frames across saved replay");
        var dest=VideoEditor.BuildOutputPath(folder,file);
        sw.Restart();
        var req=new VideoExportRequest(file,dest,.25,2.25,new(120,50,480,360));
        await VideoEditor.ExportAsync(req);
        Log("Export time "+sw.ElapsedMilliseconds+" ms");
        var edited=await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(dest));
        var v=edited.GetVideoEncodingProperties();
        Check(v.Width==480 && v.Height==360 && Math.Abs(edited.OriginalDuration.TotalSeconds-2)<.2,"trim+crop "+v.Width+"x"+v.Height+" "+edited.OriginalDuration.TotalSeconds+" s");
        bool cancelled=false;var cancelledFile=VideoEditor.BuildOutputPath(folder,file);
        try{await VideoEditor.ExportAsync(req with{OutputPath=cancelledFile},null,new CancellationToken(true));}
        catch(OperationCanceledException){cancelled=true;}
        Check(cancelled&&!File.Exists(cancelledFile),"cancel no output");
        Library.Verify(clip);Check(true,"original unchanged");
        // Test directory enumeration independently of media decoding.
        string perf=Path.Combine(Root,"index-only");
        Directory.CreateDirectory(perf);
        for(int i=0;i<2000;i++)File.WriteAllBytes(Path.Combine(perf,$"sample-{i}.mp4"),[0]);
        sw.Restart();var scanned=Library.Scan(perf);
        Check(scanned.Count==2000,"2000 file entries, index only "+sw.ElapsedMilliseconds+" ms");
    }
}
internal sealed class Pattern:Form
{
    protected override bool ShowWithoutActivation=>Environment.GetCommandLineArgs().Contains("--long");
    readonly System.Windows.Forms.Timer clock=new(){Interval=15};
    readonly Stopwatch watch=Stopwatch.StartNew();
    public Pattern(){
        ClientSize=new(960,540);StartPosition=FormStartPosition.CenterScreen;
        Text="Retracement QA · this window only · no audio";DoubleBuffered=true;
        clock.Tick+=(_,_)=>Invalidate();clock.Start();FormClosed+=(_,_)=>clock.Dispose();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;double t=watch.Elapsed.TotalSeconds;
        g.ScaleTransform(ClientSize.Width/960f,ClientSize.Height/540f);
        using var sky=new LinearGradientBrush(new Rectangle(0,0,960,540),Color.FromArgb(22,27,64),Color.FromArgb(215,105,127),90);
        g.FillRectangle(sky,ClientRectangle);
        using var glow=new SolidBrush(Color.FromArgb(255,195,120));g.FillEllipse(glow,410,96,140,140);
        for(int i=0;i<4;i++){
            using var mountain=new SolidBrush(Color.FromArgb(86-i*20,66-i*16,122-i*20));
            var pts=Enumerable.Range(0,61).Select(x=>new PointF(x*16, (float)(222+i*28+46*Math.Sin(x*.15+i*26)+25*Math.Cos(x*.35+i*t*.12)))).ToList();
            pts.Add(new(960,540));pts.Add(new(0,540));g.FillPolygon(mountain,pts.ToArray());
        }
        using var pen=new Pen(Color.FromArgb(105,158,143,242),2);
        for(int i=-18;i<=18;i++)g.DrawLine(pen,480+i*8,305,480+i*104,540);
        for(int i=0;i<16;i++){float y=305+MathF.Pow((float)((i+t*5)%16)/16,3)*240;g.DrawLine(pen,0,y,960,y);}
        using var font=new Font("Segoe UI",14,FontStyle.Bold);
        g.DrawString("RETRACEMENT    /    WGC TEST                                    "+watch.Elapsed.ToString(@"mm\:ss\.ff"),font,Brushes.White,28,24);
    }
}

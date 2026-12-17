using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace Retracement;

internal sealed record ReleasePackage(Version Version, Uri Url, long Size, string Digest)
{
    internal const string Repository="vpskvd/fbuzgcmodkjz";
    internal const string FileName="InstantReplaySetup.exe";
    internal const long Limit=256L*1024*1024;
    internal static ReleasePackage? Parse(JsonElement json,Version current){
        if(json.GetProperty("draft").GetBoolean()||json.GetProperty("prerelease").GetBoolean())
            throw new InvalidDataException("This is not a stable release.");
        var tag=json.GetProperty("tag_name").GetString();
        if(tag==null || !tag.StartsWith('v') || !Version.TryParse(tag[1..],out var version)
           ||version.Build<0 || version.Revision>=0 || "v"+version!=tag)throw new InvalidDataException("Invalid release tag.");
        if(version<=current)return null;
        var expected=$"https://github.com/{Repository}/releases/download/{tag}/{FileName}";
        foreach(var asset in json.GetProperty("assets").EnumerateArray()){
            if(asset.GetProperty("name").GetString()!=FileName)continue;
            var size=asset.GetProperty("size").GetInt64();
            var digest=asset.TryGetProperty("digest",out var hash)?hash.GetString():null;
            if(size<=0||size>Limit||asset.GetProperty("browser_download_url").GetString()!=expected||
               digest==null||!digest.StartsWith("sha256:",StringComparison.Ordinal)||digest.Length!=71||
               !digest[7..].All(Uri.IsHexDigit))throw new InvalidDataException("Unverified setup file.");
            return new(version,new Uri(expected),size,digest[7..]);
        }
        throw new InvalidDataException("Setup file missing.");
    }
    internal async Task VerifyAndSave(Stream input,Stream output,CancellationToken cancel,Action<int>? report=null){
        using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer=new byte[81920];long count=0;int n,last=-1;
        while((n=await input.ReadAsync(buffer,cancel))!=0){
            count+=n;if(count>Size)throw new InvalidDataException("Download too large.");
            sha.AppendData(buffer,0,n);await output.WriteAsync(buffer.AsMemory(0,n),cancel);
            int percent=(int)(count*100/Size);
            if(last!=percent){last=percent;report?.Invoke(percent);}
        }
        if(count!=Size||!Convert.ToHexString(sha.GetHashAndReset()).Equals(Digest,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Setup integrity check failed.");
        await output.FlushAsync(cancel);
    }
}
internal sealed partial class Shell
{
    static readonly HttpClient client=new(new HttpClientHandler{MaxAutomaticRedirections=5,UseCookies=false}){
        Timeout=TimeSpan.FromMinutes(3),MaxResponseContentBufferSize=2_000_000,
        DefaultRequestHeaders={{"User-Agent","Retracement-Updater/1.3"},{"Accept","application/vnd.github+json"}}
    };
    CancellationTokenSource? download;
    ReleasePackage? package;
    bool checking;
    readonly CancellationTokenSource updateLifetime=new();
    void ReleaseState(string message,bool pending=false)=>Send("updateState",new{message,pending,available=package!=null,version=package?.Version.ToString()});
    async Task CheckUpdate(){
        if(checking||quitting)return;
        checking=true;package=null;ReleaseState("Checking…",true);
        try{
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(updateLifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            using var response=await client.GetAsync($"https://api.github.com/repos/{ReleasePackage.Repository}/releases/latest",timeout.Token);
            if(response.StatusCode==HttpStatusCode.NotFound){ReleaseState("No Public Release");return;}
            response.EnsureSuccessStatusCode();
            using var doc=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(timeout.Token));
            package=ReleasePackage.Parse(doc.RootElement,typeof(Program).Assembly.GetName().Version!);
            ReleaseState(package==null?"Up To Date":"v"+package.Version);
        }catch(Exception e){
            Logger.Error("updates",e);
            ReleaseState(e is HttpRequestException or OperationCanceledException?"Check Failed":"Release Unavailable");
            if(!quitting)Notice(e is InvalidDataException?e.Message:"Could not check GitHub Releases. Try again later.",true);
        }finally{checking=false;}
    }
    internal static bool UpdateAllowed(bool active,string capture)=>
        active?capture=="save":capture=="off";

    internal static ProcessStartInfo SetupCommand(string path)=>new(path){
        UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(path)!,
        Arguments="/SP- /SILENT /NORESTART /NOCLOSEAPPLICATIONS --update"
    };
    void UpdateStep(string label,int percent=-1,bool cancelable=true)=>
        Send("updateProgress",new{label,percent,cancelable});
    async Task DownloadUpdate(string version,string capture){
        if(checking||!Visible||quitting)return;
        if(package==null||version!=package.Version.ToString())throw new IOException("Check for updates again.");
        if(busy||export!=null||!UpdateAllowed(recorder!=null,capture))
            throw new IOException("Capture or export state changed. Please try again.");
        checking=true;Busy("Downloading update");ReleaseState("Downloading…",true);
        var dir=Path.Combine(Store.Home,"Updates",Guid.NewGuid().ToString("N"));
        var file=Path.Combine(dir,ReleasePackage.FileName);
        var part=file+".part";
        bool launched=false;
        using var cancel=download=CancellationTokenSource.CreateLinkedTokenSource(updateLifetime.Token);
        cancel.CancelAfter(TimeSpan.FromMinutes(3));
        UpdateStep("Downloading",0);
        try{
            using var response=await client.GetAsync(package.Url,HttpCompletionOption.ResponseHeadersRead,cancel.Token);
            response.EnsureSuccessStatusCode();
            var u=response.RequestMessage!.RequestUri!;
            if(u.Scheme!=Uri.UriSchemeHttps||!(u.Host=="github.com"||u.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Unexpected release host.");
            Directory.CreateDirectory(dir);
            await using(var target=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
            await using(var stream=await response.Content.ReadAsStreamAsync(cancel.Token))
                await package.VerifyAndSave(stream,target,cancel.Token,n=>UpdateStep("Downloading",n));
            cancel.Token.ThrowIfCancellationRequested();
            File.Move(part,file);
            UpdateStep("Verifying");
            // Hold a read-only share across the final hash and setup launch.
            using var guard=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
            var digest=await SHA256.HashDataAsync(guard,cancel.Token);
            if(!CryptographicOperations.FixedTimeEquals(digest,Convert.FromHexString(package.Digest)))
                throw new InvalidDataException("Setup integrity check failed.");
            if(!ready||quitting)throw new OperationCanceledException();
            cancel.Token.ThrowIfCancellationRequested();
            cancel.CancelAfter(System.Threading.Timeout.InfiniteTimeSpan);
            if(!UpdateAllowed(recorder!=null,capture))
                throw new IOException("Capture state changed. Try updating again.");
            if(recorder is { } current){
                var stats=current.ReadStats();
                // Waiting for a game is an armed recorder with no replay to save.
                if(current.TargetState!="waiting for game"||stats.Bytes>0||stats.Ms>0){
                    UpdateStep("Saving Replay",-1,false);
                    await SaveBuffer();
                }
            }
            if(!ready||quitting)throw new OperationCanceledException();
            cancel.Token.ThrowIfCancellationRequested();
            UpdateStep("Installing Update",-1,false);
#if QA
            throw new IOException("Setup launch disabled in QA.");
#else
            using var setup=Process.Start(SetupCommand(file))??throw new IOException("Could not start the installer.");
            launched=true;
            requestedExit=true;pulse.Stop();updates.Stop();
            var old=recorder;recorder=null;
            try{if(old!=null)await Task.Run(old.Dispose);}
            catch(Exception e){Logger.Error("capture shutdown",e);}
            quitting=true;Close();
#endif
        }catch(Exception e){
            Logger.Error("installer",e);
            string message=e switch{
                OperationCanceledException when cancel.IsCancellationRequested&&!cancelByUser=>"Download timed out. Try again.",
                OperationCanceledException=>"Update canceled.",
                InvalidDataException=>"The installer failed verification. Nothing was installed.",
                HttpRequestException=>"Could not download the update. Check your connection.",
                _=>e.Message
            };
            ReleaseState(cancelByUser?"v"+package.Version:"Update Failed");
            Send("updateProgress");
            Notice(message,!cancelByUser);
        }finally{
            checking=false;download=null;cancelByUser=false;
            if(!launched){
                Busy();
                try{File.Delete(part);File.Delete(file);Directory.Delete(dir,false);}
                catch(Exception e) when(e is IOException or UnauthorizedAccessException){Logger.Warn("Update cache cleanup deferred");}
            }
        }
    }
    bool cancelByUser;
}

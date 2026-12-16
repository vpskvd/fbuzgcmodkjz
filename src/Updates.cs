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
    internal async Task VerifyAndSave(Stream input,Stream output,CancellationToken cancel){
        using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer=new byte[81920];long count=0;int n;
        while((n=await input.ReadAsync(buffer,cancel))!=0){
            count+=n;if(count>Size)throw new InvalidDataException("Download too large.");
            sha.AppendData(buffer,0,n);await output.WriteAsync(buffer.AsMemory(0,n),cancel);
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
    async Task DownloadUpdate(){
        if(checking||package==null||!Visible||quitting)return;
        if(recorder!=null||busy||export!=null)throw new IOException("Stop capture and finish exporting before updating.");
        checking=true;Busy("Downloading update");ReleaseState("Downloading…",true);
        var dir=Path.Combine(Store.Home,"Updates",Guid.NewGuid().ToString("N"));
        var file=Path.Combine(dir,ReleasePackage.FileName);
        var part=file+".part";
        bool revealed=false;
        try{
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(updateLifetime.Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            using var response=await client.GetAsync(package.Url,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
            response.EnsureSuccessStatusCode();
            var u=response.RequestMessage!.RequestUri!;
            if(u.Scheme!=Uri.UriSchemeHttps||!(u.Host=="github.com"||u.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Unexpected release host.");
            Directory.CreateDirectory(dir);
            await using(var target=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
            await using(var stream=await response.Content.ReadAsStreamAsync(timeout.Token))
                await package.VerifyAndSave(stream,target,timeout.Token);
            if(quitting||recorder!=null||export!=null||!Visible)throw new OperationCanceledException();
            File.Move(part,file);
            Reveal(file);
            revealed=true;
            ReleaseState("Download Verified");
            Notice("Setup verified. Exit Retracement from the tray, then run the selected installer.");
        }catch(Exception e){
            Logger.Error("installer",e);ReleaseState("Update Failed");
            Notice("Could not download, verify or locate the installer. Your current version is unchanged.",true);
        }finally{
            checking=false;Busy();
            if(!revealed)try{File.Delete(part);}catch(IOException){}catch(UnauthorizedAccessException){}
        }

    }
}

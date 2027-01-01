using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace Retracement;

internal static class CompressionTools
{
    const string Repo="FFmpeg-Builds/FFmpeg-Builds";
    const string Asset="ffmpeg-master-latest-win64-gpl.zip";
    static readonly HttpClient Client=new(new HttpClientHandler{UseCookies=false,MaxAutomaticRedirections=5}){
        DefaultRequestHeaders={{"User-Agent","Retracement-Compression"}},MaxResponseContentBufferSize=2_000_000
    };

    internal static async Task<string?> Resolve(IProgress<int> progress,CancellationToken ct,bool checkInstalled=true){
        string installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ffcompress","ffmpeg.exe");
        if(checkInstalled&&File.Exists(installed))return installed;
        string folder=Path.Combine(Store.Home,"Tools");
        string exe=Path.Combine(folder,"ffmpeg.exe"), stamp=exe+".sha256";
        string zip=Path.Combine(folder,Guid.NewGuid()+".zip"), part=zip+".part";
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromMinutes(10));
        var token=limit.Token;
        try{
            if(File.Exists(exe)&&File.Exists(stamp)&&new FileInfo(stamp).Length==64){
                await using var cached=File.OpenRead(exe);
                if(Convert.ToHexString(await SHA256.HashDataAsync(cached,token))==await File.ReadAllTextAsync(stamp,token))return exe;
            }
            progress.Report(0);
            Directory.CreateDirectory(folder);
            using var json=JsonDocument.Parse(await Client.GetByteArrayAsync($"https://api.github.com/repos/{Repo}/releases/tags/latest",token));
            var item=json.RootElement.GetProperty("assets").EnumerateArray().First(a=>a.GetProperty("name").GetString()==Asset);
            var digest=item.GetProperty("digest").GetString();
            long size=item.GetProperty("size").GetInt64();
            if(digest==null||digest.Length!=71||!digest.StartsWith("sha256:")||size is <=0 or >536870912)
                throw new InvalidDataException("Invalid FFmpeg release metadata.");
            var url=new Uri($"https://github.com/{Repo}/releases/download/latest/{Asset}");
            var package=new ReleasePackage(new Version(1,0),url,size,digest[7..]);
            using var response=await Client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token);
            response.EnsureSuccessStatusCode();
            var host=response.RequestMessage!.RequestUri!;
            if(host.Scheme!="https"||!(host.Host=="github.com"||host.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Unexpected FFmpeg download host.");
            await using(var file=new FileStream(zip,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            await using(var stream=await response.Content.ReadAsStreamAsync(token))
                await package.VerifyAndSave(stream,file,token,progress.Report);
            using(var archive=ZipFile.OpenRead(zip)){
                var entry=archive.Entries.Single(e=>e.FullName.EndsWith("/bin/ffmpeg.exe",StringComparison.OrdinalIgnoreCase));
                if(entry.Length is <=0 or >536870912)throw new InvalidDataException("Unexpected FFmpeg size.");
                await using var input=entry.Open();
                await using var output=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                await input.CopyToAsync(output,token);
                if(output.Length!=entry.Length)throw new InvalidDataException("Incomplete FFmpeg executable.");
            }
            await using(var file=File.OpenRead(part))
                await File.WriteAllTextAsync(stamp,Convert.ToHexString(await SHA256.HashDataAsync(file,token)),token);
            File.Move(part,exe,true);
            return exe;
        }catch(Exception e) when(e is IOException or InvalidDataException or HttpRequestException or UnauthorizedAccessException or
            JsonException or InvalidOperationException or KeyNotFoundException or OperationCanceledException or FormatException){
            ct.ThrowIfCancellationRequested();
            Logger.Warn("FFmpeg unavailable: "+e.Message);
#if QA
            Checks.Log("FFmpeg unavailable: "+e.Message);
#endif
            return null;
        }finally{
            foreach(var file in new[]{zip,part})try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Media.Editing;
using Microsoft.VisualBasic.FileIO;
namespace Retracement;

internal record Clip(string Id,string Name,string Game,long Date,long Bytes,string Url,[property:JsonIgnore]string Path,[property:JsonIgnore]long Stamp);
internal sealed class Library
{
    public static long Free(string root){
        try{return new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace;}catch{return -1;}
    }
    public static void Space(Settings s,long estimate){
        long available=Free(s.SaveDestination);
        if(available>=0 && available< (long)s.ReserveGb*1073741824 + estimate)
            throw new IOException("Not enough free space. Choose another folder or lower the reserve.");
    }
    static bool Link(string path)=>(File.GetAttributes(path)&System.IO.FileAttributes.ReparsePoint)!=0;
    static string Key(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];
    public static List<Clip> Scan(string root){
        List<Clip> list=[];
        if(!Directory.Exists(root))return list;
        void Add(string path,string game){
            try{
                var f=new FileInfo(path);
                if(!f.Exists || Link(path) || f.Length==0)return;
                string url=new Uri(path).AbsoluteUri;
                list.Add(new(Key(path.ToLowerInvariant()+f.LastWriteTimeUtc.Ticks),Path.GetFileNameWithoutExtension(path),game,
                   new DateTimeOffset(f.LastWriteTimeUtc).ToUnixTimeMilliseconds(),f.Length,url,path,f.LastWriteTimeUtc.Ticks));
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        var options=new EnumerationOptions{AttributesToSkip=System.IO.FileAttributes.Hidden|System.IO.FileAttributes.System|System.IO.FileAttributes.ReparsePoint,IgnoreInaccessible=true};
        void Files(string path,string game){
            foreach(var file in Directory.EnumerateFiles(path,"*.mp4",options)) Add(file,game);
        }
        Files(root,"desktop");
        foreach(var dir in Directory.EnumerateDirectories(root,"*",options)){
            string game=Path.GetFileName(dir);
            if(game.StartsWith("replay_",StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(dir,"replay.mp4")))game="desktop";
            Files(dir,game);
            foreach(var legacy in Directory.EnumerateDirectories(dir,"replay_*",options))
                Add(Path.Combine(legacy,"replay.mp4"),game);
        }
        return list.OrderByDescending(c=>c.Date).ToList();
    }
    public static void Verify(Clip c){
        var f=new FileInfo(c.Path);
        if(!f.Exists || Link(c.Path) || Link(f.DirectoryName!) || f.LastWriteTimeUtc.Ticks!=c.Stamp || f.Length!=c.Bytes)
           throw new IOException("Clip changed or moved. Refresh the library.");
    }
    public static void Recycle(Clip c){
        Verify(c);
        FileSystem.DeleteFile(c.Path,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
    }
    public static async Task<object> Metadata(Clip c){
        Verify(c);
        var file=await StorageFile.GetFileFromPathAsync(c.Path);
        var prop=await file.Properties.GetVideoPropertiesAsync();
        string? poster=null;
        // Explorer's videos view can bake pillarboxing into its bitmap.
        try{
            var comp=new MediaComposition();
            comp.Clips.Add(await MediaClip.CreateFromFileAsync(file));
            using var png=await comp.GetThumbnailAsync(TimeSpan.FromSeconds(Math.Min(1,prop.Duration.TotalSeconds/3)),480,0,VideoFramePrecision.NearestFrame);
            poster=await ImageData(png.AsStreamForRead());
        }catch(Exception ex) when(ex is not OutOfMemoryException){
            using var thumb=await file.GetThumbnailAsync(ThumbnailMode.VideosView,480,ThumbnailOptions.None);
            if(thumb!=null && thumb.Type==ThumbnailType.Image && thumb.Size>0)poster=await ImageData(thumb.AsStreamForRead());
        }
        return new{id=c.Id,poster,seconds=prop.Duration.TotalSeconds,width=prop.Width,height=prop.Height};
    }
    static async Task<string> ImageData(Stream input){
        using(input){
            using var ms=new MemoryStream();
            await input.CopyToAsync(ms);
            var bytes=ms.ToArray();
            return "data:image/"+(bytes[0]==255?"jpeg":bytes[0]==137?"png":"bmp")+";base64,"+Convert.ToBase64String(bytes);
        }
    }
}

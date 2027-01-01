using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Retracement;

internal abstract class AlphaWindow : Form
{
    // WinUser.h and wingdi.h, Windows SDK 10.0.26100.0
    const int Layered=0x80000, NoActivate=0x08000000, Transparent=0x20, ToolWindow=0x80;
    const uint Alpha=2;
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    struct Blend { public byte Op, Flags, Opacity, SourceAlpha; }
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr target,ref Point location,ref Size size,
        IntPtr source,ref Point origin,uint key,ref Blend blend,uint flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr target);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr bitmap);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr bitmap);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);

    IntPtr memory, bitmap, original;
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams{
        get{var p=base.CreateParams;p.ExStyle|=NoActivate|ToolWindow|Layered|Transparent;return p;}
    }
    protected AlphaWindow(){
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;
    }
    protected bool Upload(Bitmap art){
        ReleaseImage();
        memory=CreateCompatibleDC(IntPtr.Zero);
        if(memory==IntPtr.Zero){ReleaseImage();return false;}
        bitmap=art.GetHbitmap(Color.FromArgb(0));
        original=SelectObject(memory,bitmap);
        if(original==IntPtr.Zero||original==new IntPtr(-1)){ReleaseImage();return false;}
        return true;
    }
    protected bool DrawAt(Point p,Size size,byte opacity){
        var blend=new Blend{Opacity=opacity,SourceAlpha=1};
        var zero=Point.Empty;
        return UpdateLayeredWindow(Handle,IntPtr.Zero,ref p,ref size,memory,ref zero,0,ref blend,Alpha);
    }
    protected void ReleaseImage(){
        if(memory!=IntPtr.Zero&&original!=IntPtr.Zero&&original!=new IntPtr(-1))SelectObject(memory,original);
        if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
        if(memory!=IntPtr.Zero)DeleteDC(memory);
        memory=original=bitmap=IntPtr.Zero;
    }
    protected override void Dispose(bool disposing){
        if(disposing)ReleaseImage();
        base.Dispose(disposing);
    }
}

// The right-hand column ends at the WebView boundary. An owned, non-activating
// tool window can cross that boundary without enlarging the capture controls.
internal sealed class RowHint : AlphaWindow
{
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    int generation;
#if QA
    int frames;
#endif
    readonly Stopwatch age=new();
    readonly System.Windows.Forms.Timer timeout=new(){Interval=4800};
    bool desktop;
    NoticeGlass? glass;
    bool glassDisabled;
    int glassInset;
    void DisableGlass(Exception ex){
        Logger.Error("notification backdrop",ex);
#if QA
        Checks.Log("Backdrop fallback "+ex);
#endif
        glassDisabled=true;
        glass?.Dispose();glass=null;
    }
    Point target;
    Size imageSize;
    double level,from,to;
    bool still;
    int distance;
    public RowHint(){
        timeout.Tick+=(_,_)=>{timeout.Stop();Dismiss();};

    }

    internal static Point PlaceCard(Rectangle work,int right,int middle,Size card,int pad,int gap,int rowHalf){
        int x=right+gap,y=middle-card.Height/2;
        if(x+card.Width+gap>work.Right){
            x=Math.Clamp(right-card.Width-gap,work.Left,Math.Max(work.Left,work.Right-card.Width));
            y=middle+rowHalf+gap;
            if(y+card.Height>work.Bottom-gap)y=middle-rowHalf-gap-card.Height;
        }
        y=Math.Clamp(y,work.Top+gap,Math.Max(work.Top+gap,work.Bottom-card.Height-gap));
        return new Point(x-pad,y-pad);
    }

    internal static Bitmap? Decode(string png){
        const string prefix="data:image/png;base64,";
        if(png.Length>1800000||!png.StartsWith(prefix,StringComparison.Ordinal))return null;
        byte[] raw=Convert.FromBase64String(png[prefix.Length..]);
        if(raw.Length<24 || !raw.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) ||
           System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(raw.AsSpan(16))>1700 ||
           System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(raw.AsSpan(20))>2200)return null;
        using var buffer=new MemoryStream(raw);
        using var source=new Bitmap(buffer);
        return source.Clone(new Rectangle(Point.Empty,source.Size),PixelFormat.Format32bppPArgb);
    }

    // WebView renders one transparent bitmap for both in-window and detached cards.
    internal void Present(Form owner,Control viewport,string png,string title,double y,double scale,bool noMotion,bool notification=false,bool allowGlass=false){
        if(!double.IsFinite(y)||!double.IsFinite(scale)||scale<.4||scale>5)return;
        using var art=Decode(png);
        if(art==null)return;
        desktop=notification;
        var origin=viewport.PointToScreen(Point.Empty);
        var work=(desktop?Screen.FromPoint(Cursor.Position):Screen.FromControl(viewport)).WorkingArea;
        int Px(double n)=>(int)Math.Round(n*scale);
        int pad=Px(10),right=origin.X+viewport.ClientSize.Width,middle=origin.Y+Px(y);
        var card=new Size(art.Width-2*pad,art.Height-2*pad);
        if(card.Width<1||card.Height<1)return;
        if(desktop){
            using var mark=new Bitmap(Path.Combine(AppContext.BaseDirectory,"ui","mark.png"));
            using var graphics=Graphics.FromImage(art);
            graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(mark,new Rectangle(pad+Px(12),(art.Height-Px(40))/2,Px(40),Px(40)));
            if(!glassDisabled&&allowGlass&&!SystemInformation.HighContrast&&OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)){
                try{
                    glassInset=pad;
                    glass??=new NoticeGlass();
                    glass.Prepare(card,Px(14));
#if QA
                    Checks.Log("Desktop composition backdrop ready");
#endif
                }catch(Exception ex){DisableGlass(ex);}
            }else if(glass!=null){glass.Hide();glassInset=0;}
        }
        var next=desktop?new Point(work.Right-Px(16)-card.Width-pad,work.Top+Px(16)-pad):
            PlaceCard(work,right,middle,card,pad,Px(5),Px(21));
#if QA
        if(Checks.Root.Length>0&&(title=="Quality"||desktop))
            art.Save(Path.Combine(Checks.Root,desktop?"desktop-card.png":"quality-hint.png"),ImageFormat.Png);
#else
        if(!desktop&&!work.IntersectsWith(owner.Bounds))return;
#endif
        if(!Upload(art)){Finish();return;}
        target=next;imageSize=art.Size;still=noMotion;distance=desktop?Px(16):0;
        if(!Visible){
            Bounds=new Rectangle(target,imageSize);
            if(desktop){TopMost=true;Show();}else Show(owner);
        }
        if(desktop){timeout.Stop();timeout.Start();}
        Fade(1);
    }
    void Fade(double end){
        int id=++generation;
        from=level;to=end;age.Restart();
#if QA
        frames=0;
#endif
        if(!Step())_=Animate(id);
    }
    // Wait off the UI thread. Only the current fade can submit a frame.
    async Task Animate(int id){
        while(id==generation && !IsDisposed && Visible){
            var start=Stopwatch.GetTimestamp();
            if(await Task.Run(DwmFlush)!=0 || Stopwatch.GetElapsedTime(start).TotalMilliseconds<1)
                await Task.Delay(8);
            if(id!=generation || IsDisposed || !Visible || Step())return;
        }
    }
    internal void Dismiss(bool immediate=false){
        if(!Visible)return;
        if(immediate||still){Finish();return;}
        if(to!=0)Fade(0);
    }
    bool Step(){
        double t=still||from==to?1:Math.Min(1,age.Elapsed.TotalMilliseconds/(to==1?180:125));
        level=from+(to-from)*t*(2-t);
#if QA
        if(t>=1&&Checks.Root.Length>0)Checks.Log($"Overlay {(desktop?"desktop":"hint")} to {to} · {frames} submissions before final · {age.ElapsedMilliseconds} ms");
#endif
        if(t>=1 && to==0){Finish();return true;}
        var p=new Point(target.X+(int)Math.Round((1-level)*distance),target.Y);
        if(glass!=null&&glassInset>0){
            var bounds=new Rectangle(p,imageSize);
            bounds.Inflate(-glassInset,-glassInset);
            try{glass.Place(Handle,bounds,level);}
            catch(Exception ex){DisableGlass(ex);}
        }
        if(!DrawAt(p,imageSize,(byte)Math.Round(255*level))){
            Logger.Warn("Hint surface unavailable ("+Marshal.GetLastWin32Error()+")");
            Finish();return true;
        }
#if QA
        frames++;
#endif
        return t>=1;
    }
    void Finish(){generation++;timeout.Stop();level=to=0;glass?.Hide();Hide();ReleaseImage();}
    protected override void Dispose(bool disposing){
        if(disposing&&!IsDisposed){generation++;timeout.Dispose();glass?.Dispose();glass=null;ReleaseImage();}
        base.Dispose(disposing);
    }
}

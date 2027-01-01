using System.Drawing.Drawing2D;

namespace Retracement;
internal sealed class TrayRenderer : ToolStripProfessionalRenderer, IDisposable
{
    Color surface=SystemColors.Menu,hover=SystemColors.Highlight,text=SystemColors.MenuText,line=SystemColors.ControlDark,sub=SystemColors.GrayText;
    // Match the studio's type and weights at the actual monitor DPI. Cache
    // both normal and disabled labels. No JS round trip while painting.
    internal static readonly string[] Labels=["Open Retracement","Save Replay","Stop Capture…","Clips Folder","Settings","Restart","Exit"];
    Bitmap? sheet;
    int dpi,revision;
    internal bool Ready(int atDpi)=>sheet!=null&&atDpi==dpi;
    internal object Request(int atDpi)=>new{labels=Labels,dpi=atDpi,revision=++revision};
    internal void Install(string png,int atDpi,int id){
        if(id!=revision||atDpi is <72 or >480)return;
        using var img=RowHint.Decode(png);
        if(img==null || img.Width!=(int)Math.Ceiling(154*atDpi/96d) ||
            img.Height!=2*Labels.Length*(int)Math.Ceiling(24*atDpi/96d))return;
        var next=img.Clone(new Rectangle(Point.Empty,img.Size),System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        sheet?.Dispose();sheet=next;dpi=atDpi;
    }
    public void Dispose(){sheet?.Dispose();sheet=null;}
    public void Colors(string[] palette){
        if(palette.Length!=5 || SystemInformation.HighContrast)return;
        var colors=palette.Select(ColorTranslator.FromHtml).ToArray();
        (surface,hover,text,line,sub)=(colors[0],colors[1],colors[2],colors[3],colors[4]);
    }
    static GraphicsPath Shape(float w,float h,float r){
        var d=Math.Min(Math.Min(w,h),r*2);
        var path=new GraphicsPath();
        path.AddArc(0,0,d,d,180,90);path.AddArc(w-d,0,d,d,270,90);
        path.AddArc(w-d,h-d,d,d,0,90);path.AddArc(0,h-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)=>e.Graphics.Clear(surface);
    // The compositor clips the corners. A second border would alias against them.
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)=>e.Graphics.Flush();
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
        if(!e.Item.Selected||!e.Item.Enabled)return;
        using var bg=new SolidBrush(hover);
        float scale=(e.Item.Owner?.DeviceDpi??96)/96f;
        int inset=(int)Math.Round(6*scale);
        int right=Math.Min(e.Item.Width,(e.Item.Owner?.ClientSize.Width??e.Item.Width)-e.Item.Bounds.Left);
        int x=Math.Max(0,inset-e.Item.Bounds.Left),y=Math.Max(1,(int)Math.Round(scale));
        using var path=Shape(right-x-inset-1,e.Item.Height-2*y,8*scale);
        e.Graphics.TranslateTransform(x,y);
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.FillPath(bg,path);e.Graphics.TranslateTransform(-x,-y);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
        float scale=(e.Item.Owner?.DeviceDpi??96)/96f;
        var fg=!e.Item.Enabled?sub:e.Item.Selected&&SystemInformation.HighContrast?SystemColors.HighlightText:text;
        int x=(int)Math.Round(16*scale)-e.Item.Bounds.Left,label=Array.IndexOf(Labels,e.Text);
        if(!SystemInformation.HighContrast && sheet!=null && Ready(e.Item.Owner?.DeviceDpi??96) && label>=0){
            int h=sheet.Height/(2*Labels.Length),y=(e.Item.Height-h)/2;
            if(!e.Item.Enabled)label+=Labels.Length;
            int w=Math.Min(sheet.Width,e.Item.Width-x);
            e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
            e.Graphics.DrawImage(sheet,new Rectangle(x,y,w,h),0,label*h,w,h,GraphicsUnit.Pixel);
            return;
        }
        // Native fallback for high contrast and while the typeface loads.
        TextRenderer.DrawText(e.Graphics,e.Text,e.TextFont,new Rectangle(x,0,e.Item.Width-x,e.Item.Height),fg,
            TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
    }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
        using var p=new Pen(line);e.Graphics.DrawLine(p,9,e.Item.Height/2,e.Item.Width-9,e.Item.Height/2);
    }
}

// Keep ContextMenuStrip's notification-area activation and click-away handling.
internal sealed class TrayPopup : ContextMenuStrip
{
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmFlush();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rectangle bounds);
    Rectangle work,screen;
    Point anchor;
    protected override Padding DefaultPadding=>new(0,6,0,6);
    int animation;
    bool anchored;

    internal static Point Placement(Rectangle monitor,Rectangle area,Point cursor,Size size,int gap){
        int x=cursor.X-size.Width/2;
        int y=area.Bottom-size.Height-gap;
        if(cursor.Y<area.Top){y=area.Top+gap;}
        else if(cursor.X<area.Left||cursor.X>=area.Right){
            x=cursor.X<area.Left?area.Left+gap:area.Right-size.Width-gap;
            y=cursor.Y-size.Height/2;
        }else if(cursor.Y<area.Bottom){
            // Auto-hidden taskbar without a reserved work area.
            x=cursor.X-size.Width/2;
            int away=Math.Max(4*gap,monitor.Bottom-area.Bottom);
            y=cursor.Y-size.Height-away;
            if(y<area.Top+gap)y=cursor.Y+away;
        }
        return new Point(Math.Clamp(x,area.Left+gap,Math.Max(area.Left+gap,area.Right-size.Width-gap)),
                         Math.Clamp(y,area.Top+gap,Math.Max(area.Top+gap,area.Bottom-size.Height-gap)));
    }

    protected override void SetBoundsCore(int x,int y,int width,int height,BoundsSpecified specified){
        if(anchored){
            var p=Placement(screen,work,anchor,new(width,height),Math.Max(6,8*DeviceDpi/96));
            x=p.X;y=p.Y;specified|=BoundsSpecified.Location;
        }
        base.SetBoundsCore(x,y,width,height,specified);
    }
    protected override void OnOpening(System.ComponentModel.CancelEventArgs e){
        anchor=Cursor.Position;
        var monitor=Screen.FromPoint(anchor);
        screen=monitor.Bounds;work=monitor.WorkingArea;
        // Treat a small overflow flyout as reserved space too. Win32 RECT
        // contains absolute right and bottom coordinates, not width and height.
        if(work.Contains(anchor)&&GetWindowRect(GetAncestor(WindowFromPoint(anchor),2),out var raw)){
            var panel=Rectangle.FromLTRB(raw.X,raw.Y,raw.Width,raw.Height);
            if(panel.Contains(anchor)&&panel.Width<work.Width/2&&panel.Height<work.Height/2){
                if(panel.Top>work.Top+work.Height/2)work=Rectangle.FromLTRB(work.Left,work.Top,work.Right,panel.Top);
                else work=Rectangle.FromLTRB(work.Left,panel.Bottom,work.Right,work.Bottom);
            }
        }
        anchored=true;
        base.OnOpening(e);
        if(e.Cancel){anchored=false;return;}
        Opacity=SystemInformation.HighContrast?1:.08;
    }
    protected override void OnOpened(EventArgs e){
        base.OnOpened(e);
        Location=Placement(screen,work,anchor,Size,Math.Max(6,8*DeviceDpi/96));
        if(Opacity<1)_=Fade(++animation);
    }
    async Task Fade(int id){
        var watch=System.Diagnostics.Stopwatch.StartNew();
        try{
            while(id==animation&&Visible&&!IsDisposed){
                double t=Math.Min(1,watch.Elapsed.TotalMilliseconds/260);
                Opacity=.08+.92*t*t*(3-2*t);
                if(t>=1)break;
                var start=watch.ElapsedMilliseconds;
                if(await Task.Run(DwmFlush)!=0||watch.ElapsedMilliseconds-start<2)await Task.Delay(8);
            }
        }finally{if(!IsDisposed&&id==animation)Opacity=1;}
    }
    protected override void OnClosed(ToolStripDropDownClosedEventArgs e){
        ++animation;anchored=false;
        base.OnClosed(e);
    }
}

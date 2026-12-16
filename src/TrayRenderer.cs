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
        using var path=Shape(e.Item.Width,e.Item.Height,8*(e.Item.Owner?.DeviceDpi??96)/96f);
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.FillPath(bg,path);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
        float scale=(e.Item.Owner?.DeviceDpi??96)/96f;
        var fg=!e.Item.Enabled?sub:e.Item.Selected&&SystemInformation.HighContrast?SystemColors.HighlightText:text;
        int x=(int)Math.Round(12*scale),label=Array.IndexOf(Labels,e.Text);
        if(!SystemInformation.HighContrast && sheet!=null && Ready(e.Item.Owner?.DeviceDpi??96) && label>=0){
            int h=sheet.Height/(2*Labels.Length),y=(e.Item.Height-h)/2;
            if(!e.Item.Enabled)label+=Labels.Length;
            int w=Math.Min(sheet.Width,e.Item.Width-x);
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

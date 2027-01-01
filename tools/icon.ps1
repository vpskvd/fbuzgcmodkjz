# Package the full-resolution master for Windows and the studio.
# Measure the visible symbol, not the canvas, then sample each density directly.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$root=Split-Path -Parent $PSScriptRoot
if(-not ('Retracement.IconRaster' -as [type])){
Add-Type -TypeDefinition @"
using System;
namespace Retracement {
 public sealed class IconRaster {
    readonly int width,height;
    readonly double midX,midY,span;
    readonly byte[] blue;
    public IconRaster(byte[] bgra,int w,int h) {
        width=w;height=h;blue=new byte[w*h];
        int left=w,right=0,top=h,bottom=0;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            int i=y*w+x;
            byte v=blue[i]=bgra[i*4];
            if(v<140)continue;
            left=Math.Min(x,left);right=Math.Max(x,right);top=Math.Min(y,top);bottom=Math.Max(y,bottom);
        }
        if(right<=left||bottom<=top)throw new FormatException("No foreground in icon master.");
        midX=(left+right+1)*.5;midY=(top+bottom+1)*.5;span=Math.Max(right-left+1,bottom-top+1);
    }
    public byte[] Scale(int size) {
        var result=new byte[4*size*size];
        double step=span/(size*(size<=20?.686:size<=32?.648:.604));
        double r=size*.224;
        int n=(int)Math.Max(6,Math.Ceiling(step));
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            int alpha=0;double sum=0;
            for(int j=0;j<n;j++)for(int i=0;i<n;i++){
                double dx=x+(i+.5)/n-size/2.0,dy=y+(j+.5)/n-size/2.0;
                double ax=Math.Max(0,Math.Abs(dx)-size/2.0+r),ay=Math.Max(0,Math.Abs(dy)-size/2.0+r);
                if(ax*ax+ay*ay>r*r)continue;
                alpha++;
                int sx=(int)(midX+dx*step),sy=(int)(midY+dy*step);
                if(sx>=0&&sy>=0&&sx<width&&sy<height)
                    sum+=Math.Min(1,Math.Max(0,(blue[sy*width+sx]-32)/219.0));
            }
            if(alpha==0)continue;
            double m=sum/alpha;
            if(size<=24)m=Math.Pow(m,.85);
            int k=4*(y*size+x);
            result[k]=(byte)Math.Round(27+228*m);
            result[k+1]=(byte)Math.Round(15+240*m);
            result[k+2]=(byte)Math.Round(9+246*m);
            result[k+3]=(byte)Math.Round(255.0*alpha/(n*n));
        }
        return result;
    }
 }
}
"@
}
$pixel=[Drawing.Imaging.PixelFormat]::Format32bppArgb
$master=[Drawing.Bitmap]::new("$root\design\brand\khanda.png")
$rect=[Drawing.Rectangle]::new(0,0,$master.Width,$master.Height)
$data=$master.LockBits($rect,'ReadOnly',$pixel)
try{
    $raw=[byte[]]::new($data.Stride*$data.Height)
    [Runtime.InteropServices.Marshal]::Copy($data.Scan0,$raw,0,$raw.Length)
    $raster=[Retracement.IconRaster]::new($raw,$rect.Width,$rect.Height)
}finally{$master.UnlockBits($data);$master.Dispose()}
function ConvertTo-RetracementIconFrame([int]$Size){
    $img=[Drawing.Bitmap]::new($Size,$Size,$pixel)
    $stream=[IO.MemoryStream]::new()
    try{
        $data=$img.LockBits([Drawing.Rectangle]::new(0,0,$Size,$Size),'WriteOnly',$pixel)
        try{
            $frame=$raster.Scale($Size)
            [Runtime.InteropServices.Marshal]::Copy($frame,0,$data.Scan0,$frame.Length)
        }finally{$img.UnlockBits($data)}
        $img.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
        return ,$stream.ToArray()
    }finally{$stream.Dispose();$img.Dispose()}
}
[IO.File]::WriteAllBytes("$root\src\ui\mark.png",(ConvertTo-RetracementIconFrame 144))
$sizes=16,20,24,28,32,36,40,48,64,96,128,256
$bytes=[IO.MemoryStream]::new()
$writer=[IO.BinaryWriter]::new($bytes)
try{
    $writer.Write([int16]0);$writer.Write([int16]1);$writer.Write([int16]$sizes.Length)
    $offset=6+16*$sizes.Length
    $imgs=@()
    foreach($sz in $sizes){
        $png=ConvertTo-RetracementIconFrame $sz
        $imgs+=,$png
        $writer.Write([byte]($sz%256));$writer.Write([byte]($sz%256));$writer.Write([int16]0)
        $writer.Write([int16]1);$writer.Write([int16]32)
        $writer.Write([int]$png.Length);$writer.Write([int]$offset);$offset+=$png.Length
    }
    foreach($png in $imgs){$writer.Write([byte[]]$png)}
    [IO.File]::WriteAllBytes("$root\src\assets\retracement.ico",$bytes.ToArray())
}finally{$writer.Dispose();$bytes.Dispose()}


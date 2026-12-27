Add-Type -AssemblyName PresentationCore,WindowsBase
$brush=[System.Windows.Media.BrushConverter]::new()
$disk=[System.Windows.Media.DrawingVisual]::new()
$ctx=$disk.RenderOpen()
$ctx.DrawRoundedRectangle($brush.ConvertFromString('#006D5D'),$null,[Windows.Rect]::new(0,0,128,128),34,34)
$pen=[Windows.Media.Pen]::new($brush.ConvertFromString('#F5FFF9'),10)
$pen.StartLineCap=$pen.EndLineCap='Round'
$pen.LineJoin='Round'
$ctx.DrawGeometry($null,$pen,[Windows.Media.Geometry]::Parse('M 100,50 A 39,39 0 1 1 63,25'))
$mint=$brush.ConvertFromString('#AEF3CA')
$p=[Windows.Media.Pen]::new($mint,10)
$p.StartLineCap=$p.EndLineCap='Round'
$p.LineJoin='Round'
$ctx.DrawGeometry($null,$p,[Windows.Media.Geometry]::Parse('M 46,63 L 60,77 L 87,44'))
$ctx.DrawEllipse($mint,$null,[Windows.Point]::new(86,29),6,6)
$ctx.Close()
$images=@()
$sizes=@(16,20,24,32,40,48,64,128,256)
foreach($size in $sizes) {
 $b=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96*$size/128,96*$size/128,[Windows.Media.PixelFormats]::Pbgra32)
 $b.Render($disk)
 $e=[Windows.Media.Imaging.PngBitmapEncoder]::new()
 $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b))
 $s=[IO.MemoryStream]::new()
 $e.Save($s)
 $images+=,($s.ToArray())
 $s.Dispose()
}
$o=[System.IO.BinaryWriter]::new([System.IO.File]::Create((Join-Path $PSScriptRoot '..\src\FocusLedger.App\Assets\app.ico')))
try {
 $o.Write([uint16]0)
 $o.Write([uint16]1)
 $o.Write([uint16]$sizes.Count)
 $offset=6+16*$sizes.Count
 for($i=0;$i -lt $sizes.Count;$i++){
   $o.Write([byte]($sizes[$i]%256))
   $o.Write([byte]($sizes[$i]%256))
   $o.Write([uint16]0)
   $o.Write([uint16]1)
   $o.Write([uint16]32)
   $o.Write([int]$images[$i].Length)
   $o.Write([int]$offset)
   $offset+=$images[$i].Length
 }
 foreach($im in $images){$o.Write([byte[]]$im)}
} finally { $o.Dispose() }

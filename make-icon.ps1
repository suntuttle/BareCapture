Add-Type -AssemblyName System.Drawing
$frames = @()
foreach ($size in @(16,24,32,48,64,128,256)) {
    $bitmap = [Drawing.Bitmap]::new($size,$size)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.ScaleTransform($size/64.0,$size/64.0)
    $g.Clear([Drawing.Color]::Transparent)
    $shape = [Drawing.Drawing2D.GraphicsPath]::new()
    $shape.AddArc(2,2,16,16,180,90); $shape.AddArc(46,2,16,16,270,90)
    $shape.AddArc(46,46,16,16,0,90); $shape.AddArc(2,46,16,16,90,90); $shape.CloseFigure()
    $fill = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(34,54,85))
    $g.FillPath($fill,$shape)
    $pen = [Drawing.Pen]::new([Drawing.Color]::FromArgb(245,249,255),4)
    $pen.StartCap=[Drawing.Drawing2D.LineCap]::Round; $pen.EndCap=[Drawing.Drawing2D.LineCap]::Round
    $g.DrawLines($pen,[Drawing.PointF[]]@([Drawing.PointF]::new(17,27),[Drawing.PointF]::new(17,17),[Drawing.PointF]::new(27,17)))
    $g.DrawLines($pen,[Drawing.PointF[]]@([Drawing.PointF]::new(37,17),[Drawing.PointF]::new(47,17),[Drawing.PointF]::new(47,27)))
    $g.DrawLines($pen,[Drawing.PointF[]]@([Drawing.PointF]::new(17,37),[Drawing.PointF]::new(17,47),[Drawing.PointF]::new(27,47)))
    $pen.Color=[Drawing.Color]::FromArgb(89,192,235)
    $g.DrawLines($pen,[Drawing.PointF[]]@([Drawing.PointF]::new(37,47),[Drawing.PointF]::new(47,47),[Drawing.PointF]::new(47,37)))
    $dot=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(89,192,235));$g.FillEllipse($dot,28,28,8,8)
    $ms=[IO.MemoryStream]::new(); $bitmap.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
    $frames += ,@{ Size=$size; Data=$ms.ToArray() }
    $ms.Dispose();$dot.Dispose();$pen.Dispose();$fill.Dispose();$shape.Dispose();$g.Dispose();$bitmap.Dispose()
}
$path=Join-Path $PSScriptRoot 'CaptureTool/Assets/BareCapture.ico'
$stream=[IO.File]::Create($path);$writer=[IO.BinaryWriter]::new($stream)
try {
    $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$frames.Count)
    $offset=6+16*$frames.Count
    foreach($frame in $frames) {
        $dimension=if($frame.Size -eq 256){0}else{$frame.Size}
        $writer.Write([byte]$dimension);$writer.Write([byte]$dimension);$writer.Write([uint16]0)
        $writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([uint32]$frame.Data.Length);$writer.Write([uint32]$offset)
        $offset += $frame.Data.Length
    }
    foreach($frame in $frames){$writer.Write([byte[]]$frame.Data)}
} finally {$writer.Dispose();$stream.Dispose()}

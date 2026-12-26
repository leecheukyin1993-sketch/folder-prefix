# Draw the app's vector mark into a multi-resolution ICO using Windows GDI+.
param([Parameter(Mandatory)][string]$Path)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$sizes = 16,20,24,32,40,48,64,128,256
$images = New-Object 'System.Collections.Generic.List[byte[]]'
foreach ($size in $sizes) {
    $bmp = [Drawing.Bitmap]::new($size, $size)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.ScaleTransform($size/40.0, $size/40.0)
    $base = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(0,111,96))
    $tab = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(145,236,208))
    $shape = [Drawing.Drawing2D.GraphicsPath]::new()
    $shape.AddArc(1,1,19,19,180,90)
    $shape.AddArc(20,1,19,19,270,90)
    $shape.AddArc(20,20,19,19,0,90)
    $shape.AddArc(1,20,19,19,90,90)
    $shape.CloseFigure()
    $g.FillPath($base,$shape)
    $g.FillPolygon($tab,[Drawing.Point[]]@('6,10','16,10','20,14','34,14','34,19','6,19'))
    $g.FillPolygon([Drawing.Brushes]::White,[Drawing.Point[]]@('6,16','34,16','32,31','8,31'))
    $pen = [Drawing.Pen]::new($base,2.5)
    $pen.LineJoin = [Drawing.Drawing2D.LineJoin]::Round
    $pen.StartCap = $pen.EndCap = [Drawing.Drawing2D.LineCap]::Round
    $g.DrawLines($pen,[Drawing.Point[]]@('13,20','17,23','13,26'))
    $g.DrawLine($pen,21,26,26,26)
    $stream = [IO.MemoryStream]::new()
    $bmp.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    $images.Add($stream.ToArray())
    foreach ($obj in @($stream,$pen,$shape,$base,$tab,$g,$bmp)) { $obj.Dispose() }
}
$writer = [IO.BinaryWriter]::new([IO.File]::Create($Path))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i=0; $i -lt $sizes.Count; $i++) {
        $writer.Write([byte]($sizes[$i] % 256))
        $writer.Write([byte]($sizes[$i] % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$images[$i].Length)
        $writer.Write([int]$offset)
        $offset += $images[$i].Length
    }
    foreach ($image in $images) { $writer.Write($image) }
} finally { $writer.Dispose() }

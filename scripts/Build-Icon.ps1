# Regenerate PNG and multi-resolution ICO from the original geometry in assets/logo.svg.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$assets = Join-Path $PSScriptRoot '..\assets'
function New-RoundedShape([float]$x,[float]$y,[float]$w,[float]$h,[float]$r) {
    $p=[Drawing.Drawing2D.GraphicsPath]::new()
    $d=2*$r
    $p.AddArc($x,$y,$d,$d,180,90)
    $p.AddArc($x+$w-$d,$y,$d,$d,270,90)
    $p.AddArc($x+$w-$d,$y+$h-$d,$d,$d,0,90)
    $p.AddArc($x,$y+$h-$d,$d,$d,90,90)
    $p.CloseFigure()
    return $p
}
function New-LogoBytes([int]$size) {
    $image=[Drawing.Bitmap]::new($size,$size)
    $g=[Drawing.Graphics]::FromImage($image)
    $g.SmoothingMode='AntiAlias'
    $g.PixelOffsetMode='HighQuality'
    $g.ScaleTransform($size/128,$size/128)
    $gradient=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(3,3,122,122),[Drawing.ColorTranslator]::FromHtml('#656AF6'),[Drawing.ColorTranslator]::FromHtml('#4431B8'),[float]52)
    $top=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#5145D3'))
    $pen=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#BFC8FF'),8)
    $tile=New-RoundedShape 4 4 120 120 29
    $back=New-RoundedShape 24 28 63 51 10
    $front=New-RoundedShape 41 47 67 54 11
    $g.FillPath($gradient,$tile)
    $g.DrawPath($pen,$back)
    $g.FillPath($top,$front)
    $pen.Color=[Drawing.Color]::White
    $g.DrawPath($pen,$front)
    $pen.Color=[Drawing.ColorTranslator]::FromHtml('#83F2D7')
    $pen.StartCap='Round'
    $pen.EndCap='Round'
    $g.DrawLine($pen,58,74,91,74)
    $stream=[IO.MemoryStream]::new()
    $image.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
    $result=$stream.ToArray()
    foreach($object in @($stream,$gradient,$top,$pen,$tile,$back,$front,$g,$image)){$object.Dispose()}
    return ,$result
}
[IO.File]::WriteAllBytes((Join-Path $assets 'logo.png'),(New-LogoBytes 512))
$sizes=@(16,20,24,32,40,48,64,96,128,256)
$images=@{}
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $assets 'SnapStack.ico')))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset=6+16*$sizes.Count
    foreach($size in $sizes) {
        $images[$size]=New-LogoBytes $size
        $writer.Write([byte]($size%256))
        $writer.Write([byte]($size%256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$images[$size].Length)
        $writer.Write([int]$offset)
        $offset+=$images[$size].Length
    }
    foreach($size in $sizes){$writer.Write([byte[]]$images[$size])}
} finally { $writer.Dispose() }

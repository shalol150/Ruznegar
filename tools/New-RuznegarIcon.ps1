using namespace System.Drawing
using namespace System.Drawing.Drawing2D
using namespace System.IO

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$assets = Join-Path $PSScriptRoot '..\Ruznegar\Assets'

function Get-IconColor([string] $html) { [ColorTranslator]::FromHtml($html) }
function Draw-Panel($x, $y, $width, $height, $radius, $from, $to) {
    $path = [GraphicsPath]::new()
    $diameter = $radius * 2
    $path.AddArc($x,$y,$diameter,$diameter,180,90)
    $path.AddArc(($x+$width-$diameter),$y,$diameter,$diameter,270,90)
    $path.AddArc(($x+$width-$diameter),($y+$height-$diameter),$diameter,$diameter,0,90)
    $path.AddArc($x,($y+$height-$diameter),$diameter,$diameter,90,90)
    $path.CloseFigure()
    $fill = [LinearGradientBrush]::new([Rectangle]::new($x-1,$y-1,$width+2,$height+2),
        (Get-IconColor $from),(Get-IconColor $to),[single]68)
    $g.FillPath($fill,$path)
    $fill.Dispose()
    $path.Dispose()
}

# Draw in a 256-unit coordinate system with transparent corners.
function Export-Frame([int]$size) {
    $high = [Bitmap]::new(1024,1024)
    $g = [Graphics]::FromImage($high)
    $g.SmoothingMode = [SmoothingMode]::AntiAlias
    $g.ScaleTransform(4,4)
    Draw-Panel 10 34 220 202 40 '#5779CB' '#183675'
    Draw-Panel 10 26 220 202 40 '#FFFFFF' '#C7DDFB'
    $g.SetClip([Rectangle]::new(0,0,256,89))
    Draw-Panel 10 26 220 202 40 '#60BEFF' '#1B47EE'
    $g.ResetClip()
    foreach ($x in 57,159) {
        Draw-Panel ($x-5) 34 36 35 17 '#1842A7' '#2957C5'
        Draw-Panel $x 7 26 54 13 '#FFFFFF' '#C6E9FF'
    }
    foreach ($x in 38,91,144) {
        Draw-Panel $x 111 32 30 8 '#6599EE' '#3B61C4'
        if ($x -lt 144) { Draw-Panel $x 163 32 30 8 '#6599EE' '#3B61C4' }
    }
    $g.FillEllipse([SolidBrush]::new((Get-IconColor '#0C746E')),124,128,126,126)
    $badge = [LinearGradientBrush]::new([Rectangle]::new(122,118,132,132),
        (Get-IconColor '#43E6B8'),(Get-IconColor '#00A58A'),[single]64)
    $g.FillEllipse($badge,124,120,126,126)
    $badge.Dispose()
    $pen = [Pen]::new([Color]::White,18)
    $pen.StartCap = $pen.EndCap = [LineCap]::Round
    $pen.LineJoin = [LineJoin]::Round
    $g.DrawLines($pen,[Point[]]@([Point]::new(155,183),[Point]::new(177,205),[Point]::new(219,160)))
    $pen.Dispose()
    $g.Dispose()
    $frame = [Bitmap]::new($size,$size)
    $surface = [Graphics]::FromImage($frame)
    $surface.InterpolationMode = [InterpolationMode]::HighQualityBicubic
    $surface.PixelOffsetMode = [PixelOffsetMode]::Half
    $surface.DrawImage($high,[Rectangle]::new(0,0,$size,$size))
    $surface.Dispose()
    $high.Dispose()
    $stream = [MemoryStream]::new()
    $frame.Save($stream,[Imaging.ImageFormat]::Png)
    $frame.Dispose()
    $bytes = $stream.ToArray()
    $stream.Dispose()
    return ,$bytes
}

$sizes = @(16,20,24,32,40,48,64,96,128,256)
$frames = @{}
foreach ($size in $sizes) { $frames[$size] = Export-Frame $size }
[File]::WriteAllBytes((Join-Path $assets 'Ruznegar.png'),$frames[256])
$writer = [BinaryWriter]::new([File]::Create((Join-Path $assets 'Ruznegar.ico')))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    foreach ($size in $sizes) {
        $writer.Write([byte]($size % 256))
        $writer.Write([byte]($size % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frames[$size].Length)
        $writer.Write([uint32]$offset)
        $offset += $frames[$size].Length
    }
    foreach ($size in $sizes) { $writer.Write([byte[]]$frames[$size]) }
} finally { $writer.Dispose() }

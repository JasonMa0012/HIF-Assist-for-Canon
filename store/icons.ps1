# Draw the project's own two-curve mark. No image or font dependencies.
[CmdletBinding(DefaultParameterSetName='Exe')]
param(
    [Parameter(ParameterSetName='Exe')]
    [string]$IconFile=(Join-Path $PSScriptRoot 'HIFAssistForCanon.ico'),
    [Parameter(ParameterSetName='Listing', Mandatory=$true)]
    [string]$ListingIcon,
    [Parameter(ParameterSetName='Msix', Mandatory=$true)]
    [string]$Assets
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
function New-HifAssistLogo([int]$Size) {
    $bmp=[Drawing.Bitmap]::new($Size,$Size)
    $g=[Drawing.Graphics]::FromImage($bmp)
    $pen=[Drawing.Pen]::new([Drawing.Color]::FromArgb(255,237,85,145),3.6)
    $background=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255,27,23,31))
    $shape=[Drawing.Drawing2D.GraphicsPath]::new()
    $buf=[IO.MemoryStream]::new()
    try {
        $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::Half
        $g.ScaleTransform($Size/48.0,$Size/48.0)
        foreach ($corner in @(@(0,0,180),@(28,0,270),@(28,28,0),@(0,28,90))) {
            $shape.AddArc($corner[0],$corner[1],20,20,$corner[2],90)
        }
        $shape.CloseFigure()
        $g.FillPath($background,$shape)
        $pen.StartCap=[Drawing.Drawing2D.LineCap]::Round
        $pen.EndCap=[Drawing.Drawing2D.LineCap]::Round
        $g.TranslateTransform(4,4)
        $g.DrawArc($pen,4,4,32,32,60,300)
        $g.DrawLine($pen,27,27,36,36)
        $pen.Width=2.6
        $g.DrawBezier($pen,10,23,18,23,19,14,29,14)
        $g.DrawBezier($pen,12,28,20,28,21,19,30,19)
        $bmp.Save($buf,[Drawing.Imaging.ImageFormat]::Png)
        return ,$buf.ToArray()
    } finally {
        $buf.Dispose()
        $shape.Dispose()
        $background.Dispose()
        $pen.Dispose()
        $g.Dispose()
        $bmp.Dispose()
    }
}
if ($PSCmdlet.ParameterSetName -eq 'Listing') {
    [IO.File]::WriteAllBytes($ListingIcon,(New-HifAssistLogo 300))
    return
}
if ($PSCmdlet.ParameterSetName -eq 'Msix') {
    [void][IO.Directory]::CreateDirectory($Assets)
    foreach ($size in @(44,50,150)) {
        [IO.File]::WriteAllBytes((Join-Path $Assets "Logo$size.png"),(New-HifAssistLogo $size))
    }
    return
}

$sizes=@(16,24,32,48,64,128,256)
$buf=[IO.MemoryStream]::new()
$writer=[IO.BinaryWriter]::new($buf)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset=6+16*$sizes.Count
    $images=foreach ($size in $sizes) {
        $png=New-HifAssistLogo $size
        $writer.Write([byte]($size%256))
        $writer.Write([byte]($size%256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$png.Length)
        $writer.Write([int]$offset)
        $offset+=$png.Length
        ,$png
    }
    foreach ($image in $images) { $writer.Write([byte[]]$image) }
    [IO.File]::WriteAllBytes($IconFile,$buf.ToArray())
} finally {
    $writer.Dispose()
    $buf.Dispose()
}

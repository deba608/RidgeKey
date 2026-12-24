<#
.SYNOPSIS
    Writes ridgekey.ico, the documentation logo and the web preview favicon.

.DESCRIPTION
    The fingerprint comes from src/RidgeKey.App/Ui/FingerprintMark.cs, so the icon always matches
    the app. The tile colours match UiTheme.DrawAppIcon.
#>
param(
    [string]$OutDir = (Join-Path $PSScriptRoot '..\src\RidgeKey.App\Assets'),
    [string]$LogoPath = (Join-Path $PSScriptRoot '..\assets\ridgekey-logo.png'),
    [string]$FaviconPath = (Join-Path $PSScriptRoot '..\web-preview\public\favicon.png')
)

Add-Type -AssemblyName System.Drawing

$markSource = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '..\src\RidgeKey.App\Ui\FingerprintMark.cs')
$references = if ($PSVersionTable.PSEdition -eq 'Core') {
    'System.Drawing.Common', 'System.Drawing.Primitives', 'System.Collections', 'System.Runtime'
} else {
    'System.Drawing'
}
Add-Type -TypeDefinition $markSource -ReferencedAssemblies $references

function New-RoundedPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconBitmap([int]$size) {
    $bmp = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $path = New-RoundedPath 0 0 $size $size ($size * 0.225)
    $bg = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        [System.Drawing.RectangleF]::new(0, 0, $size, $size),
        [System.Drawing.Color]::FromArgb(22, 48, 90),
        [System.Drawing.Color]::FromArgb(11, 27, 51),
        [single]90.0)
    $g.FillPath($bg, $path)

    $share = if ($size -lt 40) { 0.125 } else { 0.17 }
    $inset = [single]($size * $share)
    $side = [single]($size - 2 * $inset)
    [RidgeKey.App.FingerprintMark]::Draw(
        $g,
        [System.Drawing.RectangleF]::new($inset, $inset, $side, $side),
        [System.Drawing.Color]::FromArgb(34, 211, 238))

    $bg.Dispose()
    $path.Dispose()
    $g.Dispose()
    return $bmp
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$outIco = Join-Path $OutDir 'ridgekey.ico'
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$pngs = @()
foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s
    $ms = [System.IO.MemoryStream]::new()
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += ,($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$fs = [System.IO.File]::Create($outIco)
$bw = [System.IO.BinaryWriter]::new($fs)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $len = $pngs[$i].Length
    if ($s -ge 256) { $dim = [byte]0 } else { $dim = [byte]$s }
    $bw.Write($dim)
    $bw.Write($dim)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$len)
    $bw.Write([uint32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Flush(); $bw.Dispose(); $fs.Dispose()
Write-Host "Wrote $outIco ($((Get-Item $outIco).Length) bytes)"

foreach ($png in @(@($LogoPath, 256), @($FaviconPath, 96))) {
    if ($png[0]) {
        $bmp = New-IconBitmap $png[1]
        $bmp.Save([System.IO.Path]::GetFullPath($png[0]), [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        Write-Host "Wrote $($png[0])"
    }
}

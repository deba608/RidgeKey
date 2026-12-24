param(
    [string]$OutDir = (Join-Path $PSScriptRoot '..\src\RidgeKey.App\Assets'),
    [string]$PreviewPath = ''
)

Add-Type -AssemblyName System.Drawing

function New-RectF([single]$x, [single]$y, [single]$w, [single]$h) {
    return [System.Drawing.RectangleF]::new($x, $y, $w, $h)
}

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
    $sf = [single]$size

    # Card background
    $inset = [single]($sf * 0.035)
    $path = New-RoundedPath $inset $inset ($sf - 2 * $inset) ($sf - 2 * $inset) ([single]($sf * 0.22))
    $full = New-RectF 0 0 $sf $sf
    $bg = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        $full,
        [System.Drawing.Color]::FromArgb(255, 17, 30, 56),
        [System.Drawing.Color]::FromArgb(255, 5, 9, 18),
        [single]90.0)
    $g.FillPath($bg, $path)
    $bg.Dispose()

    # Subtle border
    $borderWidth = [single][Math]::Max(1.0, $sf * 0.028)
    $borderPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(210, 38, 70, 112), $borderWidth)
    $g.DrawPath($borderPen, $path)
    $borderPen.Dispose()

    # Soft glow behind the print
    $cx = [single]($sf * 0.5)
    $cy = [single]($sf * 0.505)
    $glowR = [single]($sf * 0.37)
    $glowRect = New-RectF ($cx - $glowR) ($cy - $glowR) (2 * $glowR) (2 * $glowR)
    $glowBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(26, 34, 211, 238))
    $g.FillEllipse($glowBrush, $glowRect)
    $glowBrush.Dispose()

    # Fingerprint arcs
    if ($sf -le 20) { $arcCount = 3 } elseif ($sf -le 40) { $arcCount = 4 } else { $arcCount = 5 }
    $penWidth = [single][Math]::Max(1.15, $sf * 0.038)
    for ($i = 0; $i -lt $arcCount; $i++) {
        $rx = [single]($sf * (0.295 - $i * 0.053))
        $ry = [single]($sf * (0.345 - $i * 0.061))
        $ay = [single]($cy + $i * $sf * 0.012)
        $arcRect = New-RectF ($cx - $rx) ($ay - $ry) (2 * $rx) (2 * $ry)
        $col = [System.Drawing.Color]::FromArgb(255, 103, 232, 249)
        if ($i -eq $arcCount - 1) { $col = [System.Drawing.Color]::FromArgb(255, 34, 211, 238) }
        $pen = [System.Drawing.Pen]::new($col, $penWidth)
        $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $g.DrawArc($pen, $arcRect, [single]148.0, [single]244.0)
        $pen.Dispose()
    }

    # Core ridge
    $coreRx = [single]($sf * 0.045)
    $coreRy = [single]($sf * 0.030)
    $coreCy = [single]($sf * 0.625)
    $coreRect = New-RectF ($cx - $coreRx) ($coreCy - $coreRy) (2 * $coreRx) (2 * $coreRy)
    $coreWidth = [single][Math]::Max(1.0, $sf * 0.034)
    $corePen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 34, 211, 238), $coreWidth)
    $corePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $corePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawArc($corePen, $coreRect, [single]200.0, [single]140.0)
    $corePen.Dispose()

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

if ($PreviewPath) {
    $big = New-IconBitmap 512
    $big.Save($PreviewPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $big.Dispose()
    Write-Host "Wrote preview $PreviewPath"
}

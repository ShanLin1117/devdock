# 產生 DevDock 圖示（src/DevDock.App/Assets/devdock.ico）
#
# 設計「Dock」：藍色圓角底，底座上排著三個工具，中間黃色那個代表正在啟動。
# 以 32×32 為設計格線；16 px 另外做像素對齊的版本，避免縮小後糊掉。
# 修改設計後執行：pwsh tools/generate-icon.ps1
#
# ICO 內的每個尺寸都以 PNG 儲存（Windows Vista 起支援）。

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$Blue = [System.Drawing.Color]::FromArgb(0x1D, 0x4E, 0xD8)
$White = [System.Drawing.Color]::White
$Bar = [System.Drawing.Color]::FromArgb(235, 255, 255, 255)
$Amber = [System.Drawing.Color]::FromArgb(0xFB, 0xBF, 0x24)

function New-RoundedRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = [Math]::Min($r * 2, [Math]::Min($w, $h))
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Fill($g, $color, $x, $y, $w, $h, $r) {
    $brush = New-Object System.Drawing.SolidBrush($color)
    $path = New-RoundedRect $x $y $w $h $r
    $g.FillPath($brush, $path)
    $path.Dispose(); $brush.Dispose()
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    if ($size -le 16) {
        # 16 px：整數座標，邊緣清楚
        Fill $g $Blue 0 0 16 16 3.5
        Fill $g $White 2 5 3 4 0.8
        Fill $g $Amber 6 3 4 6 0.8
        Fill $g $White 11 5 3 4 0.8
        Fill $g $Bar 2 11 12 2 1
    }
    else {
        $s = $size / 32.0
        Fill $g $Blue 0 0 (32 * $s) (32 * $s) (7 * $s)
        Fill $g $White (6 * $s) (9 * $s) (6 * $s) (8 * $s) (1.5 * $s)
        Fill $g $Amber (13 * $s) (6 * $s) (6 * $s) (11 * $s) (1.5 * $s)
        Fill $g $White (20 * $s) (9 * $s) (6 * $s) (8 * $s) (1.5 * $s)
        Fill $g $Bar (4 * $s) (20 * $s) (24 * $s) (5 * $s) (2.5 * $s)
    }

    $g.Dispose()
    return $bmp
}

$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root 'src/DevDock.App/Assets'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$icoPath = Join-Path $outDir 'devdock.ico'

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$images = foreach ($size in $sizes) {
    $bmp = New-IconBitmap $size
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    [pscustomobject]@{ Size = $size; Bytes = $ms.ToArray() }
}

# ICO 格式：ICONDIR（6 bytes）+ 每個尺寸一筆 ICONDIRENTRY（16 bytes）+ 影像資料
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter($out)
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($img in $images) {
    $dim = if ($img.Size -ge 256) { 0 } else { $img.Size }
    $w.Write([byte]$dim); $w.Write([byte]$dim)
    $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$img.Bytes.Length); $w.Write([uint32]$offset)
    $offset += $img.Bytes.Length
}
foreach ($img in $images) { $w.Write($img.Bytes) }
$w.Flush()
[System.IO.File]::WriteAllBytes($icoPath, $out.ToArray())
$w.Dispose()

Write-Host "已產生 $icoPath（$($sizes -join '、') px）"

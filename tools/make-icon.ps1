# アプリアイコン（app.ico）を生成する。
# 重なった3つの吹き出しを緑・青・オレンジで塗り分けたデザイン。
# 使い方: powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
param(
    [string]$OutFile = "$PSScriptRoot\..\src\AIMultiBrowser\Assets\app.ico"
)

Add-Type -AssemblyName System.Drawing

function New-BubblePath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r, [bool]$tailLeft) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    if ($tailLeft) {
        $p.AddLine($x + $w * 0.45, $y + $h, $x + $w * 0.22, $y + $h + $h * 0.32)
        $p.AddLine($x + $w * 0.22, $y + $h + $h * 0.32, $x + $w * 0.22, $y + $h)
    } else {
        $p.AddLine($x + $w * 0.78, $y + $h, $x + $w * 0.78, $y + $h + $h * 0.32)
        $p.AddLine($x + $w * 0.78, $y + $h + $h * 0.32, $x + $w * 0.55, $y + $h)
    }
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconPng([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$size
    $outline = [Math]::Max(1.0, $s / 16.0)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), $outline
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $green  = [System.Drawing.Color]::FromArgb(255, 0x22, 0xC5, 0x5E)
    $blue   = [System.Drawing.Color]::FromArgb(255, 0x3B, 0x82, 0xF6)
    $orange = [System.Drawing.Color]::FromArgb(255, 0xF9, 0x73, 0x16)

    if ($size -le 16) {
        # 小さいサイズは2つの吹き出しに簡略化して形を保つ
        $bubbles = @(
            @{ X = 0.03; Y = 0.06; W = 0.66; H = 0.48; C = $green;  L = $true },
            @{ X = 0.31; Y = 0.36; W = 0.66; H = 0.44; C = $blue;   L = $false }
        )
    } else {
        $bubbles = @(
            @{ X = 0.04; Y = 0.04; W = 0.60; H = 0.40; C = $green;  L = $true },
            @{ X = 0.36; Y = 0.22; W = 0.60; H = 0.38; C = $blue;   L = $false },
            @{ X = 0.12; Y = 0.46; W = 0.60; H = 0.36; C = $orange; L = $true }
        )
    }

    foreach ($b in $bubbles) {
        $path = New-BubblePath ($b.X * $s) ($b.Y * $s) ($b.W * $s) ($b.H * $s) ([Math]::Max(1.5, $b.H * $s * 0.35)) $b.L
        $brush = New-Object System.Drawing.SolidBrush $b.C
        $g.FillPath($brush, $path)
        $g.DrawPath($pen, $path)
        $brush.Dispose(); $path.Dispose()
    }

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return ,$ms.ToArray()
}

$sizes = 16, 24, 32, 48, 256
$images = @()
foreach ($sz in $sizes) { $images += ,(New-IconPng $sz) }

$dir = Split-Path -Parent $OutFile
if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }

$fs = [System.IO.File]::Create($OutFile)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]; $data = $images[$i]
    $dim = if ($sz -ge 256) { 0 } else { $sz }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length); $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($data in $images) { $bw.Write($data) }
$bw.Close()
Write-Output "Created: $OutFile"

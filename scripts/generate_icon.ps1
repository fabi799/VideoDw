#Requires -Version 5.1
<#
.SYNOPSIS
    Genera assets/app.ico multi-resolucion (16, 24, 32, 48, 64, 128 y 256 px)
    a partir de assets/icon_source.png eliminando el fondo blanco exterior
    sin modificar la imagen fuente.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$repoRoot = Split-Path -Parent $PSScriptRoot
$sourcePath = Join-Path $repoRoot 'assets\icon_source.png'
$outputPath = Join-Path $repoRoot 'assets\app.ico'

if (-not (Test-Path -LiteralPath $sourcePath)) {
    throw "No se encontro la imagen origen en: $sourcePath"
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)

$origImage = [System.Drawing.Image]::FromFile($sourcePath)
$src = New-Object System.Drawing.Bitmap($origImage.Width, $origImage.Height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$gInit = [System.Drawing.Graphics]::FromImage($src)
$gInit.DrawImage($origImage, 0, 0, $origImage.Width, $origImage.Height)
$gInit.Dispose()
$origImage.Dispose()

$w = $src.Width
$h = $src.Height

# BFS flood-fill from image border to remove exterior white background only (preserves interior white arrow)
$visited = New-Object 'bool[,]' $w, $h
$cleared = New-Object 'bool[,]' $w, $h
$queue = New-Object System.Collections.Generic.Queue[System.Drawing.Point]

function Test-NearWhite([System.Drawing.Color]$c) {
    return ($c.A -lt 20) -or ($c.R -gt 235 -and $c.G -gt 235 -and $c.B -gt 235)
}

for ($x = 0; $x -lt $w; $x++) {
    foreach ($y in @(0, ($h - 1))) {
        if (-not $visited[$x, $y] -and (Test-NearWhite ($src.GetPixel($x, $y)))) {
            $visited[$x, $y] = $true
            $queue.Enqueue((New-Object System.Drawing.Point($x, $y)))
        }
    }
}
for ($y = 0; $y -lt $h; $y++) {
    foreach ($x in @(0, ($w - 1))) {
        if (-not $visited[$x, $y] -and (Test-NearWhite ($src.GetPixel($x, $y)))) {
            $visited[$x, $y] = $true
            $queue.Enqueue((New-Object System.Drawing.Point($x, $y)))
        }
    }
}

$dirs = @(@(1,0), @(-1,0), @(0,1), @(0,-1))
while ($queue.Count -gt 0) {
    $pt = $queue.Dequeue()
    $cleared[$pt.X, $pt.Y] = $true
    $src.SetPixel($pt.X, $pt.Y, [System.Drawing.Color]::FromArgb(0, 0, 0, 0))

    foreach ($d in $dirs) {
        $nx = $pt.X + $d[0]
        $ny = $pt.Y + $d[1]
        if ($nx -ge 0 -and $nx -lt $w -and $ny -ge 0 -and $ny -lt $h -and -not $visited[$nx, $ny]) {
            if (Test-NearWhite ($src.GetPixel($nx, $ny))) {
                $visited[$nx, $ny] = $true
                $queue.Enqueue((New-Object System.Drawing.Point($nx, $ny)))
            }
        }
    }
}

# Soften 1-2px anti-aliased pink/white fringe adjacent to exterior transparent pixels
for ($pass = 0; $pass -lt 2; $pass++) {
    $toAdjust = New-Object System.Collections.Generic.List[object]
    for ($y = 0; $y -lt $h; $y++) {
        for ($x = 0; $x -lt $w; $x++) {
            if ($cleared[$x, $y]) { continue }
            $adjTransparent = $false
            foreach ($d in $dirs) {
                $nx = $x + $d[0]
                $ny = $y + $d[1]
                if ($nx -ge 0 -and $nx -lt $w -and $ny -ge 0 -and $ny -lt $h -and $cleared[$nx, $ny]) {
                    $adjTransparent = $true
                    break
                }
            }
            if (-not $adjTransparent) { continue }

            $c = $src.GetPixel($x, $y)
            $minGB = [Math]::Min($c.G, $c.B)
            if ($c.R -gt 180 -and $minGB -gt 35 -and [Math]::Abs($c.G - $c.B) -lt 35) {
                $alpha = [Math]::Max(0, [Math]::Min(255, 255 - $minGB))
                $toAdjust.Add([PSCustomObject]@{ X = $x; Y = $y; A = $alpha; R = [Math]::Min(255, [int]$c.R) })
            }
        }
    }
    foreach ($item in $toAdjust) {
        if ($item.A -le 12) {
            $cleared[$item.X, $item.Y] = $true
            $src.SetPixel($item.X, $item.Y, [System.Drawing.Color]::FromArgb(0, 0, 0, 0))
        } else {
            $src.SetPixel($item.X, $item.Y, [System.Drawing.Color]::FromArgb($item.A, 254, 0, 0))
        }
    }
}

# Compute tight bounding box of visible content
$minX = $w; $minY = $h; $maxX = 0; $maxY = 0
for ($y = 0; $y -lt $h; $y++) {
    for ($x = 0; $x -lt $w; $x++) {
        if ($src.GetPixel($x, $y).A -gt 10) {
            if ($x -lt $minX) { $minX = $x }
            if ($y -lt $minY) { $minY = $y }
            if ($x -gt $maxX) { $maxX = $x }
            if ($y -gt $maxY) { $maxY = $y }
        }
    }
}

$contentW = $maxX - $minX + 1
$contentH = $maxY - $minY + 1
$maxDim = [Math]::Max($contentW, $contentH)
$pad = [int][Math]::Ceiling($maxDim * 0.04)
$canvasSize = $maxDim + ($pad * 2)

$square = New-Object System.Drawing.Bitmap($canvasSize, $canvasSize, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$gSq = [System.Drawing.Graphics]::FromImage($square)
$gSq.Clear([System.Drawing.Color]::Transparent)
$gSq.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
$gSq.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$gSq.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
$gSq.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

$destX = [int](($canvasSize - $contentW) / 2)
$destY = [int](($canvasSize - $contentH) / 2)
$srcRect = New-Object System.Drawing.Rectangle($minX, $minY, $contentW, $contentH)
$dstRect = New-Object System.Drawing.Rectangle($destX, $destY, $contentW, $contentH)
$gSq.DrawImage($src, $dstRect, $srcRect, [System.Drawing.GraphicsUnit]::Pixel)
$gSq.Dispose()
$src.Dispose()

# Render each target size as PNG bytes
$frames = New-Object System.Collections.Generic.List[object]
foreach ($size in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.DrawImage($square, 0, 0, $size, $size)
    $g.Dispose()

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()
    $ms.Dispose()
    $bmp.Dispose()

    $frames.Add([PSCustomObject]@{ Size = $size; Bytes = $bytes })
}
$square.Dispose()

# Assemble multi-resolution ICO binary (PNG-encoded entries, Vista+/Win10/11/WPF standard)
$outStream = New-Object System.IO.FileStream($outputPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$writer = New-Object System.IO.BinaryWriter($outStream)

try {
    # ICONDIR header (6 bytes)
    $writer.Write([UInt16]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]$frames.Count)

    $offset = [UInt32](6 + (16 * $frames.Count))
    foreach ($frame in $frames) {
        $dimByte = if ($frame.Size -ge 256) { [byte]0 } else { [byte]$frame.Size }
        $writer.Write($dimByte)                 # Width
        $writer.Write($dimByte)                 # Height
        $writer.Write([byte]0)                  # ColorCount
        $writer.Write([byte]0)                  # Reserved
        $writer.Write([UInt16]1)                # Planes
        $writer.Write([UInt16]32)               # BitCount
        $writer.Write([UInt32]$frame.Bytes.Length) # BytesInRes
        $writer.Write($offset)                  # ImageOffset
        $offset += [UInt32]$frame.Bytes.Length
    }

    foreach ($frame in $frames) {
        $writer.Write($frame.Bytes)
    }
}
finally {
    $writer.Dispose()
    $outStream.Dispose()
}

# Quick verification load
$verifyIcon = New-Object System.Drawing.Icon($outputPath)
$verifyIcon.Dispose()

Write-Host "Icono multi-resolucion generado correctamente en: $outputPath"
Write-Host ("Resoluciones incluidas: " + (($sizes | ForEach-Object { "${_}x${_}" }) -join ', '))

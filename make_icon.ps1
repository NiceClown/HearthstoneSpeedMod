# Generates src\Assets\app.ico - the SpeedMod launcher icon.
#
# Design: a Hearthstone-style fantasy card
#   - golden beveled frame (fantasy / card game),
#   - deep arcane-blue card face with a soft glow,
#   - white double chevron = "speed up".
#
# The card silhouette is what makes it read as Hearthstone, the chevrons
# carry the meaning. Details are dropped at small sizes so 16x16 stays clean.
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File .\make_icon.ps1
#   $env:SPEEDMOD_ICON_PREVIEW=1  -> also writes a PNG preview sheet

[CmdletBinding()]
param(
    [string]$OutFile = ''
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $OutFile) {
    $OutFile = Join-Path $root 'src\Assets\app.ico'
}

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)

function New-RoundedPath {
    param(
        [single]$X, [single]$Y, [single]$W, [single]$H, [single]$R
    )

    if ($W -le 0 -or $H -le 0) { return $null }
    $R = [Math]::Min($R, [Math]::Min($W, $H) / 2.0)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    if ($R -le 0.01) {
        $path.AddRectangle((New-Object System.Drawing.RectangleF($X, $Y, $W, $H)))
        return $path
    }

    $d = $R * 2
    $path.AddArc($X, $Y, $d, $d, 180, 90)
    $path.AddArc(($X + $W - $d), $Y, $d, $d, 270, 90)
    $path.AddArc(($X + $W - $d), ($Y + $H - $d), $d, $d, 0, 90)
    $path.AddArc($X, ($Y + $H - $d), $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

# --- palette --------------------------------------------------------------
function C([int]$r, [int]$g, [int]$b) { return [System.Drawing.Color]::FromArgb(255, $r, $g, $b) }
function A([int]$a, [int]$r, [int]$g, [int]$b) { return [System.Drawing.Color]::FromArgb($a, $r, $g, $b) }

$goldLight = C 246 214 129
$goldMid   = C 205 155 58
$goldDark  = C 120 79 20

$cardTop    = C 62 106 196
$cardBottom = C 20 32 74
$cardGlow   = C 92 148 236

function New-IconBitmap {
    param([int]$Size)

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)

        $S = [single]$Size

        # Card geometry: portrait rectangle, like a physical Hearthstone card.
        $cardW = $S * 0.76
        $cardH = $S * 0.90
        $x0 = ($S - $cardW) / 2.0
        $y0 = ($S - $cardH) / 2.0
        $radius = $S * 0.10

        $border = [single][Math]::Max(1.0, $S * 0.065)
        # Small sizes need a thinner frame: the card face must stay readable.
        if ($Size -lt 32) { $border = [single][Math]::Max(0.9, $S * 0.055) }

        # ---------- soft drop shadow (hidden at 16px, it would just blur) ----
        if ($Size -ge 24) {
            $shadowOffset = $S * 0.035
            $shadow = New-RoundedPath ($x0 + $shadowOffset * 0.4) ($y0 + $shadowOffset) $cardW $cardH $radius
            $shadowBrush = New-Object System.Drawing.SolidBrush((A 70 0 0 0))
            $g.FillPath($shadowBrush, $shadow)
            $shadowBrush.Dispose()
            $shadow.Dispose()
        }

        # ---------- golden frame --------------------------------------------
        $framePath = New-RoundedPath $x0 $y0 $cardW $cardH $radius
        $frameRect = New-Object System.Drawing.RectangleF($x0, $y0, $cardW, $cardH)
        $frameBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            $frameRect, $goldLight, $goldDark, [System.Drawing.Drawing2D.LinearGradientMode]::Vertical)
        # A bright band in the middle gives the metal a beveled look.
        $blend = New-Object System.Drawing.Drawing2D.ColorBlend(4)
        $blend.Colors = @($goldLight, $goldMid, $goldLight, $goldDark)
        $blend.Positions = @(0.0, 0.35, 0.55, 1.0)
        $frameBrush.InterpolationColors = $blend
        $g.FillPath($frameBrush, $framePath)
        $frameBrush.Dispose()

        # ---------- card face ------------------------------------------------
        $ix = $x0 + $border
        $iy = $y0 + $border
        $iw = $cardW - 2 * $border
        $ih = $cardH - 2 * $border
        $innerRadius = [single][Math]::Max(0.5, $radius - $border * 0.5)
        $facePath = New-RoundedPath $ix $iy $iw $ih $innerRadius

        $faceRect = New-Object System.Drawing.RectangleF($ix, $iy, $iw, $ih)
        $faceBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            $faceRect, $cardTop, $cardBottom, [System.Drawing.Drawing2D.LinearGradientMode]::Vertical)
        $g.FillPath($faceBrush, $facePath)
        $faceBrush.Dispose()

        # Arcane glow in the middle of the card face.
        if ($iw -gt 2 -and $ih -gt 2) {
            $glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
            $glowPath.AddEllipse($ix, ($iy + $ih * 0.12), $iw, ($ih * 0.76))
            $glowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
            $glowBrush.CenterColor = (A 165 $cardGlow.R $cardGlow.G $cardGlow.B)
            $glowBrush.SurroundColors = @((A 0 $cardGlow.R $cardGlow.G $cardGlow.B))
            $g.FillPath($glowBrush, $glowPath)
            $glowBrush.Dispose()
            $glowPath.Dispose()
        }

        # ---------- inner hairline frame --------------------------------------
        # The thin second border is what makes it read as a real card, not a tile.
        if ($Size -ge 40) {
            $hairInset = $border * 0.55
            $hx = $ix + $hairInset
            $hy = $iy + $hairInset
            $hw = $iw - 2 * $hairInset
            $hh = $ih - 2 * $hairInset
            if ($hw -gt 1 -and $hh -gt 1) {
                $hairPath = New-RoundedPath $hx $hy $hw $hh ([single][Math]::Max(0.5, $innerRadius * 0.8))
                $hairPen = New-Object System.Drawing.Pen((A 115 $goldLight.R $goldLight.G $goldLight.B),
                    [single][Math]::Max(0.5, $S * 0.008))
                $g.DrawPath($hairPen, $hairPath)
                $hairPen.Dispose()
                $hairPath.Dispose()
            }
        }

        # ---------- fast-forward chevrons ------------------------------------
        # Kept as two separate triangles with a real gap so they never merge at 16x16.
        $gap = [single][Math]::Max(1.0, $S * 0.055)
        $totalW = $cardW * 0.56
        # At 16-24 px the chevrons must dominate the face, otherwise it reads as a blank card.
        if ($Size -lt 32) {
            $totalW = $cardW * 0.68
            $gap = [single][Math]::Max(0.9, $S * 0.04)
        }
        $triW = ($totalW - $gap) / 2.0
        $left = ($S - $totalW) / 2.0
        $topY = $S * 0.335
        $bottomY = $S * 0.665
        $midY = $S * 0.5
        if ($Size -lt 32) {
            $topY = $S * 0.30
            $bottomY = $S * 0.70
        }

        # Dark inner shadow first: gives the chevrons some depth on the glow.
        if ($Size -ge 32) {
            $shadowBrush = New-Object System.Drawing.SolidBrush((A 90 8 16 40))
            for ($i = 0; $i -lt 2; $i++) {
                $x = $left + $i * ($triW + $gap)
                $offset = [single]($S * 0.018)
                $points = @(
                    (New-Object System.Drawing.PointF($x, ($topY + $offset))),
                    (New-Object System.Drawing.PointF(($x + $triW), ($midY + $offset))),
                    (New-Object System.Drawing.PointF($x, ($bottomY + $offset)))
                )
                $g.FillPolygon($shadowBrush, $points)
            }
            $shadowBrush.Dispose()
        }

        $chevronBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.RectangleF($left, $topY, $totalW, ($bottomY - $topY))),
            (C 255 255 255), (C 214 232 255),
            [System.Drawing.Drawing2D.LinearGradientMode]::Vertical)

        for ($i = 0; $i -lt 2; $i++) {
            $x = $left + $i * ($triW + $gap)
            $points = @(
                (New-Object System.Drawing.PointF($x, $topY)),
                (New-Object System.Drawing.PointF(($x + $triW), $midY)),
                (New-Object System.Drawing.PointF($x, $bottomY))
            )
            $g.FillPolygon($chevronBrush, $points)
        }
        $chevronBrush.Dispose()

        # ---------- top gem ---------------------------------------------------
        # A tiny gold-framed gem, the classic fantasy-card ornament.
        # Only drawn when there are enough pixels to show it as a gem.
        if ($Size -ge 32) {
            $gemH = $S * 0.085
            $gemW = $gemH * 1.15
            $gemX = ($S - $gemW) / 2.0
            $gemY = $y0 + $border - $gemH * 0.15

            $gemPath = New-Object System.Drawing.Drawing2D.GraphicsPath
            # Diamond-ish ellipse reads better than a circle at these sizes.
            $gemPath.AddEllipse($gemX, $gemY, $gemW, $gemH)
            $gemBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($gemPath)
            $gemBrush.CenterColor = (C 190 245 255)
            $gemBrush.SurroundColors = @((C 32 92 176))
            $g.FillPath($gemBrush, $gemPath)
            $gemBrush.Dispose()
            $gemPath.Dispose()

            $gemRing = New-Object System.Drawing.Pen($goldDark, [single][Math]::Max(1.0, $S * 0.014))
            $gemRingPath = New-Object System.Drawing.Drawing2D.GraphicsPath
            $gemRingPath.AddEllipse($gemX, $gemY, $gemW, $gemH)
            $g.DrawPath($gemRing, $gemRingPath)
            $gemRing.Dispose()
            $gemRingPath.Dispose()
        }

        # ---------- sheen ------------------------------------------------------
        # A diagonal light sweep across the face, the "painted art" feel.
        if ($Size -ge 48) {
            $sheenPath = New-RoundedPath $ix $iy $iw $ih $innerRadius
            $sheenBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
                $faceRect, (A 46 255 255 255), (A 0 255 255 255),
                [System.Drawing.Drawing2D.LinearGradientMode]::ForwardDiagonal)
            $blend2 = New-Object System.Drawing.Drawing2D.ColorBlend(3)
            $blend2.Colors = @((A 0 255 255 255), (A 42 255 255 255), (A 0 255 255 255))
            $blend2.Positions = @(0.0, 0.42, 1.0)
            $sheenBrush.InterpolationColors = $blend2
            $g.FillPath($sheenBrush, $sheenPath)
            $sheenBrush.Dispose()
            $sheenPath.Dispose()
        }

        # ---------- frame edge -------------------------------------------------
        # Thin dark outline keeps the icon readable on light backgrounds.
        $edge = New-Object System.Drawing.Pen((A 150 62 40 8), [single][Math]::Max(0.6, $S * 0.012))
        $g.DrawPath($edge, $framePath)
        $edge.Dispose()

        $framePath.Dispose()
        $facePath.Dispose()
    }
    finally {
        $g.Dispose()
    }

    return $bmp
}

function Get-IconDib {
    param([System.Drawing.Bitmap]$Bitmap)

    $width = $Bitmap.Width
    $height = $Bitmap.Height

    $buffer = New-Object System.IO.MemoryStream
    $writer = New-Object System.IO.BinaryWriter($buffer)

    # BITMAPINFOHEADER: height is doubled because of the AND mask.
    $writer.Write([int]40)
    $writer.Write([int]$width)
    $writer.Write([int]($height * 2))
    $writer.Write([int16]1)
    $writer.Write([int16]32)
    $writer.Write([int]0)
    $writer.Write([int]($width * $height * 4))
    $writer.Write([int]0)
    $writer.Write([int]0)
    $writer.Write([int]0)
    $writer.Write([int]0)

    # XOR pixels, bottom-up BGRA.
    for ($y = $height - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $width; $x++) {
            $c = $Bitmap.GetPixel($x, $y)
            $writer.Write([byte]$c.B)
            $writer.Write([byte]$c.G)
            $writer.Write([byte]$c.R)
            $writer.Write([byte]$c.A)
        }
    }

    # AND mask, all zero (alpha channel already carries transparency).
    $maskRow = [int]([Math]::Floor(($width + 31) / 32) * 4)
    $zeros = New-Object 'byte[]' $maskRow
    for ($y = 0; $y -lt $height; $y++) {
        $writer.Write($zeros)
    }

    $writer.Flush()
    $bytes = $buffer.ToArray()
    $writer.Dispose()
    $buffer.Dispose()
    return $bytes
}

# ---- build the .ico ------------------------------------------------------
$images = @()
foreach ($size in $sizes) {
    $bmp = New-IconBitmap -Size $size
    try {
        # Large frames are stored as PNG inside the .ico (supported since Vista):
        # raw 32-bit DIB would make the icon ~380 KB heavier for no benefit.
        if ($size -ge 128) {
            $pngStream = New-Object System.IO.MemoryStream
            $bmp.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
            $data = $pngStream.ToArray()
            $pngStream.Dispose()
        }
        else {
            $data = Get-IconDib -Bitmap $bmp
        }

        $images += [pscustomobject]@{ Size = $size; Data = $data }
    }
    finally {
        $bmp.Dispose()
    }
}

$dir = Split-Path -Parent $OutFile
if (-not (Test-Path $dir)) {
    New-Item -ItemType Directory -Force $dir | Out-Null
}

$stream = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter($stream)

# ICONDIR
$writer.Write([int16]0)
$writer.Write([int16]1)
$writer.Write([int16]$images.Count)

$offset = 6 + 16 * $images.Count
$entries = @()
foreach ($image in $images) {
    $dim = if ($image.Size -ge 256) { 0 } else { $image.Size }
    $writer.Write([byte]$dim)
    $writer.Write([byte]$dim)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([int16]1)
    $writer.Write([int16]32)
    $writer.Write([int]$image.Data.Length)
    $writer.Write([int]$offset)

    $entries += $image
    $offset += $image.Data.Length
}

foreach ($image in $entries) {
    # Cast explicitly: PowerShell otherwise binds to Write(byte) and truncates the array.
    $writer.Write([byte[]]$image.Data)
}

$writer.Flush()
[System.IO.File]::WriteAllBytes($OutFile, $stream.ToArray())
$writer.Dispose()
$stream.Dispose()

Write-Host "Icon written: $OutFile"
Write-Host ("Sizes: " + ($sizes -join ', ') + "   total: " + (Get-Item $OutFile).Length + " bytes")

# ---- optional preview strip (for visual checks) --------------------------
if ($env:SPEEDMOD_ICON_PREVIEW) {
    $previewSizes = @(16, 24, 32, 48, 64, 128)
    $pad = 12
    $scaled = 128
    $w = ($scaled + $pad) * $previewSizes.Count + $pad
    $h = $scaled + 2 * $pad

    $sheet = New-Object System.Drawing.Bitmap($w, $h)
    $sg = [System.Drawing.Graphics]::FromImage($sheet)
    try {
        $sg.Clear([System.Drawing.Color]::FromArgb(238, 240, 244))
        $sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
        $sg.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half

        $x = $pad
        foreach ($size in $previewSizes) {
            $bmp = New-IconBitmap -Size $size
            try {
                $sg.DrawImage($bmp, (New-Object System.Drawing.Rectangle($x, $pad, $scaled, $scaled)))
            }
            finally {
                $bmp.Dispose()
            }
            $x += $scaled + $pad
        }
    }
    finally {
        $sg.Dispose()
    }

    $preview = [System.IO.Path]::ChangeExtension($OutFile, '.preview.png')
    $sheet.Save($preview, [System.Drawing.Imaging.ImageFormat]::Png)
    $sheet.Dispose()
    Write-Host "Preview written: $preview"
}

# Generates an original open-source multi-size .ico (48x48, 32x32, 16x16) for the installer & launcher.
param(
    [Parameter(Mandatory=$true)]
    [string]$OutPath
)

Add-Type -AssemblyName System.Drawing

function New-BadgeBitmap([int]$size) {
    $bmp = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [int][Math]::Max(1, [Math]::Round([double]$size * 0.06))
    $inner = $size - ($pad * 2)
    $rect = [System.Drawing.Rectangle]::new($pad, $pad, $inner, $inner)

    # Dark asphalt badge background
    $bgBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 22, 24, 30))
    $g.FillEllipse($bgBrush, $rect)

    # Amber highway ring border
    $penW = [float][Math]::Max(2.0, [double]$size * 0.085)
    $borderPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 236, 162, 32), $penW)
    $g.DrawEllipse($borderPen, $rect)

    # Dashed road stripe across lower third
    $stripeW = [float][Math]::Max(1.5, [double]$size * 0.055)
    $stripePen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(150, 255, 206, 84), $stripeW)
    $stripePen.DashStyle = [System.Drawing.Drawing2D.DashStyle]::Dash
    $yStripe = [int][Math]::Round([double]$size * 0.75)
    $x1 = [int][Math]::Round([double]$size * 0.22)
    $x2 = [int][Math]::Round([double]$size * 0.78)
    $g.DrawLine($stripePen, $x1, $yStripe, $x2, $yStripe)

    # Bold "RR" monogram
    $fontSz = [float]([double]$size * 0.36)
    $font = [System.Drawing.Font]::new('Segoe UI', $fontSz, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $sf = [System.Drawing.StringFormat]::new()
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $yOff = [float](-1.0 * [double]$size * 0.04)
    $txtRect = [System.Drawing.RectangleF]::new(0.0, $yOff, [float]$size, [float]$size)
    $txtBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 255, 212, 82))
    $g.DrawString('RR', $font, $txtBrush, $txtRect, $sf)

    $g.Dispose()
    $bgBrush.Dispose(); $borderPen.Dispose(); $stripePen.Dispose(); $font.Dispose(); $txtBrush.Dispose(); $sf.Dispose()
    return $bmp
}

$sizes = @(48, 32, 16)
$entries = New-Object System.Collections.ArrayList
foreach ($sz in $sizes) {
    $b = New-BadgeBitmap $sz
    $ms = [System.IO.MemoryStream]::new()
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    [void]$entries.Add(@{ Size = $sz; Bytes = $ms.ToArray() })
    $ms.Dispose()
    $b.Dispose()
}

$outDir = Split-Path -Parent $OutPath
if ($outDir -and -not (Test-Path $outDir)) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }

$fs = [System.IO.File]::Create($OutPath)
$bw = [System.IO.BinaryWriter]::new($fs)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$entries.Count)

$offset = 6 + (16 * $entries.Count)
foreach ($e in $entries) {
    $sz = [int]$e.Size
    $bytes = [byte[]]$e.Bytes
    $bw.Write([byte]($sz -band 0xFF))
    $bw.Write([byte]($sz -band 0xFF))
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$bytes.Length)
    $bw.Write([uint32]$offset)
    $offset += $bytes.Length
}
foreach ($e in $entries) {
    $bw.Write([byte[]]$e.Bytes)
}
$bw.Flush()
$bw.Close()
$fs.Close()
Write-Output "Generated original open-source icon: $OutPath ($((Get-Item $OutPath).Length) bytes)"

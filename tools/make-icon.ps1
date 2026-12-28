# Génère l'icône de CryptoFolio (anneau de répartition + flèche de tendance) en PNG et en .ico multi-tailles.
# Usage : pwsh tools/make-icon.ps1
param([string]$OutDir = (Join-Path $PSScriptRoot '..\src\CryptoFolio.App\Assets'))

Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $OutDir | Out-Null

function New-RoundedRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.CompositingQuality = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $size / 256.0
    $small = $size -le 32

    # Fond : carré arrondi, dégradé bleu nuit + liseré lumineux
    $pad = if ($small) { 0 } else { 8 * $s }
    $bg = New-RoundedRect $pad $pad ($size - 2 * $pad) ($size - 2 * $pad) ([Math]::Max(3, 52 * $s))
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF $size, $size),
        ([System.Drawing.Color]::FromArgb(255, 0x24, 0x31, 0x5A)), ([System.Drawing.Color]::FromArgb(255, 0x0B, 0x10, 0x22))
    $g.FillPath($grad, $bg)
    if (-not $small) {
        $edge = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(70, 0x60, 0xCD, 0xFF)), ([single](3 * $s))
        $g.DrawPath($edge, $bg)
    }

    # Anneau de répartition (BTC, ETH, SOL, autres)
    $cx = $size / 2.0; $cy = $size / 2.0
    $thick = if ($small) { 0.20 * $size } else { 30 * $s }
    $radius = if ($small) { 0.36 * $size } else { 80 * $s }
    $rect = New-Object System.Drawing.RectangleF ([single]($cx - $radius)), ([single]($cy - $radius)), ([single](2 * $radius)), ([single](2 * $radius))
    $slices = @(
        @{ c = '#F7931A'; v = 0.42 },
        @{ c = '#627EEA'; v = 0.29 },
        @{ c = '#14F195'; v = 0.17 },
        @{ c = '#E05A9B'; v = 0.12 }
    )
    $gap = if ($small) { 4.0 } else { 5.0 }
    $start = -90.0
    foreach ($sl in $slices) {
        $sweep = 360.0 * $sl.v
        $pen = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml($sl.c)), ([single]$thick)
        $g.DrawArc($pen, $rect, [single]($start + $gap / 2), [single]($sweep - $gap))
        $start += $sweep
    }

    # Flèche de tendance haussière au centre (omise sur les toutes petites tailles)
    if ($size -ge 24) {
        $w = [single]([Math]::Max(2, 11 * $s))
        $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), $w
        $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
        $pts = [System.Drawing.PointF[]]@(
            (New-Object System.Drawing.PointF ([single]($cx - 34 * $s)), ([single]($cy + 20 * $s))),
            (New-Object System.Drawing.PointF ([single]($cx - 10 * $s)), ([single]($cy - 2 * $s))),
            (New-Object System.Drawing.PointF ([single]($cx + 6 * $s)),  ([single]($cy + 12 * $s))),
            (New-Object System.Drawing.PointF ([single]($cx + 30 * $s)), ([single]($cy - 14 * $s)))
        )
        $g.DrawLines($pen, $pts)
        # Pointe de flèche
        $tip = New-Object System.Drawing.PointF ([single]($cx + 36 * $s)), ([single]($cy - 22 * $s))
        $head = [System.Drawing.PointF[]]@(
            $tip,
            (New-Object System.Drawing.PointF ([single]($tip.X - 26 * $s)), ([single]($tip.Y + 3 * $s))),
            (New-Object System.Drawing.PointF ([single]($tip.X - 3 * $s)),  ([single]($tip.Y + 26 * $s)))
        )
        $g.FillPolygon([System.Drawing.Brushes]::White, $head)
    }

    $g.Dispose()
    return $bmp
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = @()
foreach ($sz in $sizes) {
    $bmp = New-IconBitmap $sz
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    if ($sz -eq 256) { $bmp.Save((Join-Path $OutDir 'CryptoFolio.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    $bmp.Dispose()
    $pngs += , @{ size = $sz; data = $ms.ToArray() }
}

# Fichier .ico : en-tête + répertoire + images PNG (format accepté depuis Windows Vista)
$ico = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $ico
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$pngs.Count)
$offset = 6 + 16 * $pngs.Count
foreach ($p in $pngs) {
    $dim = if ($p.size -ge 256) { 0 } else { $p.size }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$p.data.Length); $bw.Write([UInt32]$offset)
    $offset += $p.data.Length
}
foreach ($p in $pngs) { $bw.Write($p.data) }
$bw.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $OutDir 'CryptoFolio.ico'), $ico.ToArray())
"Icône générée dans $OutDir ($($sizes -join ', ') px)"

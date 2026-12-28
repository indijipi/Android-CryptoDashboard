# Génère les SVG de l'icône Android adaptative (fond + premier plan) et de l'écran de démarrage,
# avec le même dessin que l'icône Windows (anneau de répartition + flèche de tendance).
param([string]$Out = (Join-Path $PSScriptRoot '..\src\CryptoFolio.Mobile\Resources'))
$inv = [Globalization.CultureInfo]::InvariantCulture
function F([double]$v) { $v.ToString('0.##', $inv) }

function Get-Donut([double]$cx, [double]$cy, [double]$r, [double]$th, [double]$scale) {
    $slices = @(@('#F7931A', 0.42), @('#627EEA', 0.29), @('#14F195', 0.17), @('#E05A9B', 0.12))
    $gap = 5.0; $start = 0.0; $sb = ''
    foreach ($s in $slices) {
        $sweep = 360 * $s[1]
        $a0 = ($start + $gap / 2 - 90) * [Math]::PI / 180
        $a1 = ($start + $sweep - $gap / 2 - 90) * [Math]::PI / 180
        $x0 = $cx + $r * [Math]::Cos($a0); $y0 = $cy + $r * [Math]::Sin($a0)
        $x1 = $cx + $r * [Math]::Cos($a1); $y1 = $cy + $r * [Math]::Sin($a1)
        $large = if ($sweep - $gap -gt 180) { 1 } else { 0 }
        $sb += "<path d='M $(F $x0) $(F $y0) A $(F $r) $(F $r) 0 $large 1 $(F $x1) $(F $y1)' fill='none' stroke='$($s[0])' stroke-width='$(F $th)'/>"
        $start += $sweep
    }
    # Flèche de tendance
    $p = @(@(-34, 20), @(-10, -2), @(6, 12), @(30, -14)) | ForEach-Object { "$(F ($cx + $_[0] * $scale)),$(F ($cy + $_[1] * $scale))" }
    $tip = @(($cx + 36 * $scale), ($cy - 22 * $scale))
    $head = "$(F $tip[0]),$(F $tip[1]) $(F ($tip[0] - 26 * $scale)),$(F ($tip[1] + 3 * $scale)) $(F ($tip[0] - 3 * $scale)),$(F ($tip[1] + 26 * $scale))"
    $sb += "<polyline points='$($p -join ' ')' fill='none' stroke='#FFFFFF' stroke-width='$(F (11 * $scale))' stroke-linecap='round' stroke-linejoin='round'/>"
    $sb += "<polygon points='$head' fill='#FFFFFF'/>"
    return $sb
}

$bg = @"
<svg xmlns='http://www.w3.org/2000/svg' width='456' height='456' viewBox='0 0 456 456'>
<defs><linearGradient id='g' x1='0' y1='0' x2='1' y2='1'><stop offset='0' stop-color='#24315A'/><stop offset='1' stop-color='#0B1022'/></linearGradient></defs>
<rect width='456' height='456' fill='url(#g)'/>
</svg>
"@
# Premier plan : dans la zone sûre centrale (66 %) des icônes adaptatives Android.
$fg = "<svg xmlns='http://www.w3.org/2000/svg' width='456' height='456' viewBox='0 0 456 456'>" + (Get-Donut 228 228 104 38 1.25) + "</svg>"
$splash = "<svg xmlns='http://www.w3.org/2000/svg' width='256' height='256' viewBox='0 0 256 256'>" + (Get-Donut 128 128 92 32 1.1) + "</svg>"

Set-Content (Join-Path $Out 'AppIcon\appicon.svg') $bg -Encoding utf8
Set-Content (Join-Path $Out 'AppIcon\appiconfg.svg') $fg -Encoding utf8
Set-Content (Join-Path $Out 'Splash\splash.svg') $splash -Encoding utf8
"SVG générés dans $Out"

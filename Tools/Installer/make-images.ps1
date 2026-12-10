# Draws the installer artwork (BMP) and the launcher icon (ICO) - own drawings, no game artwork.
# Run: powershell -ExecutionPolicy Bypass -File make-images.ps1
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot 'assets'
New-Item -ItemType Directory -Force $out | Out-Null

$navy1 = [Drawing.Color]::FromArgb(30, 54, 112)
$navy2 = [Drawing.Color]::FromArgb(8, 16, 38)
$gold  = [Drawing.Color]::FromArgb(236, 198, 104)
$teal  = [Drawing.Color]::FromArgb(78, 222, 226)
$white = [Drawing.Color]::FromArgb(240, 244, 255)

# heart outline with a crown on top, centred at (cx, cy), width w
function Draw-Emblem($g, [single]$cx, [single]$cy, [single]$w, [single]$pw) {
    $h = $w * 0.92
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $top = $cy - $h * 0.30; $bot = $cy + $h * 0.55
    $p.AddBezier($cx, $top, $cx - $w * 0.10, $top - $h * 0.30, $cx - $w * 0.62, $top - $h * 0.22, $cx - $w * 0.50, $top + $h * 0.22)
    $p.AddBezier($cx - $w * 0.50, $top + $h * 0.22, $cx - $w * 0.42, $top + $h * 0.52, $cx - $w * 0.12, $bot - $h * 0.15, $cx, $bot)
    $p.AddBezier($cx, $bot, $cx + $w * 0.12, $bot - $h * 0.15, $cx + $w * 0.42, $top + $h * 0.52, $cx + $w * 0.50, $top + $h * 0.22)
    $p.AddBezier($cx + $w * 0.50, $top + $h * 0.22, $cx + $w * 0.62, $top - $h * 0.22, $cx + $w * 0.10, $top - $h * 0.30, $cx, $top)
    $glow = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(70, $teal)), ($pw * 2.6)
    $g.DrawPath($glow, $p)
    $g.DrawPath((New-Object Drawing.Pen $gold, $pw), $p)
    # crown
    $cw = $w * 0.42; $ch = $w * 0.22; $cb = $top - $h * 0.06; $cl = $cx - $cw / 2
    $pts = @(
        (New-Object Drawing.PointF $cl, $cb),
        (New-Object Drawing.PointF ($cl - $cw * 0.04), ($cb - $ch)),
        (New-Object Drawing.PointF ($cl + $cw * 0.27), ($cb - $ch * 0.45)),
        (New-Object Drawing.PointF $cx, ($cb - $ch * 1.25)),
        (New-Object Drawing.PointF ($cl + $cw * 0.73), ($cb - $ch * 0.45)),
        (New-Object Drawing.PointF ($cl + $cw * 1.04), ($cb - $ch)),
        (New-Object Drawing.PointF ($cl + $cw), $cb))
    $g.FillPolygon((New-Object Drawing.SolidBrush $gold), $pts)
    $r = $ch * 0.14
    foreach ($q in $pts[1], $pts[3], $pts[5]) { $g.FillEllipse((New-Object Drawing.SolidBrush $gold), $q.X - $r, $q.Y - $r, 2 * $r, 2 * $r) }
}

function New-Canvas([int]$w, [int]$h) {
    $b = New-Object Drawing.Bitmap $w, $h, ([Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'
    $br = New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.Rectangle 0, 0, $w, $h), $navy1, $navy2, 90
    $g.FillRectangle($br, 0, 0, $w, $h)
    # faint stained-glass rings
    $ring = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(28, $teal)), ([single]($w / 160))
    foreach ($k in 1..4) { $d = $w * (0.5 + $k * 0.32); $g.DrawEllipse($ring, ($w - $d) / 2, $h * 0.30 - $d / 2, $d, $d) }
    return $b, $g
}

function New-Side([int]$s) {
    $w = 164 * $s; $h = 314 * $s
    $b, $g = New-Canvas $w $h
    Draw-Emblem $g ($w / 2) (96 * $s) (92 * $s) (2.2 * $s)
    $fmt = New-Object Drawing.StringFormat; $fmt.Alignment = 'Center'; $fmt.FormatFlags = 'NoWrap'
    $f1 = New-Object Drawing.Font 'Georgia', (13 * $s), ([Drawing.FontStyle]::Bold), ([Drawing.GraphicsUnit]::Pixel)
    $f2 = New-Object Drawing.Font 'Georgia', (17 * $s), ([Drawing.FontStyle]::Italic), ([Drawing.GraphicsUnit]::Pixel)
    $f3 = New-Object Drawing.Font 'Georgia', (11 * $s), ([Drawing.FontStyle]::Regular), ([Drawing.GraphicsUnit]::Pixel)
    $g.DrawString('KINGDOM HEARTS', $f1, (New-Object Drawing.SolidBrush $white), (New-Object Drawing.RectangleF 0, (180 * $s), $w, (22 * $s)), $fmt)
    $g.DrawString("Union $([char]0x03C7)", $f2, (New-Object Drawing.SolidBrush $gold), (New-Object Drawing.RectangleF 0, (204 * $s), $w, (26 * $s)), $fmt)
    $g.DrawString('Dark Road', $f2, (New-Object Drawing.SolidBrush $gold), (New-Object Drawing.RectangleF 0, (228 * $s), $w, (26 * $s)), $fmt)
    $g.DrawLine((New-Object Drawing.Pen $gold, ([single]$s)), (34 * $s), (262 * $s), ($w - 34 * $s), (262 * $s))
    $g.DrawString('P C  -  L A U N C H E R', $f3, (New-Object Drawing.SolidBrush $white), (New-Object Drawing.RectangleF 0, (270 * $s), $w, (18 * $s)), $fmt)
    $g.Dispose()
    $b.Save((Join-Path $out ("wizard-side-{0}.bmp" -f ($s * 100))), [Drawing.Imaging.ImageFormat]::Bmp); $b.Dispose()
}

function New-Small([int]$s) {
    $w = 55 * $s
    $b, $g = New-Canvas $w $w
    Draw-Emblem $g ($w / 2) ($w * 0.56) ($w * 0.62) (1.6 * $s)
    $g.Dispose()
    $b.Save((Join-Path $out ("wizard-small-{0}.bmp" -f ($s * 100))), [Drawing.Imaging.ImageFormat]::Bmp); $b.Dispose()
}

# multi-size icon (PNG-compressed entries)
function New-Icon([string]$path) {
    $sizes = 16, 24, 32, 48, 64, 128, 256
    $pngs = foreach ($z in $sizes) {
        $b = New-Object Drawing.Bitmap $z, $z, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'
        $rect = New-Object Drawing.RectangleF 0.5, 0.5, ($z - 1), ($z - 1)
        $br = New-Object Drawing.Drawing2D.LinearGradientBrush $rect, $navy1, $navy2, 90
        $g.FillEllipse($br, $rect)
        $g.DrawEllipse((New-Object Drawing.Pen $gold, ([single][Math]::Max(1, $z / 40))), $rect)
        Draw-Emblem $g ($z / 2) ($z * 0.57) ($z * 0.56) ([single][Math]::Max(1, $z / 44))
        $g.Dispose()
        $ms = New-Object IO.MemoryStream; $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); , $ms.ToArray()
    }
    $fs = [IO.File]::Create($path); $bw = New-Object IO.BinaryWriter $fs
    $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $z = $sizes[$i]; $d = $pngs[$i]
        $bw.Write([byte]($z % 256)); $bw.Write([byte]($z % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
        $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$d.Length); $bw.Write([uint32]$offset)
        $offset += $d.Length
    }
    foreach ($d in $pngs) { $bw.Write($d) }
    $bw.Close()
}

New-Side 1; New-Side 2
New-Small 1; New-Small 2
New-Icon (Join-Path $out 'launcher.ico')
Copy-Item (Join-Path $out 'launcher.ico') (Join-Path $PSScriptRoot '..\Launcher\launcher.ico') -Force
Get-ChildItem $out | ForEach-Object { '{0,8} {1}' -f $_.Length, $_.Name }

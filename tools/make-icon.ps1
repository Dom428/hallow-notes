# Draws src\hallow.ico (the app icon): a peach page with text lines and a caret on the Hallow dark tile. Run once; the .ico is committed.
Add-Type -AssemblyName System.Drawing
$sizes = 16, 20, 24, 32, 40, 48, 64, 256
function RoundRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, 2 * $r, 2 * $r, 180, 90); $p.AddArc($x + $w - 2 * $r, $y, 2 * $r, 2 * $r, 270, 90)
    $p.AddArc($x + $w - 2 * $r, $y + $h - 2 * $r, 2 * $r, 2 * $r, 0, 90); $p.AddArc($x, $y + $h - 2 * $r, 2 * $r, 2 * $r, 90, 90); $p.CloseFigure(); $p
}
$pngs = foreach ($s in $sizes) {
    $b = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.Clear([Drawing.Color]::Transparent)
    $w = [single]($s - 1)
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(0x21, 0x1B, 0x2A))), (RoundRect 0 0 $w $w ([single]($s * 0.22))))
    $peach = [Drawing.Color]::FromArgb(0xFF, 0x9E, 0x7A); $dark = [Drawing.Color]::FromArgb(0x21, 0x1B, 0x2A)
    # the page
    $g.FillPath((New-Object Drawing.SolidBrush $peach), (RoundRect ([single]($s * 0.22)) ([single]($s * 0.16)) ([single]($s * 0.56)) ([single]($s * 0.68)) ([single][Math]::Max(1, $s * 0.07))))
    if ($s -ge 20) {
        $pen = New-Object Drawing.Pen $dark, ([single][Math]::Max(1.2, $s * 0.055)); $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
        $g.DrawLine($pen, [single]($s * 0.33), [single]($s * 0.33), [single]($s * 0.66), [single]($s * 0.33))
        $g.DrawLine($pen, [single]($s * 0.33), [single]($s * 0.47), [single]($s * 0.58), [single]($s * 0.47))
        $g.DrawLine($pen, [single]($s * 0.33), [single]($s * 0.61), [single]($s * 0.52), [single]($s * 0.61))
        # the caret
        $cp = New-Object Drawing.Pen $dark, ([single][Math]::Max(1.2, $s * 0.06))
        $g.DrawLine($cp, [single]($s * 0.62), [single]($s * 0.55), [single]($s * 0.62), [single]($s * 0.72))
    }
    $g.Dispose(); $ms = New-Object IO.MemoryStream; $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); , $ms.ToArray()
}
$out = New-Object IO.MemoryStream; $bw = New-Object IO.BinaryWriter $out
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$off = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $bw.Write([byte]($s % 256)); $bw.Write([byte]($s % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$pngs[$i].Length); $bw.Write([uint32]$off); $off += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write($p) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '..\src\hallow.ico'), $out.ToArray())
"Wrote src\hallow.ico"

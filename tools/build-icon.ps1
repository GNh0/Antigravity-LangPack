# Draws installer/app.ico: two speech bubbles on the installer's blue.
param([string]$Out = (Join-Path $PSScriptRoot '..\installer\app.ico'))
Add-Type -AssemblyName System.Drawing
function New-Rounded([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
  $p = New-Object System.Drawing.Drawing2D.GraphicsPath
  $d = 2 * $r
  $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
  $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
  $p.CloseFigure(); return ,$p
}
$sizes = 16, 24, 32, 48, 64, 256
$images = foreach ($s in $sizes) {
  $bmp = New-Object System.Drawing.Bitmap $s, $s
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'
  $u = $s / 32.0
  $rect = New-Object System.Drawing.RectangleF 0, 0, $s, $s
  $blue = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(59, 120, 255)), ([System.Drawing.Color]::FromArgb(21, 57, 174)), 60
  $g.FillPath($blue, (New-Rounded 0 0 ($s - 0.5) ($s - 0.5) (7.5 * $u)))
  $format = New-Object System.Drawing.StringFormat
  $format.Alignment = 'Center'; $format.LineAlignment = 'Center'
  $white = [System.Drawing.Brushes]::White
  $latin = New-Object System.Drawing.Font 'Segoe UI', (15 * $u), 'Bold', 'Pixel'
  $hangul = New-Object System.Drawing.Font 'Malgun Gothic', (15 * $u), 'Bold', 'Pixel'
  $g.DrawString('A', $latin, $white, (New-Object System.Drawing.RectangleF (1 * $u), (0 * $u), (17 * $u), (20 * $u)), $format)
  $g.DrawString([string][char]0xAC00, $hangul, $white, (New-Object System.Drawing.RectangleF (12 * $u), (12 * $u), (21 * $u), (20 * $u)), $format)
  $g.Dispose()
  $ms = New-Object System.IO.MemoryStream
  $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); ,$ms.ToArray()
}
$w = New-Object System.IO.BinaryWriter ([System.IO.File]::Create($Out))
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
  $b = [byte]($sizes[$i] % 256)
  $w.Write($b); $w.Write($b); $w.Write([byte]0); $w.Write([byte]0); $w.Write([uint16]1); $w.Write([uint16]32)
  $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset); $offset += $images[$i].Length
}
foreach ($i in $images) { $w.Write([byte[]]$i) }
$w.Close()

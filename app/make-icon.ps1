# Draws the app icon (black tile, white dot-matrix letter P, one orange dot) and writes a multi-size PNG .ico.
param([Parameter(Mandatory)] [string] $Out)

Add-Type -AssemblyName System.Drawing

function New-Frame([int] $size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($size / 256.0, $size / 256.0)

    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    $r = 56
    $tile.AddArc(8, 8, $r, $r, 180, 90); $tile.AddArc(248 - $r, 8, $r, $r, 270, 90)
    $tile.AddArc(248 - $r, 248 - $r, $r, $r, 0, 90); $tile.AddArc(8, 248 - $r, $r, $r, 90, 90)
    $tile.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(0x11, 0x11, 0x11))), $tile)

    # The letter P on a 5x7 dot grid; unlit dots stay faintly visible from 32px up.
    $rows = '####o', '#...#', '#...#', '####.', '#....', '#....', '#....'
    $lit = [System.Drawing.Brushes]::White
    $accent = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(0xFF, 0x6B, 0x1A))
    $dim = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(56, 255, 255, 255))
    $pitch = 28; $d = 22
    $x0 = 128 - (4 * $pitch + $d) / 2; $y0 = 128 - (6 * $pitch + $d) / 2
    for ($y = 0; $y -lt 7; $y++) {
        for ($x = 0; $x -lt 5; $x++) {
            $c = $rows[$y][$x]
            if ($c -eq 'o' -or ($c -eq '.' -and $size -lt 32)) { continue }
            $g.FillEllipse($(if ($c -eq '#') { $lit } else { $dim }), $x0 + $x * $pitch, $y0 + $y * $pitch, $d, $d)
        }
    }
    # The orange accent sits in the 'o' cell, larger than a dot and nudged out to the top-right corner.
    $ad = 40; $ax = $x0 + 4 * $pitch + $d / 2 + 6; $ay = $y0 + $d / 2 - 6
    $g.FillEllipse($accent, $ax - $ad / 2, $ay - $ad / 2, $ad, $ad)

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return , $ms.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$frames = $sizes | ForEach-Object { , (New-Frame $_) }

$fs = [System.IO.File]::Create($Out)
$w = New-Object System.IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $frames[$i].Length
    $w.Write([byte]($s % 256)); $w.Write([byte]($s % 256)); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$len); $w.Write([uint32]$offset)
    $offset += $len
}
foreach ($f in $frames) { $w.Write($f) }
$w.Close()

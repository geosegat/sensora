# Draws the Sensora icon (graphite rounded square, symmetric S painted red / amber / green)
# at every size Windows uses, then packs them into Sensora.ico. Run with Windows PowerShell:
#   powershell -ExecutionPolicy Bypass -File make-icon.ps1
Add-Type -AssemblyName System.Drawing
$here = Split-Path -Parent $MyInvocation.MyCommand.Path

function New-RoundRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function Draw-Icon([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = $size / 256.0

    # Background tile (graphite)
    $bg = New-RoundRect (8*$s) (8*$s) (240*$s) (240*$s) (56*$s)
    $solid = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 23, 25, 31))
    $g.FillPath($solid, $bg)

    # The S: one point-symmetric stroke (the bottom half is the top half turned 180 degrees around the centre).
    function P([single]$x, [single]$y) { New-Object System.Drawing.PointF ($x*$s), ($y*$s) }
    $sPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $sPath.AddBezier((P 174 84), (P 168 62), (P 150 50), (P 128 50))
    $sPath.AddBezier((P 128 50), (P 100 50), (P 80 66), (P 80 90))
    $sPath.AddBezier((P 80 90), (P 80 114), (P 104 122), (P 128 128))
    $sPath.AddBezier((P 128 128), (P 152 134), (P 176 142), (P 176 166))
    $sPath.AddBezier((P 176 166), (P 176 190), (P 156 206), (P 128 206))
    $sPath.AddBezier((P 128 206), (P 106 206), (P 88 194), (P 82 172))

    # Painted in three flat bands, top to bottom: red, amber, green (hot on top, like a thermometer) (the app's temperature colours).
    $bands = @(
        @{ Top = 0;   Height = 104; Color = [System.Drawing.Color]::FromArgb(255, 239, 68, 68) },  # red: hot, at the top
        @{ Top = 104; Height = 48;  Color = [System.Drawing.Color]::FromArgb(255, 255, 163, 26) },
        @{ Top = 152; Height = 104; Color = [System.Drawing.Color]::FromArgb(255, 48, 196, 108) }  # green: cool, at the bottom
    )
    foreach ($b in $bands) {
        $pen = New-Object System.Drawing.Pen $b.Color, ([single](32*$s))
        $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
        $g.SetClip((New-Object System.Drawing.RectangleF 0, ($b.Top*$s), $size, ($b.Height*$s)))
        $g.DrawPath($pen, $sPath)
        $g.ResetClip()
        $pen.Dispose()
    }
    $g.Dispose()
    return $bmp
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = @()
foreach ($sz in $sizes) {
    $bmp = Draw-Icon $sz
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    if ($sz -eq 64)  { $bmp.Save((Join-Path $here 'Sensora-64.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    if ($sz -eq 256) { $bmp.Save((Join-Path $here 'Sensora-256.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    $bmp.Dispose()
    $pngs += , $ms.ToArray()
}

# ICO container: header, one directory entry per image, then the PNG bytes.
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]; $len = $pngs[$i].Length
    $w.Write([byte]($(if ($sz -ge 256) { 0 } else { $sz })))
    $w.Write([byte]($(if ($sz -ge 256) { 0 } else { $sz })))
    $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$len); $w.Write([uint32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $here 'Sensora.ico'), $out.ToArray())
"ok: $((Get-Item (Join-Path $here 'Sensora.ico')).Length) bytes"

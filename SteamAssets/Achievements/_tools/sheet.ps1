param([string]$out, [int]$cols, [int]$w, [int]$h, [string[]]$files)
# Lays images out in a grid (each scaled to w x h, nearest-neighbour so pixel art stays crisp), with a grid of
# 100-pixel guide lines when the source is large, so crops can be read off.
Add-Type -AssemblyName System.Drawing
$rows = [Math]::Ceiling($files.Count / $cols)
$pad = 6
$sheet = New-Object System.Drawing.Bitmap(($cols * ($w + $pad) + $pad), ($rows * ($h + $pad) + $pad))
$g = [System.Drawing.Graphics]::FromImage($sheet)
$g.Clear([System.Drawing.Color]::FromArgb(255, 40, 34, 52))
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
$font = New-Object System.Drawing.Font('Arial', 9)
for ($i = 0; $i -lt $files.Count; $i++) {
    $img = [System.Drawing.Image]::FromFile($files[$i])
    $x = $pad + ($i % $cols) * ($w + $pad)
    $y = $pad + [Math]::Floor($i / $cols) * ($h + $pad)
    $g.DrawImage($img, $x, $y, $w, $h)
    if ($img.Width -gt 400) {
        $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(110, 255, 255, 0), 1)
        for ($gx = 200; $gx -lt $img.Width; $gx += 200) { $px = $x + $gx * $w / $img.Width; $g.DrawLine($pen, $px, $y, $px, $y + $h) }
        for ($gy = 200; $gy -lt $img.Height; $gy += 200) { $py = $y + $gy * $h / $img.Height; $g.DrawLine($pen, $x, $py, $x + $w, $py) }
        $g.DrawString([System.IO.Path]::GetFileNameWithoutExtension($files[$i]), $font, [System.Drawing.Brushes]::Yellow, $x + 2, $y + 2)
    }
    $img.Dispose()
}
$sheet.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)

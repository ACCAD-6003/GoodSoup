param([string]$jobs)
# Each line of the jobs file: source|x|y|size|out|n   -> crops a size x size square at (x,y) and shrinks it to n x n.
Add-Type -AssemblyName System.Drawing
foreach ($line in Get-Content $jobs) {
    if (-not $line.Trim()) { continue }
    $p = $line.Split('|')
    $src = [System.Drawing.Image]::FromFile($p[0])
    $n = [int]$p[5]
    $bmp = New-Object System.Drawing.Bitmap($n, $n, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $attr = New-Object System.Drawing.Imaging.ImageAttributes
    $attr.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)
    $dest = New-Object System.Drawing.Rectangle(0, 0, $n, $n)
    $g.DrawImage($src, $dest, [int]$p[1], [int]$p[2], [int]$p[3], [int]$p[3], [System.Drawing.GraphicsUnit]::Pixel, $attr)
    $g.Dispose()
    $bmp.Save($p[4], [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose(); $src.Dispose()
}

param([string]$dir)
# Converts every PNG in a folder to a high-quality JPG beside it (Steam wants JPG achievement icons).
Add-Type -AssemblyName System.Drawing
$codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
$params = New-Object System.Drawing.Imaging.EncoderParameters(1)
$params.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter([System.Drawing.Imaging.Encoder]::Quality, [long]96)
foreach ($f in Get-ChildItem $dir -Filter *.png) {
    $img = [System.Drawing.Image]::FromFile($f.FullName)
    $img.Save([System.IO.Path]::ChangeExtension($f.FullName, '.jpg'), $codec, $params)
    $img.Dispose()
}

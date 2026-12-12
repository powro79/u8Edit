param([Parameter(Mandatory)][string]$IconPath, [Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# Render the bundled icon into the size variants Windows uses for tiles and launch surfaces.
$icon = [Drawing.Icon]::new($IconPath, 256, 256)
$source = $icon.ToBitmap()
function Save-AppLogo([string]$Name, [int]$Size) {
    $bitmap = [Drawing.Bitmap]::new($Size, $Size)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.DrawImage($source, 0, 0, $Size, $Size)
        $bitmap.Save((Join-Path $Destination "$Name.png"), [Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}
try {
    foreach ($scale in 100,125,150,200,400) {
        Save-AppLogo "Square44x44Logo.scale-$scale" ([Math]::Round(44 * $scale / 100, [MidpointRounding]::AwayFromZero))
        Save-AppLogo "Square150x150Logo.scale-$scale" ([Math]::Round(150 * $scale / 100, [MidpointRounding]::AwayFromZero))
        Save-AppLogo "StoreLogo.scale-$scale" ([Math]::Round(50 * $scale / 100, [MidpointRounding]::AwayFromZero))
    }
    foreach ($size in 16,20,24,32,40,48,64,96,256) {
        Save-AppLogo "Square44x44Logo.targetsize-$size" $size
        Save-AppLogo "Square44x44Logo.targetsize-${size}_altform-unplated" $size
    }
} finally {
    $source.Dispose()
    $icon.Dispose()
}

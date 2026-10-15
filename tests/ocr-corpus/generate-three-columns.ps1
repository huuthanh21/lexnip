$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new(2560, 1440)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$font = [Drawing.Font]::new('Segoe UI', 28, [Drawing.FontStyle]::Regular, [Drawing.GraphicsUnit]::Pixel)
try {
    $graphics.Clear([Drawing.Color]::White)
    $graphics.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    foreach ($x in @(100, 700, 1300)) {
        $graphics.DrawString('Read this.', $font, [Drawing.Brushes]::Black, $x, 100)
        $graphics.DrawString('Then leave.', $font, [Drawing.Brushes]::Black, $x, 138)
        $graphics.DrawString('Stay nearby.', $font, [Drawing.Brushes]::Black, $x, 176)
    }
    $bitmap.Save((Join-Path $PSScriptRoot 'three-columns-long.png'), [Drawing.Imaging.ImageFormat]::Png)
} finally { $font.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }

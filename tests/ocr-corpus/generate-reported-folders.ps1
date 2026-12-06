$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new(2560, 1440)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$font = [Drawing.Font]::new('Segoe UI', 14, [Drawing.FontStyle]::Regular, [Drawing.GraphicsUnit]::Pixel)
$background = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(32, 32, 32))
$text = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(230, 230, 230))
try {
    $graphics.FillRectangle($background, 0, 0, 2560, 1440)
    $graphics.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $folders = @('.agents', '.artifacts', '.scratch', 'dist', 'docs', 'scripts', 'src', 'tests')
    for ($i = 0; $i -lt $folders.Count; $i++) {
        $y = 161 + 28 * $i
        $graphics.DrawString($folders[$i], $font, $text, 195, $y)
        $graphics.DrawString('01/02/2024 10:30 AM', $font, $text, 430, $y)
        $graphics.DrawString('File folder', $font, $text, 620, $y)
    }
    $bitmap.Save((Join-Path $PSScriptRoot 'reported-folders.png'), [Drawing.Imaging.ImageFormat]::Png)
} finally { $text.Dispose(); $background.Dispose(); $font.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }

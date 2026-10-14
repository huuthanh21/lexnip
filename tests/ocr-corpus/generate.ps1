$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new(2560, 1440)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$font = [Drawing.Font]::new('Segoe UI', 24, [Drawing.FontStyle]::Regular, [Drawing.GraphicsUnit]::Pixel)
try {
    $graphics.Clear([Drawing.Color]::White)
    $graphics.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $graphics.DrawString('A weary detective waited. A detective returned.', $font, [Drawing.Brushes]::Black, 100, 100)
    $graphics.DrawString('The well-known detective did not leave.', $font, [Drawing.Brushes]::Black, 100, 132)
    $graphics.DrawString("Don't leave the folder/file.txt behind.", $font, [Drawing.Brushes]::Black, 100, 400)
    $graphics.FillRectangle([Drawing.Brushes]::Black, 90, 690, 1200, 100)
    $graphics.DrawString('Small bright words remain selectable.', $font, [Drawing.Brushes]::White, 100, 700)
    $bitmap.Save((Join-Path $PSScriptRoot 'ordinary.png'), [Drawing.Imaging.ImageFormat]::Png)
} finally { $font.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }

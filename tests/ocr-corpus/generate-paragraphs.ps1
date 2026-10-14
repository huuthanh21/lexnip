$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new(2560, 1440)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$font = [Drawing.Font]::new('Segoe UI', 28, [Drawing.FontStyle]::Regular, [Drawing.GraphicsUnit]::Pixel)
try {
    $graphics.Clear([Drawing.Color]::White)
    $graphics.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    foreach ($line in @(
        @(100,100,'The detective waited. Rain fell.'),
        @(100,138,'The detective returned to the harbor.'),
        @(100,176,'The well-known detective stayed.'),
        @(1200,100,'Lanterns glimmer above the quiet harbor.'),
        @(1200,138,"Don't leave the folder/file.txt behind."),
        @(1200,176,'The lights remain bright.'),
        @(100,480,'1. Ask the detective about the harbor.'),
        @(140,518,'The detective remembers the rain.'),
        @(140,556,'Ask again. The answer matters.'),
        @(100,594,'2. Leave the detective alone.'),
        @(140,632,'Wait outside. The detective stays.'),
        @(100,880,'A weary detective waited.'),
        @(100,918,'A detective returned. Rain fell at the harbor.'),
        @(100,956,'The detective did not leave.')
    )) { $graphics.DrawString($line[2], $font, [Drawing.Brushes]::Black, $line[0], $line[1]) }
    $bitmap.Save((Join-Path $PSScriptRoot 'paragraphs.png'), [Drawing.Imaging.ImageFormat]::Png)
} finally { $font.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }

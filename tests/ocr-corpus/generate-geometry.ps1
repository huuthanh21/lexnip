$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new(2560, 1440)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$plain = [Drawing.Font]::new('Segoe UI', 30, [Drawing.FontStyle]::Regular, [Drawing.GraphicsUnit]::Pixel)
$ornate = [Drawing.Font]::new('Georgia', 30, [Drawing.FontStyle]::Italic, [Drawing.GraphicsUnit]::Pixel)
$format = [Drawing.StringFormat]::GenericTypographic
$format.FormatFlags = $format.FormatFlags -bor [Drawing.StringFormatFlags]::MeasureTrailingSpaces
try {
    $graphics.Clear([Drawing.Color]::White)
    $graphics.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $graphics.DrawString('Will will wait.', $plain, [Drawing.Brushes]::Black, 100, 100, $format)
    $graphics.DrawString("Don't re-enter folder/file.txt.", $plain, [Drawing.Brushes]::Black, 100, 300, $format)
    $graphics.TranslateTransform(100, 600)
    $graphics.RotateTransform(-7)
    $graphics.DrawString('Quiet tilted words remain.', $plain, [Drawing.Brushes]::Black, 0, 0, $format)
    $graphics.ResetTransform()
    # A textured border makes pixel refinement unsuitable; CTC alignment is retained.
    for ($x = 90; $x -lt 700; $x += 2) {
        $level = if (($x / 2) % 2) { 210 } else { 255 }
        $brush = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb($level, $level, $level))
        $graphics.FillRectangle($brush, $x, 790, 2, 65)
        $brush.Dispose()
    }
    $graphics.DrawString('Soft textured words remain.', $plain, [Drawing.Brushes]::Black, 100, 800, $format)
    $graphics.DrawString('Ornate narrow words remain.', $ornate, [Drawing.Brushes]::Black, 100, 1100, $format)
    $bitmap.Save((Join-Path $PSScriptRoot 'geometry.png'), [Drawing.Imaging.ImageFormat]::Png)
} finally { $plain.Dispose(); $ornate.Dispose(); $graphics.Dispose(); $bitmap.Dispose(); $format.Dispose() }

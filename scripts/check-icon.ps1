param([string]$BundleRoot = (Join-Path $PSScriptRoot '../dist/Lexnip'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.Drawing
$appDirectory = Join-Path $BundleRoot 'app'
$package = [IO.Compression.ZipFile]::OpenRead((Join-Path $BundleRoot 'Lexnip.msix'))
try {
    $reader = [IO.StreamReader]::new($package.GetEntry('AppxManifest.xml').Open())
    try { [xml]$manifest = $reader.ReadToEnd() } finally { $reader.Dispose() }
    $logoPath = $manifest.Package.Applications.Application.VisualElements.Square44x44Logo.Replace('\', '/')
    $logoBase = $logoPath.Substring(0, $logoPath.Length - 4)
    $expected = @()
    foreach ($size in @(16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256)) {
        foreach ($form in @('', '_altform-unplated', '_altform-lightunplated')) {
            $name = "$logoBase.targetsize-$size$form.png"
            $expected += $name.Replace('/', '\')
            $path = Join-Path $appDirectory $name
            if (-not (Test-Path -LiteralPath $path)) { throw "FAIL missing external taskbar icon $name" }
            $image = [System.Drawing.Bitmap]::new($path)
            try {
                if ($image.Width -ne $size -or $image.Height -ne $size) { throw "FAIL incorrect size for $name" }
                foreach ($corner in @(@(0, 0), @(($size - 1), 0), @(0, ($size - 1)), @(($size - 1), ($size - 1)))) {
                    if ($image.GetPixel($corner[0], $corner[1]).A -ne 0) { throw "FAIL opaque background in $name" }
                }
                if ($image.GetPixel([int]($size / 2), [int]($size / 2)).A -eq 0) { throw "FAIL empty icon $name" }
            } finally { $image.Dispose() }
        }
    }
    $sdkTools = Join-Path $env:USERPROFILE '.nuget/packages/microsoft.windows.sdk.buildtools/10.0.26100.4654/bin/10.0.26100.0/x64'
    $dumpPath = Join-Path ([IO.Path]::GetTempPath()) ('Lexnip-icon-index-' + [Guid]::NewGuid().ToString('N') + '.xml')
    try {
        & (Join-Path $sdkTools 'makepri.exe') dump /if (Join-Path $appDirectory 'resources.pri') /of $dumpPath /dt detailed /o | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'FAIL cannot read external icon resource index' }
        [xml]$index = Get-Content -LiteralPath $dumpPath -Raw
        $candidates = $index.SelectNodes('//NamedResource[@name="logo.png"]/Candidate/Value') | ForEach-Object { $_.InnerText }
        foreach ($name in $expected) {
            if ($name -notin $candidates) { throw "FAIL external resource index does not resolve $name" }
        }
    } finally { if (Test-Path -LiteralPath $dumpPath) { Remove-Item -LiteralPath $dumpPath -Force } }
    Write-Host 'PASS 42 taskbar icons have transparent backgrounds, correct dimensions, visible artwork and entries in the external app resource index.'
} finally { $package.Dispose() }

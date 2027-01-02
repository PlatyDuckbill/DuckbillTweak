#Requires -Version 7.0
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'extensions/crystal-shop'
$manifest = Get-Content -LiteralPath (Join-Path $src 'manifest.json') -Raw -Encoding utf8 | ConvertFrom-Json
if ($manifest.version -notmatch '^\d+\.\d+\.\d+$' -or $manifest.manifest_version -ne 3) { throw 'Check manifest version.' }
$files = @(
    'manifest.json', 'background.js', 'ownership.js', 'catalog.js', 'catalog-category.js', 'catalog-match.js', 'catalog-page.js',
    'catalog-scan.js', 'kr-item-index.json.gz', 'pagination.js', 'shop.js', 'shop.css',
    'manage.html', 'manage.css', 'manage.js', 'ui.js', 'popup.html', 'popup.js',
    'icons/16.png', 'icons/24.png', 'icons/32.png', 'icons/48.png', 'icons/128.png', 'icons/mascot.svg',
    'fonts/Pretendard-Regular.woff2', 'fonts/Pretendard-SemiBold.woff2', 'fonts/OFL.txt'
)
$dest = Join-Path $root 'artifacts/crystal-shop'
New-Item -ItemType Directory -Path $dest -Force | Out-Null
$out = Join-Path $dest "Duckbill-Crystal-Shop-$($manifest.version).zip"
$stream = [IO.MemoryStream]::new()
try {
    $zip = [IO.Compression.ZipArchive]::new($stream, 'Create', $true)
    try {
        foreach ($name in $files) {
            $path = Join-Path $src $name
            $entry = $zip.CreateEntry($name)
            $entry.LastWriteTime = [DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
            $target = $entry.Open()
            try { $target.Write([IO.File]::ReadAllBytes($path)) }
            finally { $target.Dispose() }
        }
    } finally { $zip.Dispose() }
    [IO.File]::WriteAllBytes($out, $stream.ToArray())
} finally { $stream.Dispose() }
Get-FileHash -LiteralPath $out -Algorithm SHA256 | Format-List

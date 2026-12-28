#Requires -Version 5.1
<#
.SYNOPSIS
    Prepara el entorno de desarrollo de VideoDw: comprueba prerrequisitos
    (.NET SDK, PowerShell, Git) y descarga con verificacion SHA-256 las
    versiones oficiales estaticas win-x64 de yt-dlp.exe (yt-dlp/yt-dlp),
    ffmpeg.exe + ffprobe.exe (GyanD/codexffmpeg essentials) y deno.exe (denoland/deno),
    empaquetandolas en src/VideoDw/EmbeddedBinaries/ para su incrustacion.
#>
[CmdletBinding()]
param(
    [switch]$Force,
    [switch]$UseGZip
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$repoRoot = Split-Path -Parent $PSScriptRoot
$embedDir = Join-Path $repoRoot 'src\VideoDw\EmbeddedBinaries'
$manifestPath = Join-Path $embedDir 'binaries-manifest.json'

Write-Host '=== VideoDw: Bootstrap del entorno de desarrollo ===' -ForegroundColor Cyan

# 1. Prerrequisitos
$dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnetCmd) {
    throw '.NET SDK no encontrado en PATH. Instala .NET 8/9/10 SDK.'
}
$sdks = & dotnet --list-sdks
$hasSupportedSdk = $false
foreach ($line in $sdks) {
    if ($line -match '^(\d+)\.') {
        if ([int]$Matches[1] -ge 8) { $hasSupportedSdk = $true }
    }
}
if (-not $hasSupportedSdk) {
    throw "Se requiere .NET SDK 8 o superior. SDKs detectados:`n$($sdks -join "`n")"
}
Write-Host ("  [OK] .NET SDK: " + ($sdks -join '; ')) -ForegroundColor Green

$gitCmd = Get-Command git -ErrorAction SilentlyContinue
if (-not $gitCmd) {
    throw 'Git no encontrado en PATH.'
}
Write-Host ("  [OK] Git: " + (& git --version)) -ForegroundColor Green
Write-Host ("  [OK] PowerShell: " + $PSVersionTable.PSVersion.ToString()) -ForegroundColor Green

# Comprobar si ya existen binarios empaquetados
$suffix = if ($UseGZip) { '.gz' } else { '' }
$expectedFiles = @("yt-dlp.exe$suffix", "ffmpeg.exe$suffix", "ffprobe.exe$suffix", "deno.exe$suffix", 'binaries-manifest.json')
$allPresent = $true
foreach ($f in $expectedFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $embedDir $f))) {
        $allPresent = $false
        break
    }
}

if ($allPresent -and -not $Force) {
    Write-Host '  [OK] Los binarios embebidos ya estan presentes. Usa -Force para redescargarlos.' -ForegroundColor Yellow
    exit 0
}

if (Test-Path -LiteralPath $embedDir) {
    Get-ChildItem -LiteralPath $embedDir -File -ErrorAction SilentlyContinue | Remove-Item -Force
}
New-Item -ItemType Directory -Path $embedDir -Force | Out-Null

$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ("videodw_bootstrap_" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tempDir -Force | Out-Null

function Get-FileSha256Lower([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Compress-FileGZip([string]$SourceFile, [string]$DestFile) {
    $inFs = [System.IO.File]::OpenRead($SourceFile)
    $outFs = [System.IO.File]::Create($DestFile)
    $gz = New-Object System.IO.Compression.GZipStream($outFs, [System.IO.Compression.CompressionLevel]::Optimal)
    try {
        $inFs.CopyTo($gz)
    }
    finally {
        $gz.Dispose()
        $outFs.Dispose()
        $inFs.Dispose()
    }
}

function Invoke-DownloadFile([string]$Url, [string]$Destination) {
    Write-Host "  Descargando: $Url"
    $headers = @{ 'User-Agent' = 'VideoDw-Bootstrap/1.1.0' }
    Invoke-WebRequest -Uri $Url -OutFile $Destination -Headers $headers -UseBasicParsing
}

try {
    $apiHeaders = @{ 'User-Agent' = 'VideoDw-Bootstrap/1.1.0' }
    Add-Type -AssemblyName System.IO.Compression.FileSystem

    # 2. Descargar y verificar yt-dlp.exe oficial
    Write-Host "`n[1/3] Obteniendo ultima release oficial de yt-dlp..." -ForegroundColor Cyan
    $ytRelease = Invoke-RestMethod -Uri 'https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest' -Headers $apiHeaders
    $ytExeAsset = $ytRelease.assets | Where-Object { $_.name -eq 'yt-dlp.exe' } | Select-Object -First 1
    $ytSumAsset = $ytRelease.assets | Where-Object { $_.name -eq 'SHA2-256SUMS' } | Select-Object -First 1
    if (-not $ytExeAsset -or -not $ytSumAsset) {
        throw 'No se encontraron yt-dlp.exe o SHA2-256SUMS en la ultima release de yt-dlp.'
    }

    $ytExePath = Join-Path $tempDir 'yt-dlp.exe'
    $ytSumPath = Join-Path $tempDir 'yt-dlp.SHA2-256SUMS'
    Invoke-DownloadFile -Url $ytExeAsset.browser_download_url -Destination $ytExePath
    Invoke-DownloadFile -Url $ytSumAsset.browser_download_url -Destination $ytSumPath

    $expectedYtHash = $null
    foreach ($line in (Get-Content -LiteralPath $ytSumPath)) {
        if ($line -match '^([0-9a-fA-F]{64})\s+\*?yt-dlp\.exe\s*$') {
            $expectedYtHash = $Matches[1].ToLowerInvariant()
            break
        }
    }
    if (-not $expectedYtHash) {
        throw 'No se pudo extraer el SHA-256 de yt-dlp.exe desde SHA2-256SUMS.'
    }
    $actualYtHash = Get-FileSha256Lower $ytExePath
    if ($actualYtHash -ne $expectedYtHash) {
        throw "Error de integridad en yt-dlp.exe. Esperado: $expectedYtHash, Obtenido: $actualYtHash"
    }
    Write-Host "  [OK] yt-dlp.exe verificado (SHA-256: $actualYtHash)" -ForegroundColor Green

    # 3. Descargar y verificar FFmpeg essentials oficial de GyanD (GyanD/codexffmpeg)
    Write-Host "`n[2/3] Obteniendo ultima build estatica essentials win64 de FFmpeg (GyanD/codexffmpeg)..." -ForegroundColor Cyan
    $ffRelease = Invoke-RestMethod -Uri 'https://api.github.com/repos/GyanD/codexffmpeg/releases/latest' -Headers $apiHeaders
    $ffZipAsset = $ffRelease.assets | Where-Object { $_.name -like 'ffmpeg-*-essentials_build.zip' } | Select-Object -First 1
    if (-not $ffZipAsset) {
        throw 'No se encontro el asset ffmpeg-*-essentials_build.zip en la ultima release de GyanD/codexffmpeg.'
    }

    $expectedFfHash = $null
    if ($ffZipAsset.PSObject.Properties.Name -contains 'digest' -and $ffZipAsset.digest -match '^sha256:([0-9a-fA-F]{64})$') {
        $expectedFfHash = $Matches[1].ToLowerInvariant()
        Write-Host "  Checksum oficial obtenido del digest de GitHub Releases ($($ffZipAsset.name))."
    } else {
        Write-Host '  Obteniendo checksum desde gyan.dev (.sha256)...'
        $shaContent = (Invoke-WebRequest -Uri 'https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip.sha256' -Headers $apiHeaders -UseBasicParsing).Content.Trim()
        if ($shaContent -match '^([0-9a-fA-F]{64})') {
            $expectedFfHash = $Matches[1].ToLowerInvariant()
        }
    }
    if (-not $expectedFfHash) {
        throw 'No se pudo obtener el SHA-256 oficial de FFmpeg essentials.'
    }

    $ffZipPath = Join-Path $tempDir 'ffmpeg-essentials.zip'
    Invoke-DownloadFile -Url $ffZipAsset.browser_download_url -Destination $ffZipPath

    $actualFfHash = Get-FileSha256Lower $ffZipPath
    if ($actualFfHash -ne $expectedFfHash) {
        throw "Error de integridad en $($ffZipAsset.name). Esperado: $expectedFfHash, Obtenido: $actualFfHash"
    }
    Write-Host "  [OK] $($ffZipAsset.name) verificado (SHA-256: $actualFfHash)" -ForegroundColor Green

    $ffmpegExePath = Join-Path $tempDir 'ffmpeg.exe'
    $ffprobeExePath = Join-Path $tempDir 'ffprobe.exe'
    $zip = [System.IO.Compression.ZipFile]::OpenRead($ffZipPath)
    try {
        foreach ($entry in $zip.Entries) {
            if ($entry.FullName -like '*/bin/ffmpeg.exe') {
                [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $ffmpegExePath, $true)
            } elseif ($entry.FullName -like '*/bin/ffprobe.exe') {
                [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $ffprobeExePath, $true)
            }
        }
    }
    finally {
        $zip.Dispose()
    }

    if (-not (Test-Path -LiteralPath $ffmpegExePath) -or -not (Test-Path -LiteralPath $ffprobeExePath)) {
        throw 'No se pudieron extraer ffmpeg.exe y ffprobe.exe desde el paquete zip.'
    }

    # 4. Descargar y verificar Deno oficial win64 (denoland/deno) para retos JS de YouTube
    Write-Host "`n[3/3] Obteniendo ultima release oficial de Deno win64 (denoland/deno)..." -ForegroundColor Cyan
    $denoRelease = Invoke-RestMethod -Uri 'https://api.github.com/repos/denoland/deno/releases/latest' -Headers $apiHeaders
    $denoZipAsset = $denoRelease.assets | Where-Object { $_.name -eq 'deno-x86_64-pc-windows-msvc.zip' } | Select-Object -First 1
    if (-not $denoZipAsset) {
        throw 'No se encontro deno-x86_64-pc-windows-msvc.zip en la ultima release de denoland/deno.'
    }

    $expectedDenoHash = $null
    if ($denoZipAsset.PSObject.Properties.Name -contains 'digest' -and $denoZipAsset.digest -match '^sha256:([0-9a-fA-F]{64})$') {
        $expectedDenoHash = $Matches[1].ToLowerInvariant()
        Write-Host "  Checksum oficial obtenido del digest de GitHub Releases ($($denoZipAsset.name))."
    } else {
        $denoSumAsset = $denoRelease.assets | Where-Object { $_.name -eq 'deno-x86_64-pc-windows-msvc.zip.sha256sum' } | Select-Object -First 1
        if ($denoSumAsset) {
            $denoSumPath = Join-Path $tempDir 'deno.sha256sum'
            Invoke-DownloadFile -Url $denoSumAsset.browser_download_url -Destination $denoSumPath
            $sumText = (Get-Content -LiteralPath $denoSumPath -Raw).Trim()
            if ($sumText -match '([0-9a-fA-F]{64})') {
                $expectedDenoHash = $Matches[1].ToLowerInvariant()
            }
        }
    }
    if (-not $expectedDenoHash) {
        throw 'No se pudo obtener el SHA-256 oficial de Deno.'
    }

    $denoZipPath = Join-Path $tempDir 'deno-win64.zip'
    Invoke-DownloadFile -Url $denoZipAsset.browser_download_url -Destination $denoZipPath

    $actualDenoHash = Get-FileSha256Lower $denoZipPath
    if ($actualDenoHash -ne $expectedDenoHash) {
        throw "Error de integridad en $($denoZipAsset.name). Esperado: $expectedDenoHash, Obtenido: $actualDenoHash"
    }
    Write-Host "  [OK] $($denoZipAsset.name) verificado (SHA-256: $actualDenoHash)" -ForegroundColor Green

    $denoExePath = Join-Path $tempDir 'deno.exe'
    $denoZip = [System.IO.Compression.ZipFile]::OpenRead($denoZipPath)
    try {
        foreach ($entry in $denoZip.Entries) {
            if ($entry.Name -eq 'deno.exe') {
                [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $denoExePath, $true)
                break
            }
        }
    }
    finally {
        $denoZip.Dispose()
    }

    if (-not (Test-Path -LiteralPath $denoExePath)) {
        throw 'No se pudo extraer deno.exe desde el paquete zip.'
    }

    # Consultar versiones exactas
    $ytVersion = (& $ytExePath --version | Select-Object -First 1).Trim()
    $ffmpegVersion = (& $ffmpegExePath -version | Select-Object -First 1).Trim()
    $ffprobeVersion = (& $ffprobeExePath -version | Select-Object -First 1).Trim()
    $denoVersion = (& $denoExePath --version | Select-Object -First 1).Trim()

    Write-Host "`nVersiones detectadas:" -ForegroundColor Cyan
    Write-Host "  yt-dlp : $ytVersion"
    Write-Host "  ffmpeg : $ffmpegVersion"
    Write-Host "  ffprobe: $ffprobeVersion"
    Write-Host "  deno   : $denoVersion"

    $compressionMode = if ($UseGZip) { 'gzip' } else { 'none' }
    Write-Host "`nEmpaquetando binarios embebidos (modo: $compressionMode)..." -ForegroundColor Cyan
    $tools = @(
        @{ FileName = 'yt-dlp.exe';  Source = $ytExePath;      Version = $ytVersion },
        @{ FileName = 'ffmpeg.exe';  Source = $ffmpegExePath;  Version = $ffmpegVersion },
        @{ FileName = 'ffprobe.exe'; Source = $ffprobeExePath; Version = $ffprobeVersion },
        @{ FileName = 'deno.exe';    Source = $denoExePath;    Version = $denoVersion }
    )

    $manifestTools = New-Object System.Collections.Generic.List[object]
    foreach ($tool in $tools) {
        $packagedName = "$($tool.FileName)$suffix"
        $packagedDest = Join-Path $embedDir $packagedName
        if ($UseGZip) {
            Compress-FileGZip -SourceFile $tool.Source -DestFile $packagedDest
        } else {
            Copy-Item -LiteralPath $tool.Source -Destination $packagedDest -Force
        }

        $rawInfo = Get-Item -LiteralPath $tool.Source
        $pkgInfo = Get-Item -LiteralPath $packagedDest
        $rawSha = Get-FileSha256Lower $tool.Source

        $manifestTools.Add([ordered]@{
            fileName          = $tool.FileName
            resourceName      = "VideoDw.EmbeddedBinaries.$packagedName"
            compression       = $compressionMode
            version           = $tool.Version
            sha256            = $rawSha
            uncompressedBytes = $rawInfo.Length
            compressedBytes   = $pkgInfo.Length
        })

        Write-Host ("  [OK] {0}: {1:N2} MB -> {2:N2} MB ({3})" -f $tool.FileName, ($rawInfo.Length / 1MB), ($pkgInfo.Length / 1MB), $compressionMode) -ForegroundColor Green
    }

    $manifest = [ordered]@{
        generatedUtc = (Get-Date).ToUniversalTime().ToString('o')
        compression  = $compressionMode
        tools        = $manifestTools
    }
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 5), $utf8NoBom)

    Write-Host "`nBootstrap completado. Manifiesto guardado en: $manifestPath" -ForegroundColor Green
}
finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

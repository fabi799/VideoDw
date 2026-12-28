#Requires -Version 5.1
<#
.SYNOPSIS
    Prepara el entorno de desarrollo de VideoDw: comprueba prerrequisitos
    (.NET SDK, PowerShell, Git) y descarga con verificacion SHA-256 las
    versiones oficiales estaticas win-x64 de yt-dlp.exe, ffmpeg.exe y ffprobe.exe,
    comprimiendolas en src/VideoDw/EmbeddedBinaries/ para su incrustacion.
#>
[CmdletBinding()]
param(
    [switch]$Force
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
        $major = [int]$Matches[1]
        if ($major -ge 8) { $hasSupportedSdk = $true }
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
$expectedFiles = @('yt-dlp.exe.gz', 'ffmpeg.exe.gz', 'ffprobe.exe.gz', 'binaries-manifest.json')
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
    $headers = @{ 'User-Agent' = 'VideoDw-Bootstrap/1.0' }
    Invoke-WebRequest -Uri $Url -OutFile $Destination -Headers $headers -UseBasicParsing
}

try {
    $apiHeaders = @{ 'User-Agent' = 'VideoDw-Bootstrap/1.0' }

    # 2. Descargar y verificar yt-dlp.exe oficial
    Write-Host "`n[1/2] Obteniendo ultima release oficial de yt-dlp..." -ForegroundColor Cyan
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

    # 3. Descargar y verificar FFmpeg static win64 oficial (yt-dlp/FFmpeg-Builds)
    Write-Host "`n[2/2] Obteniendo ultima build estatica win64 de FFmpeg (yt-dlp/FFmpeg-Builds)..." -ForegroundColor Cyan
    $ffRelease = Invoke-RestMethod -Uri 'https://api.github.com/repos/yt-dlp/FFmpeg-Builds/releases/latest' -Headers $apiHeaders
    $ffZipAsset = $ffRelease.assets | Where-Object { $_.name -eq 'ffmpeg-master-latest-win64-gpl.zip' } | Select-Object -First 1
    $ffSumAsset = $ffRelease.assets | Where-Object { $_.name -eq 'checksums.sha256' } | Select-Object -First 1
    if (-not $ffZipAsset -or -not $ffSumAsset) {
        throw 'No se encontraron ffmpeg-master-latest-win64-gpl.zip o checksums.sha256 en yt-dlp/FFmpeg-Builds.'
    }

    $ffZipPath = Join-Path $tempDir 'ffmpeg-win64.zip'
    $ffSumPath = Join-Path $tempDir 'ffmpeg.checksums.sha256'
    Invoke-DownloadFile -Url $ffZipAsset.browser_download_url -Destination $ffZipPath
    Invoke-DownloadFile -Url $ffSumAsset.browser_download_url -Destination $ffSumPath

    $expectedFfHash = $null
    foreach ($line in (Get-Content -LiteralPath $ffSumPath)) {
        if ($line -match '^([0-9a-fA-F]{64})\s+\*?ffmpeg-master-latest-win64-gpl\.zip\s*$') {
            $expectedFfHash = $Matches[1].ToLowerInvariant()
            break
        }
    }
    if (-not $expectedFfHash) {
        throw 'No se pudo extraer el SHA-256 de ffmpeg-master-latest-win64-gpl.zip desde checksums.sha256.'
    }
    $actualFfHash = Get-FileSha256Lower $ffZipPath
    if ($actualFfHash -ne $expectedFfHash) {
        throw "Error de integridad en ffmpeg-master-latest-win64-gpl.zip. Esperado: $expectedFfHash, Obtenido: $actualFfHash"
    }
    Write-Host "  [OK] FFmpeg zip verificado (SHA-256: $actualFfHash)" -ForegroundColor Green

    # Extraer unicamente ffmpeg.exe y ffprobe.exe
    Add-Type -AssemblyName System.IO.Compression.FileSystem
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

    # Consultar versiones exactas
    $ytVersion = (& $ytExePath --version | Select-Object -First 1).Trim()
    $ffmpegVersion = (& $ffmpegExePath -version | Select-Object -First 1).Trim()
    $ffprobeVersion = (& $ffprobeExePath -version | Select-Object -First 1).Trim()

    Write-Host "`nVersiones detectadas:" -ForegroundColor Cyan
    Write-Host "  yt-dlp : $ytVersion"
    Write-Host "  ffmpeg : $ffmpegVersion"
    Write-Host "  ffprobe: $ffprobeVersion"

    # Comprimir en GZip y generar manifiesto
    Write-Host "`nComprimiendo binarios embebidos (GZip)..." -ForegroundColor Cyan
    $tools = @(
        @{ FileName = 'yt-dlp.exe';  Source = $ytExePath;      Version = $ytVersion },
        @{ FileName = 'ffmpeg.exe';  Source = $ffmpegExePath;  Version = $ffmpegVersion },
        @{ FileName = 'ffprobe.exe'; Source = $ffprobeExePath; Version = $ffprobeVersion }
    )

    $manifestTools = New-Object System.Collections.Generic.List[object]
    foreach ($tool in $tools) {
        $gzName = "$($tool.FileName).gz"
        $gzDest = Join-Path $embedDir $gzName
        Compress-FileGZip -SourceFile $tool.Source -DestFile $gzDest

        $rawInfo = Get-Item -LiteralPath $tool.Source
        $gzInfo = Get-Item -LiteralPath $gzDest
        $rawSha = Get-FileSha256Lower $tool.Source

        $manifestTools.Add([ordered]@{
            fileName          = $tool.FileName
            resourceName      = "VideoDw.EmbeddedBinaries.$gzName"
            version           = $tool.Version
            sha256            = $rawSha
            uncompressedBytes = $rawInfo.Length
            compressedBytes   = $gzInfo.Length
        })

        Write-Host ("  [OK] {0}: {1:N2} MB -> {2:N2} MB (.gz)" -f $tool.FileName, ($rawInfo.Length / 1MB), ($gzInfo.Length / 1MB)) -ForegroundColor Green
    }

    $manifest = [ordered]@{
        generatedUtc = (Get-Date).ToUniversalTime().ToString('o')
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

#Requires -Version 5.1
<#
.SYNOPSIS
    Compila VideoDw como unico ejecutable portable win-x64 self-contained en dist/VideoDw.exe,
    verifica que no existan DLLs ni archivos sueltos necesarios junto al .exe y genera dist/SHA256SUMS.txt.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $repoRoot 'src\VideoDw\VideoDw.csproj'
$manifest = Join-Path $repoRoot 'src\VideoDw\EmbeddedBinaries\binaries-manifest.json'
$distDir = Join-Path $repoRoot 'dist'

Write-Host '=== VideoDw: Build Release Single-File ===' -ForegroundColor Cyan

if (-not (Test-Path -LiteralPath $manifest)) {
    throw "No se encontraron los binarios embebidos. Ejecuta primero: powershell -ExecutionPolicy Bypass -File scripts\bootstrap_dev.ps1"
}

if (Test-Path -LiteralPath $distDir) {
    Remove-Item -LiteralPath $distDir -Recurse -Force
}
New-Item -ItemType Directory -Path $distDir -Force | Out-Null

& dotnet publish $csproj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $distDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish fallo con codigo de salida $LASTEXITCODE."
}

# Eliminar posibles simbolos PDB sueltos si se generaron
Get-ChildItem -LiteralPath $distDir -Filter '*.pdb' -ErrorAction SilentlyContinue | Remove-Item -Force

# Verificar estrictamente que solo existe VideoDw.exe en dist/
$filesInDist = @(Get-ChildItem -LiteralPath $distDir -Force)
if ($filesInDist.Count -ne 1 -or $filesInDist[0].Name -ne 'VideoDw.exe') {
    $listing = ($filesInDist | ForEach-Object { $_.Name }) -join ', '
    throw "Error de portabilidad: dist/ contiene archivos inesperados junto a VideoDw.exe: [$listing]"
}

$exePath = Join-Path $distDir 'VideoDw.exe'
$exeInfo = Get-Item -LiteralPath $exePath
$sha256 = (Get-FileHash -LiteralPath $exePath -Algorithm SHA256).Hash.ToLowerInvariant()

$sumsPath = Join-Path $distDir 'SHA256SUMS.txt'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($sumsPath, "$sha256  VideoDw.exe`n", $utf8NoBom)

Write-Host ''
Write-Host '[OK] Build portable completado:' -ForegroundColor Green
Write-Host ("  Archivo : {0}" -f $exePath)
Write-Host ("  Tamano  : {0:N0} bytes ({1:N2} MB)" -f $exeInfo.Length, ($exeInfo.Length / 1MB))
Write-Host ("  SHA-256 : {0}" -f $sha256)
Write-Host ("  Checksums: {0}" -f $sumsPath)

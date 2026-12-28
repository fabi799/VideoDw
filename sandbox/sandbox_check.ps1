#Requires -Version 5.1
<#
.SYNOPSIS
    Script de verificacion ejecutado automaticamente dentro de Windows Sandbox
    para validar que VideoDw.exe es 100% portable en un Windows limpio.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Write-Host '=== VideoDw: Verificacion en Windows Sandbox ===' -ForegroundColor Cyan

# 1. Confirmar entorno limpio (sin .NET, yt-dlp, ffmpeg ni winget)
foreach ($tool in @('dotnet', 'yt-dlp', 'ffmpeg', 'ffprobe', 'winget')) {
    $found = Get-Command $tool -ErrorAction SilentlyContinue
    $status = if ($found) { "presente ($($found.Source))" } else { 'no instalado (limpio)' }
    Write-Host "  Entorno [$tool]: $status"
}

# 2. Copiar unicamente VideoDw.exe al Escritorio del Sandbox
$distExe = Join-Path $env:USERPROFILE 'Desktop\VideoDwDist\VideoDw.exe'
$localExe = Join-Path $env:USERPROFILE 'Desktop\VideoDw.exe'
if (-not (Test-Path -LiteralPath $distExe)) {
    throw "No se encontro $distExe. Compila primero con scripts\build_release.ps1 en el equipo host."
}
Copy-Item -LiteralPath $distExe -Destination $localExe -Force
Write-Host "`n[1/4] VideoDw.exe copiado al Escritorio del Sandbox (sin DLLs ni archivos adicionales)." -ForegroundColor Green

# 3. Extraccion silenciosa en %LOCALAPPDATA%\VideoDw\bin
Write-Host '[2/4] Ejecutando extraccion de binarios embebidos...' -ForegroundColor Cyan
& $localExe --extract-only
if ($LASTEXITCODE -ne 0) {
    throw "VideoDw.exe --extract-only fallo con codigo $LASTEXITCODE"
}

$binDir = Join-Path $env:LOCALAPPDATA 'VideoDw\bin'
foreach ($f in @('yt-dlp.exe', 'ffmpeg.exe', 'ffprobe.exe', 'deno.exe')) {
    $p = Join-Path $binDir $f
    if (-not (Test-Path -LiteralPath $p)) {
        throw "Falta binario extraido: $p"
    }
}
Write-Host "  [OK] Binarios extraidos en $binDir (Escritorio limpio)." -ForegroundColor Green

# 4. Comprobar yt-dlp -U y descarga de prueba con deno embebido
Write-Host '[3/4] Probando yt-dlp -U y descarga corta...' -ForegroundColor Cyan
$yt = Join-Path $binDir 'yt-dlp.exe'
$deno = Join-Path $binDir 'deno.exe'
& $yt --version
& $yt -U

$dlDir = Join-Path $env:USERPROFILE 'Downloads\YouTube'
New-Item -ItemType Directory -Path $dlDir -Force | Out-Null
& $yt --no-playlist --encoding utf-8 --ffmpeg-location $binDir --no-js-runtimes --js-runtimes "deno:$deno" `
    -f 'bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/b' --merge-output-format mp4 `
    -o (Join-Path $dlDir '%(title)s.%(ext)s') `
    'https://www.youtube.com/watch?v=jNQXAC9IVRw'

# 5. Lanzar la interfaz grafica de VideoDw para validacion visual
Write-Host "`n[4/4] Abriendo VideoDw.exe (interfaz grafica)..." -ForegroundColor Green
Start-Process -FilePath $localExe

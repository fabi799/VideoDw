#Requires -Version 5.1
<#
.SYNOPSIS
    Ejecuta pruebas unitarias xUnit y una verificacion funcional real con dist/VideoDw.exe:
    - Extraccion aislada en entorno limpio (PATH minimo y LOCALAPPDATA temporal)
    - Descarga corta en MP3 (con thumbnail y metadatos)
    - Descarga corta en MP4
    - Recorte de pocos segundos con sufijo limpio en nombre de salida
    - Descarga simultanea de 2 enlaces en paralelo
    - Comprobacion de actualizacion interna (yt-dlp -U)
#>
[CmdletBinding()]
param(
    [switch]$KeepTempFiles
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$slnPath = Join-Path $repoRoot 'VideoDw.sln'
$exePath = Join-Path $repoRoot 'dist\VideoDw.exe'

Write-Host '=== VideoDw: QA Automatizado ===' -ForegroundColor Cyan

# 1. Pruebas unitarias xUnit
Write-Host "`n[1/6] Ejecutando pruebas unitarias xUnit..." -ForegroundColor Cyan
& dotnet test $slnPath -c Release --verbosity minimal
if ($LASTEXITCODE -ne 0) {
    throw "Las pruebas unitarias fallaron (codigo $LASTEXITCODE)."
}

# 2. Verificar dist/VideoDw.exe unico
Write-Host "`n[2/6] Verificando ejecutable unico dist/VideoDw.exe..." -ForegroundColor Cyan
if (-not (Test-Path -LiteralPath $exePath)) {
    throw "No existe dist/VideoDw.exe. Ejecuta primero scripts\build_release.ps1."
}
$distFiles = @(Get-ChildItem -LiteralPath (Split-Path -Parent $exePath) -File | Select-Object -ExpandProperty Name)
$unexpected = @($distFiles | Where-Object { $_ -notin @('VideoDw.exe', 'SHA256SUMS.txt') })
if ($unexpected.Count -gt 0) {
    throw "Archivos no permitidos en dist/: $($unexpected -join ', ')"
}
Write-Host "  [OK] dist/ contiene unicamente: $($distFiles -join ', ')" -ForegroundColor Green

# 3. Simulacion de entorno limpio (PATH minimo + LOCALAPPDATA aislado) + extraccion real
$qaRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("VideoDw_QA_Español_ç_ñ_" + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$isolatedLocalAppData = Join-Path $qaRoot 'LocalAppData'
$outputDir = Join-Path $qaRoot 'Descargas_Español_ç_ñ'
New-Item -ItemType Directory -Path $isolatedLocalAppData, $outputDir -Force | Out-Null

try {
    Write-Host "`n[3/6] Probando extraccion autocontenida con PATH minimo y LOCALAPPDATA aislado..." -ForegroundColor Cyan
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $exePath
    $psi.Arguments = '--extract-only'
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true
    $psi.EnvironmentVariables['LOCALAPPDATA'] = $isolatedLocalAppData
    $psi.EnvironmentVariables['PATH'] = "$env:SystemRoot\System32;$env:SystemRoot"

    $proc = [System.Diagnostics.Process]::Start($psi)
    $stdout = $proc.StandardOutput.ReadToEnd()
    $stderr = $proc.StandardError.ReadToEnd()
    $proc.WaitForExit()

    if ($proc.ExitCode -ne 0) {
        throw "VideoDw.exe --extract-only fallo (codigo $($proc.ExitCode)). StdErr: $stderr"
    }

    $binDir = Join-Path $isolatedLocalAppData 'VideoDw\bin'
    $ytDlp = Join-Path $binDir 'yt-dlp.exe'
    $ffmpeg = Join-Path $binDir 'ffmpeg.exe'
    $ffprobe = Join-Path $binDir 'ffprobe.exe'

    foreach ($bin in @($ytDlp, $ffmpeg, $ffprobe)) {
        if (-not (Test-Path -LiteralPath $bin) -or (Get-Item -LiteralPath $bin).Length -le 0) {
            throw "Falta binario extraido: $bin"
        }
    }
    Write-Host "  [OK] Binarios extraidos en entorno limpio: $binDir" -ForegroundColor Green

    # Helper para ejecutar yt-dlp con UTF-8 forzado
    function Invoke-YtDlpTest([string[]]$YtArgs, [string]$Label) {
        $p = New-Object System.Diagnostics.ProcessStartInfo
        $p.FileName = $ytDlp
        $p.UseShellExecute = $false
        $p.RedirectStandardOutput = $true
        $p.RedirectStandardError = $true
        $p.StandardOutputEncoding = [System.Text.Encoding]::UTF8
        $p.StandardErrorEncoding = [System.Text.Encoding]::UTF8
        $p.CreateNoWindow = $true
        $p.EnvironmentVariables['PYTHONIOENCODING'] = 'utf-8'
        $p.EnvironmentVariables['PYTHONUTF8'] = '1'
        $p.EnvironmentVariables['PATH'] = "$env:SystemRoot\System32;$env:SystemRoot"

        # Escape args cleanly for Windows command line
        $escaped = $YtArgs | ForEach-Object {
            if ($_ -match '[\s"]') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ }
        }
        $p.Arguments = $escaped -join ' '

        $child = [System.Diagnostics.Process]::Start($p)
        $outTask = $child.StandardOutput.ReadToEndAsync()
        $errTask = $child.StandardError.ReadToEndAsync()
        $child.WaitForExit()
        $out = $outTask.GetAwaiter().GetResult()
        $err = $errTask.GetAwaiter().GetResult()

        if ($child.ExitCode -ne 0) {
            throw "Fallo '$Label' (codigo $($child.ExitCode)):`n$out`n$err"
        }
        return $out
    }

    $url1 = 'https://www.youtube.com/watch?v=jNQXAC9IVRw'
    $url2 = 'https://www.youtube.com/watch?v=C0DPdy98e4c'

    # 4. Prueba funcional MP3, MP4 y Recorte en carpeta con caracteres Unicode
    Write-Host "`n[4/6] Descarga real MP3, MP4 y recorte (carpeta Unicode)..." -ForegroundColor Cyan

    $mp3Dir = Join-Path $outputDir 'MP3_Español'
    $mp4Dir = Join-Path $outputDir 'MP4_Español'
    $clipDir = Join-Path $outputDir 'Recorte_ç_ñ'
    New-Item -ItemType Directory -Path $mp3Dir, $mp4Dir, $clipDir -Force | Out-Null

    # 4a. MP3
    Invoke-YtDlpTest -Label 'Descarga MP3' -YtArgs @(
        '--no-playlist', '--encoding', 'utf-8', '--ffmpeg-location', $binDir,
        '--newline', '--progress', '--no-simulate',
        '-x', '--audio-format', 'mp3', '--audio-quality', '0', '--embed-thumbnail', '--add-metadata',
        '-o', (Join-Path $mp3Dir '%(title)s.%(ext)s'),
        $url1
    ) | Out-Null
    $mp3File = Get-ChildItem -LiteralPath $mp3Dir -Filter '*.mp3' | Select-Object -First 1
    if (-not $mp3File -or $mp3File.Length -le 0) { throw 'No se genero el archivo MP3.' }
    $mp3Probe = & $ffprobe -v error -show_entries format=format_name,duration -of default=nw=1 $mp3File.FullName
    Write-Host ("  [OK] MP3 generado: {0} ({1:N1} KB) | {2}" -f $mp3File.Name, ($mp3File.Length / 1KB), ($mp3Probe -join ', ')) -ForegroundColor Green

    # 4b. MP4
    Invoke-YtDlpTest -Label 'Descarga MP4' -YtArgs @(
        '--no-playlist', '--encoding', 'utf-8', '--ffmpeg-location', $binDir,
        '--newline', '--progress', '--no-simulate',
        '-f', 'bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/b', '--merge-output-format', 'mp4',
        '-o', (Join-Path $mp4Dir '%(title)s.%(ext)s'),
        $url1
    ) | Out-Null
    $mp4File = Get-ChildItem -LiteralPath $mp4Dir -Filter '*.mp4' | Select-Object -First 1
    if (-not $mp4File -or $mp4File.Length -le 0) { throw 'No se genero el archivo MP4.' }
    $mp4Probe = & $ffprobe -v error -show_entries format=format_name,duration -of default=nw=1 $mp4File.FullName
    Write-Host ("  [OK] MP4 generado: {0} ({1:N1} KB) | {2}" -f $mp4File.Name, ($mp4File.Length / 1KB), ($mp4Probe -join ', ')) -ForegroundColor Green

    # 4c. Recorte (00:02 - 00:07)
    Invoke-YtDlpTest -Label 'Recorte MP4' -YtArgs @(
        '--no-playlist', '--encoding', 'utf-8', '--ffmpeg-location', $binDir,
        '--newline', '--progress', '--no-simulate',
        '-f', 'bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/b', '--merge-output-format', 'mp4',
        '--download-sections', '*00:02-00:07', '--force-keyframes-at-cuts',
        '-o', (Join-Path $clipDir '%(title)s [00-02_00-07].%(ext)s'),
        $url1
    ) | Out-Null
    $clipFile = Get-ChildItem -LiteralPath $clipDir -Filter '*[00-02_00-07]*.mp4' | Select-Object -First 1
    if (-not $clipFile -or $clipFile.Length -le 0) { throw 'No se genero el archivo recortado con sufijo [00-02_00-07].' }
    $clipDurationStr = (& $ffprobe -v error -show_entries format=duration -of default=nw=1:nk=1 $clipFile.FullName | Select-Object -First 1).Trim()
    $clipDuration = [double]::Parse($clipDurationStr, [System.Globalization.CultureInfo]::InvariantCulture)
    if ($clipDuration -lt 2.0 -or $clipDuration -gt 10.0) {
        throw "Duracion inesperada del recorte: $clipDuration s (esperado ~5 s)."
    }
    Write-Host ("  [OK] Recorte generado: {0} (duracion: {1:N2} s)" -f $clipFile.Name, $clipDuration) -ForegroundColor Green

    # 5. Descarga simultanea de 2 enlaces
    Write-Host "`n[5/6] Probando descarga simultanea de 2 enlaces en paralelo..." -ForegroundColor Cyan
    $parDir1 = Join-Path $outputDir 'Paralelo_1'
    $parDir2 = Join-Path $outputDir 'Paralelo_2'
    New-Item -ItemType Directory -Path $parDir1, $parDir2 -Force | Out-Null

    $job1 = Start-Job -ScriptBlock {
        param($yt, $bin, $dst, $u)
        $env:PYTHONIOENCODING = 'utf-8'
        $env:PYTHONUTF8 = '1'
        & $yt --no-playlist --encoding utf-8 --ffmpeg-location $bin --newline --progress --no-simulate `
            -f 'bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/b' --merge-output-format mp4 `
            -o (Join-Path $dst '%(title)s.%(ext)s') $u 2>&1
        return $LASTEXITCODE
    } -ArgumentList $ytDlp, $binDir, $parDir1, $url1

    $job2 = Start-Job -ScriptBlock {
        param($yt, $bin, $dst, $u)
        $env:PYTHONIOENCODING = 'utf-8'
        $env:PYTHONUTF8 = '1'
        & $yt --no-playlist --encoding utf-8 --ffmpeg-location $bin --newline --progress --no-simulate `
            -x --audio-format mp3 --audio-quality 0 --embed-thumbnail --add-metadata `
            -o (Join-Path $dst '%(title)s.%(ext)s') $u 2>&1
        return $LASTEXITCODE
    } -ArgumentList $ytDlp, $binDir, $parDir2, $url2

    Wait-Job -Job @($job1, $job2) | Out-Null
    $res1 = Receive-Job -Job $job1
    $res2 = Receive-Job -Job $job2
    $code1 = $res1[-1]
    $code2 = $res2[-1]
    Remove-Job -Job @($job1, $job2) -Force

    if ($code1 -ne 0 -or $code2 -ne 0) {
        throw "Descarga simultanea fallo (code1=$code1, code2=$code2).`nJob1:`n$($res1 -join "`n")`nJob2:`n$($res2 -join "`n")"
    }
    $parFile1 = Get-ChildItem -LiteralPath $parDir1 -Filter '*.mp4' | Select-Object -First 1
    $parFile2 = Get-ChildItem -LiteralPath $parDir2 -Filter '*.mp3' | Select-Object -First 1
    if (-not $parFile1 -or -not $parFile2) {
        throw 'Falta uno de los archivos de la descarga simultanea.'
    }
    Write-Host ("  [OK] Descarga simultanea completada: '{0}' + '{1}'" -f $parFile1.Name, $parFile2.Name) -ForegroundColor Green

    # 6. Verificar yt-dlp -U (sin winget ni admin)
    Write-Host "`n[6/6] Verificando actualizacion interna (yt-dlp.exe -U)..." -ForegroundColor Cyan
    $verBefore = (& $ytDlp --version | Select-Object -First 1).Trim()
    $updOut = & $ytDlp -U 2>&1
    $updCode = $LASTEXITCODE
    $verAfter = (& $ytDlp --version | Select-Object -First 1).Trim()
    if ($updCode -ne 0) {
        throw "yt-dlp -U fallo con codigo $updCode`: $($updOut -join "`n")"
    }
    Write-Host ("  [OK] yt-dlp -U ejecutado correctamente (antes: {0}, despues: {1})" -f $verBefore, $verAfter) -ForegroundColor Green

    Write-Host "`n=== TODAS LAS VERIFICACIONES DE QA PASARON CORRECTAMENTE ===" -ForegroundColor Green
}
finally {
    if (-not $KeepTempFiles -and (Test-Path -LiteralPath $qaRoot)) {
        Remove-Item -LiteralPath $qaRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

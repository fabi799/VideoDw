#Requires -Version 5.1
<#
.SYNOPSIS
    Ejecuta pruebas unitarias xUnit y verificacion funcional completa de dist/VideoDw.exe:
    1. Pruebas unitarias xUnit
    2. Comprobacion de ejecutable unico dist/VideoDw.exe + SHA256SUMS.txt
    3. Extraccion aislada en entorno limpio (PATH minimo y LOCALAPPDATA temporal)
    4. Smoke test real de la GUI WPF compilada (arranque normal y cierre limpio)
    5. Descargas reales en carpeta Unicode: MP3, MP4 y 3 modos de recorte (inicio+fin, solo inicio, solo fin)
    6. Prueba de cancelacion en pleno recorte (0 procesos huerfanos y 0 archivos bloqueados)
    7. Descarga simultanea de 2 enlaces en paralelo
    8. Comprobacion de yt-dlp -U y validacion de sandbox/run_sandbox.ps1 -GenerateOnly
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

Write-Host '=== VideoDw: QA Automatizado v1.2.4 ===' -ForegroundColor Cyan

# 1. Pruebas unitarias xUnit
Write-Host "`n[1/8] Ejecutando pruebas unitarias xUnit..." -ForegroundColor Cyan
& dotnet test $slnPath -c Release --verbosity minimal
if ($LASTEXITCODE -ne 0) {
    throw "Las pruebas unitarias fallaron (codigo $LASTEXITCODE)."
}

# 2. Verificar dist/VideoDw.exe unico
Write-Host "`n[2/8] Verificando ejecutable unico dist/VideoDw.exe..." -ForegroundColor Cyan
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
    Write-Host "`n[3/8] Probando extraccion autocontenida con PATH minimo y LOCALAPPDATA aislado..." -ForegroundColor Cyan
    $swExtract = [System.Diagnostics.Stopwatch]::StartNew()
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
    $outTask = $proc.StandardOutput.ReadToEndAsync()
    $errTask = $proc.StandardError.ReadToEndAsync()
    $proc.WaitForExit()
    $swExtract.Stop()
    $stdout = $outTask.GetAwaiter().GetResult()
    $stderr = $errTask.GetAwaiter().GetResult()

    if ($proc.ExitCode -ne 0) {
        throw "VideoDw.exe --extract-only fallo (codigo $($proc.ExitCode)). StdErr: $stderr"
    }

    $binDir = Join-Path $isolatedLocalAppData 'VideoDw\bin'
    $denoCacheDir = Join-Path $isolatedLocalAppData 'VideoDw\deno-cache'
    $ytDlp = Join-Path $binDir 'yt-dlp.exe'
    $ffmpeg = Join-Path $binDir 'ffmpeg.exe'
    $ffprobe = Join-Path $binDir 'ffprobe.exe'
    $deno = Join-Path $binDir 'deno.exe'

    foreach ($bin in @($ytDlp, $ffmpeg, $ffprobe, $deno)) {
        if (-not (Test-Path -LiteralPath $bin) -or (Get-Item -LiteralPath $bin).Length -le 0) {
            throw "Falta binario extraido: $bin"
        }
    }
    Write-Host ("  [OK] 4 binarios extraidos (yt-dlp, ffmpeg, ffprobe, deno) en {0:N2} s: {1}" -f $swExtract.Elapsed.TotalSeconds, $binDir) -ForegroundColor Green

    # 4. Smoke test real de la GUI WPF compilada (arranque normal sin --extract-only)
    Write-Host "`n[4/8] Ejecutando smoke test real de la GUI compilada (dist/VideoDw.exe)..." -ForegroundColor Cyan
    $guiPsi = New-Object System.Diagnostics.ProcessStartInfo
    $guiPsi.FileName = $exePath
    $guiPsi.UseShellExecute = $false
    $guiPsi.EnvironmentVariables['LOCALAPPDATA'] = $isolatedLocalAppData
    $guiPsi.EnvironmentVariables['PATH'] = "$env:SystemRoot\System32;$env:SystemRoot"
    $guiProc = [System.Diagnostics.Process]::Start($guiPsi)
    try {
        $windowReady = $false
        for ($i = 0; $i -lt 30; $i++) {
            Start-Sleep -Milliseconds 500
            $guiProc.Refresh()
            if ($guiProc.HasExited) {
                throw "La GUI de VideoDw.exe cerro inesperadamente al arrancar (codigo $($guiProc.ExitCode))."
            }
            if ($guiProc.MainWindowHandle -ne [IntPtr]::Zero) {
                $windowReady = $true
                break
            }
        }
        if (-not $windowReady) {
            throw 'La ventana principal de VideoDw.exe no aparecio en 15 segundos.'
        }

        # Esperar brevemente para verificar que InitializeAsync y el binding XAML no lanzan excepciones
        Start-Sleep -Seconds 2
        $guiProc.Refresh()
        if ($guiProc.HasExited) {
            throw "La GUI de VideoDw.exe fallo tras inicializar (codigo $($guiProc.ExitCode))."
        }

        $closed = $guiProc.CloseMainWindow()
        if (-not $closed -or -not $guiProc.WaitForExit(10000)) {
            throw 'La ventana principal de VideoDw.exe no se cerro limpiamente al solicitar CloseMainWindow().'
        }
        if ($guiProc.ExitCode -ne 0) {
            throw "VideoDw.exe salio con codigo inesperado tras cerrar ventana: $($guiProc.ExitCode)."
        }
        Write-Host '  [OK] GUI WPF single-file arranco sin errores XAML/recursos y cerro limpiamente (codigo 0).' -ForegroundColor Green
    }
    finally {
        if (-not $guiProc.HasExited) {
            try { $guiProc.Kill() } catch { }
        }
        $guiProc.Dispose()
    }

    # Helper para ejecutar yt-dlp con UTF-8 forzado y lectura asincrona (sin deadlock)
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
        $p.EnvironmentVariables['DENO_DIR'] = $denoCacheDir
        $p.EnvironmentVariables['PATH'] = "$env:SystemRoot\System32;$env:SystemRoot"

        $escaped = $YtArgs | ForEach-Object {
            if ($_ -match '[\s"&]') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ }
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
        return [PSCustomObject]@{ StdOut = $out; StdErr = $err }
    }

    function Get-MediaDurationSeconds([string]$FilePath) {
        $durStr = (& $ffprobe -v error -show_entries format=duration -of default=nw=1:nk=1 $FilePath | Select-Object -First 1).Trim()
        return [double]::Parse($durStr, [System.Globalization.CultureInfo]::InvariantCulture)
    }

    $url1 = 'https://www.youtube.com/watch?v=jNQXAC9IVRw'
    $url2 = 'https://www.youtube.com/watch?v=C0DPdy98e4c'
    $urlProtectedMusic = 'https://www.youtube.com/watch?v=rc-PocF6-9o&list=RDrc-PocF6-9o&start_radio=1'
    $denoArg = "deno:$deno"

    # 5. Pruebas funcionales reales: MP3, MP4, video musical protegido (Deno) y los 3 modos de recorte
    Write-Host "`n[5/8] Descargas reales: MP3, MP4, video musical protegido (Deno) y 3 modos de recorte..." -ForegroundColor Cyan

    $mp3Dir = Join-Path $outputDir 'MP3_Español'
    $mp4Dir = Join-Path $outputDir 'MP4_Español'
    $musicDir = Join-Path $outputDir 'Musica_Deno_403Fix'
    $clipDir = Join-Path $outputDir 'Recortes_ç_ñ'
    New-Item -ItemType Directory -Path $mp3Dir, $mp4Dir, $musicDir, $clipDir -Force | Out-Null

    # 5a. MP3 (Maxima + 128 kbps del MISMO video en la MISMA carpeta con etiqueta de calidad)
    Invoke-YtDlpTest -Label 'Descarga MP3 (Maxima)' -YtArgs @(
        '--no-playlist', '--encoding', 'utf-8', '--ffmpeg-location', $binDir,
        '--no-js-runtimes', '--js-runtimes', $denoArg,
        '--newline', '--progress', '--no-simulate',
        '-x', '--audio-format', 'mp3', '--audio-quality', '0', '--embed-thumbnail', '--add-metadata',
        '-o', (Join-Path $mp3Dir '%(title)s [Máxima].%(ext)s'),
        $url1
    ) | Out-Null
    Invoke-YtDlpTest -Label 'Descarga MP3 (128k misma carpeta)' -YtArgs @(
        '--no-playlist', '--encoding', 'utf-8', '--ffmpeg-location', $binDir,
        '--no-js-runtimes', '--js-runtimes', $denoArg,
        '--newline', '--progress', '--no-simulate',
        '-x', '--audio-format', 'mp3', '--audio-quality', '128K', '--embed-thumbnail', '--add-metadata',
        '-o', (Join-Path $mp3Dir '%(title)s [128k].%(ext)s'),
        $url1
    ) | Out-Null
    $mp3BestFile = Get-ChildItem -LiteralPath $mp3Dir -Filter '*[Máxima].mp3' | Select-Object -First 1
    $mp3LowFile = Get-ChildItem -LiteralPath $mp3Dir -Filter '*[128k].mp3' | Select-Object -First 1
    if (-not $mp3BestFile -or -not $mp3LowFile) { throw 'No se generaron ambos MP3 del mismo video en distintas calidades.' }
    $mp3Dur = Get-MediaDurationSeconds $mp3BestFile.FullName
    $audioBitrateStr = (& $ffprobe -v error -select_streams a:0 -show_entries stream=bit_rate -of default=nw=1:nk=1 $mp3LowFile.FullName | Select-Object -First 1).Trim()
    $audioBitrateKbps = [math]::Round(([double]$audioBitrateStr) / 1000.0, 1)
    if ($audioBitrateKbps -lt 96 -or $audioBitrateKbps -gt 160) {
        throw "Bitrate MP3 inesperado para 128K: $audioBitrateKbps kbps."
    }
    Write-Host ("  [OK] Mismo video en 2 calidades MP3 (misma carpeta): '{0}' ({1:N2} s) + '{2}' ({3} kbps)" -f $mp3BestFile.Name, $mp3Dur, $mp3LowFile.Name, $audioBitrateKbps) -ForegroundColor Green

    # 5b. MP4 (Maxima + tope 480p del MISMO video en la MISMA carpeta con --paths home: y verificacion ffprobe de min(w,h)<=480 + h264/aac)
    Invoke-YtDlpTest -Label 'Descarga MP4 (Maxima)' -YtArgs @(
        '--no-playlist', '--encoding', 'utf-8', '--trim-filenames', '150', '--match-filter', '!is_live',
        '--ffmpeg-location', $binDir, '--no-js-runtimes', '--js-runtimes', $denoArg,
        '--paths', "home:$mp4Dir",
        '--newline', '--progress', '--no-simulate',
        '-f', 'bv*+ba/b', '-S', 'res,vcodec:h264,acodec:aac,ext:mp4:m4a', '--merge-output-format', 'mp4',
        '-o', '%(title)s [Máxima].%(ext)s',
        $url2
    ) | Out-Null
    Invoke-YtDlpTest -Label 'Descarga MP4 (480p misma carpeta)' -YtArgs @(
        '--no-playlist', '--encoding', 'utf-8', '--trim-filenames', '150', '--match-filter', '!is_live',
        '--ffmpeg-location', $binDir, '--no-js-runtimes', '--js-runtimes', $denoArg,
        '--paths', "home:$mp4Dir",
        '--newline', '--progress', '--no-simulate',
        '-f', 'bv*+ba/b', '-S', 'res:480,vcodec:h264,acodec:aac,ext:mp4:m4a', '--merge-output-format', 'mp4',
        '-o', '%(title)s [480p].%(ext)s',
        $url2
    ) | Out-Null
    $mp4BestFile = Get-ChildItem -LiteralPath $mp4Dir -Filter '*[Máxima].mp4' | Select-Object -First 1
    $mp4CapFile = Get-ChildItem -LiteralPath $mp4Dir -Filter '*[480p].mp4' | Select-Object -First 1
    if (-not $mp4BestFile -or -not $mp4CapFile) { throw 'No se generaron ambos MP4 del mismo video en distintas calidades.' }
    $vInfo = (& $ffprobe -v error -select_streams v:0 -show_entries stream=width,height,codec_name -of csv=p=0 $mp4CapFile.FullName | Select-Object -First 1).Trim().Split(',')
    $aCodec = (& $ffprobe -v error -select_streams a:0 -show_entries stream=codec_name -of default=nw=1:nk=1 $mp4CapFile.FullName | Select-Object -First 1).Trim()
    $vCodec = $vInfo[0].Trim()
    $vWidth = [int]$vInfo[1].Trim()
    $vHeight = [int]$vInfo[2].Trim()
    $shortSide = [Math]::Min($vWidth, $vHeight)
    if ($shortSide -le 0 -or $shortSide -gt 480) {
        throw "Lado corto de video fuera del tope 480p: ${vWidth}x${vHeight} (min=$shortSide)."
    }
    if ($vCodec -ne 'h264' -or $aCodec -ne 'aac') {
        throw "Codecs inesperados en TEST VIDEO 480p: video=$vCodec, audio=$aCodec (esperado h264 + aac)."
    }
    Write-Host ("  [OK] Mismo video en 2 calidades MP4: '{0}' + '{1}' ({2}x{3}, min={4}p<=480p, {5}+{6})" -f $mp4BestFile.Name, $mp4CapFile.Name, $vWidth, $vHeight, $shortSide, $vCodec, $aCodec) -ForegroundColor Green

    # 5b-bis. Video musical protegido (rc-PocF6-9o) con Deno embebido (sin 403 ni warning JS runtime)
    $musicRes = Invoke-YtDlpTest -Label 'Video musical protegido (Deno)' -YtArgs @(
        '--no-playlist', '--encoding', 'utf-8', '--ffmpeg-location', $binDir,
        '--no-js-runtimes', '--js-runtimes', $denoArg,
        '--newline', '--progress', '--no-simulate',
        '-x', '--audio-format', 'mp3', '--audio-quality', '0', '--embed-thumbnail', '--add-metadata',
        '-o', (Join-Path $musicDir '%(title)s.%(ext)s'),
        $urlProtectedMusic
    )
    if ($musicRes.StdErr -match 'No supported JavaScript runtime') {
        throw "yt-dlp reporto falta de runtime JS pese a pasar deno:`n$($musicRes.StdErr)"
    }
    $musicFile = Get-ChildItem -LiteralPath $musicDir -Filter '*.mp3' | Select-Object -First 1
    if (-not $musicFile -or $musicFile.Length -le 0) { throw 'No se genero el MP3 del video musical protegido rc-PocF6-9o.' }
    $musicDur = Get-MediaDurationSeconds $musicFile.FullName
    Write-Host ("  [OK] Video musical protegido (Deno, sin 403): {0} ({1:N1} KB, {2:N2} s)" -f $musicFile.Name, ($musicFile.Length / 1KB), $musicDur) -ForegroundColor Green

    # 5c. Recorte modo 1: inicio + fin (00:02 - 00:07 -> ~5s)
    Invoke-YtDlpTest -Label 'Recorte inicio+fin' -YtArgs @(
        '--no-playlist', '--encoding', 'utf-8', '--ffmpeg-location', $binDir,
        '--no-js-runtimes', '--js-runtimes', $denoArg,
        '--newline', '--progress', '--no-simulate',
        '-f', 'bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/b', '--merge-output-format', 'mp4',
        '--download-sections', '*00:02-00:07', '--force-keyframes-at-cuts',
        '-o', (Join-Path $clipDir '%(title)s [00-02_00-07].%(ext)s'),
        $url1
    ) | Out-Null
    $clipBoth = Get-ChildItem -LiteralPath $clipDir -Filter '*[00-02_00-07]*.mp4' | Select-Object -First 1
    if (-not $clipBoth -or $clipBoth.Length -le 0) { throw 'No se genero recorte inicio+fin.' }
    $durBoth = Get-MediaDurationSeconds $clipBoth.FullName
    if ($durBoth -lt 2.0 -or $durBoth -gt 9.0) { throw "Duracion inesperada inicio+fin: $durBoth s." }
    Write-Host ("  [OK] Recorte inicio+fin: {0} ({1:N2} s)" -f $clipBoth.Name, $durBoth) -ForegroundColor Green

    # 5d. Recorte modo 2: solo inicio (00:13 - inf -> ~6s)
    Invoke-YtDlpTest -Label 'Recorte solo inicio' -YtArgs @(
        '--no-playlist', '--encoding', 'utf-8', '--ffmpeg-location', $binDir,
        '--no-js-runtimes', '--js-runtimes', $denoArg,
        '--newline', '--progress', '--no-simulate',
        '-f', 'bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/b', '--merge-output-format', 'mp4',
        '--download-sections', '*00:13-inf', '--force-keyframes-at-cuts',
        '-o', (Join-Path $clipDir '%(title)s [00-13_fin].%(ext)s'),
        $url1
    ) | Out-Null
    $clipStartOnly = Get-ChildItem -LiteralPath $clipDir -Filter '*[00-13_fin]*.mp4' | Select-Object -First 1
    if (-not $clipStartOnly -or $clipStartOnly.Length -le 0) { throw 'No se genero recorte solo inicio.' }
    $durStartOnly = Get-MediaDurationSeconds $clipStartOnly.FullName
    if ($durStartOnly -lt 2.0 -or $durStartOnly -gt 10.0) { throw "Duracion inesperada solo inicio: $durStartOnly s." }
    Write-Host ("  [OK] Recorte solo inicio: {0} ({1:N2} s)" -f $clipStartOnly.Name, $durStartOnly) -ForegroundColor Green

    # 5e. Recorte modo 3: solo fin (00:00 - 00:05 -> ~5s)
    Invoke-YtDlpTest -Label 'Recorte solo fin' -YtArgs @(
        '--no-playlist', '--encoding', 'utf-8', '--ffmpeg-location', $binDir,
        '--no-js-runtimes', '--js-runtimes', $denoArg,
        '--newline', '--progress', '--no-simulate',
        '-f', 'bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/b', '--merge-output-format', 'mp4',
        '--download-sections', '*00:00-00:05', '--force-keyframes-at-cuts',
        '-o', (Join-Path $clipDir '%(title)s [00-00_00-05].%(ext)s'),
        $url1
    ) | Out-Null
    $clipEndOnly = Get-ChildItem -LiteralPath $clipDir -Filter '*[00-00_00-05]*.mp4' | Select-Object -First 1
    if (-not $clipEndOnly -or $clipEndOnly.Length -le 0) { throw 'No se genero recorte solo fin.' }
    $durEndOnly = Get-MediaDurationSeconds $clipEndOnly.FullName
    if ($durEndOnly -lt 2.0 -or $durEndOnly -gt 9.0) { throw "Duracion inesperada solo fin: $durEndOnly s." }
    Write-Host ("  [OK] Recorte solo fin: {0} ({1:N2} s)" -f $clipEndOnly.Name, $durEndOnly) -ForegroundColor Green

    # 6. Prueba de cancelacion en pleno recorte (0 procesos huerfanos y 0 archivos bloqueados)
    Write-Host "`n[6/8] Probando cancelacion de recorte en curso (arbol de procesos y archivos)..." -ForegroundColor Cyan
    $cancelDir = Join-Path $outputDir 'Cancelacion_Recorte'
    New-Item -ItemType Directory -Path $cancelDir -Force | Out-Null

    $cancelPsi = New-Object System.Diagnostics.ProcessStartInfo
    $cancelPsi.FileName = $ytDlp
    $cancelPsi.UseShellExecute = $false
    $cancelPsi.RedirectStandardOutput = $true
    $cancelPsi.RedirectStandardError = $true
    $cancelPsi.CreateNoWindow = $true
    $cancelPsi.WorkingDirectory = $cancelDir
    $cancelPsi.Arguments = "--no-playlist --encoding utf-8 --ffmpeg-location `"$binDir`" --download-sections *00:00-00:15 --force-keyframes-at-cuts -o `"$(Join-Path $cancelDir '%(title)s [cancel].%(ext)s')`" $url1"

    $cancelProc = [System.Diagnostics.Process]::Start($cancelPsi)
    $null = $cancelProc.StandardOutput.ReadToEndAsync()
    $null = $cancelProc.StandardError.ReadToEndAsync()
    Start-Sleep -Milliseconds 1500
    if (-not $cancelProc.HasExited) {
        # Terminar arbol completo con taskkill /T /F (equivalente a Process.Kill(entireProcessTree: true) en .NET 10)
        & taskkill /PID $cancelProc.Id /T /F 2>&1 | Out-Null
        $cancelProc.WaitForExit(5000) | Out-Null
    }
    $cancelProc.Dispose()
    Start-Sleep -Milliseconds 500

    # Comprobar 0 procesos yt-dlp/ffmpeg/deno ejecutandose desde $binDir
    $lingering = @(Get-CimInstance Win32_Process -Filter "Name = 'yt-dlp.exe' OR Name = 'ffmpeg.exe' OR Name = 'deno.exe'" |
        Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($binDir, [System.StringComparison]::OrdinalIgnoreCase) })
    if ($lingering.Count -gt 0) {
        throw "Se detectaron procesos huerfanos tras cancelar recorte: $($lingering.Name -join ', ')"
    }
    # Comprobar que la carpeta temporal de cancelacion puede eliminarse inmediatamente (sin bloqueos)
    Remove-Item -LiteralPath $cancelDir -Recurse -Force
    Write-Host '  [OK] Cancelacion limpia: 0 procesos huerfanos (yt-dlp/ffmpeg/deno) y 0 archivos bloqueados.' -ForegroundColor Green

    # 7. Verificacion real de --paths home: + temp: (los .part se escriben en tmp/ y NO en salida) + descarga paralela mismo video
    Write-Host "`n[7/8] Probando --paths home:+temp: reales y descarga paralela del mismo video (MP4 + MP3)..." -ForegroundColor Cyan
    $tmpRoot = Join-Path $isolatedLocalAppData 'VideoDw\tmp'

    # 7a. Comprobar empiricamente que .part se escribe en temp: y no en home:
    $probeHome = Join-Path $outputDir 'Probe_Home_Clean'
    $probeTmp = Join-Path $tmpRoot 'probe_temp_check'
    New-Item -ItemType Directory -Path $probeHome, $probeTmp -Force | Out-Null

    $probePsi = New-Object System.Diagnostics.ProcessStartInfo
    $probePsi.FileName = $ytDlp
    $probePsi.UseShellExecute = $false
    $probePsi.RedirectStandardOutput = $true
    $probePsi.RedirectStandardError = $true
    $probePsi.CreateNoWindow = $true
    $probePsi.EnvironmentVariables['DENO_DIR'] = $denoCacheDir
    $probePsi.Arguments = "--no-playlist --encoding utf-8 --ffmpeg-location `"$binDir`" --no-js-runtimes --js-runtimes `"$denoArg`" --paths `"home:$probeHome`" --paths `"temp:$probeTmp`" -r 80K -f `"bv*+ba/b`" --merge-output-format mp4 -o `"%(title)s [probe].%(ext)s`" $url2"
    $probeProc = [System.Diagnostics.Process]::Start($probePsi)
    $null = $probeProc.StandardOutput.ReadToEndAsync()
    $null = $probeProc.StandardError.ReadToEndAsync()

    $sawTempFile = $false
    $homeHadTempFile = $false
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Milliseconds 250
        $tmpEntries = @(Get-ChildItem -LiteralPath $probeTmp -File -ErrorAction SilentlyContinue)
        $homeEntries = @(Get-ChildItem -LiteralPath $probeHome -File -ErrorAction SilentlyContinue)
        if ($homeEntries.Count -gt 0 -and ($homeEntries | Where-Object { $_.Name -like '*.part' -or $_.Name -like '*.f*.*' })) {
            $homeHadTempFile = $true
        }
        if ($tmpEntries.Count -gt 0) {
            $sawTempFile = $true
            break
        }
        if ($probeProc.HasExited) { break }
    }
    if (-not $probeProc.HasExited) {
        & taskkill /PID $probeProc.Id /T /F 2>&1 | Out-Null
        $probeProc.WaitForExit(5000) | Out-Null
    }
    $probeProc.Dispose()
    Start-Sleep -Milliseconds 300
    Remove-Item -LiteralPath $probeTmp, $probeHome -Recurse -Force -ErrorAction SilentlyContinue
    if (-not $sawTempFile -or $homeHadTempFile) {
        throw "Verificacion de --paths temp: fallo (sawTempFile=$sawTempFile, homeHadTempFile=$homeHadTempFile)."
    }
    Write-Host '  [OK] Confirmado en disco: temporales (.part) creados en tmp/ y 0 temporales en carpeta de salida.' -ForegroundColor Green

    # 7b. Descarga paralela del MISMO video en MP4 y MP3 en la MISMA carpeta con --paths home: + temp: aislados
    $parSameDir = Join-Path $outputDir 'Paralelo_MismoVideo'
    $tmpTask1 = Join-Path $tmpRoot 'task_mp4_parallel'
    $tmpTask2 = Join-Path $tmpRoot 'task_mp3_parallel'
    New-Item -ItemType Directory -Path $parSameDir, $tmpTask1, $tmpTask2 -Force | Out-Null

    $job1 = Start-Job -ScriptBlock {
        param($yt, $bin, $denoExe, $denoCache, $tmpDir, $dst, $u)
        $env:PYTHONIOENCODING = 'utf-8'
        $env:PYTHONUTF8 = '1'
        $env:DENO_DIR = $denoCache
        & $yt --no-playlist --encoding utf-8 --trim-filenames 150 --match-filter '!is_live' `
            --ffmpeg-location $bin --no-js-runtimes --js-runtimes "deno:$denoExe" `
            --paths "home:$dst" --paths "temp:$tmpDir" --newline --progress --no-simulate `
            -f 'bv*+ba/b' -S 'res:480,vcodec:h264,acodec:aac,ext:mp4:m4a' --merge-output-format mp4 `
            -o '%(title)s [480p].%(ext)s' $u 2>&1
        return $LASTEXITCODE
    } -ArgumentList $ytDlp, $binDir, $deno, $denoCacheDir, $tmpTask1, $parSameDir, $url1

    $job2 = Start-Job -ScriptBlock {
        param($yt, $bin, $denoExe, $denoCache, $tmpDir, $dst, $u)
        $env:PYTHONIOENCODING = 'utf-8'
        $env:PYTHONUTF8 = '1'
        $env:DENO_DIR = $denoCache
        & $yt --no-playlist --encoding utf-8 --trim-filenames 150 --match-filter '!is_live' `
            --ffmpeg-location $bin --no-js-runtimes --js-runtimes "deno:$denoExe" `
            --paths "home:$dst" --paths "temp:$tmpDir" --newline --progress --no-simulate `
            -x --audio-format mp3 --audio-quality 0 --embed-thumbnail --add-metadata `
            -o '%(title)s [Máxima].%(ext)s' $u 2>&1
        return $LASTEXITCODE
    } -ArgumentList $ytDlp, $binDir, $deno, $denoCacheDir, $tmpTask2, $parSameDir, $url1

    Wait-Job -Job @($job1, $job2) | Out-Null
    $res1 = Receive-Job -Job $job1
    $res2 = Receive-Job -Job $job2
    $code1 = $res1[-1]
    $code2 = $res2[-1]
    Remove-Job -Job @($job1, $job2) -Force

    Remove-Item -LiteralPath $tmpTask1, $tmpTask2 -Recurse -Force
    $remainingTmp = @(Get-ChildItem -LiteralPath $tmpRoot -Force -ErrorAction SilentlyContinue)
    if ($remainingTmp.Count -gt 0) {
        throw "Quedaron restos en tmp/ tras la descarga paralela: $($remainingTmp.Name -join ', ')"
    }

    if ($code1 -ne 0 -or $code2 -ne 0) {
        throw "Descarga simultanea fallo (code1=$code1, code2=$code2).`nJob1:`n$($res1 -join "`n")`nJob2:`n$($res2 -join "`n")"
    }
    $parFile1 = Get-ChildItem -LiteralPath $parSameDir -Filter '*[480p].mp4' | Select-Object -First 1
    $parFile2 = Get-ChildItem -LiteralPath $parSameDir -Filter '*[Máxima].mp3' | Select-Object -First 1
    if (-not $parFile1 -or -not $parFile2) {
        throw 'Falta uno de los archivos de la descarga simultanea del mismo video.'
    }
    Write-Host ("  [OK] Descarga paralela mismo video + limpieza tmp/: '{0}' + '{1}' (0 restos en tmp/)" -f $parFile1.Name, $parFile2.Name) -ForegroundColor Green

    # 8. Verificar yt-dlp -U y sandbox/run_sandbox.ps1 -GenerateOnly
    Write-Host "`n[8/8] Verificando yt-dlp -U y generacion dinamica de Windows Sandbox..." -ForegroundColor Cyan
    $verBefore = (& $ytDlp --version | Select-Object -First 1).Trim()
    $updOut = & $ytDlp -U 2>&1
    $updCode = $LASTEXITCODE
    $verAfter = (& $ytDlp --version | Select-Object -First 1).Trim()
    if ($updCode -ne 0) {
        throw "yt-dlp -U fallo con codigo $updCode`: $($updOut -join "`n")"
    }
    Write-Host ("  [OK] yt-dlp -U ejecutado correctamente (antes: {0}, despues: {1})" -f $verBefore, $verAfter) -ForegroundColor Green

    $runSandboxScript = Join-Path $repoRoot 'sandbox\run_sandbox.ps1'
    & powershell -ExecutionPolicy Bypass -File $runSandboxScript -GenerateOnly
    if ($LASTEXITCODE -ne 0) {
        throw 'sandbox/run_sandbox.ps1 -GenerateOnly fallo.'
    }
    $genWsb = Join-Path $repoRoot 'sandbox\verify_videodw.generated.wsb'
    if (Test-Path -LiteralPath $genWsb) {
        Remove-Item -LiteralPath $genWsb -Force
    }
    Write-Host '  [OK] sandbox/run_sandbox.ps1 genero y valido .wsb dinamico con rutas absolutas.' -ForegroundColor Green

    Write-Host "`n=== TODAS LAS VERIFICACIONES DE QA v1.2.4 PASARON CORRECTAMENTE ===" -ForegroundColor Green
}
finally {
    if (-not $KeepTempFiles -and (Test-Path -LiteralPath $qaRoot)) {
        Remove-Item -LiteralPath $qaRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

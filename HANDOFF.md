# HANDOFF — VideoDw

> **Fuente única de verdad** del estado actual del proyecto. Lee este archivo antes de modificar código.

## Resumen ejecutivo

- **Proyecto:** VideoDw — aplicación de escritorio para Windows (C# / WPF sobre .NET 10) para descargar vídeos (MP4) y audio (MP3) de YouTube en un **único archivo portable `VideoDw.exe`**, sin instalador ni dependencias externas.
- **Versión publicada:** `v1.1.0`
- **Repositorio:** `https://github.com/fabi799/VideoDw`
- **Release oficial:** `https://github.com/fabi799/VideoDw/releases/tag/v1.1.0`
- **Rama principal:** `main` (tag `v1.1.0`)
- **Fecha de verificación:** `2026-12-28`

---

## Evolución de tamaño (`v1.0.0` → `v1.0.1` → `v1.1.0`)

| Versión | Binarios embebidos | Tamaño exacto (`VideoDw.exe`) |
| --- | --- | --- |
| `v1.0.0` | `yt-dlp` + `yt-dlp/FFmpeg-Builds` completo (`.gz`) | `225.337.798 bytes` (`214,90 MB`) |
| `v1.0.1` | `yt-dlp` + `GyanD` FFmpeg 9.1 essentials (una pasada) | `168.757.905 bytes` (`160,94 MB`) |
| **`v1.1.0`** | **`yt-dlp` + `GyanD` FFmpeg 9.1 essentials + `Deno 2.9.10` (una pasada)** | **`211.579.568 bytes` (`201,78 MB`)** |

> Incluso incorporando `deno.exe` completo (`96,47 MB` sin comprimir) para resolver los retos JS de YouTube y eliminar `HTTP Error 403: Forbidden`, `VideoDw.exe v1.1.0` sigue pesando **13,12 MB menos** que `v1.0.0`.

---

## Estado de funcionalidades

| Funcionalidad | Estado | Notas |
| --- | --- | --- |
| Icono oficial (`assets/icon_source.png` + `assets/app.ico` 16..256 px) | Completado | Transparencia exterior limpia; incrustado en exe, ventana y barra de tareas. |
| Tema oscuro **negro carbón y verde oscuro esmeralda** (`DarkEmeraldTheme.xaml`) | Completado | Paleta renovada (`#0D0F0E` / `#141816` + acento esmeralda `#0F7A54` / `#10B981`), sustituyendo el acento rojo anterior. |
| Empaquetado único `win-x64` self-contained (`VideoDw.exe`) | Completado | `201,78 MB`, sin DLLs, sin PDBs, sin instalador. |
| Binarios embebidos (`yt-dlp`, `ffmpeg`, `ffprobe`, `deno`) en `%LOCALAPPDATA%\VideoDw\bin` | Completado | Extracción en hilo de fondo (`Task.Run`), verificación SHA-256 en `ffmpeg`/`ffprobe`/`deno`, caché `DENO_DIR` aislada en `%LOCALAPPDATA%\VideoDw\deno-cache` y comparación de versiones en `yt-dlp.exe`. |
| Resolución de retos JS de YouTube (`--no-js-runtimes --js-runtimes deno:<ruta>`) | Completado | Resuelve `HTTP Error 403: Forbidden` y el aviso de falta de runtime JS en vídeos musicales/protegidos (verificado con `rc-PocF6-9o`). |
| Descarga MP3 y MP4 | Completado | Flags exactas verificadas en xUnit y QA real con `ffprobe`. |
| Selector visual de recorte `HH : MM : SS` (`TimeInputControl`) | Completado | Tres cuadros numéricos para **Inicio** y **Fin** con validación de dígitos, autoavance, flechas/rueda, vista previa en vivo, botón «Limpiar» y 3 modos (`inicio + fin`, `solo inicio`, `solo fin`). |
| Cola concurrente (1–4, defecto 2) + bloqueo mutuo estricto con `yt-dlp -U` | Completado | Cancelación mata árbol completo (`yt-dlp`, `ffmpeg` y `deno`) y limpia `.part`/`.ytdl`. |
| Errores legibles en español (`YtDlpErrorClassifier`) + botón «Ver registro» | Completado | Clasifica privado/eliminado, edad/login, geobloqueo, URL inválida, red y extractor YouTube. |
| Windows Sandbox portable (`sandbox/run_sandbox.ps1`) | Completado | Genera `.wsb` temporal (ignorado en `.gitignore`) con rutas absolutas dinámicas desde `$PSScriptRoot`. |

---

## Checklist de verificación y métricas reales (`v1.1.0`)

- [x] **Compilación Release Single-File (`scripts/build_release.ps1`):** `0` errores, `0` advertencias; `dist/` contiene exclusivamente `VideoDw.exe` y `SHA256SUMS.txt`.
- [x] **Pruebas unitarias xUnit (`dotnet test VideoDw.sln -c Release`):** **70/70 superadas** (`0` fallos, `0` omitidas, `221 ms`).
- [x] **QA funcional completo (`scripts/qa_verify.ps1`):** **8/8 fases superadas** en entorno aislado (`PATH` mínimo, `LOCALAPPDATA` y `DENO_DIR` temporales, carpeta Unicode `Español_ç_ñ`):
  - Extracción autocontenida de los 4 binarios (`yt-dlp`, `ffmpeg`, `ffprobe`, `deno`) vía `dist\VideoDw.exe --extract-only`: **OK** (`6,11 s`)
  - **Smoke test real de la GUI WPF compilada** (`dist\VideoDw.exe` en modo normal): `DarkEmeraldTheme.xaml` + `TimeInputControl` abiertos sin errores XAML/recursos y cerrados limpiamente con código `0`: **OK**
  - **Vídeo musical protegido (`rc-PocF6-9o` con Deno embebido):** `Komm Süsser Tod (Come Sweet Death) - The End Of Evangelion - Arianne - (Sub Español⧸Lyrics).mp3` (`14.681,3 KB`, `464,97 s`), **0 errores 403** y **0 avisos de JS runtime**: **OK**
  - Descarga MP3 real: `Me at the zoo.mp3` (`524,4 KB`, `19,01 s`): **OK**
  - Descarga MP4 real: `Me at the zoo.mp4` (`521,4 KB`, `19,06 s`): **OK**
  - Recorte `inicio + fin` (`00:02`–`00:07`): `Me at the zoo [00-02_00-07].mp4` (`5,00 s`): **OK**
  - Recorte `solo inicio` (`00:13`–`inf`): `Me at the zoo [00-13_fin].mp4` (`6,00 s`): **OK**
  - Recorte `solo fin` (`00:00`–`00:05`): `Me at the zoo [00-00_00-05].mp4` (`5,00 s`): **OK**
  - Cancelación en pleno recorte: **0 procesos huérfanos (`yt-dlp`/`ffmpeg`/`deno`) y 0 archivos bloqueados**: **OK**
  - Descarga simultánea en paralelo (2 enlaces): `Me at the zoo.mp4` + `TEST VIDEO.mp3`: **OK**
  - Actualización interna `yt-dlp.exe -U`: `2026.12.12` → `2026.12.12` (código `0`): **OK**
  - Generación y validación dinámica de Windows Sandbox (`sandbox/run_sandbox.ps1 -GenerateOnly`): **OK**
- [x] **Auditoría de portabilidad:** **0 rutas absolutas locales y 0 secretos** en todos los archivos versionados.
- [~] **Ejecución interactiva de `WindowsSandbox.exe`:** la característica opcional no está habilitada en este equipo de compilación; `sandbox/run_sandbox.ps1` queda validado con `-GenerateOnly` y listo para ejecutarse en cualquier Windows Pro/Enterprise con Sandbox activado.

### Versiones exactas y artefacto verificado (`v1.1.0`)

- **.NET SDK:** `10.0.404` (`net10.0` / `net10.0-windows`)
- **`yt-dlp.exe` embebido:** `2026.12.12` (SHA-256: `4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6`, `22,58 MB`)
- **`ffmpeg.exe` embebido:** `9.1-essentials_build-www.gyan.dev` (`GyanD/codexffmpeg` win64 estático essentials, `105,47 MB`)
- **`ffprobe.exe` embebido:** `9.1-essentials_build-www.gyan.dev` (`GyanD/codexffmpeg` win64 estático essentials, `105,26 MB`)
- **`deno.exe` embebido:** `deno 2.9.10 (stable, release, x86_64-pc-windows-msvc)` (`denoland/deno`, `96,47 MB`)
- **Artefacto final `dist/VideoDw.exe`:**
  - **Tamaño exacto:** `211.579.568 bytes` (`201,78 MB`)
  - **SHA-256:** `3046730dc8d22c55dddd30c0ac80cd01a02227b341bb7591188855ec096e5a9e`

---

## Bugs encontrados y resueltos

### En `v1.1.0`
- **`HTTP Error 403: Forbidden` por falta de runtime JS en vídeos musicales/protegidos de YouTube:** `yt-dlp` emitía `No supported JavaScript runtime could be found` y fallaba con `403` en `https://www.youtube.com/watch?v=rc-PocF6-9o&list=RDrc-PocF6-9o&start_radio=1`. Resuelto incrustando `deno.exe` (`v2.9.10`), pasándolo con `--no-js-runtimes --js-runtimes deno:<ruta_deno.exe>` y aislando `DENO_DIR` en `%LOCALAPPDATA%\VideoDw\deno-cache`.

### En `v1.0.1` y `v1.0.0`
- Rutas relativas en `.wsb` reemplazadas por `sandbox/run_sandbox.ps1` dinámico.
- Exclusión mutua estricta entre `yt-dlp -U` y la cola; comparación numérica de versiones en `BinaryExtractor`.
- Extracción en `Task.Run`, fallback de carpeta inexistente, clasificación de errores en español (`YtDlpErrorClassifier`) y estado `Procesando` para recortes FFmpeg.
- Regex estándar de `yt-dlp`, prioridad de `LOCALAPPDATA` y lectura asíncrona de streams en `qa_verify.ps1`.

---

## Comandos rápidos para retomar en un PC nuevo

```powershell
# 1. Clonar repositorio
git clone https://github.com/fabi799/VideoDw.git
cd VideoDw

# 2. Descargar y verificar (SHA-256) yt-dlp + FFmpeg essentials + Deno
powershell -ExecutionPolicy Bypass -File scripts\bootstrap_dev.ps1

# 3. Ejecutar pruebas unitarias xUnit
dotnet test VideoDw.sln -c Release

# 4. Compilar ejecutable único dist/VideoDw.exe y dist/SHA256SUMS.txt
powershell -ExecutionPolicy Bypass -File scripts\build_release.ps1

# 5. Ejecutar QA funcional completo (8 fases, incluyendo vídeo protegido con Deno y GUI smoke test)
powershell -ExecutionPolicy Bypass -File scripts\qa_verify.ps1

# 6. Lanzar Windows Sandbox (en equipos Windows Pro/Enterprise con Sandbox activado)
powershell -ExecutionPolicy Bypass -File sandbox\run_sandbox.ps1
```

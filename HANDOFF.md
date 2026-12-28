# HANDOFF — VideoDw

> **Fuente única de verdad** del estado actual del proyecto. Lee este archivo antes de modificar código.

## Resumen ejecutivo

- **Proyecto:** VideoDw — aplicación de escritorio para Windows (C# / WPF sobre .NET 10) para descargar vídeos (MP4) y audio (MP3) de YouTube en un **único archivo portable `VideoDw.exe`**, sin instalador ni dependencias externas.
- **Versión publicada:** `v1.2.4`
- **Repositorio:** `https://github.com/fabi799/VideoDw`
- **Release oficial:** `https://github.com/fabi799/VideoDw/releases/tag/v1.2.4`
- **Rama principal:** `main` (tag `v1.2.4`)
- **Fecha de verificación:** `2026-12-28`

---

## Evolución de versiones y tamaño

| Versión | Hitos principales | Tamaño exacto (`VideoDw.exe`) |
| --- | --- | --- |
| `v1.0.0` | Release inicial (`yt-dlp` + `yt-dlp/FFmpeg-Builds` completo `.gz`) | `225.337.798 bytes` (`214,90 MB`) |
| `v1.0.1` | `GyanD` FFmpeg 9.1 essentials (una pasada), `YtDlpErrorClassifier`, Sandbox dinámico | `168.757.905 bytes` (`160,94 MB`) |
| `v1.1.0` | `Deno 2.9.10` embebido (fix 403), selector `HH : MM : SS`, tema carbón/esmeralda | `211.579.568 bytes` (`201,78 MB`) |
| `v1.2.0` | Selector de calidad MP4/MP3 persistente, reglas `-S res,ext:mp4:m4a` y badges por tarea | `211.584.061 bytes` (`201,78 MB`) |
| `v1.2.1` | Hotfix UI: visualización limpia de `QualityOption.Label` en `DarkComboBox` y foco esmeralda sin borde punteado | `211.584.094 bytes` (`201,78 MB`) |
| `v1.2.2` | Etiqueta de calidad al final del nombre (`[1080p]`, `[480p]`, `[320k]`, `[Máxima]`) para descargar el mismo vídeo en varias calidades | `211.584.134 bytes` (`201,78 MB`) |
| `v1.2.3` | Shorts verticales + códecs H.264/AAC (`-S`), `--paths temp:<taskId>`, `--trim-filenames 150`, filtro de directos `!is_live`, aviso de playlists puras, detección de antivirus y `SafeEnumJsonConverter` | `211.585.156 bytes` (`201,78 MB`) |
| **`v1.2.4`** | **`--paths home:<salida>` + `--paths temp:<tmp>` con `-o` relativo real, limpieza `tmp/` segura por antigüedad (`> 2 h`) y verificación `ffprobe` de `min(w,h)<=480` + `h264/aac`** | **`211.585.444 bytes` (`201,78 MB`)** |

---

## Estado de funcionalidades

| Funcionalidad | Estado | Notas |
| --- | --- | --- |
| Icono oficial (`assets/icon_source.png` + `assets/app.ico` 16..256 px) | Completado | Transparencia exterior limpia; incrustado en exe, ventana y barra de tareas. |
| Tema oscuro **negro carbón y verde oscuro esmeralda** (`DarkEmeraldTheme.xaml`) | Completado | Paleta `#0D0F0E` / `#141816` + acento esmeralda `#0F7A54` / `#10B981`. |
| Empaquetado único `win-x64` self-contained (`VideoDw.exe`) | Completado | `201,78 MB`, sin DLLs, sin PDBs, sin instalador. |
| Binarios embebidos (`yt-dlp`, `ffmpeg`, `ffprobe`, `deno`) en `%LOCALAPPDATA%\VideoDw\bin` | Completado | Extracción en `Task.Run`, SHA-256 en `ffmpeg`/`ffprobe`/`deno`, caché `DENO_DIR` aislada y comparación real de versiones en `yt-dlp.exe`. |
| **Selector de calidad MP4 y MP3 (`VideoQuality` / `AudioQuality`)** | Completado | MP4: `Máxima`, `4K (2160p)`, `1440p`, `1080p`, `720p`, `480p` (`-S res[:H],ext:mp4:m4a`); MP3: `Máxima (VBR)`, `320 kbps`, `192 kbps`, `128 kbps`. Se recuerda por separado en `settings.json` (retrocompatible con `v1.1.0`) y cada tarea conserva su badge (`MP4 · 1080p`, `MP3 · 320k`). |
| Resolución de retos JS de YouTube (`--no-js-runtimes --js-runtimes deno:<ruta>`) | Completado | Resuelve `HTTP Error 403: Forbidden` en vídeos musicales/protegidos (verificado con `rc-PocF6-9o`). |
| Selector visual de recorte `HH : MM : SS` (`TimeInputControl`) | Completado | Tres cuadros numéricos para Inicio/Fin, rangos parciales, vista previa y botón «Limpiar». |
| Cola concurrente (1–4, defecto 2) + bloqueo mutuo estricto con `yt-dlp -U` | Completado | Cancelación mata árbol completo (`yt-dlp`, `ffmpeg`, `deno`) y limpia `.part`/`.ytdl`. |
| Errores legibles en español (`YtDlpErrorClassifier`) + botón «Ver registro» | Completado | Clasifica errores comunes de YouTube con acción recomendada. |
| Windows Sandbox portable (`sandbox/run_sandbox.ps1`) | Completado | Genera `.wsb` temporal (ignorado en `.gitignore`) con rutas absolutas dinámicas desde `$PSScriptRoot`. |

---

## Checklist de verificación y métricas reales (`v1.2.0`)

- [x] **Compilación Release Single-File (`scripts/build_release.ps1`):** `0` errores, `0` advertencias; `dist/` contiene exclusivamente `VideoDw.exe` y `SHA256SUMS.txt`.
- [x] **Pruebas unitarias xUnit (`dotnet test VideoDw.sln -c Release`):** **95/95 superadas** (`0` fallos, `0` omitidas, `546 ms`).
- [x] **QA funcional completo (`scripts/qa_verify.ps1`):** **8/8 fases superadas** en entorno aislado (`PATH` mínimo, `LOCALAPPDATA`, `DENO_DIR` y `tmp/` temporales, carpeta Unicode `Español_ç_ñ`):
  - Extracción autocontenida de los 4 binarios (`yt-dlp`, `ffmpeg`, `ffprobe`, `deno`) vía `dist\VideoDw.exe --extract-only`: **OK** (`8,13 s`)
  - **Smoke test real de la GUI WPF compilada** (`dist\VideoDw.exe` en modo normal): **OK** (código `0`)
  - **Mismo vídeo en 2 calidades MP4 (`-S res[:480],vcodec:h264,acodec:aac,ext:mp4:m4a`):** `TEST VIDEO [Máxima].mp4` + `TEST VIDEO [480p].mp4` (`640×480`, `min=480p <= 480p`, **`h264` + `aac`**): **OK**
  - **Mismo vídeo en 2 calidades MP3 en la misma carpeta:** `Me at the zoo [Máxima].mp3` + `Me at the zoo [128k].mp3` (`128 kbps`): **OK**
  - **Confirmación real en disco de `--paths home:+temp:` con `-o` relativo:** `.part` creados dentro de `tmp/` y **0 temporales en la carpeta de salida**: **OK**
  - **Descarga paralela del mismo vídeo (MP4 + MP3):** `Me at the zoo [480p].mp4` + `Me at the zoo [Máxima].mp3` y **0 restos en `tmp/`**: **OK**
  - **Vídeo musical protegido (`rc-PocF6-9o` con Deno embebido):** `Komm Süsser Tod (Come Sweet Death) - The End Of Evangelion - Arianne - (Sub Español⧸Lyrics).mp3` (`14.681,3 KB`, `464,97 s`), **0 errores 403** y **0 avisos de JS runtime**: **OK**
  - Recortes reales: `inicio + fin` (`5,00 s`), `solo inicio` (`6,00 s`), `solo fin` (`5,00 s`): **OK**
  - Cancelación en pleno recorte: **0 procesos huérfanos (`yt-dlp`/`ffmpeg`/`deno`) y 0 archivos bloqueados**: **OK**
  - Actualización interna `yt-dlp.exe -U`: `2026.12.12` → `2026.12.12` (código `0`): **OK**
  - Generación y validación dinámica de Windows Sandbox (`sandbox/run_sandbox.ps1 -GenerateOnly`): **OK**
- [x] **Auditoría de portabilidad:** **0 rutas absolutas locales y 0 secretos** en todos los archivos versionados.
- [~] **Ejecución interactiva de `WindowsSandbox.exe`:** la característica opcional no está habilitada en este equipo de compilación; `sandbox/run_sandbox.ps1` queda validado con `-GenerateOnly` y listo para ejecutarse en cualquier Windows Pro/Enterprise con Sandbox activado.

### Versiones exactas y artefacto verificado (`v1.2.4`)

- **.NET SDK:** `10.0.404` (`net10.0` / `net10.0-windows`)
- **`yt-dlp.exe` embebido:** `2026.12.12` (SHA-256: `4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6`, `22,58 MB`)
- **`ffmpeg.exe` embebido:** `9.1-essentials_build-www.gyan.dev` (`GyanD/codexffmpeg` win64 estático essentials, `105,47 MB`)
- **`ffprobe.exe` embebido:** `9.1-essentials_build-www.gyan.dev` (`GyanD/codexffmpeg` win64 estático essentials, `105,26 MB`)
- **`deno.exe` embebido:** `deno 2.9.10 (stable, release, x86_64-pc-windows-msvc)` (`denoland/deno`, `96,47 MB`)
- **Artefacto final `dist/VideoDw.exe`:**
  - **Tamaño exacto:** `211.585.444 bytes` (`201,78 MB`)
  - **SHA-256:** `6a3959267dce41f76da5aff10755b641ba4cf33b8845a2057265ec2836bc702c`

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

# 5. Ejecutar QA funcional completo (8 fases, incluyendo ffprobe de calidad, Deno 403-fix y GUI smoke test)
powershell -ExecutionPolicy Bypass -File scripts\qa_verify.ps1

# 6. Lanzar Windows Sandbox (en equipos Windows Pro/Enterprise con Sandbox activado)
powershell -ExecutionPolicy Bypass -File sandbox\run_sandbox.ps1
```

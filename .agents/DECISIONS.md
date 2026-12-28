# Registro de decisiones técnicas (ADR) — VideoDw

## ADR-001: WPF sobre .NET 10 en modo Single-File Self-Contained (`win-x64`)
- **Decisión:** Compilar `VideoDw` con `net10.0-windows`, `UseWPF=true`, `SelfContained=true`, `PublishSingleFile=true`, `IncludeNativeLibrariesForSelfExtract=true` y `EnableCompressionInSingleFile=true`.
- **Motivo:** Garantiza portabilidad real en un único `VideoDw.exe` sin requerir runtime `.NET` previo ni instaladores (MSI/MSIX/Inno Setup), además de aprovechar `Microsoft.Win32.OpenFolderDialog` nativo en WPF sin depender de WinForms.

## ADR-002: Incrustación de `yt-dlp` y `FFmpeg essentials` (GyanD) en una sola pasada de compresión
- **Decisión:** `scripts/bootstrap_dev.ps1` descarga `yt-dlp.exe` (`yt-dlp/yt-dlp` + `SHA2-256SUMS`) y `ffmpeg-*-essentials_build.zip` (`GyanD/codexffmpeg` + `digest` SHA-256 de GitHub Releases, con fallback a `gyan.dev`), extrayendo únicamente `ffmpeg.exe` y `ffprobe.exe` en `src/VideoDw/EmbeddedBinaries/` (excluido de Git) sin precompresión `.gz` por defecto (`compression: "none"`), dejando que `EnableCompressionInSingleFile=true` comprima todo el ejecutable en una sola pasada.
- **Motivo:** Frente a `yt-dlp/FFmpeg-Builds` completo + `.gz` (`214,90 MB` en `v1.0.0`), la build essentials de GyanD en una sola pasada reduce `VideoDw.exe` a `160,94 MB` (`-53,96 MB` / `-25,11 %`), evita el coste de doble descompresión al arrancar (`4,40 s` vs `4,51 s` en frío) y elimina la dependencia de `www.gyan.dev` cuando sufre errores 503.

## ADR-003: Extracción silenciosa en `%LOCALAPPDATA%\VideoDw\bin` con comparación real de versiones de `yt-dlp`
- **Decisión:** Al arrancar, `BinaryExtractor` corre en `Task.Run` (sin bloquear la UI) y extrae los binarios en `%LOCALAPPDATA%\VideoDw\bin`. Para `ffmpeg.exe` y `ffprobe.exe` se valida siempre el SHA-256 contra el manifiesto; para `yt-dlp.exe` se valida integridad PE/tamaño mínimo y, si difiere del embebido al cambiar de versión de `VideoDw.exe`, se comparan numéricamente las versiones (`CompareYtDlpVersions`) preservando versiones locales más recientes actualizadas con `yt-dlp -U` y actualizando cuando la embebida es más nueva.
- **Motivo:** Protege actualizaciones del usuario vía `yt-dlp -U`, repara binarios faltantes o corruptos (0 bytes) y garantiza actualizaciones automáticas al instalar una versión más reciente de `VideoDw.exe`.

## ADR-004: Recorte de fragmentos mediante `--download-sections` + `--force-keyframes-at-cuts`
- **Decisión:** Implementar el recorte opcional con `--download-sections "*<inicio>-<fin>"` (usando `00:00` o `inf` en rangos parciales) y `--force-keyframes-at-cuts`, apoyado en el `ffmpeg` embebido (`--ffmpeg-location`), añadiendo un sufijo limpio `[inicio_fin]` al nombre de salida.
- **Motivo:** Produce cortes precisos por fotograma clave sin descargar innecesariamente todo el vídeo cuando el stream lo permite y evita sobrescribir el vídeo completo si ya existía en la carpeta de destino.

## ADR-005: Metadatos y progreso en tiempo real con `--no-simulate` y UTF-8 estricto
- **Decisión:** Pasar `--encoding utf-8`, `--newline`, `--progress`, `--progress-template` y `--no-simulate --print before_dl:... --print after_move:...` mediante `ProcessStartInfo.ArgumentList`, con `StandardOutputEncoding`/`StandardErrorEncoding = Encoding.UTF8` y `PYTHONIOENCODING=utf-8` / `PYTHONUTF8=1`.
- **Motivo:** Evita problemas de escape en rutas con espacios o caracteres Unicode (`ñ`, `ç`, tildes), impide que `--print` active simulación silenciosa y captura con precisión el título real y la ruta final del archivo descargado.

## ADR-006: Terminación limpia del árbol de procesos con Job Object + `Kill(entireProcessTree: true)`
- **Decisión:** Asignar cada proceso hijo a un Win32 Job Object con `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE` (best-effort) y cancelar mediante `Process.Kill(entireProcessTree: true)`.
- **Motivo:** Garantiza que ni cancelar una tarea ni cerrar la aplicación deje procesos huérfanos de `yt-dlp.exe` o `ffmpeg.exe`.

## ADR-007: Modo CLI `--extract-only` y lanzamiento dinámico de Windows Sandbox (`sandbox/run_sandbox.ps1`)
- **Decisión:** `VideoDw.exe --extract-only` extrae y verifica los binarios sin abrir GUI (código `0`/`1`). Para Windows Sandbox, en lugar de versionar un `.wsb` con rutas relativas (no soportadas por `WindowsSandbox.exe`), `sandbox/run_sandbox.ps1` resuelve las rutas absolutas con `$PSScriptRoot`, genera `sandbox/verify_videodw.generated.wsb` (ignorado en `.gitignore`) y lanza Sandbox.
- **Motivo:** Permite QA desatendido, smoke tests limpios y portabilidad real de Windows Sandbox en cualquier PC sin guardar rutas locales en Git.

## ADR-008: Clasificación de errores legibles en español (`YtDlpErrorClassifier`)
- **Decisión:** Traducir la salida de error de `yt-dlp` mediante `YtDlpErrorClassifier` a mensajes breves en español con acción recomendada (p. ej. «Actualizar yt-dlp» ante errores de extractor/403) y ofrecer un botón directo «Ver registro» en tareas fallidas.
- **Motivo:** Evita exponer trazas crudas en inglés al usuario final manteniendo acceso inmediato al log técnico completo.

## ADR-009: Runtime JS `deno.exe` embebido (`--js-runtimes deno:<ruta>`) y `DENO_DIR` aislado
- **Decisión:** Incrustar el binario oficial estático `deno.exe` (`denoland/deno`) verificado por SHA-256 dentro de `VideoDw.exe`, extraerlo junto a `ffmpeg`/`ffprobe` en `%LOCALAPPDATA%\VideoDw\bin`, pasar `--no-js-runtimes --js-runtimes deno:<ruta_deno.exe>` a `yt-dlp` y fijar `DENO_DIR=%LOCALAPPDATA%\VideoDw\deno-cache`.
- **Motivo:** `yt-dlp` requiere un runtime JS (Deno por defecto) para resolver los retos EJS/n-challenge de YouTube en vídeos musicales y protegidos; sin él fallan con `HTTP Error 403: Forbidden`. Embeberlo mantiene la portabilidad real sin dependencias externas.

## ADR-010: Selector de recorte `HH : MM : SS` (`TimeInputControl`) y tema negro carbón + verde esmeralda
- **Decisión:** Reemplazar los campos de texto libre de recorte por un control reutilizable de tres cuadros numéricos (`HH : MM : SS`) para Inicio y Fin con `TimeRangeParser.TryParseParts(...)`, y migrar la paleta a negro carbón (`#0D0F0E`/`#141816`) con acento verde oscuro esmeralda (`#0F7A54`/`#10B981`) en `Themes/DarkEmeraldTheme.xaml`.
- **Motivo:** Elimina errores tipográficos de formato al recortar, soporta rangos parciales intuitivamente con vista previa en tiempo real y ofrece una estética oscura más sobria y elegante.

## ADR-011: Selector de calidad MP4/MP3 (`VideoQuality` / `AudioQuality`) y reglas `-S res[:H],ext:mp4:m4a`
- **Decisión:** Añadir `VideoQuality` (`Best`, `P2160`, `P1440`, `P1080`, `P720`, `P480`) y `AudioQuality` (`BestVbr`, `Kbps320`, `Kbps192`, `Kbps128`) en `DownloadRequest` y `AppSettings` (serializados como texto con fallback seguro para `settings.json` antiguos).
- **Motivo:** Permite elegir resolución o bitrate por tarea manteniendo la calidad en el nombre de salida (`[1080p]`, `[320k]`, `[Máxima]`).

## ADR-012: Endurecimiento de casos límite en `v1.2.3` (Shorts/H.264+AAC, `--paths temp:`, `MAX_PATH`, directos, playlists y antivirus)
- **Decisión:**
  1. Usar `-f "bv*+ba/b"` con `-S "res[:H],vcodec:h264,acodec:aac,ext:mp4:m4a"` en lugar de `height<=H` estricto.
  2. Aislar temporales por tarea pasando `--paths "home:<carpeta_salida>"`, `--paths "temp:%LOCALAPPDATA%\VideoDw\tmp\<taskId>"` y `-o` estrictamente **relativo** (`%(title)s [1080p].%(ext)s`) para que `yt-dlp` nunca ignore `--paths`; borrar en `finally` y limpiar al arrancar solo carpetas inactivas con antigüedad `> 2 h` (`TempDirectoryManager`) para seguridad con múltiples ventanas abiertas.
  3. Añadir `--trim-filenames 150` y `--match-filter "!is_live"` (capturando `does not pass filter` en stdout incluso con código de salida `0`).
  4. Detectar playlists puras (`/playlist?list=...`) en `UrlParser.IsPurePlaylistUrl`, excepciones `UnauthorizedAccessException`/`Win32Exception` en `YtDlpErrorClassifier.ClassifyException` y valores de enum inválidos en `SafeEnumJsonConverter<T>`.
- **Motivo:** Evita degradar YouTube Shorts verticales (`1080×1920`), maximiza compatibilidad en reproductores de Windows (H.264 + AAC), elimina colisiones en descargas paralelas del mismo vídeo y ofrece mensajes claros en español ante límites de Windows, directos en emisión, playlists o antivirus.

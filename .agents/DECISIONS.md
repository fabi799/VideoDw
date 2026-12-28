# Registro de decisiones técnicas (ADR) — VideoDw

## ADR-001: WPF sobre .NET 10 en modo Single-File Self-Contained (`win-x64`)
- **Decisión:** Compilar `VideoDw` con `net10.0-windows`, `UseWPF=true`, `SelfContained=true`, `PublishSingleFile=true`, `IncludeNativeLibrariesForSelfExtract=true` y `EnableCompressionInSingleFile=true`.
- **Motivo:** Garantiza portabilidad real en un único `VideoDw.exe` sin requerir runtime `.NET` previo ni instaladores (MSI/MSIX/Inno Setup), además de aprovechar `Microsoft.Win32.OpenFolderDialog` nativo en WPF sin depender de WinForms.

## ADR-002: Incrustación de `yt-dlp`, `ffmpeg` y `ffprobe` comprimidos en GZip como `EmbeddedResource`
- **Decisión:** `scripts/bootstrap_dev.ps1` descarga las builds oficiales estáticas `win-x64` (`yt-dlp/yt-dlp` y `yt-dlp/FFmpeg-Builds`) verificando sus checksums SHA-256 oficiales, comprime cada `.exe` con GZip en `src/VideoDw/EmbeddedBinaries/` (excluido de Git) y genera `binaries-manifest.json`.
- **Motivo:** Reduce drásticamente el tamaño del ensamblado intermedio en compilación (~355 MB sin comprimir → ~153 MB en `.gz`), mantiene todo dentro de un único `VideoDw.exe` y evita subir binarios pesados a Git.

## ADR-003: Extracción silenciosa en `%LOCALAPPDATA%\VideoDw\bin` preservando `yt-dlp -U`
- **Decisión:** Al arrancar, `BinaryExtractor` extrae los binarios en `%LOCALAPPDATA%\VideoDw\bin` para no ensuciar la carpeta donde el usuario guarda `VideoDw.exe`. Para `ffmpeg.exe` y `ffprobe.exe` se valida siempre el SHA-256 contra el manifiesto; para `yt-dlp.exe` se guarda el hash embebido extraído en `.embedded_state.json`.
- **Motivo:** Si el usuario actualiza `yt-dlp.exe` con el botón "Actualizar yt-dlp" (`yt-dlp.exe -U`), su hash cambia respecto al binario embebido. Comparar contra `.embedded_state.json` evita degradar la versión actualizada al reiniciar la app, a la vez que repara automáticamente binarios faltantes o corruptos.

## ADR-004: Recorte de fragmentos mediante `--download-sections` + `--force-keyframes-at-cuts`
- **Decisión:** Implementar el recorte opcional con `--download-sections "*<inicio>-<fin>"` (usando `00:00` o `inf` en rangos parciales) y `--force-keyframes-at-cuts`, apoyado en el `ffmpeg` embebido (`--ffmpeg-location`), añadiendo un sufijo limpio `[inicio_fin]` al nombre de salida.
- **Motivo:** Produce cortes precisos por fotograma clave sin descargar innecesariamente todo el vídeo cuando el stream lo permite y evita sobrescribir el vídeo completo si ya existía en la carpeta de destino.

## ADR-005: Metadatos y progreso en tiempo real con `--no-simulate` y UTF-8 estricto
- **Decisión:** Pasar `--encoding utf-8`, `--newline`, `--progress`, `--progress-template` y `--no-simulate --print before_dl:... --print after_move:...` mediante `ProcessStartInfo.ArgumentList`, con `StandardOutputEncoding`/`StandardErrorEncoding = Encoding.UTF8` y `PYTHONIOENCODING=utf-8` / `PYTHONUTF8=1`.
- **Motivo:** Evita problemas de escape en rutas con espacios o caracteres Unicode (`ñ`, `ç`, tildes), impide que `--print` active simulación silenciosa y captura con precisión el título real y la ruta final del archivo descargado.

## ADR-006: Terminación limpia del árbol de procesos con Job Object + `Kill(entireProcessTree: true)`
- **Decisión:** Asignar cada proceso hijo a un Win32 Job Object con `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE` (best-effort) y cancelar mediante `Process.Kill(entireProcessTree: true)`.
- **Motivo:** Garantiza que ni cancelar una tarea ni cerrar la aplicación deje procesos huérfanos de `yt-dlp.exe` o `ffmpeg.exe`.

## ADR-007: Modo CLI `--extract-only` en `VideoDw.exe`
- **Decisión:** Si `VideoDw.exe` recibe `--extract-only`, ejecuta únicamente la extracción y validación de binarios sin abrir ventana gráfica y devuelve código de salida `0`/`1`.
- **Motivo:** Permite que `scripts/qa_verify.ps1` y `sandbox/sandbox_check.ps1` verifiquen de forma desatendida el empaquetado y la autoextracción real del ejecutable portable.

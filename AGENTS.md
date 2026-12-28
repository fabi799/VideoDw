# VideoDw — Guía de entrada para agentes

**VideoDw** es una aplicación de escritorio para Windows (C# / WPF sobre .NET 10) cuyo único propósito es descargar vídeos (MP4) y audio (MP3) de YouTube de forma rápida, limpia y 100 % portable en un **único archivo `VideoDw.exe`** sin instalador y sin dependencias previas en el sistema.

## Regla obligatoria antes de modificar código
> **Lee primero [`HANDOFF.md`](HANDOFF.md)** para conocer el estado exacto del proyecto, la versión publicada, las métricas verificadas y cualquier pendiente abierto antes de editar archivos.

## Reglas esenciales
1. **Cero instaladores y cero dependencias externas:** el entregable es exclusivamente `dist/VideoDw.exe` (`win-x64`, `SelfContained=true`, `PublishSingleFile=true`, `IncludeNativeLibrariesForSelfExtract=true`, `EnableCompressionInSingleFile=true`). Prohibido crear MSI, MSIX o Inno Setup, o depender de `winget`, Python o `PATH` del sistema.
2. **Binarios autocontenidos:** `yt-dlp.exe`, `ffmpeg.exe`, `ffprobe.exe` y `deno.exe` (runtime JS oficial para retos de YouTube) se descargan con verificación SHA-256 mediante `scripts/bootstrap_dev.ps1` (excluidos de Git), se incrustan dentro de `VideoDw.exe` (`EnableCompressionInSingleFile=true`) y se extraen silenciosamente en `%LOCALAPPDATA%\VideoDw\bin` (caché de Deno aislada en `%LOCALAPPDATA%\VideoDw\deno-cache`).
3. **UTF-8 y Unicode estrictos:** usa siempre `ProcessStartInfo.ArgumentList`, `--encoding utf-8`, `StandardOutputEncoding = Encoding.UTF8`, `StandardErrorEncoding = Encoding.UTF8`, `PYTHONIOENCODING=utf-8` y `PYTHONUTF8=1`.
4. **Portabilidad absoluta del repositorio:** prohibido escribir rutas absolutas de un equipo local o credenciales en cualquier archivo versionado. Usa rutas relativas, `$PSScriptRoot` o variables de entorno (`%USERPROFILE%`, `%LOCALAPPDATA%`).
5. **Sin alcance innecesario:** mantén la app enfocada exclusivamente en MP3, MP4, recorte opcional (`--download-sections` + `--force-keyframes-at-cuts`), cola concurrente (1-4), carpeta de destino configurable y actualización interna `yt-dlp -U`.

## Documentación de continuidad
- [`HANDOFF.md`](HANDOFF.md) — **Fuente única de verdad** del estado actual, versiones, hashes, resultados de QA y notas de traspaso.
- [`.agents/README.md`](.agents/README.md) — Índice de reglas, workflows, decisiones técnicas (ADR) y mapa del proyecto.

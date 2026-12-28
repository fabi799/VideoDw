# HANDOFF — VideoDw

> **Fuente única de verdad** del estado actual del proyecto. Lee este archivo antes de modificar código.

## Resumen ejecutivo

- **Proyecto:** VideoDw — aplicación de escritorio para Windows (C# / WPF sobre .NET 10) para descargar vídeos (MP4) y audio (MP3) de YouTube en un **único archivo portable `VideoDw.exe`**, sin instalador ni dependencias externas.
- **Versión publicada:** `v1.0.0`
- **Repositorio:** `https://github.com/fabi799/VideoDw`
- **Release oficial:** `https://github.com/fabi799/VideoDw/releases/tag/v1.0.0`
- **Rama principal:** `main` (tag `v1.0.0`)
- **Fecha de verificación:** `2026-12-28`

---

## Estado de funcionalidades

| Funcionalidad | Estado | Notas |
| --- | --- | --- |
| Icono oficial (`assets/icon_source.png` + `assets/app.ico` 16..256 px) | Completado | Fondo blanco exterior limpiado con transparencia; flecha blanca interior intacta; incrustado en exe, ventana y barra de tareas. |
| Empaquetado único `win-x64` self-contained (`VideoDw.exe`) | Completado | Sin DLLs, sin PDBs, sin instalador. |
| Binarios embebidos (`yt-dlp`, `ffmpeg`, `ffprobe`) en `%LOCALAPPDATA%\VideoDw\bin` | Completado | Comprimidos en GZip dentro de `VideoDw.exe`, verificación SHA-256 en `ffmpeg`/`ffprobe` y preservación de `yt-dlp -U`. |
| Descarga MP3 (`--no-playlist -x --audio-format mp3 --audio-quality 0 --embed-thumbnail --add-metadata`) | Completado | Verificada en QA real con `ffprobe`. |
| Descarga MP4 (`--no-playlist -f "bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/b" --merge-output-format mp4`) | Completado | Verificada en QA real con `ffprobe`. |
| Recorte opcional (`--download-sections` + `--force-keyframes-at-cuts` + sufijo `[inicio_fin]`) | Completado | Soporta `MM:SS`, `HH:MM:SS` y rangos parciales; validado recorte real de `5.00 s`. |
| Cola concurrente (1–4, por defecto 2) y entrada multilínea | Completado | Limpia comillas/espacios/vacías/duplicadas; progreso en tiempo real, velocidad/ETA, cancelar (árbol completo), reintentar, eliminar y abrir. |
| Carpeta de destino (`%USERPROFILE%\Downloads\YouTube` + `settings.json`) | Completado | Selector nativo `OpenFolderDialog` y apertura en Explorador. |
| Actualización interna `yt-dlp -U` | Completado | Sin `winget` ni permisos de administrador; deshabilitado con descargas activas; muestra versión antes y después. |
| UI oscura Fluent/Win11 en español + consola técnica colapsable + cierre seguro | Completado | Paleta adaptada al rojo del icono (`#E51A1A`), barra de título oscura DWM y confirmación al cerrar con descargas activas. |

---

## Checklist de verificación y métricas reales

- [x] **Compilación Release Single-File (`scripts/build_release.ps1`):** `0` errores, `0` advertencias; `dist/` contiene exclusivamente `VideoDw.exe` y `SHA256SUMS.txt`.
- [x] **Pruebas unitarias xUnit (`dotnet test VideoDw.sln -c Release`):** **34/34 superadas** (`0` fallos, `0` omitidas, `263 ms`).
- [x] **QA funcional real (`scripts/qa_verify.ps1`):** **6/6 fases superadas** en carpeta temporal con caracteres Unicode (`Español_ç_ñ`), `PATH` mínimo (`System32`) y `LOCALAPPDATA` aislado:
  - Extracción autocontenida vía `dist\VideoDw.exe --extract-only`: **OK**
  - Descarga MP3 real: `Me at the zoo.mp3` (`524,7 KB`, `format_name=mp3`, `19.01 s`): **OK**
  - Descarga MP4 real: `Me at the zoo.mp4` (`521,4 KB`, `mp4`, `19.06 s`): **OK**
  - Recorte MP4 (`00:02`–`00:07`): `Me at the zoo [00-02_00-07].mp4` (duración exacta `5,00 s`): **OK**
  - Descarga simultánea en paralelo (2 enlaces): `Me at the zoo.mp4` + `TEST VIDEO.mp3`: **OK**
  - Actualización interna `yt-dlp.exe -U`: `2026.12.12` → `2026.12.12` (código `0`): **OK**
- [~] **Windows Sandbox (`sandbox/verify_videodw.wsb` + `sandbox/sandbox_check.ps1`):**
  - XML validado y libre de rutas absolutas del equipo host (usa rutas relativas `..\dist` y `.`).
  - Portabilidad en entorno limpio simulada y verificada en `scripts/qa_verify.ps1` (`PATH` reducido a `System32` + `LOCALAPPDATA` aislado).
  - **Nota:** la característica opcional `WindowsSandbox.exe` no está instalada en el equipo de compilación actual, por lo que la ejecución interactiva dentro de Windows Sandbox queda lista para lanzarse en cualquier equipo Windows Pro/Enterprise con Windows Sandbox habilitado.

### Versiones exactas y artefacto verificado

- **.NET SDK:** `10.0.404` (`net10.0` / `net10.0-windows`)
- **`yt-dlp.exe` embebido:** `2026.12.12` (SHA-256 sin comprimir: `4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6`, `22,58 MB` → `22,35 MB` `.gz`)
- **`ffmpeg.exe` embebido:** `N-130994-gbce9601cf5-20261227` (`yt-dlp/FFmpeg-Builds` win64 GPL estático, `166,62 MB` → `65,33 MB` `.gz`)
- **`ffprobe.exe` embebido:** `N-130994-gbce9601cf5-20261227` (`166,41 MB` → `65,23 MB` `.gz`)
- **Artefacto final `dist/VideoDw.exe`:**
  - **Tamaño exacto:** `225.337.798 bytes` (`214,90 MB`)
  - **SHA-256:** `3658809b354f7ad57bc375e86e81afeafb586e467908f899de452a60c7c8187d`

---

## Bugs encontrados y resueltos durante el desarrollo

1. **Regex de progreso estándar de `yt-dlp`:** el cuantificador perezoso `.+?` en `YtDlpProgressParser.StandardDownloadRegex` dejaba sin capturar velocidad y ETA cuando ambos grupos eran opcionales. Se corrigió a `of\s+~?\s*[^\s]+` y se verificó con xUnit.
2. **Resolución de `LOCALAPPDATA` en entornos aislados:** en Windows, `Environment.GetFolderPath(SpecialFolder.LocalApplicationData)` consulta la API de Shell e ignora cambios en la variable de entorno `LOCALAPPDATA`. `BinaryExtractor` y `SettingsService` priorizan ahora `Environment.GetEnvironmentVariable("LOCALAPPDATA")` con fallback a `SpecialFolder.LocalApplicationData`, permitiendo pruebas y ejecución completamente aisladas.
3. **Bloqueo de pipes stdout/stderr en recorte con `ffmpeg` (`qa_verify.ps1`):** leer `StandardOutput.ReadToEnd()` de forma síncrona antes de `StandardError.ReadToEnd()` bloqueaba el buffer de stderr cuando `ffmpeg` emitía progreso durante `--download-sections`. Se cambió a `ReadToEndAsync()` en paralelo (en la app C#, `ProcessTreeRunner` ya leía ambos streams concurrentemente con `Task.WhenAll`).
4. **Preservación de actualizaciones `yt-dlp -U`:** para evitar que reiniciar `VideoDw.exe` sobreescriba un `yt-dlp.exe` actualizado por el usuario, `BinaryExtractor` registra el hash embebido extraído en `.embedded_state.json` y conserva el binario si ya existe y tiene cabecera PE válida, restaurándolo solo si falta, está corrupto o llega una versión nueva embebida sin modificación manual.

---

## Pendientes y mejoras opcionales futuras

- Ejecutar `sandbox\verify_videodw.wsb` en un equipo con Windows Sandbox habilitado para completar la validación visual interactiva dentro de la VM desechable.
- (Opcional futuro) Evaluar compilación de FFmpeg *essentials* si se desea reducir el peso de `VideoDw.exe` de ~215 MB a ~155 MB manteniendo compatibilidad con todos los códecs de YouTube.
- (Opcional futuro) Añadir atajo de teclado `Ctrl+Enter` en la caja de URLs para disparar «Añadir / Descargar».

---

## Comandos rápidos para retomar en un PC nuevo

```powershell
# 1. Clonar repositorio
git clone https://github.com/fabi799/VideoDw.git
cd VideoDw

# 2. Descargar y empaquetar binarios embebidos (excluidos de Git)
powershell -ExecutionPolicy Bypass -File scripts\bootstrap_dev.ps1

# 3. Ejecutar pruebas unitarias xUnit
dotnet test VideoDw.sln -c Release

# 4. Compilar ejecutable único dist/VideoDw.exe y dist/SHA256SUMS.txt
powershell -ExecutionPolicy Bypass -File scripts\build_release.ps1

# 5. Ejecutar QA funcional completo
powershell -ExecutionPolicy Bypass -File scripts\qa_verify.ps1
```

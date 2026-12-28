# HANDOFF — VideoDw

> **Fuente única de verdad** del estado actual del proyecto. Lee este archivo antes de modificar código.

## Resumen ejecutivo

- **Proyecto:** VideoDw — aplicación de escritorio para Windows (C# / WPF sobre .NET 10) para descargar vídeos (MP4) y audio (MP3) de YouTube en un **único archivo portable `VideoDw.exe`**, sin instalador ni dependencias externas.
- **Versión publicada:** `v1.0.1`
- **Repositorio:** `https://github.com/fabi799/VideoDw`
- **Release oficial:** `https://github.com/fabi799/VideoDw/releases/tag/v1.0.1`
- **Rama principal:** `main` (tag `v1.0.1`)
- **Fecha de verificación:** `2026-12-28`

---

## Reducción de tamaño lograda (`v1.0.0` → `v1.0.1`)

| Configuración | Tamaño exacto (`VideoDw.exe`) | Diferencia vs `v1.0.0` | Extracción en frío (`--extract-only`) |
| --- | --- | --- | --- |
| `v1.0.0` (`yt-dlp/FFmpeg-Builds` GPL completo + `.gz` + SingleFile) | `225.337.798 bytes` (`214,90 MB`) | — | — |
| `v1.0.1` Modo A (`GyanD` essentials + `.gz` + `EnableCompressionInSingleFile`) | `169.274.783 bytes` (`161,43 MB`) | `-53,47 MB` (`-24,88 %`) | `4,51 s` |
| **`v1.0.1` Modo B elegido (`GyanD` essentials sin doble compresión + `EnableCompressionInSingleFile`)** | **`168.757.905 bytes` (`160,94 MB`)** | **`-53,96 MB` (`-25,11 %`)** | **`4,40 s` (`2,68 s` en caché de disco)** |

> **Conclusión de compresión:** Precomprimir en `.gz` y volver a comprimir con `EnableCompressionInSingleFile=true` introduce sobrecarga de doble compresión (pesa `+0,49 MB` más y tarda más en extraer). Dejar los binarios sin precompresión para que `EnableCompressionInSingleFile=true` los comprima en una sola pasada resultó más ligero y más rápido.

---

## Estado de funcionalidades

| Funcionalidad | Estado | Notas |
| --- | --- | --- |
| Icono oficial (`assets/icon_source.png` + `assets/app.ico` 16..256 px) | Completado | Transparencia exterior limpia; incrustado en exe, ventana y barra de tareas. |
| Empaquetado único `win-x64` self-contained (`VideoDw.exe`) | Completado | `160,94 MB`, sin DLLs, sin PDBs, sin instalador. |
| Binarios embebidos (`yt-dlp`, `ffmpeg`, `ffprobe` essentials) en `%LOCALAPPDATA%\VideoDw\bin` | Completado | Extracción en hilo de fondo (`Task.Run`), verificación SHA-256 en `ffmpeg`/`ffprobe` y comparación real de versiones en `yt-dlp.exe`. |
| Descarga MP3 y MP4 | Completado | Flags exactas verificadas en xUnit y QA real con `ffprobe`. |
| Recorte opcional (3 modos: `inicio + fin`, `solo inicio`, `solo fin`) | Completado | Sufijos válidos en Windows (`[00-02_00-07]`, `[00-13_fin]`, `[00-00_00-05]`) y estado `Procesando` visible durante la fase FFmpeg. |
| Cola concurrente (1–4, defecto 2) + bloqueo mutuo estricto con `yt-dlp -U` | Completado | Imposible lanzar descargas durante `yt-dlp -U` y viceversa; cancelación mata árbol completo (`yt-dlp` + `ffmpeg`) y limpia `.part`/`.ytdl`. |
| Errores legibles en español (`YtDlpErrorClassifier`) + acceso a consola | Completado | Clasifica privado/eliminado, edad/login, geobloqueo, URL inválida, red y extractor YouTube; botón directo «Ver registro» en tareas fallidas. |
| Carpeta de destino y recuperación ante fallos | Completado | Fallback automático a `%USERPROFILE%\Downloads\YouTube` si `settings.json` está corrupto o la unidad/carpeta guardada ya no existe. |
| Windows Sandbox portable (`sandbox/run_sandbox.ps1`) | Completado | Genera un `.wsb` temporal (ignorado en `.gitignore`) con rutas absolutas dinámicas desde `$PSScriptRoot`. |

---

## Checklist de verificación y métricas reales (`v1.0.1`)

- [x] **Compilación Release Single-File (`scripts/build_release.ps1`):** `0` errores, `0` advertencias; `dist/` contiene exclusivamente `VideoDw.exe` y `SHA256SUMS.txt`.
- [x] **Pruebas unitarias xUnit (`dotnet test VideoDw.sln -c Release`):** **59/59 superadas** (`0` fallos, `0` omitidas, `207 ms`).
- [x] **QA funcional completo (`scripts/qa_verify.ps1`):** **8/8 fases superadas** (`56 s`) en entorno aislado (`PATH` mínimo, `LOCALAPPDATA` temporal, carpeta Unicode `Español_ç_ñ`):
  - Extracción autocontenida vía `dist\VideoDw.exe --extract-only`: **OK** (`2,68 s`)
  - **Smoke test real de la GUI WPF compilada** (`dist\VideoDw.exe` en modo normal): ventana abierta sin errores XAML/icono/recursos y cerrada limpiamente con código `0`: **OK**
  - Descarga MP3 real: `Me at the zoo.mp3` (`524,4 KB`, `19,01 s`): **OK**
  - Descarga MP4 real: `Me at the zoo.mp4` (`521,4 KB`, `19,06 s`): **OK**
  - Recorte `inicio + fin` (`00:02`–`00:07`): `Me at the zoo [00-02_00-07].mp4` (`5,00 s`): **OK**
  - Recorte `solo inicio` (`00:13`–`inf`): `Me at the zoo [00-13_fin].mp4` (`6,00 s`): **OK**
  - Recorte `solo fin` (`00:00`–`00:05`): `Me at the zoo [00-00_00-05].mp4` (`5,00 s`): **OK**
  - Cancelación en pleno recorte: **0 procesos huérfanos (`yt-dlp`/`ffmpeg`) y 0 archivos bloqueados**: **OK**
  - Descarga simultánea en paralelo (2 enlaces): `Me at the zoo.mp4` + `TEST VIDEO.mp3`: **OK**
  - Actualización interna `yt-dlp.exe -U`: `2026.12.12` → `2026.12.12` (código `0`): **OK**
  - Generación y validación dinámica de Windows Sandbox (`sandbox/run_sandbox.ps1 -GenerateOnly`): **OK**
- [x] **Auditoría de portabilidad:** **0 rutas absolutas locales y 0 secretos** en todos los archivos versionados.
- [~] **Ejecución interactiva de `WindowsSandbox.exe`:** la característica opcional no está habilitada en este equipo de compilación; `sandbox/run_sandbox.ps1` queda probado con `-GenerateOnly` y listo para ejecutarse en cualquier PC con Windows Pro/Enterprise y Sandbox activado.

### Versiones exactas y artefacto verificado (`v1.0.1`)

- **.NET SDK:** `10.0.404` (`net10.0` / `net10.0-windows`)
- **`yt-dlp.exe` embebido:** `2026.12.12` (SHA-256: `4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6`, `22,58 MB`)
- **`ffmpeg.exe` embebido:** `9.1-essentials_build-www.gyan.dev` (`GyanD/codexffmpeg` win64 estático essentials, `105,47 MB`)
- **`ffprobe.exe` embebido:** `9.1-essentials_build-www.gyan.dev` (`GyanD/codexffmpeg` win64 estático essentials, `105,26 MB`)
- **Artefacto final `dist/VideoDw.exe`:**
  - **Tamaño exacto:** `168.757.905 bytes` (`160,94 MB`)
  - **SHA-256:** `3ce380b927035b56cde5c794e469d799b4b7b7bef37d90e77d2d94aaa39ef2f0`

---

## Bugs encontrados y resueltos

### En `v1.0.1` (auditoría dirigida)
1. **Rutas relativas en `.wsb`:** `WindowsSandbox.exe` rechaza `<HostFolder>` relativos. Se eliminó `sandbox/verify_videodw.wsb` y se reemplazó por `sandbox/run_sandbox.ps1` que genera un `.wsb` temporal (ignorado en `.gitignore`) con rutas absolutas dinámicas desde `$PSScriptRoot`.
2. **Condición de carrera entre `yt-dlp -U` y la cola:** `PumpQueue()` no comprobaba `IsUpdatingYtDlp`. Se añadió exclusión mutua estricta bajo `_queueLock` y reanudación automática de la cola al terminar `yt-dlp -U`.
3. **Comparación real de versiones en `BinaryExtractor`:** anteriormente un `yt-dlp.exe` modificado por el usuario nunca se actualizaba aunque llegara una `VideoDw.exe` con un `yt-dlp` embebido más reciente. Se implementó `CompareYtDlpVersions` con proveedor inyectable y 4 tests unitarios dedicados.
4. **Bloqueo de UI al iniciar y crash por carpeta inexistente:** se envolvió `EnsureExtractedAsync` en `Task.Run` y se añadió fallback seguro en el constructor de `MainViewModel` si la carpeta configurada dejó de existir o no es accesible.
5. **Estado `Procesando` en recortes FFmpeg:** `YtDlpProgressParser` ahora devuelve `DownloadStatus.Processing` para líneas de progreso de FFmpeg (vídeo y audio) y muestra tiempo/velocidad en la tarjeta.
6. **Errores crudos en inglés:** añadido `YtDlpErrorClassifier` con mensajes claros en español, acción recomendada y botón «Ver registro» para abrir el panel técnico en un clic.
7. **Disponibilidad de `gyan.dev`:** `www.gyan.dev` devolvió HTTP 503 durante la auditoría; `bootstrap_dev.ps1` descarga ahora desde el repositorio oficial `GyanD/codexffmpeg` en GitHub Releases verificando el `digest` SHA-256 oficial del asset (con fallback a `gyan.dev`).

### En `v1.0.0`
- Regex de progreso estándar de `yt-dlp` corregida (`of\s+~?\s*[^\s]+`).
- Prioridad de variable de entorno `LOCALAPPDATA` frente a `SpecialFolder.LocalApplicationData`.
- Lectura asíncrona en paralelo de stdout/stderr en `qa_verify.ps1` para evitar deadlocks con FFmpeg.

---

## Pendientes y mejoras opcionales futuras

- Ejecutar `sandbox\run_sandbox.ps1` en un equipo Windows Pro/Enterprise con Windows Sandbox habilitado para validación visual interactiva en VM limpia.
- (Opcional futuro) Añadir atajo `Ctrl+Enter` en el cuadro de URLs para lanzar «Añadir / Descargar».

---

## Comandos rápidos para retomar en un PC nuevo

```powershell
# 1. Clonar repositorio
git clone https://github.com/fabi799/VideoDw.git
cd VideoDw

# 2. Descargar y verificar (SHA-256) yt-dlp + FFmpeg essentials de GyanD
powershell -ExecutionPolicy Bypass -File scripts\bootstrap_dev.ps1

# 3. Ejecutar pruebas unitarias xUnit
dotnet test VideoDw.sln -c Release

# 4. Compilar ejecutable único dist/VideoDw.exe y dist/SHA256SUMS.txt
powershell -ExecutionPolicy Bypass -File scripts\build_release.ps1

# 5. Ejecutar QA funcional completo (8 fases, incluyendo GUI smoke test)
powershell -ExecutionPolicy Bypass -File scripts\qa_verify.ps1

# 6. Lanzar Windows Sandbox (en equipos Windows Pro/Enterprise con Sandbox activado)
powershell -ExecutionPolicy Bypass -File sandbox\run_sandbox.ps1
```

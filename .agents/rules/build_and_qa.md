# Reglas de Build, QA y cierre de cambios — VideoDw

Al implementar cualquier cambio en `VideoDw`, sigue este procedimiento completo antes de darlo por cerrado:

## 1. Preparar binarios embebidos (si faltan o tras actualizar herramientas)
```powershell
powershell -ExecutionPolicy Bypass -File scripts\bootstrap_dev.ps1
```
(Usa `-Force` para forzar la redescarga de las últimas versiones oficiales de `yt-dlp` y `FFmpeg-Builds`.)

## 2. Pruebas unitarias (xUnit)
```powershell
dotnet test VideoDw.sln -c Release --verbosity normal
```
Todas las pruebas deben pasar con 0 errores. Cualquier nueva regla de parseo, validación o generación de argumentos debe incluir pruebas unitarias.

## 3. Compilar ejecutable portable único
```powershell
powershell -ExecutionPolicy Bypass -File scripts\build_release.ps1
```
Verifica que `dist/` contiene únicamente `VideoDw.exe` y `SHA256SUMS.txt` (sin DLLs ni PDBs).

## 4. Verificación funcional real (QA)
```powershell
powershell -ExecutionPolicy Bypass -File scripts\qa_verify.ps1
```
Valida en entorno aislado (`PATH` mínimo + `LOCALAPPDATA` temporal + carpeta de salida con caracteres Unicode `ç`, `ñ`, tildes):
- Extracción real mediante `dist\VideoDw.exe --extract-only`.
- Descarga MP3 (`--embed-thumbnail --add-metadata`).
- Descarga MP4 (`bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/b`).
- Recorte de fragmento (`--download-sections` + `--force-keyframes-at-cuts` + sufijo limpio).
- Descarga simultánea de 2 URLs en paralelo.
- Actualización interna `yt-dlp.exe -U`.

## 5. Verificación en Windows Sandbox
En un equipo Windows 10/11 Pro/Enterprise con la característica **Windows Sandbox** habilitada, ejecutar tras compilar `dist\VideoDw.exe`:
```powershell
powershell -ExecutionPolicy Bypass -File sandbox\run_sandbox.ps1
```
El script resuelve las rutas absolutas con `$PSScriptRoot`, genera un `.wsb` temporal (ignorado en `.gitignore`) y lanza Sandbox automáticamente. Para validar solo la generación del `.wsb` en equipos sin Sandbox: `-GenerateOnly`.

## 6. Auditoría de portabilidad y actualización de `HANDOFF.md`
Antes del commit final:
1. Comprobar que ningún archivo versionado contiene rutas absolutas locales ni secretos.
2. Actualizar `HANDOFF.md` con versiones exactas, resultado de pruebas, tamaño y SHA-256 reales de `VideoDw.exe`, y cualquier cambio relevante.

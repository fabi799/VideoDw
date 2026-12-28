# VideoDw

Aplicación de escritorio para Windows (C# / WPF sobre .NET 10) diseñada para descargar vídeos (**MP4**) y audio (**MP3**) de YouTube de forma rápida, limpia y **100 % portable en un único archivo `VideoDw.exe`**, sin instalador ni dependencias previas en el sistema.

## Funcionalidades

- **Descarga MP3 (solo audio):** extrae audio en calidad seleccionable (**Máxima VBR**, `320 kbps`, `192 kbps`, `128 kbps`) con carátula incrustada (`--embed-thumbnail`) y metadatos (`--add-metadata`).
- **Descarga MP4 (vídeo):** selector de resolución (**Máxima**, `4K (2160p)`, `1440p`, `1080p`, `720p`, `480p`) compatible con YouTube Shorts verticales y reproductores nativos de Windows (`-S res[:H],vcodec:h264,acodec:aac,ext:mp4:m4a`); recuerda por separado la última calidad elegida en `settings.json`, la muestra en cada tarjeta de la cola (`MP4 · 1080p`, `MP3 · 320k`) y añade la etiqueta de calidad al final del nombre (`%(title)s [1080p].mp4`, `%(title)s [320k].mp3`) para poder descargar el mismo vídeo en varias calidades sin colisiones.
- **Protecciones de casos límite:** carpetas temporales aisladas por tarea (`%LOCALAPPDATA%\VideoDw\tmp\<taskId>`), recorte seguro de nombres largos (`--trim-filenames 150`), bloqueo de directos en emisión (`--match-filter "!is_live"`), aviso claro para playlists puras (`/playlist?list=...`) y detección amigable de bloqueos por antivirus.
- **Recorte opcional de fragmentos:** casilla «Descargar solo un fragmento» con selector visual numérico **`HH : MM : SS`** para **Inicio** y **Fin** (admite rangos parciales, flechas/rueda, vista previa y botón «Limpiar»), usando `--download-sections` y `--force-keyframes-at-cuts`, con sufijo limpio en el nombre de salida (`%(title)s [01-20_02-45].%(ext)s`).
- **Cola de descargas simultáneas:** caja multilínea (limpia comillas, espacios, líneas vacías y duplicados), control de 1 a 4 descargas en paralelo (por defecto 2), progreso en tiempo real, velocidad/ETA, cancelación limpia del árbol de procesos, errores legibles en español, reintento y apertura directa de archivo/carpeta.
- **Cero dependencias:** `yt-dlp.exe`, `ffmpeg.exe`, `ffprobe.exe` y `deno.exe` (runtime JS oficial para retos de YouTube) viajan incrustados dentro de `VideoDw.exe` y se extraen silenciosamente en `%LOCALAPPDATA%\VideoDw\bin` sin ensuciar la carpeta del ejecutable.
- **Actualización interna de `yt-dlp`:** botón discreto en la barra superior que ejecuta `yt-dlp.exe -U` sin `winget` ni permisos de administrador, preservando la actualización entre reinicios.
- **Soporte completo de Unicode:** rutas y títulos con tildes, `ñ`, `ç`, espacios y símbolos usando UTF-8 en todo el flujo.

## Estructura del proyecto

```text
VideoDw/
├── AGENTS.md                 # Punto de entrada para agentes de código
├── HANDOFF.md                # Estado actual, métricas verificadas y notas de traspaso
├── README.md                 # Esta guía
├── VideoDw.sln               # Solución .NET 10
├── assets/
│   ├── icon_source.png       # Imagen original del icono oficial
│   └── app.ico               # Icono multi-resolución (16..256 px)
├── src/
│   ├── VideoDw.Core/         # Lógica de negocio pura (testeable con xUnit)
│   └── VideoDw/              # Interfaz WPF win-x64 single-file
├── tests/VideoDw.Tests/      # Pruebas unitarias xUnit
├── scripts/
│   ├── generate_icon.ps1     # Regenera assets/app.ico desde assets/icon_source.png
│   ├── bootstrap_dev.ps1     # Descarga verificada SHA-256 de yt-dlp + ffmpeg/ffprobe
│   ├── build_release.ps1     # Compila dist/VideoDw.exe único y dist/SHA256SUMS.txt
│   └── qa_verify.ps1         # Ejecuta xUnit + pruebas reales de descarga y recorte
├── sandbox/
│   ├── run_sandbox.ps1       # Genera .wsb temporal dinámico ($PSScriptRoot) y lanza Windows Sandbox
│   └── sandbox_check.ps1     # Script de comprobación dentro del Sandbox
└── .agents/                  # Reglas, workflows, ADRs y mapa del proyecto
```

## Requisitos para compilar desde el código fuente

> Para **usar** `VideoDw.exe` descargado desde Releases no hace falta instalar nada.

Para **compilar** el proyecto en Windows 10/11 (x64):
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- PowerShell 5.1 o superior
- Git

## Cómo generar `VideoDw.exe` portable

```powershell
# 1. Descargar y verificar (SHA-256) los binarios oficiales de yt-dlp, ffmpeg, ffprobe y deno
powershell -ExecutionPolicy Bypass -File scripts\bootstrap_dev.ps1

# 2. Ejecutar pruebas unitarias
dotnet test VideoDw.sln -c Release

# 3. Compilar el único ejecutable portable y su SHA-256
powershell -ExecutionPolicy Bypass -File scripts\build_release.ps1
```

El resultado se genera en `dist\VideoDw.exe` junto a `dist\SHA256SUMS.txt`.

## Verificación de calidad (QA y Windows Sandbox)

```powershell
# Pruebas unitarias + extracción en entorno limpio + descargas reales (MP3, MP4, recorte y paralelo)
powershell -ExecutionPolicy Bypass -File scripts\qa_verify.ps1
```

Para comprobar en un Windows completamente limpio (requiere la característica opcional **Windows Sandbox** habilitada), ejecuta tras generar `dist\VideoDw.exe`:

```powershell
powershell -ExecutionPolicy Bypass -File sandbox\run_sandbox.ps1
```

## Cómo continuar el proyecto en otro PC

1. Clona el repositorio:
   ```powershell
   git clone https://github.com/fabi799/VideoDw.git
   cd VideoDw
   ```
2. Lee [`HANDOFF.md`](HANDOFF.md) (y [`AGENTS.md`](AGENTS.md) si trabajas con un agente de código).
3. Ejecuta el bootstrap para descargar los binarios embebidos (excluidos de Git):
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\bootstrap_dev.ps1
   ```
4. Verifica que todo compila y pasa los tests:
   ```powershell
   dotnet test VideoDw.sln -c Release
   ```
5. Sigue el checklist detallado en [`.agents/workflows/resume_on_new_pc.md`](.agents/workflows/resume_on_new_pc.md).

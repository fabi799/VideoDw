# Mapa del proyecto — VideoDw

```text
VideoDw/
├── AGENTS.md                        # Punto de entrada breve para agentes
├── HANDOFF.md                       # Fuente única de verdad del estado actual y métricas reales
├── README.md                        # Documentación general en español
├── VideoDw.sln                      # Solución .NET 10
├── .gitignore                       # Exclusión de bin/, obj/, dist/, EmbeddedBinaries/ y temporales
├── assets/
│   ├── icon_source.png              # Imagen fuente original del icono oficial (versionada)
│   └── app.ico                      # Icono multi-resolución (16..256 px) con fondo transparente
├── src/
│   ├── VideoDw.Core/                # Biblioteca de dominio pura (net10.0), 100 % testeable
│   │   ├── Models/
│   │   │   ├── DownloadFormat.cs    # Enum Mp4 / Mp3
│   │   │   ├── VideoQuality.cs      # Calidades MP4 (Máxima, 4K..480p) y etiquetas/topes
│   │   │   ├── AudioQuality.cs      # Calidades MP3 (Máxima VBR, 320/192/128 kbps)
│   │   │   ├── DownloadStatus.cs    # Estados de la cola (En cola..Error)
│   │   │   ├── TimeRange.cs         # Rango de recorte, formato yt-dlp y sufijo de archivo
│   │   │   ├── DownloadRequest.cs   # Solicitud inmutable de descarga (con calidad individual)
│   │   │   ├── ProgressUpdate.cs    # Evento parseado de progreso/título/archivo final
│   │   │   ├── AppSettings.cs       # Ajustes persistentes (carpeta, concurrencia y calidades)
│   │   │   └── BinariesManifest.cs  # Esquema JSON de binaries-manifest.json
│   │   └── Services/
│   │       ├── UrlParser.cs         # Limpieza multilínea, comillas, espacios y deduplicación
│   │       ├── TimeRangeParser.cs   # Validación estricta MM:SS / HH:MM:SS y rangos parciales
│   │       ├── YtDlpArgumentBuilder.cs # Generación exacta de argumentos CLI para yt-dlp
│   │       ├── YtDlpProgressParser.cs  # Parseo de progreso, título Unicode y fase Procesando (FFmpeg)
│   │       ├── YtDlpErrorClassifier.cs # Clasificación de errores de yt-dlp en español + acción recomendada
│   │       ├── SettingsService.cs      # Persistencia atómica en %LOCALAPPDATA%\VideoDw\settings.json
│   │       ├── TempDirectoryManager.cs # Carpetas temporales aisladas por tarea en %LOCALAPPDATA%\VideoDw\tmp\
│   │       ├── BinaryExtractor.cs      # Extracción, verificación SHA-256 y comparación de versiones yt-dlp
│   │       ├── ProcessTreeRunner.cs    # Ejecución UTF-8 + Job Object + Kill(entireProcessTree: true)
│   │       └── YtDlpUpdater.cs         # Consulta de versión y ejecución de yt-dlp.exe -U
│   └── VideoDw/                     # Aplicación WPF de escritorio (net10.0-windows, win-x64)
│       ├── App.xaml / App.xaml.cs   # Arranque GUI y modo CLI --extract-only para QA/Sandbox
│       ├── MainWindow.xaml / .cs    # Interfaz en español, barra de título oscura Win11 y cierre seguro
│       ├── Controls/
│       │   └── TimeInputControl.*   # Selector visual HH : MM : SS para Inicio y Fin de recortes
│       ├── Themes/DarkEmeraldTheme.xaml # Tema negro carbón y verde oscuro esmeralda
│       ├── Converters/ValueConverters.cs # Conversores de visibilidad, estado y formato
│       ├── ViewModels/
│       │   ├── ObservableObject.cs  # Base INotifyPropertyChanged
│       │   ├── RelayCommand.cs      # Comandos síncronos y asíncronos
│       │   ├── DownloadItemViewModel.cs # Estado, progreso y acciones por tarea
│       │   └── MainViewModel.cs     # Cola concurrente, ajustes, actualización yt-dlp y log
│       └── EmbeddedBinaries/        # (Gitignored) *.exe.gz y binaries-manifest.json de build
├── tests/
│   └── VideoDw.Tests/               # Pruebas unitarias xUnit contra VideoDw.Core
├── scripts/
│   ├── generate_icon.ps1            # Regenera assets/app.ico desde assets/icon_source.png
│   ├── bootstrap_dev.ps1            # Descarga verificada SHA-256 y empaqueta binarios embebidos
│   ├── build_release.ps1            # Compila dist/VideoDw.exe único y dist/SHA256SUMS.txt
│   └── qa_verify.ps1                # Ejecuta xUnit + QA real (MP3, MP4, recorte, paralelo, -U)
├── sandbox/
│   ├── run_sandbox.ps1              # Genera .wsb temporal con rutas dinámicas ($PSScriptRoot) y lanza Sandbox
│   └── sandbox_check.ps1            # Verificación automatizada dentro del Sandbox limpio
└── .agents/                         # Reglas, workflows, ADRs y mapa del proyecto
```

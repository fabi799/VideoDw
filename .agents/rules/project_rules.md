# Reglas del proyecto — VideoDw

## 1. Arquitectura y separación de responsabilidades
- Toda lógica de negocio, parseo, validación, construcción de argumentos, ajustes y gestión de procesos debe residir en `src/VideoDw.Core` (sin dependencias de WPF) para poder probarse directamente con xUnit.
- `src/VideoDw` contiene únicamente la capa WPF (XAML, tema, conversores, ViewModels y arranque).

## 2. Portabilidad y cero dependencias
- **Prohibido** crear instaladores (Inno Setup, MSI, MSIX, WiX) o scripts que requieran permisos de administrador.
- **Prohibido** depender de `winget`, Python, `PATH` del sistema o herramientas externas instaladas en el equipo del usuario.
- `dist/VideoDw.exe` debe funcionar copiado en cualquier carpeta arbitraria sin ningún archivo acompañante; cualquier dato en tiempo de ejecución debe escribirse exclusivamente en `%LOCALAPPDATA%\VideoDw\` (binarios y `settings.json`) o en la carpeta de descargas elegida por el usuario (`%USERPROFILE%\Downloads\YouTube` por defecto).

## 3. Rutas, codificación UTF-8 y procesos
- Nunca concatenar cadenas de argumentos para invocar `yt-dlp.exe`; usar siempre `ProcessStartInfo.ArgumentList`.
- Mantener siempre `--encoding utf-8`, `--ffmpeg-location <binDir>`, `StandardOutputEncoding = Encoding.UTF8`, `StandardErrorEncoding = Encoding.UTF8`, `PYTHONIOENCODING=utf-8` y `PYTHONUTF8=1`.
- Si se usa `--print`, acompañarlo siempre de `--no-simulate`.
- Toda cancelación o cierre de ventana debe terminar el árbol completo de procesos hijos (`yt-dlp` y `ffmpeg`).

## 4. Convenciones C# / WPF / UI
- `Nullable=enable` e `ImplicitUsings=enable` en todos los proyectos.
- Interfaz completamente en **español**, minimalista, tema oscuro estilo Fluent/Windows 11 en **negro carbón y verde oscuro esmeralda** (`Themes/DarkEmeraldTheme.xaml`).
- No añadir funciones fuera del alcance acordado (sin navegador embebido, sin cuentas, sin listas de reproducción completas, sin conversores ajenos a MP3/MP4).

## 5. Portabilidad estricta del repositorio y seguridad
- **Prohibido** dejar rutas absolutas de usuario local o letras de unidad específicas de un PC en código, scripts, `.wsb`, `AGENTS.md`, `HANDOFF.md` o `.agents/`. Usar siempre rutas relativas, `$PSScriptRoot` o variables de entorno (`%USERPROFILE%`, `%LOCALAPPDATA%`).
- **Prohibido** versionar binarios descargados (`yt-dlp.exe`, `ffmpeg.exe`, `ffprobe.exe`, `deno.exe`, `src/VideoDw/EmbeddedBinaries/`), `dist/`, `bin/`, `obj/` o secretos/tokens (`.env`).
- **Siempre** versionar `.agents/`, `AGENTS.md`, `HANDOFF.md`, `scripts/`, `sandbox/`, `assets/icon_source.png` y `assets/app.ico`.

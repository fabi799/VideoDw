# Workflow: Retomar el proyecto en un PC nuevo

Sigue este checklist paso a paso al abrir o clonar `VideoDw` en otro equipo:

1. **Leer el estado actual:**
   - Abrir [`../../AGENTS.md`](../../AGENTS.md) y [`../../HANDOFF.md`](../../HANDOFF.md).
2. **Comprobar prerrequisitos locales:**
   ```powershell
   dotnet --list-sdks   # Requiere .NET 10 SDK (o >= 8 según TargetFramework)
   git --version
   $PSVersionTable.PSVersion
   ```
3. **Comprobar si faltan binarios embebidos (excluidos de Git):**
   - Verificar si existe `src\VideoDw\EmbeddedBinaries\binaries-manifest.json`.
   - Si falta, ejecutar:
     ```powershell
     powershell -ExecutionPolicy Bypass -File scripts\bootstrap_dev.ps1
     ```
4. **Comprobar que el icono y las pruebas unitarias están sanos:**
   ```powershell
   dotnet test VideoDw.sln -c Release
   ```
   - Si se modificó `assets\icon_source.png`, regenerar `assets\app.ico` con:
     ```powershell
     powershell -ExecutionPolicy Bypass -File scripts\generate_icon.ps1
     ```
5. **Compilar y verificar localmente (si vas a probar el binario final):**
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\build_release.ps1
   powershell -ExecutionPolicy Bypass -File scripts\qa_verify.ps1
   ```
6. **Confirmar sincronización con Git:**
   ```powershell
   git status
   git log -n 5 --oneline
   ```
7. Comenzar los cambios solicitados siguiendo [`.agents/rules/project_rules.md`](../rules/project_rules.md).

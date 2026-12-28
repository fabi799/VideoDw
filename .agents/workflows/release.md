# Workflow: Publicar una nueva release de VideoDw

1. **Incrementar versión:**
   - Actualizar `<Version>`, `<AssemblyVersion>` y `<FileVersion>` en `src\VideoDw.Core\VideoDw.Core.csproj` y `src\VideoDw\VideoDw.csproj`.
2. **Actualizar binarios embebidos (opcional pero recomendado en releases):**
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\bootstrap_dev.ps1 -Force
   ```
3. **Compilar ejecutable portable único y checksum:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\build_release.ps1
   ```
4. **Ejecutar QA completo:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\qa_verify.ps1
   ```
   (Y validar `sandbox\verify_videodw.wsb` en un host con Windows Sandbox habilitado.)
5. **Auditar portabilidad del repositorio:**
   - Verificar que no haya rutas absolutas locales ni secretos en archivos rastreados por Git.
6. **Actualizar `HANDOFF.md`:**
   - Registrar nueva versión, fecha, versiones exactas de `yt-dlp`/`ffmpeg`/`ffprobe`, tamaño y SHA-256 de `dist\VideoDw.exe`, resultados de pruebas y URL del release.
7. **Commit, tag y publicación en GitHub:**
   ```powershell
   git add -A
   git commit -m "chore(release): prepare vX.Y.Z"
   git tag -a vX.Y.Z -m "VideoDw vX.Y.Z"
   git push origin main --follow-tags
   gh release create vX.Y.Z dist\VideoDw.exe dist\SHA256SUMS.txt --title "VideoDw vX.Y.Z" --notes "Release portable de VideoDw vX.Y.Z (único archivo VideoDw.exe + SHA256SUMS.txt, sin instalador)."
   ```
8. **Verificación final del release:**
   ```powershell
   gh release view vX.Y.Z --json assets,url
   ```
   Confirmar que solo estén adjuntos `VideoDw.exe` y `SHA256SUMS.txt`.

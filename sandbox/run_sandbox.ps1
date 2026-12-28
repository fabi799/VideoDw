#Requires -Version 5.1
<#
.SYNOPSIS
    Genera dinamicamente un archivo .wsb temporal con rutas absolutas resueltas
    desde $PSScriptRoot (ignorado en Git) y lanza Windows Sandbox para verificar
    VideoDw.exe en un Windows limpio.
#>
[CmdletBinding()]
param(
    [switch]$GenerateOnly
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$sandboxDir = $PSScriptRoot
$repoRoot = Split-Path -Parent $sandboxDir
$distDir = Join-Path $repoRoot 'dist'
$exePath = Join-Path $distDir 'VideoDw.exe'
$checkScript = Join-Path $sandboxDir 'sandbox_check.ps1'
$generatedWsb = Join-Path $sandboxDir 'verify_videodw.generated.wsb'

if (-not (Test-Path -LiteralPath $exePath)) {
    throw "No se encontro $exePath. Compila primero con: powershell -ExecutionPolicy Bypass -File scripts\build_release.ps1"
}
if (-not (Test-Path -LiteralPath $checkScript)) {
    throw "No se encontro $checkScript."
}

$resolvedDist = (Resolve-Path -LiteralPath $distDir).Path
$resolvedSandbox = (Resolve-Path -LiteralPath $sandboxDir).Path

function ConvertTo-XmlEscaped([string]$Value) {
    return [System.Security.SecurityElement]::Escape($Value)
}

$wsbXml = @"
<Configuration>
  <VGpu>Enable</VGpu>
  <Networking>Enable</Networking>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>$(ConvertTo-XmlEscaped $resolvedDist)</HostFolder>
      <SandboxFolder>C:\Users\WDAGUtilityAccount\Desktop\VideoDwDist</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
    <MappedFolder>
      <HostFolder>$(ConvertTo-XmlEscaped $resolvedSandbox)</HostFolder>
      <SandboxFolder>C:\Users\WDAGUtilityAccount\Desktop\SandboxScripts</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <LogonCommand>
    <Command>powershell.exe -NoExit -ExecutionPolicy Bypass -File C:\Users\WDAGUtilityAccount\Desktop\SandboxScripts\sandbox_check.ps1</Command>
  </LogonCommand>
</Configuration>
"@

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($generatedWsb, $wsbXml, $utf8NoBom)

# Validar XML generado y que contiene rutas absolutas validas
$doc = [xml](Get-Content -LiteralPath $generatedWsb -Raw)
foreach ($folder in $doc.Configuration.MappedFolders.MappedFolder) {
    if (-not [System.IO.Path]::IsPathRooted($folder.HostFolder)) {
        throw "Ruta no absoluta detectada en HostFolder: $($folder.HostFolder)"
    }
}

Write-Host "[OK] Archivo .wsb temporal generado y validado: $generatedWsb" -ForegroundColor Green

if ($GenerateOnly) {
    exit 0
}

$wsbExe = Get-Command WindowsSandbox.exe -ErrorAction SilentlyContinue
if (-not $wsbExe) {
    $sysPath = Join-Path $env:SystemRoot 'System32\WindowsSandbox.exe'
    if (Test-Path -LiteralPath $sysPath) {
        $wsbExe = Get-Item -LiteralPath $sysPath
    }
}

if (-not $wsbExe) {
    Write-Host ''
    Write-Host 'Windows Sandbox no esta habilitado en este equipo.' -ForegroundColor Yellow
    Write-Host 'En Windows 10/11 Pro o Enterprise puedes activarlo desde "Activar o desactivar las caracteristicas de Windows" -> "Espacio aislado de Windows" y volver a ejecutar este script.'
    Write-Host "El archivo .wsb temporal quedo listo en: $generatedWsb"
    exit 0
}

Write-Host 'Lanzando Windows Sandbox...' -ForegroundColor Cyan
Start-Process -FilePath $wsbExe.FullName -ArgumentList "`"$generatedWsb`""

# AIEasyPLM SwAddin Unregister Script
# Removes COM registration for the plugin DLL
#
# Usage:
#   .\Unregister.ps1                          # Unregister Release DLL (default)
#   .\Unregister.ps1 -Configuration Debug     # Unregister Debug DLL

param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
)

$dllPath = Join-Path $PSScriptRoot "..\bin\$Configuration\net48\win-x64\AieasyPlm.SwAddin.dll"
$regAsm = Join-Path $env:windir "Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"

if (Test-Path $dllPath) {
    & $regAsm /u $dllPath
    Write-Host "[$Configuration] Plugin unregistered" -ForegroundColor Green
} else {
    Write-Host "[$Configuration] DLL not found: $dllPath" -ForegroundColor Red
    Write-Host "If already unregistered, this is normal." -ForegroundColor Yellow
}

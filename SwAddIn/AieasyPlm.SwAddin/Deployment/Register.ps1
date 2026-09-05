# AIEasyPLM SwAddIn Register/Unregister Script
# Run as Administrator in PowerShell
#
# Usage:
#   .\Register.ps1                          # Register Release DLL (default)
#   .\Register.ps1 -Configuration Debug     # Register Debug DLL
#   .\Register.ps1 -Unregister              # Unregister Release DLL
#   .\Register.ps1 -Unregister -Configuration Debug

param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [switch]$Unregister
)

$dllPath = Join-Path $PSScriptRoot "..\bin\$Configuration\net48\win-x64\AieasyPlm.SwAddin.dll"
$regAsm = Join-Path $env:windir "Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"

if (-not (Test-Path $dllPath)) {
    Write-Host "[ERROR] DLL not found: $dllPath" -ForegroundColor Red
    Write-Host "Please build the project first ($Configuration | x64) in Visual Studio" -ForegroundColor Yellow
    exit 1
}

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  AIEasyPLM SolidWorks Plugin" -ForegroundColor Cyan
Write-Host "  Configuration: $Configuration" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

if ($Unregister) {
    Write-Host "[INFO] Unregistering plugin ($Configuration)..." -ForegroundColor Yellow
    & $regAsm /u $dllPath
    Write-Host "[OK] Plugin unregistered" -ForegroundColor Green

    # Clean SolidWorks command tab cache from registry
    Write-Host "[INFO] Cleaning SW command cache..." -ForegroundColor Yellow
    $swVersions = @("SOLIDWORKS 2022", "SOLIDWORKS 2023", "SOLIDWORKS 2024", "SOLIDWORKS 2025", "SOLIDWORKS 2026")
    foreach ($ver in $swVersions) {
        $regPath = "HKCU:\Software\SolidWorks\$ver\CommandManager\CommandTabs"
        if (Test-Path $regPath) {
            Get-ChildItem $regPath | Where-Object { $_.Name -like "*AIEasyPLM*" } | ForEach-Object {
                Remove-Item $_.PSPath -Recurse -Force
                Write-Host "  Removed: $($_.Name)" -ForegroundColor Gray
            }
        }
    }
    Write-Host "[OK] Registry cache cleaned" -ForegroundColor Green
    Write-Host "Please restart SolidWorks for changes to take effect." -ForegroundColor Yellow
} else {
    Write-Host "[INFO] Registering plugin ($Configuration)..." -ForegroundColor Yellow
    & $regAsm /codebase $dllPath
    Write-Host "[OK] Plugin registered. Restart SolidWorks." -ForegroundColor Green
}

$configPath = Join-Path $PSScriptRoot "..\Config\appsettings.json"
Write-Host "Config: $configPath" -ForegroundColor Gray
Write-Host "DLL: $dllPath" -ForegroundColor Gray

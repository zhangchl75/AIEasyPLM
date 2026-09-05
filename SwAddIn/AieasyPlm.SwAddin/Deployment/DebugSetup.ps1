# AIEasyPLM SwAddin — 一键调试环境设置
# ======================================================
# Run as Administrator in PowerShell (REQUIRED for COM registration)
#
# 此脚本执行:
#   1. 检查 SOLIDWORKS 是否关闭
#   2. 清理旧注册表缓存
#   3. 卸载旧 COM 注册 (Debug + Release)
#   4. 构建指定配置
#   5. 注册 DLL
#   6. (可选) 启动 SOLIDWORKS
#
# Usage:
#   .\DebugSetup.ps1                          # Debug build + register
#   .\DebugSetup.ps1 -Configuration Release   # Release build + register
#   .\DebugSetup.ps1 -Launch                  # Build + register + launch SW
#   .\DebugSetup.ps1 -SkipBuild               # Skip build, only clean + register

param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [switch]$Launch,
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectDir = Resolve-Path "$scriptDir\.."
$slnPath = Join-Path $projectDir "AieasyPlm.SwAddin.slnx"
$targetDll = Join-Path $projectDir "bin\$Configuration\net48\win-x64\AieasyPlm.SwAddin.dll"
$otherConfig = if ($Configuration -eq "Debug") { "Release" } else { "Debug" }
$otherDll = Join-Path $projectDir "bin\$otherConfig\net48\win-x64\AieasyPlm.SwAddin.dll"
$regAsm = Join-Path $env:windir "Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"
$swExe = "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\SLDWORKS.exe"

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  AIEasyPLM SwAddIn — $Configuration Setup" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan

# 1. Check if SOLIDWORKS is running
Write-Host "[1/5] Checking SOLIDWORKS status..." -ForegroundColor Yellow
$swProcess = Get-Process "SLDWORKS" -ErrorAction SilentlyContinue
if ($swProcess) {
    Write-Host "[WARN] SOLIDWORKS is running! Please close it first." -ForegroundColor Red
    Write-Host "Run: taskkill /IM SLDWORKS.exe /F" -ForegroundColor Gray
    exit 1
}
Write-Host "  SOLIDWORKS is not running. OK." -ForegroundColor Green

# 2. Clean old registrations
Write-Host "[2/5] Cleaning old COM registrations & cache..." -ForegroundColor Yellow

foreach ($dll in @($targetDll, $otherDll)) {
    if (Test-Path $dll) {
        Write-Host "  Unregistering: $dll" -ForegroundColor Gray
        & $regAsm /u $dll 2>&1 | Out-Null
    }
}

# Clean SW cache
& "$scriptDir\CleanSwCache.ps1"
Write-Host "  Registry cache cleaned." -ForegroundColor Green

# 3. Build (unless skipped)
if (-not $SkipBuild) {
    Write-Host "[3/5] Building $Configuration configuration..." -ForegroundColor Yellow
    $buildResult = dotnet build $slnPath -c $Configuration 2>&1
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[ERROR] Build failed:" -ForegroundColor Red
        Write-Host $buildResult
        exit 1
    }
    Write-Host "  Build succeeded." -ForegroundColor Green
} else {
    Write-Host "[3/5] Skipping build (--SkipBuild)" -ForegroundColor Gray
}

# 4. Register DLL
Write-Host "[4/5] Registering $Configuration DLL..." -ForegroundColor Yellow
if (-not (Test-Path $targetDll)) {
    Write-Host "[ERROR] DLL not found: $targetDll" -ForegroundColor Red
    Write-Host "Build the project first or remove -SkipBuild flag." -ForegroundColor Yellow
    exit 1
}
$regOutput = & $regAsm /codebase $targetDll 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Host "[ERROR] RegAsm failed. Are you running as Administrator?" -ForegroundColor Red
    Write-Host $regOutput
    exit 1
}
Write-Host "  COM registration successful." -ForegroundColor Green

# 5. Done
Write-Host "[5/5] Done!" -ForegroundColor Yellow
Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  $Configuration environment is ready!" -ForegroundColor Green
Write-Host "  DLL: $targetDll" -ForegroundColor Gray
Write-Host "========================================" -ForegroundColor Cyan

if ($Launch) {
    Write-Host "Launching SOLIDWORKS..." -ForegroundColor Yellow
    Start-Process $swExe
} else {
    Write-Host ""
    Write-Host "Launch SOLIDWORKS now? (Y/n): " -ForegroundColor Yellow -NoNewline
    $response = Read-Host
    if ($response -ne 'n' -and $response -ne 'N') {
        Start-Process $swExe
    }
}

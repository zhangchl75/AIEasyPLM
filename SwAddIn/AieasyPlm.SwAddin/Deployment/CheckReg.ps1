# Check xCAD/SW registration
$guid = "A1B2C3D4-E5F6-7890-ABCD-EF1234567890"

Write-Host "=== SW AddIn Registry Check ==="

$swVersions = @("SOLIDWORKS 2022", "SOLIDWORKS 2023", "SOLIDWORKS 2024", "SOLIDWORKS 2025", "SOLIDWORKS 2026")
foreach ($ver in $swVersions) {
    $addinPath = "HKCU:\Software\SolidWorks\$ver\AddIns\{$guid}"
    if (Test-Path $addinPath) {
        Write-Host "Found: $addinPath"
        $props = Get-ItemProperty $addinPath
        $props.PSObject.Properties | ForEach-Object { Write-Host "  $($_.Name) = $($_.Value)" }
    }
}

# Also check HKLM
Write-Host "`n=== HKLM AddIns ==="
$hkmlPath = "HKLM:\Software\SolidWorks\Addins"
if (Test-Path $hkmlPath) {
    Get-ChildItem $hkmlPath | Where-Object { $_.PSChildName -like "*AIEasyPLM*" -or $_.PSChildName -like "*AieasyPlm*" -or $_.PSChildName -like "*$guid*" } | ForEach-Object {
        Write-Host "Found: $($_.PSPath)"
        $props = Get-ItemProperty $_.PSPath
        $props.PSObject.Properties | ForEach-Object { Write-Host "  $($_.Name) = $($_.Value)" }
    }
}

# Check xCAD registration
Write-Host "`n=== Xarial Registration ==="
$xcadPath = "HKCU:\Software\Xarial"
if (Test-Path $xcadPath) {
    Get-ChildItem $xcadPath -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -like "*AIEasyPLM*" -or $_.PSChildName -like "*AieasyPlm*" } | ForEach-Object {
        Write-Host "Found: $($_.PSPath)"
    }
}

Write-Host "`n=== Log Files ==="
$logDir = "$env:LOCALAPPDATA\AIEasyPLM\SwAddin\Logs"
if (Test-Path $logDir) {
    Get-ChildItem $logDir -Name | Sort-Object -Descending | Select-Object -First 5 | ForEach-Object { Write-Host "  $_" }
    $latest = Get-ChildItem $logDir | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($latest) {
        Write-Host "`n=== Latest Log (last 30 lines): $($latest.Name) ==="
        Get-Content $latest.FullName -Tail 30
    }
} else {
    Write-Host "Log directory not found: $logDir"
}

Write-Host "`n=== Done ==="

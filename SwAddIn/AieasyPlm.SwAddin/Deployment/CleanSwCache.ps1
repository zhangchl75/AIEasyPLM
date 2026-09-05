# Clean ALL SolidWorks AIEasyPLM registry entries
# Run as Administrator, with SolidWorks CLOSED
Write-Host "=== AIEasyPLM SW Registry Cleanup ===" -ForegroundColor Cyan
Write-Host "Make sure SolidWorks is CLOSED before running this." -ForegroundColor Yellow

$swVersions = @("2022", "2023", "2024", "2025", "2026")
$guid = "A1B2C3D4-E5F6-7890-ABCD-EF1234567890"
$oldUserIds = @("1", "9274", "9275", "24173", "24174")
$cleaned = 0

foreach ($ver in $swVersions) {
    $basePath = "HKCU:\Software\SolidWorks\SOLIDWORKS $ver"
    if (-not (Test-Path $basePath)) { continue }

    # 1. Add-in registration
    $addinPath = "$basePath\AddIns\{$guid}"
    if (Test-Path $addinPath) {
        Remove-Item $addinPath -Recurse -Force
        Write-Host "  Removed: AddIns\{$guid}" -ForegroundColor Gray
        $cleaned++
    }

    # 2. Applications entries
    $appPath = "$basePath\Applications\{$guid}"
    if (Test-Path $appPath) {
        Remove-Item $appPath -Recurse -Force
        Write-Host "  Removed: Applications\{$guid}" -ForegroundColor Gray
        $cleaned++
    }

    # 3. CommandManager tabs and groups
    $cmdPath = "$basePath\CommandManager"
    if (Test-Path $cmdPath) {
        Get-ChildItem $cmdPath -Recurse | Where-Object {
            $_.PSPath -like "*AIEasyPLM*" -or $_.PSPath -like "*AieasyPlm*" -or
            $_.PSPath -like "*ROW1*" -or $_.PSPath -like "*ROW2*"
        } | ForEach-Object {
            Remove-Item $_.PSPath -Recurse -Force -ErrorAction SilentlyContinue
            Write-Host "  Removed: $($_.PSPath)" -ForegroundColor Gray
            $cleaned++
        }
        # Also clean by old user IDs
        foreach ($uid in $oldUserIds) {
            Get-ChildItem $cmdPath -Recurse | Where-Object { $_.PSPath -like "*$uid*" } | ForEach-Object {
                Remove-Item $_.PSPath -Recurse -Force -ErrorAction SilentlyContinue
                Write-Host "  Removed (uid=$uid): $($_.PSPath)" -ForegroundColor Gray
                $cleaned++
            }
        }

        # Clean AIEasyPLM CommandManager tab boxes (Tab* keys whose RefName = AIEasyPLM),
        # e.g. stale 割槽 group box left from an older build
        foreach ($ctx in @("PartContext", "AssyContext", "DrwContext", "EditPartContext", "LAVContext")) {
            $ctxPath = "$cmdPath\$ctx"
            if (-not (Test-Path $ctxPath)) { continue }
            Get-ChildItem $ctxPath | Where-Object { $_.PSChildName -like "Tab*" } | ForEach-Object {
                $ref = (Get-ItemProperty -Path $_.PSPath -Name "RefName" -ErrorAction SilentlyContinue).RefName
                if ($ref -and $ref -like "*AIEasyPLM*") {
                    Remove-Item $_.PSPath -Recurse -Force -ErrorAction SilentlyContinue
                    Write-Host "  Removed (tab RefName=$ref): $($_.PSChildName) in $ctx" -ForegroundColor Gray
                    $cleaned++
                }
            }
        }
    }

    # 4. General addin listing
    $genPath = "$basePath\General"
    if (Test-Path $genPath) {
        Get-ChildItem $genPath | Where-Object {
            $_.PSPath -like "*AIEasyPLM*" -or $_.PSPath -like "*AieasyPlm*"
        } | ForEach-Object {
            Remove-Item $_.PSPath -Recurse -Force -ErrorAction SilentlyContinue
            Write-Host "  Removed: $($_.PSPath)" -ForegroundColor Gray
            $cleaned++
        }
    }
}

# 5. HKLM Addins
$hkmlPath = "HKLM:\Software\SolidWorks\Addins"
if (Test-Path $hkmlPath) {
    Get-ChildItem $hkmlPath | Where-Object {
        $_.PSPath -like "*AIEasyPLM*" -or $_.PSPath -like "*AieasyPlm*" -or $_.PSPath -like "*$guid*"
    } | ForEach-Object {
        Remove-Item $_.PSPath -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host "  Removed: $($_.PSPath)" -ForegroundColor Gray
        $cleaned++
    }
}

# 6. xCAD specific
$xcadPath = "HKCU:\Software\Xarial"
if (Test-Path $xcadPath) {
    Get-ChildItem $xcadPath -Recurse | Where-Object {
        $_.PSPath -like "*AIEasyPLM*" -or $_.PSPath -like "*AieasyPlm*"
    } | ForEach-Object {
        Remove-Item $_.PSPath -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host "  Removed: $($_.PSPath)" -ForegroundColor Gray
        $cleaned++
    }
}

# 7. CLSID entries
$clsidPath = "HKCU:\Software\Classes\CLSID\{$guid}"
if (Test-Path $clsidPath) {
    Remove-Item $clsidPath -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "  Removed: CLSID\{$guid}" -ForegroundColor Gray
    $cleaned++
}

Write-Host ""
if ($cleaned -gt 0) {
    Write-Host "Cleaned $cleaned registry entries." -ForegroundColor Green
} else {
    Write-Host "No AIEasyPLM entries found. Registry is clean." -ForegroundColor Green
}
Write-Host "Now run: .\Register.ps1 to re-register, then start SolidWorks." -ForegroundColor Cyan

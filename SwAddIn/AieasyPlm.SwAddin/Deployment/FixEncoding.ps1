$files = @(
    'F:\Code\AIEasyPlm\SwAddIn\AieasyPlm.SwAddin\Deployment\DebugSetup.ps1',
    'F:\Code\AIEasyPlm\SwAddIn\AieasyPlm.SwAddin\Deployment\Register.ps1',
    'F:\Code\AIEasyPlm\SwAddIn\AieasyPlm.SwAddin\Deployment\Unregister.ps1',
    'F:\Code\AIEasyPlm\SwAddIn\AieasyPlm.SwAddin\Deployment\CleanSwCache.ps1'
)
foreach ($f in $files) {
    $content = [System.IO.File]::ReadAllText($f)
    $utf8Bom = New-Object System.Text.UTF8Encoding $true
    [System.IO.File]::WriteAllText($f, $content, $utf8Bom)
    Write-Host "Fixed: $f"
}
Write-Host "Done. All scripts now UTF-8 with BOM."

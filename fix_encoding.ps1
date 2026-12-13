$f = 'C:\Users\Wanta\Desktop\MCCheatChecker\TamperGuard.cs'
$bytes = [System.IO.File]::ReadAllBytes($f)
if ($bytes[0] -eq 0xEF) {
    Write-Host 'BOM detected'
} else {
    Write-Host 'No BOM'
}
$content = Get-Content $f -Raw
$utf8Bom = New-Object System.Text.UTF8Encoding($true)
[System.IO.File]::WriteAllText($f, $content, $utf8Bom)
Write-Host 'Fixed successfully'
param([string]$targetFile)
if (-not $targetFile) {
    $targetFile = "C:\Users\Wanta\Desktop\MCCheatChecker\MCCheatChecker\WindowsEventLogAntiTamperEngine.cs"
}
$raw = [System.IO.File]::ReadAllBytes($targetFile)
if ($raw.Length -ge 3 -and $raw[0] -eq 0xEF -and $raw[1] -eq 0xBB -and $raw[2] -eq 0xBF) {
    Write-Host "Already has BOM"
} else {
    $newBytes = New-Object byte[] ($raw.Length + 3)
    $newBytes[0] = 0xEF
    $newBytes[1] = 0xBB
    $newBytes[2] = 0xBF
    [System.Buffer]::BlockCopy($raw, 0, $newBytes, 3, $raw.Length)
    [System.IO.File]::WriteAllBytes($targetFile, $newBytes)
    Write-Host "BOM added successfully"
}

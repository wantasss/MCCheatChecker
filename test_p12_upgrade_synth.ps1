$ErrorActionPreference = "Stop"
$exePath = "C:\Users\Wanta\Desktop\MCCheatChecker\MCCheatChecker\bin\MCCheatChecker.exe"
$asm = [System.Reflection.Assembly]::LoadFrom($exePath)
$detectorType = $asm.GetType("MCCheatChecker.CheatDetector", $true)
$deepType = $asm.GetType("MCCheatChecker.DeepSystemDlcAndHealthIndicatorEngine", $true)
$hlType = $asm.GetType("MCCheatChecker.HighLevelLuytenHxdEngine", $true)

# 1. Confirm the 1 detected item in RunFullScan is host Event ID 5001 (not SystemDLC/Health/Mods/MultiAccount)
$report = $detectorType.GetMethod("RunFullScan").Invoke($null, @("Player", [System.Threading.CancellationToken]::None))
$detected = @($report.Results | Where-Object { $_.Detected })
foreach ($d in $detected) {
    Write-Host ("FULLSCAN DETECTED: Name='{0}' | Category='{1}' | Severity={2} | Details='{3}'" -f $d.Name, $d.Category, $d.Severity, $d.Details)
}

# 2. Synthetic positive/negative checks on spoofed sodium.jar + embedded DLL + SafeMode negative
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$tempRoot = Join-Path $env:TEMP ("mc_p12_upg_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
try {
    $spoofJar = [string](Join-Path $tempRoot "sodium-fabric-mc1.20.4-0.5.8.jar")
    $zip = [System.IO.Compression.ZipFile]::Open($spoofJar, [System.IO.Compression.ZipArchiveMode]::Create)
    $e1 = $zip.CreateEntry("fabric.mod.json")
    $sw1 = New-Object System.IO.StreamWriter($e1.Open(), [System.Text.Encoding]::UTF8)
    $sw1.Write('{"id":"sodium","name":"Sodium","version":"0.5.8"}')
    $sw1.Dispose()
    $e2 = $zip.CreateEntry("natives/cheat_payload.dll")
    $sw2 = New-Object System.IO.StreamWriter($e2.Open(), [System.Text.Encoding]::UTF8)
    $sw2.Write("MZ fake dll")
    $sw2.Dispose()
    $e3 = $zip.CreateEntry("fun/systemdlc/Loader.class")
    $sw3 = New-Object System.IO.StreamWriter($e3.Open(), [System.Text.Encoding]::UTF8)
    $sw3.Write("systemdlc.com SafeMod delroot")
    $sw3.Dispose()
    $zip.Dispose()

    $inspectMod = $hlType.GetMethod("InspectModJar", [type[]]@([string]))
    $res = $inspectMod.Invoke($null, [object[]]@($spoofJar))
    if (-not $res -or -not $res.IsViolation) { throw "Spoofed sodium.jar with embedded DLL + systemdlc.com failed to trigger" }
    Write-Host ("PASS: Spoofed sodium.jar flagged -> {0}" -f $res.MatchedSignatures)
} finally {
    if (Test-Path $tempRoot) { Remove-Item $tempRoot -Recurse -Force -ErrorAction SilentlyContinue }
}

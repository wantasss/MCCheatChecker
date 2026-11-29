$ErrorActionPreference = "Stop"
$exePath = "C:\Users\Wanta\Desktop\MCCheatChecker\MCCheatChecker\bin\MCCheatChecker.exe"
$asm = [System.Reflection.Assembly]::LoadFrom($exePath)
$audioType = $asm.GetType("MCCheatChecker.AudioAutoclickerAndSoundForensicsEngine", $true)
$flags = [System.Reflection.BindingFlags]"Public,NonPublic,Static"
$auditZip = $audioType.GetMethod("AuditZipResourcepack", $flags)
if (-not $auditZip) { throw "AuditZipResourcepack method not found" }

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$tempRpDir = Join-Path $env:TEMP ("mc_rp_audio_test_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tempRpDir -Force | Out-Null
try {
    $zipPath = [string](Join-Path $tempRpDir "fake_sound_pack.zip")
    $zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
    $e1 = $zip.CreateEntry("assets/minecraft/sounds/click.ogg")
    $s1 = $e1.Open()
    $mzBytes = [byte[]]@(0x4D, 0x5A, 0x90, 0x00, 0x50, 0x45, 0x00, 0x00)
    $s1.Write($mzBytes, 0, $mzBytes.Length)
    $s1.Dispose()

    $e2 = $zip.CreateEntry("assets/minecraft/sounds/hit_valid.ogg")
    $s2 = $e2.Open()
    $oggBytes = [byte[]]@(0x4F, 0x67, 0x67, 0x53, 0x00, 0x02, 0x00, 0x00)
    $s2.Write($oggBytes, 0, $oggBytes.Length)
    $s2.Dispose()

    $e3 = $zip.CreateEntry("assets/minecraft/sounds/clicker.json")
    $sw3 = New-Object System.IO.StreamWriter($e3.Open(), [System.Text.Encoding]::UTF8)
    $sw3.Write('{"cps":18}')
    $sw3.Dispose()
    $zip.Dispose()

    $fakeRes = [Activator]::CreateInstance($asm.GetType("MCCheatChecker.AudioAutoclickerScanResult", $true))
    $fakeRes.Anomalies = New-Object 'System.Collections.Generic.List[MCCheatChecker.AudioAnomalyItem]'
    $fakeRes.ResourcepackAudits = New-Object 'System.Collections.Generic.List[MCCheatChecker.AudioResourcepackAuditItem]'
    $auditZip.Invoke($null, [object[]]@($fakeRes, [string]"fake_sound_pack.zip", $zipPath, [int]50))
    Write-Host ("PASS: Synthetic RP zip audit -> Anomalies={0}, SoundAudits={1}" -f $fakeRes.Anomalies.Count, $fakeRes.ResourcepackAudits.Count)
    if ($fakeRes.Anomalies.Count -lt 2) { throw "Expected >=2 anomalies (MZ .ogg + clicker.json), got $($fakeRes.Anomalies.Count)" }
} finally {
    if (Test-Path $tempRpDir) { Remove-Item $tempRpDir -Recurse -Force -ErrorAction SilentlyContinue }
}

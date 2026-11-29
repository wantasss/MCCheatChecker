$ErrorActionPreference = "Stop"

# 0. UTF-8 BOM check
$csFiles = Get-ChildItem -Path "C:\Users\Wanta\Desktop\MCCheatChecker\MCCheatChecker" -Filter "*.cs" -Recurse
$missingBom = @()
foreach ($f in $csFiles) {
    $b = [System.IO.File]::ReadAllBytes($f.FullName)
    if ($b.Length -lt 3 -or $b[0] -ne 0xEF -or $b[1] -ne 0xBB -or $b[2] -ne 0xBF) {
        $missingBom += $f.Name
    }
}
Write-Host ("UTF-8 BOM: {0}/{1} files (Missing: {2})" -f ($csFiles.Count - $missingBom.Count), $csFiles.Count, $missingBom.Count)
if ($missingBom.Count -gt 0) { throw "Missing UTF-8 BOM on: $($missingBom -join ', ')" }

$exePath = "C:\Users\Wanta\Desktop\MCCheatChecker\MCCheatChecker\bin\MCCheatChecker.exe"
$asm = [System.Reflection.Assembly]::LoadFrom($exePath)

$audioType = $asm.GetType("MCCheatChecker.AudioAutoclickerAndSoundForensicsEngine", $true)
$formType = $asm.GetType("MCCheatChecker.AudioAutoclickerAndSoundForensicsViewerForm", $true)
$manualType = $asm.GetType("MCCheatChecker.ManualChecks", $true)
$hubType = $asm.GetType("MCCheatChecker.ForensicHubForm", $true)
$checklistType = $asm.GetType("MCCheatChecker.ModeratorChecklistForm", $true)
$detectorType = $asm.GetType("MCCheatChecker.CheatDetector", $true)

Write-Host "PASS: Feature 44 types loaded"

# 1. Constructors & UI instantiation
$c0 = $formType.GetConstructor([Type]::EmptyTypes)
$c1 = $formType.GetConstructor([type[]]@([string]))
if (-not $c0 -or -not $c1) { throw "Missing constructors on AudioAutoclickerAndSoundForensicsViewerForm" }
$form = [Activator]::CreateInstance($formType)
Write-Host "PASS: Tool 93 Form instantiated, Title: '$($form.Text)'"
$form.Dispose()

$hub = [Activator]::CreateInstance($hubType, @("Player", ""))
Write-Host "PASS: ForensicHubForm instantiated"
$hub.Dispose()

$checklist = [Activator]::CreateInstance($checklistType, @("Player", "", $null, $null, $null, $null))
Write-Host "PASS: ModeratorChecklistForm instantiated"
$checklist.Dispose()

# 2. Live AudioAutoclickerAndSoundForensicsEngine.RunScan(true) & RunDetectorChecks()
$scanRes = $audioType.GetMethod("RunScan", [type[]]@([bool])).Invoke($null, @($true))
Write-Host ("PASS: AudioAutoclickerAndSoundForensicsEngine.RunScan(true) -> Packs={0}, SoundFiles={1}, Viol={2}, HasViolation={3}, DurationMs={4}" -f $scanRes.TotalPacksScanned, $scanRes.TotalSoundFilesAudited, $scanRes.ViolationCount, $scanRes.HasViolation, $scanRes.ScanDurationMs)
if ($scanRes.ViolationCount -ne 0 -or $scanRes.HasViolation) { throw "Expected 0 violations on clean PC" }

$audioChecks = @($audioType.GetMethod("RunDetectorChecks", [Type]::EmptyTypes).Invoke($null, $null))
if ($audioChecks.Count -eq 0 -or $audioChecks[0].Detected) { throw "RunDetectorChecks unexpectedly detected on clean PC" }
$manualRes = $manualType.GetMethod("RunAudioAutoclickerAndSoundForensicsCheck", [Type]::EmptyTypes).Invoke($null, $null)
if ($manualRes.Detected) { throw "ManualChecks.RunAudioAutoclickerAndSoundForensicsCheck unexpectedly detected on clean PC" }
Write-Host "PASS: Live RunDetectorChecks & ManualCheck -> Detected=False"

# 3. Synthetic fake audio / resourcepack payload test
$flags = [System.Reflection.BindingFlags]"Public,NonPublic,Static"
$methods = ($audioType.GetMethods($flags) | ForEach-Object { $_.Name }) -join ", "
Write-Host ("Engine methods: " + $methods)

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

    $inspectZip = $audioType.GetMethod("InspectResourcepackZip", $flags)
    if ($inspectZip) {
        $fakeRes = [Activator]::CreateInstance($asm.GetType("MCCheatChecker.AudioAutoclickerScanResult", $true))
        $fakeRes.Anomalies = New-Object 'System.Collections.Generic.List[MCCheatChecker.AudioAnomalyItem]'
        $fakeRes.ResourcepackAudits = New-Object 'System.Collections.Generic.List[MCCheatChecker.AudioResourcepackAuditItem]'
        $inspectZip.Invoke($null, [object[]]@($zipPath, $fakeRes))
        Write-Host ("PASS: Synthetic RP zip audit -> Anomalies={0}, SoundAudits={1}" -f $fakeRes.Anomalies.Count, $fakeRes.ResourcepackAudits.Count)
        if ($fakeRes.Anomalies.Count -lt 2) { throw "Expected >=2 anomalies (MZ .ogg + clicker.json), got $($fakeRes.Anomalies.Count)" }
    } else {
        Write-Host "INFO: InspectResourcepackZip not found; skipping direct zip helper call"
    }
} finally {
    if (Test-Path $tempRpDir) { Remove-Item $tempRpDir -Recurse -Force -ErrorAction SilentlyContinue }
}

# 4. Full clean-PC CheatDetector.RunFullScan
$runFullMethod = $detectorType.GetMethod("RunFullScan")
$swFull = [System.Diagnostics.Stopwatch]::StartNew()
$report = $runFullMethod.Invoke($null, @("Player", [System.Threading.CancellationToken]::None))
$swFull.Stop()

$results = $report.Results
$detected = @($results | Where-Object { $_.Detected })
Write-Host ("PASS: FullScan -> TotalResults={0}, TotalDetected={1}, ElapsedMs={2}" -f $results.Count, $detected.Count, $swFull.ElapsedMilliseconds)
if ($detected.Count -gt 0) {
    foreach ($d in $detected) {
        Write-Host ("  DETECTED: [{0}] {1} ({2})" -f $d.Severity, $d.Name, $d.Category)
    }
    throw "Expected 0 detected on clean PC, got $($detected.Count)"
}

Write-Host "=== FEATURE 44 VERIFICATION: PASSED ==="

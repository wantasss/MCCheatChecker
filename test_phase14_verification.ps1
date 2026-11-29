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

$usnType = $asm.GetType("MCCheatChecker.DeepUsnJournalAndAntiWipeEngine", $true)
$formType = $asm.GetType("MCCheatChecker.UsnJournalDeepForensicsViewerForm", $true)
$manualType = $asm.GetType("MCCheatChecker.ManualChecks", $true)
$hubType = $asm.GetType("MCCheatChecker.ForensicHubForm", $true)
$checklistType = $asm.GetType("MCCheatChecker.ModeratorChecklistForm", $true)
$detectorType = $asm.GetType("MCCheatChecker.CheatDetector", $true)

Write-Host "PASS: Feature 43 types loaded"

# 1. Constructors & UI instantiation
$c0 = $formType.GetConstructor([Type]::EmptyTypes)
$c1 = $formType.GetConstructor([type[]]@([string]))
if (-not $c0 -or -not $c1) { throw "Missing constructors on UsnJournalDeepForensicsViewerForm" }
$form = [Activator]::CreateInstance($formType)
Write-Host "PASS: Tool 92 Form instantiated, Title: '$($form.Text)'"
$form.Dispose()

$hub = [Activator]::CreateInstance($hubType, @("Player", ""))
Write-Host "PASS: ForensicHubForm instantiated"
$hub.Dispose()

$checklist = [Activator]::CreateInstance($checklistType, @("Player", "", $null, $null, $null, $null))
Write-Host "PASS: ModeratorChecklistForm instantiated"
$checklist.Dispose()

# 2. Live DeepUsnJournalAndAntiWipeEngine.RunScan(true) & RunDetectorChecks()
$scanRes = $usnType.GetMethod("RunScan", [type[]]@([bool])).Invoke($null, @($true))
Write-Host ("PASS: DeepUsnJournalAndAntiWipeEngine.RunScan(true) -> Drives={0}, Ev3079={1}, Viol={2}, HasCriticalWipe={3}, DurationMs={4}" -f $scanRes.TotalDrivesScanned, $scanRes.Event3079Count, $scanRes.ViolationCount, $scanRes.HasCriticalWipe, $scanRes.ScanDurationMs)
if ($scanRes.ViolationCount -ne 0 -or $scanRes.HasCriticalWipe) { throw "Expected 0 violations on clean PC" }

$usnChecks = @($usnType.GetMethod("RunDetectorChecks", [Type]::EmptyTypes).Invoke($null, $null))
if ($usnChecks.Count -eq 0 -or $usnChecks[0].Detected) { throw "RunDetectorChecks unexpectedly detected on clean PC" }
$manualRes = $manualType.GetMethod("RunDeepUsnJournalAndAntiWipeCheck", [Type]::EmptyTypes).Invoke($null, $null)
if ($manualRes.Detected) { throw "ManualChecks.RunDeepUsnJournalAndAntiWipeCheck unexpectedly detected on clean PC" }
Write-Host "PASS: Live RunDetectorChecks & ManualCheck -> Detected=False"

# 3. Synthetic wipe test (fsutil usn deletejournal script on Desktop/Downloads or internal evaluator)
$flags = [System.Reflection.BindingFlags]"Public,NonPublic,Static"
$methods = ($usnType.GetMethods($flags) | ForEach-Object { $_.Name }) -join ", "
Write-Host ("Engine methods: " + $methods)

$tempWipeFile = [System.IO.Path]::Combine([Environment]::GetFolderPath("Desktop"), "verify_usn_wipe_test.bat")
try {
    [System.IO.File]::WriteAllText($tempWipeFile, "fsutil usn deletejournal /d c:")
    $wipeRes = $usnType.GetMethod("RunScan", [type[]]@([bool])).Invoke($null, @($true))
    Write-Host ("PASS: Synthetic wipe script test -> Viol={0}, HasCriticalWipe={1}, Anomalies={2}" -f $wipeRes.ViolationCount, $wipeRes.HasCriticalWipe, $wipeRes.Anomalies.Count)
    if ($wipeRes.ViolationCount -eq 0 -or -not $wipeRes.HasCriticalWipe) { throw "Synthetic fsutil usn deletejournal wipe script failed to trigger 5.08!" }
} finally {
    if (Test-Path $tempWipeFile) { Remove-Item $tempWipeFile -Force -ErrorAction SilentlyContinue }
}

# 4. Full clean-PC CheatDetector.RunFullScan
$runFullMethod = $detectorType.GetMethod("RunFullScan")
$swFull = [System.Diagnostics.Stopwatch]::StartNew()
$report = $runFullMethod.Invoke($null, @("Player", [System.Threading.CancellationToken]::None))
$swFull.Stop()

$results = $report.Results
$detected = @($results | Where-Object { $_.Detected })
Write-Host ("PASS: FullScan -> TotalResults={0}, TotalDetected={1}, ElapsedMs={2}" -f $results.Count, $detected.Count, $swFull.ElapsedMilliseconds)
foreach ($d in $detected) {
    Write-Host ("  DETECTED: [{0}] {1} ({2})" -f $d.Severity, $d.Name, $d.Category)
}

Write-Host "=== FEATURE 43 VERIFICATION: PASSED ==="

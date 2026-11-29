$ErrorActionPreference = "Stop"
$exePath = "C:\Users\Wanta\Desktop\MCCheatChecker\MCCheatChecker\bin\MCCheatChecker.exe"
$asm = [System.Reflection.Assembly]::LoadFrom($exePath)

$defType = $asm.GetType("MCCheatChecker.DefenderThreatHistoryForensicsEngine", $true)
$formType = $asm.GetType("MCCheatChecker.DefenderThreatHistoryViewerForm", $true)
$manualType = $asm.GetType("MCCheatChecker.ManualChecks", $true)
$hubType = $asm.GetType("MCCheatChecker.ForensicHubForm", $true)
$checklistType = $asm.GetType("MCCheatChecker.ModeratorChecklistForm", $true)
$detectorType = $asm.GetType("MCCheatChecker.CheatDetector", $true)

# 1. Instantiate Forms
$f0 = [Activator]::CreateInstance($formType)
$f1 = [Activator]::CreateInstance($formType, @("Player"))
Write-Host "PASS: DefenderThreatHistoryViewerForm instantiated (both ctors), Title: '$($f0.Text)'"
$f0.Dispose(); $f1.Dispose()

$hub = [Activator]::CreateInstance($hubType, @("Player", ""))
Write-Host "PASS: ForensicHubForm instantiated"
$hub.Dispose()

$checklist = [Activator]::CreateInstance($checklistType, @("Player", "", $null, $null, $null, $null))
Write-Host "PASS: ModeratorChecklistForm instantiated"
$checklist.Dispose()

# 2. DefenderThreatHistoryForensicsEngine.RunScan(true) & RunDetectorChecks()
$scanRes = $defType.GetMethod("RunScan", [type[]]@([bool])).Invoke($null, @($true))
Write-Host ("PASS: DefenderThreatHistoryForensicsEngine.RunScan(true) -> DetHist={0}, MpLog={1}, Quar={2}, WMI={3}, SmartScreenDisabled={4}, Cheats={5}, Viol={6}, DurationMs={7}" -f $scanRes.DetectionHistoryFilesScanned, $scanRes.MpLogFilesScanned, $scanRes.QuarantineFilesScanned, $scanRes.WmiDefenderAccessible, $scanRes.SmartScreenDisabled, $scanRes.CheatDetectionsCount, $scanRes.ViolationCount, $scanRes.ScanDurationMs)
if ($scanRes.ViolationCount -ne 0) { throw "Expected 0 violations on clean host" }

$defChecks = @($defType.GetMethod("RunDetectorChecks", [Type]::EmptyTypes).Invoke($null, $null))
if ($defChecks.Count -eq 0 -or $defChecks[0].Detected) { throw "RunDetectorChecks unexpectedly detected on clean host" }
$manualRes = @($manualType.GetMethod("RunDefenderThreatHistoryCheck", [Type]::EmptyTypes).Invoke($null, $null))
if (@($manualRes | Where-Object { $_.Detected }).Count -gt 0) { throw "ManualChecks.RunDefenderThreatHistoryCheck detected on clean host" }
Write-Host "PASS: DefenderThreatHistoryForensicsEngine.RunDetectorChecks() & ManualCheck -> Detected=False"

# 3. Full clean-PC CheatDetector.RunFullScan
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

Write-Host "=== FEATURE 52 VERIFICATION: PASSED ==="

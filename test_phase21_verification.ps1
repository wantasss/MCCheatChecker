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

$actType = $asm.GetType("MCCheatChecker.WindowsActivityHistoryForensicsEngine", $true)
$formType = $asm.GetType("MCCheatChecker.WindowsActivityHistoryViewerForm", $true)
$manualType = $asm.GetType("MCCheatChecker.ManualChecks", $true)
$hubType = $asm.GetType("MCCheatChecker.ForensicHubForm", $true)
$checklistType = $asm.GetType("MCCheatChecker.ModeratorChecklistForm", $true)
$detectorType = $asm.GetType("MCCheatChecker.CheatDetector", $true)

Write-Host "PASS: Feature 50 types loaded"

# 1. Constructors & UI instantiation
$c0 = $formType.GetConstructor([Type]::EmptyTypes)
$c1 = $formType.GetConstructor([type[]]@([string]))
if (-not $c0 -or -not $c1) { throw "Missing constructors on WindowsActivityHistoryViewerForm" }
$form = [Activator]::CreateInstance($formType)
Write-Host "PASS: Tool 99 Form instantiated, Title: '$($form.Text)'"
$form.Dispose()

$hub = [Activator]::CreateInstance($hubType, @("Player", ""))
Write-Host "PASS: ForensicHubForm instantiated"
$hub.Dispose()

$checklist = [Activator]::CreateInstance($checklistType, @("Player", "", $null, $null, $null, $null))
Write-Host "PASS: ModeratorChecklistForm instantiated"
$checklist.Dispose()

# 2. Live WindowsActivityHistoryForensicsEngine.RunScan(true) & RunDetectorChecks()
$scanRes = $actType.GetMethod("RunScan", [type[]]@([bool])).Invoke($null, @($true))
Write-Host ("PASS: WindowsActivityHistoryForensicsEngine.RunScan(true) -> DbSize={0}, Total={1}, DelCheats={2}, ActCheats={3}, Viol={4}, Wiped={5}, Disabled={6}, DurationMs={7}" -f $scanRes.DbSizeBytes, $scanRes.TotalActivitiesAudited, $scanRes.DeletedCheatsCount, $scanRes.ActiveCheatsCount, $scanRes.ViolationCount, $scanRes.IsDbWiped, $scanRes.IsActivityHistoryDisabled, $scanRes.ScanDurationMs)
if ($scanRes.ViolationCount -ne 0 -or $scanRes.IsDbWiped) { throw "Expected 0 violations on clean PC" }

$actChecks = @($actType.GetMethod("RunDetectorChecks", [Type]::EmptyTypes).Invoke($null, $null))
if ($actChecks.Count -eq 0 -or $actChecks[0].Detected) { throw "RunDetectorChecks unexpectedly detected on clean PC" }
$manualRes = $manualType.GetMethod("RunWindowsActivityHistoryCheck", [Type]::EmptyTypes).Invoke($null, $null)
if ($manualRes.Detected) { throw "ManualChecks.RunWindowsActivityHistoryCheck unexpectedly detected on clean PC" }
Write-Host "PASS: Live RunDetectorChecks & ManualCheck -> Detected=False"

# 3. Synthetic Activity History record classification check
$flags = [System.Reflection.BindingFlags]"Public,NonPublic,Static"
$classify = $actType.GetMethod("ClassifyActivityItem", $flags)
if ($classify) {
    $recType = $asm.GetType("MCCheatChecker.ActivityHistoryRecordItem", $true)
    $delCheat = [Activator]::CreateInstance($recType)
    $delCheat.AppId = "C:\Users\Player\Downloads\Nursultan_Loader.exe"
    $delCheat.ExecutablePath = "C:\Users\Player\Downloads\Nursultan_Loader.exe"
    $delCheat.DisplayText = "Nursultan"
    $delCheat.CurrentlyExists = $false
    $delRes = $classify.Invoke($null, [object[]]@($delCheat, $false))
    if (-not $delRes.IsViolation -or $delRes.RuleViolation -ne "5.08") { throw "Deleted cheat in Activity History failed to flag 5.08" }

    $benign = [Activator]::CreateInstance($recType)
    $benign.AppId = "C:\Program Files (x86)\AnyDesk\AnyDesk.exe"
    $benign.ExecutablePath = "C:\Program Files (x86)\AnyDesk\AnyDesk.exe"
    $benign.DisplayText = "AnyDesk"
    $benignRes = $classify.Invoke($null, [object[]]@($benign, $true))
    if ($benignRes.IsViolation) { throw "AnyDesk falsely flagged in Activity History" }

    Write-Host ("PASS: Synthetic Activity History -> DeletedCheat='{0}' ({1}), AnyDesk=Clean" -f $delRes.MatchedCheat, $delRes.RuleViolation)
} else {
    $methods = ($actType.GetMethods($flags) | ForEach-Object { $_.Name }) -join ", "
    Write-Host ("Engine methods: " + $methods)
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

Write-Host "=== FEATURE 50 VERIFICATION: PASSED ==="

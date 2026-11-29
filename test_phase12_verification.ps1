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

$deepType = $asm.GetType("MCCheatChecker.DeepSystemDlcAndHealthIndicatorEngine", $true)
$maType = $asm.GetType("MCCheatChecker.WindowsMultiAccountForensicsEngine", $true)
$formType = $asm.GetType("MCCheatChecker.WindowsMultiAccountAndHiddenProfileViewerForm", $true)
$manualType = $asm.GetType("MCCheatChecker.ManualChecks", $true)
$hubType = $asm.GetType("MCCheatChecker.ForensicHubForm", $true)
$checklistType = $asm.GetType("MCCheatChecker.ModeratorChecklistForm", $true)
$detectorType = $asm.GetType("MCCheatChecker.CheatDetector", $true)

Write-Host "PASS: Phase 12 types loaded"

# 1. Constructors & UI instantiation
$c0 = $formType.GetConstructor([Type]::EmptyTypes)
$c1 = $formType.GetConstructor([type[]]@([string]))
if (-not $c0 -or -not $c1) { throw "Missing constructors on WindowsMultiAccountAndHiddenProfileViewerForm" }
$form = [Activator]::CreateInstance($formType)
Write-Host "PASS: Tool 90 Form instantiated, Title: '$($form.Text)'"
$form.Dispose()

$hub = [Activator]::CreateInstance($hubType, @("Player", ""))
Write-Host "PASS: ForensicHubForm instantiated"
$hub.Dispose()

$checklist = [Activator]::CreateInstance($checklistType, @("Player", "", $null, $null, $null, $null))
Write-Host "PASS: ModeratorChecklistForm instantiated"
$checklist.Dispose()

# 2. DeepSystemDlcAndHealthIndicatorEngine.RunDetectorChecks()
$deepChecks = $deepType.GetMethod("RunDetectorChecks", [Type]::EmptyTypes).Invoke($null, $null)
Write-Host ("PASS: DeepSystemDlcAndHealthIndicatorEngine.RunDetectorChecks() -> Count={0}" -f $deepChecks.Count)
if ($deepChecks.Count -ne 2) { throw "Expected 2 CheckResults from DeepSystemDlcAndHealthIndicatorEngine" }
foreach ($cr in $deepChecks) {
    Write-Host ("  - {0}: Detected={1}, Severity={2}" -f $cr.ModuleName, $cr.Detected, $cr.Severity)
    if ($cr.Detected) { throw "Unexpected detection in DeepSystemDlcAndHealthIndicatorEngine on clean PC: $($cr.ModuleName)" }
}

# 3. WindowsMultiAccountForensicsEngine.RunScan(true) & RunDetectorChecks()
$maSummary = $maType.GetMethod("RunScan", [type[]]@([bool])).Invoke($null, @($true))
Write-Host ("PASS: WindowsMultiAccountForensicsEngine.RunScan(true) -> TotalItems={0}, WinUsers={1}, Violations={2}, Duration={3}" -f $maSummary.TotalItems, $maSummary.WindowsUserCount, $maSummary.ViolationCount, $maSummary.ScanDurationMs)
if ($maSummary.ViolationCount -ne 0) { throw "Expected 0 violations in WindowsMultiAccountForensicsEngine on clean PC" }

$maChecks = $maType.GetMethod("RunDetectorChecks", [Type]::EmptyTypes).Invoke($null, $null)
foreach ($cr in $maChecks) {
    Write-Host ("  - {0}: Detected={1}, Severity={2}" -f $cr.ModuleName, $cr.Detected, $cr.Severity)
    if ($cr.Detected) { throw "Unexpected detection in WindowsMultiAccountForensicsEngine on clean PC" }
}

# 4. ManualChecks wrappers
$m1 = @($manualType.GetMethod("RunDeepSystemDlcAndHealthIndicatorCheck", [Type]::EmptyTypes).Invoke($null, $null))
$m1Det = @($m1 | Where-Object { $_.Detected }).Count
$m2 = $manualType.GetMethod("RunWindowsMultiAccountAndHiddenProfileCheck", [Type]::EmptyTypes).Invoke($null, $null)
Write-Host ("PASS: ManualChecks -> DeepSysDlcCount={0} (Detected={1}), MultiAccDetected={2}" -f $m1.Count, $m1Det, $m2.Detected)
if ($m1Det -gt 0 -or $m2.Detected) { throw "ManualChecks Phase 12 wrappers detected violation on clean PC" }

# 5. Full clean-PC CheatDetector.RunFullScan
$runFullMethod = $detectorType.GetMethod("RunFullScan")
$swFull = [System.Diagnostics.Stopwatch]::StartNew()
$report = $runFullMethod.Invoke($null, @("Player", [System.Threading.CancellationToken]::None))
$swFull.Stop()

$results = $report.Results
$detected = @($results | Where-Object { $_.Detected })
Write-Host ("PASS: FullScan -> TotalResults={0}, TotalDetected={1}, ElapsedMs={2}" -f $results.Count, $detected.Count, $swFull.ElapsedMilliseconds)
if ($detected.Count -gt 0) {
    foreach ($d in $detected) {
        Write-Host ("DETECTED: [{0}] {1} - {2}" -f $d.Severity, $d.ModuleName, $d.Description)
    }
    throw "Expected 0 detected on clean PC, got $($detected.Count)"
}

Write-Host "=== PHASE 12 VERIFICATION: PASSED ==="

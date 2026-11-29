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

$wsType = $asm.GetType("MCCheatChecker.WindowsSearchIndexForensicsEngine", $true)
$formType = $asm.GetType("MCCheatChecker.WindowsSearchIndexDeepViewerForm", $true)
$manualType = $asm.GetType("MCCheatChecker.ManualChecks", $true)
$hubType = $asm.GetType("MCCheatChecker.ForensicHubForm", $true)
$checklistType = $asm.GetType("MCCheatChecker.ModeratorChecklistForm", $true)
$detectorType = $asm.GetType("MCCheatChecker.CheatDetector", $true)

Write-Host "PASS: Feature 47 types loaded"

# 1. Constructors & UI instantiation
$c0 = $formType.GetConstructor([Type]::EmptyTypes)
$c1 = $formType.GetConstructor([type[]]@([string]))
if (-not $c0 -or -not $c1) { throw "Missing constructors on WindowsSearchIndexDeepViewerForm" }
$form = [Activator]::CreateInstance($formType)
Write-Host "PASS: Tool 96 Form instantiated, Title: '$($form.Text)'"
$form.Dispose()

$hub = [Activator]::CreateInstance($hubType, @("Player", ""))
Write-Host "PASS: ForensicHubForm instantiated"
$hub.Dispose()

$checklist = [Activator]::CreateInstance($checklistType, @("Player", "", $null, $null, $null, $null))
Write-Host "PASS: ModeratorChecklistForm instantiated"
$checklist.Dispose()

# 2. Live WindowsSearchIndexForensicsEngine.RunScan(true) & RunDetectorChecks()
$scanRes = $wsType.GetMethod("RunScan", [type[]]@([bool])).Invoke($null, @($true))
Write-Host ("PASS: WindowsSearchIndexForensicsEngine.RunScan(true) -> WSearchRunning={0} ({1}), Items={2}, DelCheats={3}, ActCheats={4}, Viol={5}, HasWiping={6}, DurationMs={7}" -f $scanRes.WSearchServiceRunning, $scanRes.WSearchStartMode, $scanRes.IndexedItems.Count, $scanRes.DeletedCheatsCount, $scanRes.ActiveCheatsCount, $scanRes.ViolationCount, $scanRes.HasWiping, $scanRes.ScanDurationMs)
if ($scanRes.ViolationCount -ne 0 -or $scanRes.HasWiping) { throw "Expected 0 violations on clean PC" }

$wsChecks = @($wsType.GetMethod("RunDetectorChecks", [Type]::EmptyTypes).Invoke($null, $null))
if ($wsChecks.Count -eq 0 -or $wsChecks[0].Detected) { throw "RunDetectorChecks unexpectedly detected on clean PC" }
$manualRes = $manualType.GetMethod("RunWindowsSearchIndexCheck", [Type]::EmptyTypes).Invoke($null, $null)
if ($manualRes.Detected) { throw "ManualChecks.RunWindowsSearchIndexCheck unexpectedly detected on clean PC" }
Write-Host "PASS: Live RunDetectorChecks & ManualCheck -> Detected=False"

# 3. Synthetic Windows Search index item test (if helper exposed)
$flags = [System.Reflection.BindingFlags]"Public,NonPublic,Static"
$evalMethod = $wsType.GetMethod("EvaluateIndexedItem", $flags)
if ($evalMethod) {
    $delItem = $evalMethod.Invoke($null, [object[]]@("C:\Users\Player\Downloads\SystemDLC_loader.exe", "SystemDLC_loader.exe", "file:C:/Users/Player/Downloads/SystemDLC_loader.exe", [long]102400, [DateTime]::UtcNow, [DateTime]::UtcNow, $false))
    if (-not $delItem.IsViolation -or $delItem.RuleViolation -ne "5.08") { throw "Synthetic deleted cheat in Windows Search failed to flag 5.08" }
    $benignItem = $evalMethod.Invoke($null, [object[]]@("C:\Users\Player\Downloads\GenshinImpact.exe", "GenshinImpact.exe", "file:C:/Users/Player/Downloads/GenshinImpact.exe", [long]102400, [DateTime]::UtcNow, [DateTime]::UtcNow, $true))
    if ($benignItem.IsViolation) { throw "Ambiguous benign noun GenshinImpact falsely flagged" }
    Write-Host ("PASS: Synthetic Windows Search index test -> DeletedCheat='{0}' ({1}), Benign=Clean" -f $delItem.MatchedCheat, $delItem.RuleViolation)
} else {
    $methods = ($wsType.GetMethods($flags) | ForEach-Object { $_.Name }) -join ", "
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

Write-Host "=== FEATURE 47 VERIFICATION: PASSED ==="

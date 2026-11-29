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

$sbType = $asm.GetType("MCCheatChecker.RegistryShellBagsForensicsEngine", $true)
$formType = $asm.GetType("MCCheatChecker.ShellBagsDeepForensicsViewerForm", $true)
$manualType = $asm.GetType("MCCheatChecker.ManualChecks", $true)
$hubType = $asm.GetType("MCCheatChecker.ForensicHubForm", $true)
$checklistType = $asm.GetType("MCCheatChecker.ModeratorChecklistForm", $true)
$detectorType = $asm.GetType("MCCheatChecker.CheatDetector", $true)

Write-Host "PASS: Feature 45 types loaded"

# 1. Constructors & UI instantiation
$c0 = $formType.GetConstructor([Type]::EmptyTypes)
$c1 = $formType.GetConstructor([type[]]@([string]))
if (-not $c0 -or -not $c1) { throw "Missing constructors on ShellBagsDeepForensicsViewerForm" }
$form = [Activator]::CreateInstance($formType)
Write-Host "PASS: Tool 94 Form instantiated, Title: '$($form.Text)'"
$form.Dispose()

$hub = [Activator]::CreateInstance($hubType, @("Player", ""))
Write-Host "PASS: ForensicHubForm instantiated"
$hub.Dispose()

$checklist = [Activator]::CreateInstance($checklistType, @("Player", "", $null, $null, $null, $null))
Write-Host "PASS: ModeratorChecklistForm instantiated"
$checklist.Dispose()

# 2. Live RegistryShellBagsForensicsEngine.RunScan(true) & RunDetectorChecks()
$scanRes = $sbType.GetMethod("RunScan", [type[]]@([bool])).Invoke($null, @($true))
Write-Host ("PASS: RegistryShellBagsForensicsEngine.RunScan(true) -> Reconstructed={0}, Deleted={1}, Removable={2}, Cheats={3}, Viol={4}, HasWiping={5}, DurationMs={6}" -f $scanRes.TotalFoldersReconstructed, $scanRes.DeletedFoldersCount, $scanRes.RemovableMediaFoldersCount, $scanRes.CheatFoldersCount, $scanRes.ViolationCount, $scanRes.HasWiping, $scanRes.ScanDurationMs)
if ($scanRes.ViolationCount -ne 0 -or $scanRes.HasWiping) { throw "Expected 0 violations on clean PC" }

$sbChecks = @($sbType.GetMethod("RunDetectorChecks", [Type]::EmptyTypes).Invoke($null, $null))
if ($sbChecks.Count -eq 0 -or $sbChecks[0].Detected) { throw "RunDetectorChecks unexpectedly detected on clean PC" }
$manualRes = $manualType.GetMethod("RunRegistryShellBagsForensicsCheck", [Type]::EmptyTypes).Invoke($null, $null)
if ($manualRes.Detected) { throw "ManualChecks.RunRegistryShellBagsForensicsCheck unexpectedly detected on clean PC" }
Write-Host "PASS: Live RunDetectorChecks & ManualCheck -> Detected=False"

# 3. Synthetic deleted cheat folder test via engine classification helper (if exposed)
$flags = [System.Reflection.BindingFlags]"Public,NonPublic,Static"
$classifyMethod = $sbType.GetMethod("ClassifyFolderItem", $flags)
if ($classifyMethod) {
    $itemType = $asm.GetType("MCCheatChecker.ShellBagFolderItem", $true)
    $item = [Activator]::CreateInstance($itemType)
    $item.Path = "C:\Users\Player\Desktop\Celestial Premium"
    $item.FolderName = "Celestial Premium"
    $item.DriveLetter = "C:\"
    $item.CurrentlyExists = $false
    $item.IsRemovableDrive = $false
    $driveMap = New-Object 'System.Collections.Generic.Dictionary[string,System.IO.DriveType]'
    $driveMap["C:"] = [System.IO.DriveType]::Fixed
    $classifyMethod.Invoke($null, [object[]]@($item, $driveMap.PSObject.BaseObject, $false))
    if (-not $item.IsViolation -or $item.RuleViolation -ne "5.08") { throw "Synthetic deleted cheat folder failed to flag 5.08" }
    Write-Host ("PASS: Synthetic deleted cheat folder -> Matched='{0}', Rule={1}, Category={2}" -f $item.MatchedCheat, $item.RuleViolation, $item.Category)
} else {
    $methods = ($sbType.GetMethods($flags) | ForEach-Object { $_.Name }) -join ", "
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

Write-Host "=== FEATURE 45 VERIFICATION: PASSED ==="

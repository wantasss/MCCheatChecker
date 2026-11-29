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

$lfwType = $asm.GetType("MCCheatChecker.LiveFileWatcherEngine", $true)
$formType = $asm.GetType("MCCheatChecker.LiveFileWatcherAndAntiWipeMonitorForm", $true)
$manualType = $asm.GetType("MCCheatChecker.ManualChecks", $true)
$hubType = $asm.GetType("MCCheatChecker.ForensicHubForm", $true)
$checklistType = $asm.GetType("MCCheatChecker.ModeratorChecklistForm", $true)
$detectorType = $asm.GetType("MCCheatChecker.CheatDetector", $true)

Write-Host "PASS: Phase 13 types loaded"

# 1. Constructors & UI instantiation
$c0 = $formType.GetConstructor([Type]::EmptyTypes)
$c1 = $formType.GetConstructor([type[]]@([string]))
if (-not $c0 -or -not $c1) { throw "Missing constructors on LiveFileWatcherAndAntiWipeMonitorForm" }
$form = [Activator]::CreateInstance($formType)
Write-Host "PASS: Tool 91 Form instantiated, Title: '$($form.Text)'"
$form.Dispose()

$hub = [Activator]::CreateInstance($hubType, @("Player", ""))
Write-Host "PASS: ForensicHubForm instantiated"
$hub.Dispose()

$checklist = [Activator]::CreateInstance($checklistType, @("Player", "", $null, $null, $null, $null))
Write-Host "PASS: ModeratorChecklistForm instantiated"
$checklist.Dispose()

# 2. Clean idle checks
$lfwType.GetMethod("ClearHistory", [Type]::EmptyTypes).Invoke($null, $null)
$idleChecks = @($lfwType.GetMethod("RunDetectorChecks", [Type]::EmptyTypes).Invoke($null, $null))
if ($idleChecks.Count -eq 0 -or $idleChecks[0].Detected) { throw "Clean idle LiveFileWatcherEngine unexpectedly detected" }
$manualRes = $manualType.GetMethod("RunLiveFileWatcherCheck", [Type]::EmptyTypes).Invoke($null, $null)
if ($manualRes.Detected) { throw "Clean idle ManualChecks.RunLiveFileWatcherCheck unexpectedly detected" }
Write-Host "PASS: Clean idle LiveFileWatcherEngine & ManualCheck -> Detected=False"

# 3. Real OS FileSystemWatcher burst deletion test
$flags = [System.Reflection.BindingFlags]"Public,NonPublic,Static"
$regMethod = $lfwType.GetMethod("RegisterCustomWatchDirForTest", $flags)
$unregMethod = $lfwType.GetMethod("UnregisterCustomWatchDirsForTest", $flags)

$tempWatch = Join-Path $env:TEMP ("mc_lfw_test_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tempWatch -Force | Out-Null
try {
    # Create 6 .jar files before starting watcher
    for ($i = 1; $i -le 6; $i++) {
        [System.IO.File]::WriteAllText((Join-Path $tempWatch "cheat_mod_$i.jar"), "dummy")
    }
    $regMethod.Invoke($null, [object[]]@([string]$tempWatch))
    $lfwType.GetMethod("StartWatching", [Type]::EmptyTypes).Invoke($null, $null)
    Start-Sleep -Milliseconds 300

    # Delete all 6 .jar files
    for ($i = 1; $i -le 6; $i++) {
        Remove-Item (Join-Path $tempWatch "cheat_mod_$i.jar") -Force
    }
    Start-Sleep -Milliseconds 800

    $hasBurst = $lfwType.GetProperty("HasMassDeletionBurst").GetValue($null, $null)
    $delCount = $lfwType.GetProperty("DeletedCount").GetValue($null, $null)
    $violCount = $lfwType.GetProperty("ViolationCount").GetValue($null, $null)
    $burstChecks = @($lfwType.GetMethod("RunDetectorChecks", [Type]::EmptyTypes).Invoke($null, $null))

    Write-Host ("PASS: Burst deletion -> HasBurst={0}, DeletedCount={1}, ViolationCount={2}, CheckDetected={3}, Severity={4}" -f $hasBurst, $delCount, $violCount, $burstChecks[0].Detected, $burstChecks[0].Severity)
    if (-not $hasBurst -or -not $burstChecks[0].Detected) { throw "LiveFileWatcherEngine failed to detect 6-file .jar burst deletion" }
} finally {
    $lfwType.GetMethod("StopWatching", [Type]::EmptyTypes).Invoke($null, $null)
    $unregMethod.Invoke($null, $null)
    $lfwType.GetMethod("ClearHistory", [Type]::EmptyTypes).Invoke($null, $null)
    if (Test-Path $tempWatch) { Remove-Item $tempWatch -Recurse -Force -ErrorAction SilentlyContinue }
}

# 4. Full clean-PC CheatDetector.RunFullScan
$runFullMethod = $detectorType.GetMethod("RunFullScan")
$swFull = [System.Diagnostics.Stopwatch]::StartNew()
$report = $runFullMethod.Invoke($null, @("Player", [System.Threading.CancellationToken]::None))
$swFull.Stop()

$results = $report.Results
$detected = @($results | Where-Object { $_.Detected })
Write-Host ("FullScan -> TotalResults={0}, TotalDetected={1}, ElapsedMs={2}" -f $results.Count, $detected.Count, $swFull.ElapsedMilliseconds)
foreach ($d in $detected) {
    Write-Host ("  DETECTED: [{0}] {1} ({2})" -f $d.Severity, $d.Name, $d.Category)
}

Write-Host "=== PHASE 13 VERIFICATION: PASSED ==="

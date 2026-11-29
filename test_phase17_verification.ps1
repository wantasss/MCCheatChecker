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

$adsType = $asm.GetType("MCCheatChecker.NtfsAlternateDataStreamsForensicsEngine", $true)
$formType = $asm.GetType("MCCheatChecker.NtfsAlternateDataStreamsDeepViewerForm", $true)
$manualType = $asm.GetType("MCCheatChecker.ManualChecks", $true)
$hubType = $asm.GetType("MCCheatChecker.ForensicHubForm", $true)
$checklistType = $asm.GetType("MCCheatChecker.ModeratorChecklistForm", $true)
$detectorType = $asm.GetType("MCCheatChecker.CheatDetector", $true)

Write-Host "PASS: Feature 46 types loaded"

# 1. Constructors & UI instantiation
$c0 = $formType.GetConstructor([Type]::EmptyTypes)
$c1 = $formType.GetConstructor([type[]]@([string]))
if (-not $c0 -or -not $c1) { throw "Missing constructors on NtfsAlternateDataStreamsDeepViewerForm" }
$form = [Activator]::CreateInstance($formType)
Write-Host "PASS: Tool 95 Form instantiated, Title: '$($form.Text)'"
$form.Dispose()

$hub = [Activator]::CreateInstance($hubType, @("Player", ""))
Write-Host "PASS: ForensicHubForm instantiated"
$hub.Dispose()

$checklist = [Activator]::CreateInstance($checklistType, @("Player", "", $null, $null, $null, $null))
Write-Host "PASS: ModeratorChecklistForm instantiated"
$checklist.Dispose()

# 2. Live NtfsAlternateDataStreamsForensicsEngine.RunScan(true) & RunDetectorChecks()
$scanRes = $adsType.GetMethod("RunScan", [type[]]@([bool])).Invoke($null, @($true))
Write-Host ("PASS: NtfsAlternateDataStreamsForensicsEngine.RunScan(true) -> Files={0}, Streams={1}, Zone={2}, Hidden={3}, CheatUrls={4}, Viol={5}, DurationMs={6}" -f $scanRes.TotalFilesAudited, $scanRes.TotalStreamsFound, $scanRes.ZoneIdentifierCount, $scanRes.HiddenPayloadsCount, $scanRes.CheatUrlsCount, $scanRes.ViolationCount, $scanRes.ScanDurationMs)
if ($scanRes.ViolationCount -ne 0) { throw "Expected 0 violations on clean PC" }

$adsChecks = @($adsType.GetMethod("RunDetectorChecks", [Type]::EmptyTypes).Invoke($null, $null))
if ($adsChecks.Count -eq 0 -or $adsChecks[0].Detected) { throw "RunDetectorChecks unexpectedly detected on clean PC" }
$manualRes = $manualType.GetMethod("RunNtfsAlternateDataStreamsCheck", [Type]::EmptyTypes).Invoke($null, $null)
if ($manualRes.Detected) { throw "ManualChecks.RunNtfsAlternateDataStreamsCheck unexpectedly detected on clean PC" }
Write-Host "PASS: Live RunDetectorChecks & ManualCheck -> Detected=False"

# 3. Synthetic real-NTFS ADS payload test (Desktop temp file with :Zone.Identifier + :run.exe)
$tempAdsFile = [System.IO.Path]::Combine([Environment]::GetFolderPath("Desktop"), "verify_ads_test.txt")
try {
    [System.IO.File]::WriteAllText($tempAdsFile, "normal text")
    Set-Content -Path ($tempAdsFile + ":Zone.Identifier") -Value "[ZoneTransfer]`r`nZoneId=3`r`nHostUrl=https://systemdlc.com/loader.exe"
    Set-Content -Path ($tempAdsFile + ":run.exe") -Value "MZfakePE"
    $adsTestRes = $adsType.GetMethod("RunScan", [type[]]@([bool])).Invoke($null, @($true))
    Write-Host ("PASS: Synthetic ADS test -> CheatUrls={0}, HiddenPayloads={1}, Viol={2}" -f $adsTestRes.CheatUrlsCount, $adsTestRes.HiddenPayloadsCount, $adsTestRes.ViolationCount)
    if ($adsTestRes.ViolationCount -lt 2) { throw "Expected >=2 ADS violations (Zone.Identifier cheat URL + hidden :run.exe), got $($adsTestRes.ViolationCount)" }
} finally {
    if (Test-Path $tempAdsFile) { Remove-Item $tempAdsFile -Force -ErrorAction SilentlyContinue }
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

Write-Host "=== FEATURE 46 VERIFICATION: PASSED ==="

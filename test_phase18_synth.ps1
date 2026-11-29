$ErrorActionPreference = "Stop"
$exePath = "C:\Users\Wanta\Desktop\MCCheatChecker\MCCheatChecker\bin\MCCheatChecker.exe"
$asm = [System.Reflection.Assembly]::LoadFrom($exePath)
$wsType = $asm.GetType("MCCheatChecker.WindowsSearchIndexForensicsEngine", $true)
$itemType = $asm.GetType("MCCheatChecker.SearchIndexFileItem", $true)
$flags = [System.Reflection.BindingFlags]"Public,NonPublic,Static"
$classifyMethod = $wsType.GetMethod("ClassifyIndexedItem", $flags)
if (-not $classifyMethod) { throw "ClassifyIndexedItem not found" }

# 1. Deleted cheat file -> 5.08
$delItem = [Activator]::CreateInstance($itemType)
$delItem.ItemPath = "C:\Users\Player\Downloads\SystemDLC_loader.exe"
$delItem.ItemName = "SystemDLC_loader.exe"
$delItem.ItemUrl = "file:C:/Users/Player/Downloads/SystemDLC_loader.exe"
$delItem.CurrentlyExists = $false
$classifyMethod.Invoke($null, [object[]]@($delItem))
if (-not $delItem.IsViolation -or $delItem.RuleViolation -ne "5.08") { throw "Deleted cheat failed to flag 5.08" }
Write-Host ("PASS: Deleted cheat -> Matched='{0}', Rule={1}, Category={2}" -f $delItem.MatchedCheat, $delItem.RuleViolation, $delItem.Category)

# 2. Ambiguous benign noun -> clean
$benignItem = [Activator]::CreateInstance($itemType)
$benignItem.ItemPath = "C:\Games\GenshinImpact.exe"
$benignItem.ItemName = "GenshinImpact.exe"
$benignItem.ItemUrl = "file:C:/Games/GenshinImpact.exe"
$benignItem.CurrentlyExists = $true
$classifyMethod.Invoke($null, [object[]]@($benignItem))
if ($benignItem.IsViolation) { throw "Benign GenshinImpact.exe falsely flagged" }
Write-Host "PASS: Ambiguous benign noun GenshinImpact.exe -> Clean (IsViolation=False)"

Add-MpPreference -ExclusionPath 'C:\Users\Wanta\Desktop\MCCheatChecker'
Add-MpPreference -ExclusionProcess 'dotnet.exe'
Add-MpPreference -ExclusionProcess 'pwsh.exe'
Write-Host "Exclusions added successfully"
Get-MpPreference | Select-Object -ExpandProperty ExclusionPath
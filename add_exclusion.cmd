@echo off
powershell.exe -NoProfile -Command "Add-MpPreference -ExclusionPath 'C:\Users\Wanta\Desktop\MCCheatChecker'"
powershell.exe -NoProfile -Command "Add-MpPreference -ExclusionProcess 'dotnet.exe'"
powershell.exe -NoProfile -Command "Add-MpPreference -ExclusionProcess 'pwsh.exe'"
echo Done
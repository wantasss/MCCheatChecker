$obj = 'C:\Users\Wanta\Desktop\MCCheatChecker\obj\Release\net8.0-windows\MCCheatChecker.dll'
$bin = 'C:\Users\Wanta\Desktop\MCCheatChecker\bin\Release\net8.0-windows\MCCheatChecker.dll'
Write-Host ("obj exists: " + (Test-Path $obj))
if (Test-Path $obj) {
    Copy-Item $obj $bin -Force
    Write-Host ("copied, bin size: " + (Get-Item $bin).Length)
} else {
    Write-Host "DLL MISSING from obj after build"
}
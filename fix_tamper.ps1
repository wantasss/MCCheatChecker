$f='C:\Users\Wanta\Desktop\MCCheatChecker\TamperGuard.cs'
$s=Get-Content $f
$s=$s -replace '\(kernel32\.dll\)','("kernel32.dll")'
$s=$s -replace '\(kernel32\.dll,','("kernel32.dll",')
Set-Content $f $s
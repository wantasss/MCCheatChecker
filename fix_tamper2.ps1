$f='C:\Users\Wanta\Desktop\MCCheatChecker\TamperGuard.cs'
$t=[System.IO.File]::ReadAllText($f)
$t=$t.Replace('(kernel32.dll)','("kernel32.dll")')
$t=$t.Replace('(kernel32.dll,','("kernel32.dll",')
[System.IO.File]::WriteAllText($f,$t)

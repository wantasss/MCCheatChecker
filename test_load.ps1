$dllPath = 'C:\Users\Wanta\Desktop\MCCheatChecker\bin\Release\net8.0-windows\MCCheatChecker.dll'
Write-Host "Exists: $(Test-Path $dllPath)"
try {
    $asm = [System.Reflection.Assembly]::LoadFrom($dllPath)
    Write-Host "LOAD OK: $($asm.FullName)"
} catch {
    Write-Host "LOAD FAILED: $($_.Exception.GetType().Name)"
    Write-Host "Message: $($_.Exception.Message)"
}
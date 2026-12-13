$dllPath = 'C:\Users\Wanta\Desktop\MCCheatChecker\obj\Release\net8.0-windows\MCCheatChecker.dll'
Write-Host "DLL path: $dllPath"
Write-Host "Exists: $(Test-Path $dllPath)"
Write-Host "Size: $((Get-Item $dllPath).Length)"

# Method 1: Add-Type -Path
try {
    Add-Type -Path $dllPath
    Write-Host "Add-Type -Path: OK"
} catch {
    Write-Host "Add-Type -Path FAILED: $($_.Exception.Message)"
}

# Method 2: LoadFile
try {
    $asm = [System.Reflection.Assembly]::LoadFile($dllPath)
    Write-Host "LoadFile: OK - $($asm.FullName)"
} catch {
    Write-Host "LoadFile FAILED: $($_.Exception.Message)"
}

# Method 3: LoadFrom with explicit path
try {
    $asm = [System.Reflection.Assembly]::LoadFrom($dllPath)
    Write-Host "LoadFrom: OK - $($asm.FullName)"
} catch {
    Write-Host "LoadFrom FAILED: $($_.Exception.Message)"
}
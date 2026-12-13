Set-Location 'C:\Users\Wanta\Desktop\MCCheatChecker'

dotnet build -c Release --nologo > build_log.txt 2>&1

if ($LASTEXITCODE -eq 0) {
    # Copy exe from bin
    $exe = Get-ChildItem '.\bin' -Recurse -Filter 'MCCheatChecker.exe' | Select-Object -Last 1
    if ($exe) {
        Copy-Item $exe.FullName 'C:\Users\Wanta\Desktop\MCCheatChecker.exe' -Force
    }

    # Copy dll from obj (managed assembly lives in obj during build)
    $dll = Get-ChildItem '.\obj' -Recurse -Filter 'MCCheatChecker.dll' | Where-Object { $_.Length -gt 1000000 } | Select-Object -Last 1
    if ($dll) {
        Copy-Item $dll.FullName 'C:\Users\Wanta\Desktop\MCCheatChecker.dll' -Force
        # Also restore into bin so the pwsh test suite can load it (Defender may quarantine it)
        $binDll = '.\bin\Release\net8.0-windows\MCCheatChecker.dll'
        if (-not (Test-Path $binDll)) {
            Copy-Item $dll.FullName $binDll -Force
        }
    }

    Write-Output "SUCCESS: deployed exe and dll to Desktop"
} else {
    $tail = Get-Content build_log.txt -Tail 10
    Write-Output "BUILD FAILED. Last lines: $tail"
}
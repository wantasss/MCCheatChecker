# Download a valid Alpine Linux ISO for VM testing
$ErrorActionPreference = 'Stop'
$out = 'C:\Users\Wanta\Downloads\alpine.iso'

# Try mirrors in order until one succeeds
$urls = @(
    'https://dl-cdn.alpinelinux.org/alpine/v3.20/releases/x86_64/alpine-extended-3.20.1-x86_64.iso',
    'https://dl-cdn.alpinelinux.org/alpine/v3.20/releases/x86_64/alpine-extended-3.20.0-x86_64.iso',
    'https://dl-cdn.alpinelinux.org/alpine/v3.19/releases/x86_64/alpine-extended-3.19.7-x86_64.iso'
)

foreach ($url in $urls) {
    try {
        Write-Host "Trying: $url"
        Invoke-WebRequest -Uri $url -OutFile $out -TimeoutSec 60 -UseBasicParsing
        $size = (Get-Item $out).Length
        if ($size -gt 1000000) {
            Write-Host "SUCCESS: downloaded $size bytes"
            exit 0
        }
        Write-Host "File too small ($size bytes), trying next mirror..."
    } catch {
        Write-Host "Failed: $($_.Exception.Message)"
    }
}
Write-Host "All mirrors failed."
exit 1
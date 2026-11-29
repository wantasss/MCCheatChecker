try {
    $u1 = "https://www.tiktok.com/oembed?url=https://www.tiktok.com/@knlghtikk/video/7695085283758361878"
    $r1 = Invoke-RestMethod -Uri $u1 -TimeoutSec 10
    Write-Output "Video 1 Title: $($r1.title)"
    Write-Output "Video 1 Author: $($r1.author_name)"
    Write-Output "Video 1 HTML: $($r1.html)"
} catch {
    Write-Output "Video 1 error: $_"
}

try {
    $u2 = "https://www.tiktok.com/oembed?url=https://www.tiktok.com/@derbsik34/video/7700543565889309958"
    $r2 = Invoke-RestMethod -Uri $u2 -TimeoutSec 10
    Write-Output "Video 2 Title: $($r2.title)"
    Write-Output "Video 2 Author: $($r2.author_name)"
    Write-Output "Video 2 HTML: $($r2.html)"
} catch {
    Write-Output "Video 2 error: $_"
}

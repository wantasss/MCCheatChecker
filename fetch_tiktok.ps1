$urls = @(
    "https://www.tiktok.com/@knlghtikk/video/7695085283758361878",
    "https://www.tiktok.com/@derbsik34/video/7700543565889309958"
)

foreach ($u in $urls) {
    Write-Output "=== URL: $u ==="
    try {
        $wc = New-Object System.Net.WebClient
        $wc.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36")
        $html = $wc.DownloadString($u)
        
        # Extract title
        if ($html -match '<title>(.*?)</title>') {
            Write-Output "Title: $($matches[1])"
        }
        # Extract description
        if ($html -match 'property="og:description" content="(.*?)"') {
            Write-Output "og:description: $($matches[1])"
        } elseif ($html -match 'name="description" content="(.*?)"') {
            Write-Output "description: $($matches[1])"
        }
        # Extract share description or keywords
        if ($html -match '"desc":"(.*?)"') {
            Write-Output "JSON desc: $($matches[1])"
        }
    } catch {
        Write-Output "Error: $_"
    }
}

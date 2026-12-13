$pref = Get-MpPreference -ErrorAction SilentlyContinue
if ($pref) {
    Write-Host "ExclusionPath:"
    $pref.ExclusionPath
    Write-Host "ExclusionProcess:"
    $pref.ExclusionProcess
} else {
    Write-Host "Defender module unavailable"
}
$file = 'C:\Users\Wanta\Desktop\MCCheatChecker\MCCheatChecker\CheatDetector.cs'
$bytes = [System.IO.File]::ReadAllBytes($file)
$content = [System.Text.Encoding]::UTF8.GetString($bytes)

$searchFor = "return false;" + [char]13 + [char]10 + "`t}`r`n`r`n`tprivate static bool IsCheatProcessOrPath(string baseName, string exePath)"

$methodLines = New-Object System.Collections.ArrayList
$methodLines.Add("") | Out-Null
$methodLines.Add("`t/// <summary>") | Out-Null
$methodLines.Add("`t/// Определяет системные процессы Windows для исключения ложных детектов.") | Out-Null
$methodLines.Add("`t/// </summary>") | Out-Null
$methodLines.Add("`tprivate static bool IsSystemProcess(string baseName)") | Out-Null
$methodLines.Add("`t{") | Out-Null
$methodLines.Add("`t`tif (string.IsNullOrEmpty(baseName)) return false;") | Out-Null
$methodLines.Add("`t`tstring lower = baseName.ToLowerInvariant();") | Out-Null
$methodLines.Add("") | Out-Null
$methodLines.Add('`t`treturn lower == "svchost" || lower == "system" || lower == "services" ||') | Out-Null
$methodLines.Add('`t`t       lower == "explorer" || lower == "taskhostw" || lower == "dllhost" ||') | Out-Null
$methodLines.Add('`t`t       lower == "searchapp" || lower == "runtimebroker" ||') | Out-Null
$methodLines.Add('`t`t       lower == "windowsinternal" || lower == "powershell" || lower == "cmd" ||') | Out-Null
$methodLines.Add('`t`t       lower == "conhost" || lower == "notepad" || lower == "mmc" ||') | Out-Null
$methodLines.Add('`t`t       lower == "regedit" || lower == "mspaint" || lower == "controlpanel" ||') | Out-Null
$methodLines.Add('`t`t       lower == "fsplayer" || lower == "securityhealthui" ||') | Out-Null
$methodLines.Add('`t`t       lower == "winstore" || lower == "calculator" ||') | Out-Null
$methodLines.Add('`t`t       lower == "smartscreen" || lower == "defender" || lower == "antimalware" ||') | Out-Null
$methodLines.Add('`t`t       lower == "trustedinstaller" || lower == "lsass" || lower == "csseuf" ||') | Out-Null
$methodLines.Add('`t`t       lower == "logonui" || lower == "winlogon" ||') | Out-Null
$methodLines.Add('`t`t       lower == "networkconnectedstatus" || lower == "deviceenabler" ||') | Out-Null
$methodLines.Add('`t`t       lower == "windowsupdater" || lower == "update" ||') | Out-Null
$methodLines.Add('`t`t       lower == "windowsdriver" || lower == "driversigningpolicy";') | Out-Null
$methodLines.Add("`t}") | Out-Null
$methodLines.Add("") | Out-Null

$replacement = "return false;" + [char]13 + [char]10 + "`t}`r`n" + ($methodLines -join "`r`n") + "`r`n`tprivate static bool IsCheatProcessOrPath(string baseName, string exePath)"

if ($content.Contains($searchFor)) {
    $content = $content.Replace($searchFor, $replacement)
    $newBytes = [System.Text.Encoding]::UTF8.GetBytes($content)
    [System.IO.File]::WriteAllBytes($file, $newBytes)
    Write-Host 'OK'
} else {
    Write-Host 'NOT FOUND'
}
$ErrorActionPreference = "Stop"
$exePath = "C:\Users\Wanta\Desktop\MCCheatChecker\MCCheatChecker\bin\MCCheatChecker.exe"
$asm = [System.Reflection.Assembly]::LoadFrom($exePath)
$dnsType = $asm.GetType("MCCheatChecker.DnsCacheAndNetworkSocketForensicsEngine", $true)
$flags = [System.Reflection.BindingFlags]"Public,NonPublic,Static"
$matchDomain = $dnsType.GetMethod("MatchCheatDomain", $flags)
if (-not $matchDomain) { throw "MatchCheatDomain not found" }

$hit = $matchDomain.Invoke($null, [object[]]@("cdn.systemdlc.com", "1.2.3.4"))
$miss = $matchDomain.Invoke($null, [object[]]@("cdn.modrinth.com", "1.2.3.4"))
if (-not $hit -or $miss) { throw "MatchCheatDomain failed (hit='$hit', miss='$miss')" }

Write-Host ("PASS: Synthetic DNS domain check -> cdn.systemdlc.com='{0}', cdn.modrinth.com=clean" -f $hit)

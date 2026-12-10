# Julia's Trainer Mod Loader (formerly Xbox Game Trainer), by edupode. Posts a release announcement to the Discord
# webhook in DISCORD_WEBHOOK (a repository secret): nobody is pinged (allowed_mentions empty, @everyone and @here
# taken out) and the text is cut under Discord's 2000 characters. -DryRun prints the request instead.
param(
    [Parameter(Mandatory = $true)][AllowEmptyString()][string]$Text,
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'
$t = ($Text -replace '@(everyone|here)', '$1').Trim()
if ($t.Length -eq 0) { Write-Error 'nothing to announce'; exit 2 }
if ($t.Length -gt 1990) { $t = $t.Substring(0, 1987) + '...' }
$body = @{ content = $t; allowed_mentions = @{ parse = @() } } | ConvertTo-Json -Depth 4 -Compress
if ($DryRun) { Write-Output $body; exit 0 }
if ([string]::IsNullOrEmpty($env:DISCORD_WEBHOOK)) { Write-Warning 'DISCORD_WEBHOOK is not set: nothing posted'; exit 0 }
Invoke-RestMethod -Uri $env:DISCORD_WEBHOOK -Method Post -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($body)) | Out-Null
Write-Output "announced ($($t.Length) characters)"

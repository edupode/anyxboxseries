# Posts a release's announcement (docs/ANNOUNCEMENT.md, as the release workflow writes it) to a Discord channel
# through a webhook, by hand: for when the release signer's webhook is gone (it answered 404 for 0.3.28).
# The webhook's address is asked here and typed by you: it is a secret, never saved and never put in a file.
#
#   .\scripts\announce-discord.ps1 -Tag v0.3.29 -Repo edupode/cold-project-vi
#
# A new webhook: in Discord, the channel's settings > Integrations > Webhooks > New Webhook > Copy Webhook URL.
# For the release workflow to post again by itself, give the signer the same address:
#   cd server\release-signer; npx wrangler secret put DISCORD_WEBHOOK
param([Parameter(Mandatory)][string]$Tag, [string]$Repo = 'edupode/cold-project-vi', [string]$Ref = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = $Tag.TrimStart('v') -replace '-.*$', ''
$text = [IO.File]::ReadAllText((Join-Path $root 'docs\ANNOUNCEMENT.md')).Replace('{tag}', $Tag).Replace('{version}', $version).Trim()
$text = $text.Replace('https://github.com/felicienradio/cold-project-vi/releases/latest', "https://github.com/$Repo/releases/tag/$Tag")
$text = ($text -replace '(?m)^\s*@everyone\s*$', '').TrimEnd()
$footer = Join-Path $root 'docs\ANNOUNCEMENT-FOOTER.md'
if (Test-Path $footer) { $text = $text + "`n`n" + [IO.File]::ReadAllText($footer).Trim() }
foreach ($lang in @(@{ file = 'ANNOUNCEMENT.pt.md'; label = 'Português' }, @{ file = 'ANNOUNCEMENT.fr.md'; label = 'Français' })) {
  if (Test-Path (Join-Path $root "docs\$($lang.file)")) { $text += "`n$($lang.label): https://github.com/$Repo/blob/$(if ($Ref) { $Ref } else { $Tag })/docs/$($lang.file)" }
}
if ($text.Length -gt 2000) { throw "The announcement has $($text.Length) characters; Discord takes 2000." }
"----- the message -----"; $text; "-----------------------"
$secure = Read-Host 'Webhook address (paste it; it is not shown)' -AsSecureString
$url = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
if ($url -notmatch '^https://(discord|discordapp)\.com/api/webhooks/') { throw 'That is not a Discord webhook address.' }
$body = @{ content = $text; allowed_mentions = @{ parse = @() } } | ConvertTo-Json -Depth 3
Invoke-RestMethod -Method Post -Uri $url -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($body)) | Out-Null
"Posted."

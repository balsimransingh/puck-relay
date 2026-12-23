# Updates every relay listed in serverinfo.txt (kept next to this script, never committed).
#   update-servers.ps1            install the current setup-relay.sh on each server
#   update-servers.ps1 -System    also install Ubuntu updates first
param([switch]$System)

$list = Join-Path $PSScriptRoot "serverinfo.txt"
$setup = Join-Path $PSScriptRoot "setup-relay.sh"
if (-not (Test-Path $list))  { throw "Create $list first. One server per line: name|ip" }
if (-not (Test-Path $setup)) { throw "setup-relay.sh not found next to this script." }

$failed = @()
foreach ($line in Get-Content $list) {
    $line = $line.Trim()
    if ($line -eq "" -or $line.StartsWith("#")) { continue }

    $name, $ip, $allow = $line.Split("|") | ForEach-Object { $_.Trim() }
    # Only plain IP addresses are accepted, so nothing else can reach the remote command.
    if ("$ip" -notmatch '^\d{1,3}(\.\d{1,3}){3}$' -or "$allow" -notmatch '^[\d\. ]*$') {
        Write-Warning "Skipping bad line: $line"
        $failed += $line
        continue
    }

    Write-Host "`n=== $name ($ip) ===" -ForegroundColor Cyan
    scp -o ConnectTimeout=10 $setup "root@${ip}:setup-relay.sh"
    if ($LASTEXITCODE -ne 0) { $failed += $name; continue }

    $command = 'sed -i ''s/\r$//'' setup-relay.sh && bash setup-relay.sh ' + $allow + ' && systemctl is-active puckrelay caddy'
    if ($System) {
        $command = 'apt-get update && DEBIAN_FRONTEND=noninteractive apt-get upgrade -y -o Dpkg::Options::=--force-confold && ' + $command
    }
    ssh -o ConnectTimeout=10 "root@$ip" $command
    if ($LASTEXITCODE -ne 0) { $failed += $name }
}

if ($failed) { Write-Warning ("Failed: " + ($failed -join ", ")) }
else { Write-Host "`nAll servers updated." -ForegroundColor Green }

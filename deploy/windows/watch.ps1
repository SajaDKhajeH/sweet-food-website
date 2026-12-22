<#
.SYNOPSIS
  Tells the operator on Telegram when something is wrong on the Windows host (docs/06-development/DEPLOYMENT.md, section 7).

.DESCRIPTION
  Meant to run every five minutes. Looks at the health addresses, new errors in the logs, the age of the backup and the
  free space. Writes to TELEGRAM_CHAT_ID as TELEGRAM_BOT_TOKEN when a problem begins, once a day while it lasts, and when
  all is well again. Exit code 0: nothing is wrong, 1: something is, 2: Telegram could not be told.
  It cannot tell that the whole server is off: that takes a probe from another network.
  Runs in Windows PowerShell 5.1 and later.

.EXAMPLE
  .\watch.ps1 -HealthUrl https://cms.example.ir/health/ready,https://shop.example.ir/health/ready -LogFolder D:\orak\cms\logs,D:\orak\public\logs -BackupFolder D:\orak-backup -StateFile D:\orak\watch.json
#>
[CmdletBinding()]
param(
    [string[]] $HealthUrl = @(),
    [string[]] $LogFolder = @(),
    [string] $BackupFolder,
    [Parameter(Mandatory)] [string] $StateFile,
    [int] $MaxBackupHours = 26,
    [int] $MinFreePercent = 20,

    # Errors in the logs since the last run before they are worth a message.
    [int] $MaxErrors = 5
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

# -File passes "a,b" as one text.
$HealthUrl = @($HealthUrl | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$LogFolder = @($LogFolder | ForEach-Object { $_ -split ',' } | Where-Object { $_ })

$now = [DateTime]::UtcNow
$since = $now.AddMinutes(-5)
$told = @()
$toldAt = [DateTime]::MinValue
if (Test-Path -LiteralPath $StateFile) {
    try {
        $state = Get-Content -LiteralPath $StateFile -Raw | ConvertFrom-Json
        $since = [DateTime]::new([long]$state.CheckedTicks, 'Utc')
        $told = @($state.Told)
        $toldAt = [DateTime]::new([long]$state.ToldTicks, 'Utc')
    }
    catch { Write-Warning 'The state file could not be read; starting anew' }
}

# The key stays the same while the numbers in the text change.
$problems = [ordered]@{}

foreach ($url in $HealthUrl) {
    $fine = $false
    foreach ($attempt in 1..3) {
        try {
            $fine = (Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 15).StatusCode -eq 200
        }
        catch { $fine = $false }
        if ($fine) { break }
        Start-Sleep -Seconds 5
    }
    if (-not $fine) { $problems["health $url"] = "$url is not healthy" }
}

foreach ($folder in $LogFolder) {
    $errors = 0
    $breaches = 0
    try {
        # Yesterday's file as well, for the first run after midnight.
        $files = Get-ChildItem -LiteralPath $folder -File -Filter '*.json' | Where-Object { $_.LastWriteTimeUtc -ge $since }
        foreach ($file in $files) {
            # The app has the file open.
            $stream = [IO.File]::Open($file.FullName, 'Open', 'Read', 'ReadWrite, Delete')
            $reader = [IO.StreamReader]::new($stream)
            try {
                while ($null -ne ($line = $reader.ReadLine())) {
                    if (-not ($line.Contains('"@l":"Error"') -or $line.Contains('"@l":"Fatal"'))) { continue }
                    if ($line -notmatch '"@t":"([^"]+)"') { continue }
                    $at = [DateTime]::Parse($Matches[1], [Globalization.CultureInfo]::InvariantCulture, 'AdjustToUniversal')
                    if ($at -le $since -or $at -gt $now) { continue }
                    $errors++
                    if ($line.Contains('TenantIsolationException')) { $breaches++ }
                }
            }
            finally { $reader.Dispose() }
        }
    }
    catch { $problems["logs $folder"] = "The logs in $folder cannot be read" }
    if ($breaches) { $problems["isolation $folder"] = "SEV-1: $breaches tenant isolation errors in $folder" }
    if ($errors -gt $MaxErrors) { $problems["errors $folder"] = "$errors errors since the last check in $folder" }
}

if ($BackupFolder) {
    $newest = Get-ChildItem -LiteralPath $BackupFolder -File -Filter '*.bak' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTimeUtc | Select-Object -Last 1
    if ($null -eq $newest) { $problems['backup'] = "There is no backup in $BackupFolder" }
    elseif ($newest.LastWriteTimeUtc -lt $now.AddHours(-$MaxBackupHours)) {
        $problems['backup'] = "The newest backup is from $($newest.LastWriteTime.ToString('yyyy-MM-dd HH:mm'))"
    }
}

foreach ($drive in [IO.DriveInfo]::GetDrives() | Where-Object { $_.DriveType -eq 'Fixed' -and $_.IsReady -and $_.TotalSize -gt 1GB }) {
    $free = [Math]::Floor(100 * $drive.AvailableFreeSpace / $drive.TotalSize)
    if ($free -lt $MinFreePercent) { $problems["disk $($drive.Name)"] = "Only $free % of disk $($drive.Name) is free" }
}

$keys = @($problems.Keys)
$new = @($keys | Where-Object { $told -notcontains $_ })
$text = $null
if ($new.Count -gt 0 -or ($keys.Count -gt 0 -and $toldAt -lt $now.AddHours(-24))) {
    $text = "ORAK on $([Environment]::MachineName):`n" + ($problems.Values -join "`n")
}
elseif ($keys.Count -eq 0 -and $told.Count -gt 0) { $text = "ORAK on $([Environment]::MachineName): all is well again" }

$sent = $true
if ($text) {
    Write-Output $text
    try {
        if (-not ($env:TELEGRAM_BOT_TOKEN -and $env:TELEGRAM_CHAT_ID)) { throw 'no address' }
        $api = if ($env:TELEGRAM_API) { $env:TELEGRAM_API } else { 'https://api.telegram.org' }
        Invoke-RestMethod -Method Post -TimeoutSec 30 -Uri "$api/bot$($env:TELEGRAM_BOT_TOKEN)/sendMessage" `
            -Body @{ chat_id = $env:TELEGRAM_CHAT_ID; text = $text } | Out-Null
        $toldAt = $now
    }
    catch {
        # Without its text, which may name the address with the token.
        Write-Warning 'Telegram could not be told'
        $sent = $false
    }
}

# What was not sent is new again next time, and the same errors are counted again.
$checked = if ($sent) { $now } else { $since }
$remember = if ($sent) { $keys } else { $told }
[pscustomobject]@{ CheckedTicks = "$($checked.Ticks)"; Told = @($remember); ToldTicks = "$($toldAt.Ticks)" } |
    ConvertTo-Json | Set-Content -LiteralPath $StateFile -Encoding UTF8

if (-not $sent) { exit 2 }
if ($keys.Count -gt 0) { exit 1 }
exit 0

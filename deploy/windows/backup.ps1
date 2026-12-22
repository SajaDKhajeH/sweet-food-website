<#
.SYNOPSIS
  Backs up the ORAK database and media folder on the Windows host (docs/06-development/DEPLOYMENT.md, section 6).

.DESCRIPTION
  Makes a checked full backup of the database, copies media files that are new, removes backups that are too old, and
  copies the result to a second place if one is given. Old backups are removed only after a new one was made and checked.
  Exit code 0 is success, 1 a failure; a failure is also sent to Telegram if TELEGRAM_BOT_TOKEN and TELEGRAM_CHAT_ID are
  set. Runs in Windows PowerShell 5.1 and later. Needs sqlcmd, and SQL Server must be able to write to -Target.

.EXAMPLE
  .\backup.ps1 -Server localhost -Database OrakWeb -MediaRoot D:\orak\media -Target D:\orak-backup
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Server,
    [Parameter(Mandatory)] [ValidatePattern('^[A-Za-z0-9_]+$')] [string] $Database,
    [Parameter(Mandatory)] [string] $MediaRoot,
    [Parameter(Mandatory)] [string] $Target,

    # Another disk or machine. The copies there are as readable as the originals: use a place only you can open.
    [string] $SecondTarget,

    [ValidateRange(1, 3650)] [int] $KeepDays = 14,
    [ValidateRange(1, 3650)] [int] $KeepDaysSecond = 30,

    # A SQL login; without one, Windows signs in. The password comes from the variable SQLCMDPASSWORD.
    [string] $SqlUser,

    # The folder of -Target as SQL Server sees it, if that differs.
    [string] $TargetForSqlServer = $Target
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Invoke-Sql([string] $query) {
    $arguments = @('-S', $Server, '-b', '-C', '-Q', $query)
    if ($SqlUser) { $arguments += @('-U', $SqlUser) } else { $arguments += '-E' }
    $output = (& sqlcmd @arguments | Out-String).Trim()
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd ended with exit code $LASTEXITCODE. $output" }
    Write-Verbose $output
}

# Stored files never change, so a file that is there with the same length is the same file.
function Copy-New([string] $from, [string] $to) {
    $root = (Resolve-Path -LiteralPath $from).ProviderPath.TrimEnd('\', '/')
    $count = 0
    Get-ChildItem -LiteralPath $root -Recurse -File -Force |
        Where-Object { $_.Name -notlike '*.partial' -and $_.Name -notlike '.health-*' } |
        ForEach-Object {
            $copy = Join-Path $to $_.FullName.Substring($root.Length + 1)
            $known = Get-Item -LiteralPath $copy -Force -ErrorAction SilentlyContinue
            if ($null -eq $known -or $known.Length -ne $_.Length) {
                New-Item -ItemType Directory -Force -Path (Split-Path $copy) | Out-Null
                Copy-Item -LiteralPath $_.FullName -Destination $copy -Force
                $count++
            }
        }
    $count
}

function Remove-Old([string] $folder, [int] $days) {
    $limit = (Get-Date).AddDays(-$days)
    Get-ChildItem -LiteralPath $folder -File -Filter "$Database-*.bak" |
        Where-Object { $_.LastWriteTime -lt $limit } |
        Remove-Item
}

try {
    if (-not (Test-Path -LiteralPath $MediaRoot -PathType Container)) { throw "There is no folder $MediaRoot" }
    $media = Join-Path $Target 'media'
    New-Item -ItemType Directory -Force -Path $media | Out-Null

    $name = "$Database-$(Get-Date -Format 'yyyyMMdd-HHmmss').bak"
    $file = Join-Path $Target $name
    $separator = if ($TargetForSqlServer.Contains('\')) { '\' } else { '/' }
    $disk = ($TargetForSqlServer.TrimEnd('\', '/') + $separator + $name).Replace("'", "''")
    Invoke-Sql "BACKUP DATABASE [$Database] TO DISK = N'$disk' WITH CHECKSUM, INIT"
    Invoke-Sql "RESTORE VERIFYONLY FROM DISK = N'$disk' WITH CHECKSUM"
    if (-not (Test-Path -LiteralPath $file)) { throw "SQL Server reported success, but there is no $file" }

    # After the database, so that every file a row names is in the copy.
    $files = Copy-New $MediaRoot $media
    Remove-Old $Target $KeepDays

    if ($SecondTarget) {
        New-Item -ItemType Directory -Force -Path (Join-Path $SecondTarget 'media') | Out-Null
        Copy-Item -LiteralPath $file -Destination (Join-Path $SecondTarget $name)
        Copy-New $media (Join-Path $SecondTarget 'media') | Out-Null
        Remove-Old $SecondTarget $KeepDaysSecond
    }

    Write-Output "Backup $name is complete, with $files new media files"
}
catch {
    $problem = "$_"
    if ($env:TELEGRAM_BOT_TOKEN -and $env:TELEGRAM_CHAT_ID) {
        try {
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            Invoke-RestMethod -Method Post -TimeoutSec 30 `
                -Uri "https://api.telegram.org/bot$($env:TELEGRAM_BOT_TOKEN)/sendMessage" `
                -Body @{ chat_id = $env:TELEGRAM_CHAT_ID; text = "ORAK: the backup of $Database FAILED on $([Environment]::MachineName). $problem" } | Out-Null
        }
        catch {
            # Without its text, which may name the address with the token.
            Write-Warning 'Telegram could not be told'
        }
    }

    [Console]::Error.WriteLine("The backup failed: $problem")
    exit 1
}

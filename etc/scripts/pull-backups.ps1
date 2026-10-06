<#
.SYNOPSIS
    Copies the daily backups of the ground station server to this computer (off-site copy, NFR-R8).

.DESCRIPTION
    Copies every backup folder (<date>_<time> with database.dump, blobs.tar.gz, SHA256SUMS) that is not here yet,
    checks its SHA-256 checksums and only then gives it its final name, so an interrupted copy is never mistaken for
    a backup. Copies older than -KeepDays days are removed here (the server keeps its own 14 days).

    Source: the server over SSH (-Server, uses the OpenSSH client of Windows and your SSH key), or a folder (-From),
    e.g. a USB drive or a network share with a copy of the backups.

    The backups contain personal data (KVKK, NFR-L5): keep them on an encrypted disk (BitLocker) of a team member
    with the Administrator role only, and delete them at the end of the project. See docs/deployment.md.

.EXAMPLE
    ./etc/scripts/pull-backups.ps1 -Server deploy@gs.example.com
    ./etc/scripts/pull-backups.ps1 -From E:\atmaca-backups -Destination D:\AtmacaBackups
#>
[CmdletBinding(DefaultParameterSetName = 'Ssh')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Ssh')]
    [string]$Server,
    [Parameter(ParameterSetName = 'Ssh')]
    [string]$RemoteDir = 'atmaca-ground-station/backups',
    [Parameter(Mandatory, ParameterSetName = 'Folder')]
    [string]$From,
    [string]$Destination = (Join-Path $HOME 'AtmacaBackups'),
    [int]$KeepDays = 30
)

$ErrorActionPreference = 'Stop'
$namePattern = '^20\d\d-\d\d-\d\d_\d{6}$'

function Test-Backup([string]$folder) {
    $sums = Join-Path $folder 'SHA256SUMS'
    if (-not (Test-Path $sums)) { return $false }
    $lines = @(Get-Content $sums | Where-Object { $_.Trim() })
    if ($lines.Count -lt 2) { return $false }
    foreach ($line in $lines) {
        if ($line -notmatch '^([0-9a-fA-F]{64})\s+\*?(.+)$') { return $false }
        $file = Join-Path $folder $Matches[2].Trim()
        if (-not (Test-Path $file)) { return $false }
        if ((Get-FileHash $file -Algorithm SHA256).Hash -ne $Matches[1].ToUpperInvariant()) { return $false }
    }
    return $true
}

New-Item -ItemType Directory -Force $Destination | Out-Null
$incoming = Join-Path $Destination '.incoming'
if (Test-Path $incoming) { Remove-Item $incoming -Recurse -Force }
New-Item -ItemType Directory $incoming | Out-Null

if ($PSCmdlet.ParameterSetName -eq 'Ssh') {
    $available = @(& ssh $Server "ls -1 '$RemoteDir'")
    if ($LASTEXITCODE -ne 0) { throw "Could not list $RemoteDir on $Server (ssh exit code $LASTEXITCODE)." }
}
else {
    $available = @(Get-ChildItem $From -Directory | ForEach-Object Name)
}
$available = @($available | ForEach-Object { "$_".Trim() } | Where-Object { $_ -match $namePattern } | Sort-Object)

$copied = 0
$failed = 0
foreach ($name in $available) {
    $target = Join-Path $Destination $name
    if (Test-Path $target) { continue }

    Write-Host "Copying $name ..."
    if ($PSCmdlet.ParameterSetName -eq 'Ssh') {
        & scp -r -p -q "${Server}:$RemoteDir/$name" $incoming
        if ($LASTEXITCODE -ne 0) { Write-Warning "scp failed for $name (exit code $LASTEXITCODE)"; $failed++; continue }
    }
    else {
        Copy-Item (Join-Path $From $name) $incoming -Recurse
    }

    $copy = Join-Path $incoming $name
    if (Test-Backup $copy) {
        Move-Item $copy $target
        $copied++
    }
    else {
        Write-Warning "$name failed the checksum test and was not kept."
        Remove-Item $copy -Recurse -Force
        $failed++
    }
}
Remove-Item $incoming -Recurse -Force

if ($KeepDays -gt 0) {
    $limit = (Get-Date).AddDays(-$KeepDays)
    Get-ChildItem $Destination -Directory | Where-Object { $_.Name -match $namePattern } | ForEach-Object {
        $taken = [datetime]::ParseExact($_.Name, 'yyyy-MM-dd_HHmmss', $null)
        if ($taken -lt $limit) {
            Remove-Item $_.FullName -Recurse -Force
            Write-Host "Removed the old copy $($_.Name)"
        }
    }
}

$kept = @(Get-ChildItem $Destination -Directory | Where-Object { $_.Name -match $namePattern })
Write-Host "Copied $copied new backup(s) to $Destination; $($kept.Count) backup(s) there now."
if ($failed -gt 0) { throw "$failed backup(s) could not be copied." }

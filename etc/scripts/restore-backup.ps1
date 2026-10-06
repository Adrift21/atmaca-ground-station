<#
.SYNOPSIS
    Opens a backup of the ground station server on this computer: the same data in the local development setup.

.DESCRIPTION
    Restores database.dump into the local PostgreSQL (the private cluster of local-db.ps1, connection string from
    src/Atmaca.GroundStation.Blazor/appsettings.secrets.json) and blobs.tar.gz into the local BLOB folder
    (%LOCALAPPDATA%\AtmacaGroundStation\blobs, or GroundStation:BlobStorage:BasePath). Nothing is deleted: the local
    database is renamed to <name>_before_<time> and the BLOB folder to blobs.before-<time>.

    -EnvFile: a copy of the server's .env. Its STRING_ENCRYPTION_PASSPHRASE is written to the local
    appsettings.secrets.json, so that encrypted settings of the server (e.g. the SMTP password) can be read.

    Afterwards run the DbMigrator (applies migrations that are newer than the backup) and start the application;
    the accounts and passwords are those of the server.

.EXAMPLE
    ./etc/scripts/restore-backup.ps1                                   # newest backup in ~/AtmacaBackups
    ./etc/scripts/restore-backup.ps1 -Backup 2026-11-20_030000 -EnvFile D:\secrets\atmaca.env
#>
param(
    [string]$Backup,
    [string]$BackupDir = (Join-Path $HOME 'AtmacaBackups'),
    [string]$EnvFile,
    [string]$Database,
    [string]$BlobPath,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$solutionRoot = Resolve-Path (Join-Path $PSScriptRoot '../..')
$secretsFile = Join-Path $solutionRoot 'src\Atmaca.GroundStation.Blazor\appsettings.secrets.json'
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'

# --- The backup -------------------------------------------------------------------------------------------------------
if (-not $Backup) {
    $newest = Get-ChildItem $BackupDir -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^20\d\d-\d\d-\d\d_\d{6}$' } | Sort-Object Name | Select-Object -Last 1
    if (-not $newest) { throw "No backup found in $BackupDir (copy them with pull-backups.ps1)." }
    $Backup = $newest.FullName
}
elseif (-not (Test-Path $Backup)) {
    $Backup = Join-Path $BackupDir $Backup
}
if (-not (Test-Path (Join-Path $Backup 'SHA256SUMS'))) { throw "$Backup is not a backup folder." }
$Backup = (Resolve-Path $Backup).Path
$name = Split-Path $Backup -Leaf

foreach ($line in Get-Content (Join-Path $Backup 'SHA256SUMS') | Where-Object { $_.Trim() }) {
    if ($line -notmatch '^([0-9a-fA-F]{64})\s+\*?(.+)$') { throw "Unreadable SHA256SUMS in $name." }
    $file = Join-Path $Backup $Matches[2].Trim()
    if ((Get-FileHash $file -Algorithm SHA256).Hash -ne $Matches[1].ToUpperInvariant()) { throw "Checksum mismatch: $file" }
}

# --- Local database and BLOB folder -----------------------------------------------------------------------------------
if (-not (Test-Path $secretsFile)) { throw "$secretsFile not found: run ./etc/scripts/local-db.ps1 start first." }
$secrets = Get-Content $secretsFile -Raw | ConvertFrom-Json
$connection = @{}
foreach ($pair in $secrets.ConnectionStrings.Default -split ';' | Where-Object { $_ -match '=' }) {
    $key, $value = $pair -split '=', 2
    $connection[$key.Trim().ToLowerInvariant()] = $value.Trim()
}
if (-not $Database) { $Database = $connection['database'] }
if (-not $BlobPath) {
    $configured = $secrets.GroundStation.BlobStorage.BasePath
    $BlobPath = if ($configured) { $configured } else { Join-Path $env:LOCALAPPDATA 'AtmacaGroundStation\blobs' }
}

$pgBin = $env:PG_BIN
if (-not $pgBin) {
    $installed = Get-ChildItem 'C:\Program Files\PostgreSQL' -Directory -ErrorAction SilentlyContinue |
        Sort-Object { [int]($_.Name -replace '\D', '') } -Descending | Select-Object -First 1
    if (-not $installed) { throw 'PostgreSQL binaries not found. Set PG_BIN to the bin folder of a PostgreSQL installation.' }
    $pgBin = Join-Path $installed.FullName 'bin'
}
$env:PGHOST = $connection['host']
$env:PGPORT = $connection['port']
$env:PGUSER = $connection['username']
$env:PGPASSWORD = $connection['password']

function Invoke-Psql([string]$sql) {
    $result = & (Join-Path $pgBin 'psql.exe') -d postgres -v ON_ERROR_STOP=1 -At -c $sql
    if ($LASTEXITCODE -ne 0) { throw "psql failed: $sql" }
    return $result
}

$quoted = '"' + $Database.Replace('"', '""') + '"'
$literal = "'" + $Database.Replace("'", "''") + "'"
$databaseExists = (Invoke-Psql "SELECT count(*) FROM pg_database WHERE datname = $literal") -eq '1'
$blobsExist = Test-Path $BlobPath
$keptDatabase = "${Database}_before_$stamp"
$keptBlobs = "blobs.before-$stamp"

Write-Host "Backup:   $Backup"
Write-Host ("Database: $Database on $($env:PGHOST):$($env:PGPORT)" + $(if ($databaseExists) { " (the current one is kept as $keptDatabase)" } else { '' }))
Write-Host ("Logs:     $BlobPath" + $(if ($blobsExist) { " (the current folder is kept as $keptBlobs)" } else { '' }))
if (-not $Force) {
    $answer = Read-Host 'Stop the application first. Type RESTORE to continue'
    if ($answer -ne 'RESTORE') { Write-Host 'Cancelled.'; return }
}

if ($databaseExists) {
    Invoke-Psql "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = $literal AND pid <> pg_backend_pid()" | Out-Null
    Invoke-Psql "ALTER DATABASE $quoted RENAME TO `"$keptDatabase`"" | Out-Null
}
Invoke-Psql "CREATE DATABASE $quoted" | Out-Null
& (Join-Path $pgBin 'pg_restore.exe') --no-owner --exit-on-error -d $Database (Join-Path $Backup 'database.dump')
if ($LASTEXITCODE -ne 0) { throw "pg_restore failed (exit code $LASTEXITCODE). The previous database is $keptDatabase." }

$extract = Join-Path ([IO.Path]::GetTempPath()) "atmaca-restore-$stamp"
New-Item -ItemType Directory $extract | Out-Null
& tar.exe -xzf (Join-Path $Backup 'blobs.tar.gz') -C $extract
if ($LASTEXITCODE -ne 0) { throw "tar failed (exit code $LASTEXITCODE)." }
if ($blobsExist) { Rename-Item $BlobPath $keptBlobs }
New-Item -ItemType Directory -Force (Split-Path $BlobPath) | Out-Null
Move-Item (Join-Path $extract 'blobs') $BlobPath
Remove-Item $extract -Recurse -Force

if ($EnvFile) {
    $line = Get-Content $EnvFile | Where-Object { $_ -match '^STRING_ENCRYPTION_PASSPHRASE=(.+)$' } | Select-Object -First 1
    if (-not $line) { throw "STRING_ENCRYPTION_PASSPHRASE not found in $EnvFile." }
    $passPhrase = ($line -split '=', 2)[1].Trim().Trim('"')
    $secrets | Add-Member -NotePropertyName StringEncryption -NotePropertyValue ([pscustomobject]@{ DefaultPassPhrase = $passPhrase }) -Force
    [IO.File]::WriteAllText($secretsFile, ($secrets | ConvertTo-Json -Depth 10))
    Write-Host "String encryption passphrase of the server written to $secretsFile"
}

Write-Host ''
Write-Host "Restored $name. Next:"
Write-Host '  dotnet run --project src/Atmaca.GroundStation.DbMigrator   # brings the schema up to the code of this checkout'
Write-Host '  dotnet run --project src/Atmaca.GroundStation.Blazor       # sign in with an account of the server'
if ($databaseExists -or $blobsExist) {
    Write-Host "Remove the kept copies when no longer needed: database $keptDatabase, folder $keptBlobs (if present)."
}

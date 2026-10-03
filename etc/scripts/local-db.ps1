<#
.SYNOPSIS
    Private PostgreSQL cluster for local development (no admin rights, no Docker, no change to an installed server).

.DESCRIPTION
    Uses the binaries of an installed PostgreSQL (C:\Program Files\PostgreSQL\<version>\bin or $env:PG_BIN).
    On the first "start" it creates a cluster in %LOCALAPPDATA%\AtmacaGroundStation\pgdata (outside OneDrive)
    with the superuser "atmaca" and a random password, listening on localhost:5433, and writes the connection
    string to appsettings.secrets.json of the DbMigrator and Blazor projects (both ignored by Git).

    The server runs as a normal user process: run "start" again after a reboot.
    To remove everything: run "stop" and delete %LOCALAPPDATA%\AtmacaGroundStation\pgdata.

.EXAMPLE
    ./etc/scripts/local-db.ps1 start
    ./etc/scripts/local-db.ps1 stop
    ./etc/scripts/local-db.ps1 status
#>
param(
    [ValidateSet('start', 'stop', 'status')]
    [string]$Command = 'start',
    [int]$Port = 5433
)

$ErrorActionPreference = 'Stop'

$solutionRoot = Resolve-Path (Join-Path $PSScriptRoot '../..')
$dataDir = Join-Path $env:LOCALAPPDATA 'AtmacaGroundStation\pgdata'
$user = 'atmaca'
$database = 'AtmacaGroundStation'

$pgBin = $env:PG_BIN
if (-not $pgBin) {
    $installed = Get-ChildItem 'C:\Program Files\PostgreSQL' -Directory -ErrorAction SilentlyContinue |
        Sort-Object { [int]($_.Name -replace '\D', '') } -Descending | Select-Object -First 1
    if (-not $installed) { throw 'PostgreSQL binaries not found. Set PG_BIN to the bin folder of a PostgreSQL installation.' }
    $pgBin = Join-Path $installed.FullName 'bin'
}
$pgCtl = Join-Path $pgBin 'pg_ctl.exe'

function Write-Secrets([string]$connectionString) {
    $json = "{`n  `"ConnectionStrings`": {`n    `"Default`": `"$connectionString`"`n  }`n}`n"
    foreach ($project in 'Atmaca.GroundStation.DbMigrator', 'Atmaca.GroundStation.Blazor') {
        $file = Join-Path $solutionRoot "src\$project\appsettings.secrets.json"
        $existing = if (Test-Path $file) { (Get-Content $file -Raw).Trim() } else { '' }
        if ($existing -eq '' -or $existing -match '^\{\s*\}$') {
            [IO.File]::WriteAllText($file, $json)
            Write-Host "Connection string written to $file"
        }
        else {
            Write-Warning "$file is not empty; add this connection string yourself: $connectionString"
        }
    }
}

function Initialize-Cluster {
    Write-Host "Creating a PostgreSQL cluster in $dataDir ..."
    New-Item -ItemType Directory -Force (Split-Path $dataDir) | Out-Null
    $password = [guid]::NewGuid().ToString('N')
    $pwFile = New-TemporaryFile
    try {
        [IO.File]::WriteAllText($pwFile.FullName, $password)
        & (Join-Path $pgBin 'initdb.exe') -D $dataDir -U $user "--pwfile=$($pwFile.FullName)" -A scram-sha-256 -E UTF8 --no-locale | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "initdb failed with exit code $LASTEXITCODE" }
    }
    finally {
        Remove-Item $pwFile.FullName -Force
    }
    Add-Content (Join-Path $dataDir 'postgresql.conf') "`n# ATMACA local development`nport = $Port`nlisten_addresses = 'localhost'`n"
    Write-Secrets "Host=localhost;Port=$Port;Database=$database;Username=$user;Password=$password"
}

switch ($Command) {
    'start' {
        if (-not (Test-Path (Join-Path $dataDir 'PG_VERSION'))) { Initialize-Cluster }
        & $pgCtl -D $dataDir status | Out-Null
        if ($LASTEXITCODE -eq 0) { Write-Host "Already running on localhost:$Port."; break }
        # Started through the shell (hidden window) so that the server does not inherit this console's
        # output handles; otherwise a caller that captures the output would wait for the server to exit.
        $log = Join-Path $dataDir 'server.log'
        Start-Process -FilePath $pgCtl -ArgumentList @('-D', "`"$dataDir`"", '-l', "`"$log`"", 'start') -WindowStyle Hidden
        $running = $false
        foreach ($attempt in 1..30) {
            Start-Sleep -Seconds 1
            & $pgCtl -D $dataDir status | Out-Null
            if ($LASTEXITCODE -eq 0) { $running = $true; break }
        }
        if (-not $running) { throw "PostgreSQL did not start; see $log" }
        Write-Host "PostgreSQL is running on localhost:$Port (user $user). Next: dotnet run --project src/Atmaca.GroundStation.DbMigrator"
    }
    'stop' {
        & $pgCtl -D $dataDir -m fast -w stop | Out-Host
    }
    'status' {
        & $pgCtl -D $dataDir status | Out-Host
    }
}

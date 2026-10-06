# Deployment of the ground station

How to install, update, back up and restore the ATMACA ground station with Docker Compose (NFR-K2, NFR-R8). The same
definition runs on the cloud virtual machine of the demonstration and on a development machine with Docker Desktop.

## What runs

`docker-compose.yml` defines the complete system; `Dockerfile` builds the two images of the project.

| Service | Image | Purpose |
|---|---|---|
| `db` | `postgres:18` | Database (volume `db`). Not reachable from outside. |
| `migrator` | built (`migrator`) | Applies the database migrations and seeds the reference data (and, with `DEMO_DATA=true`, the mock-up data), then exits. Runs on every start, before the app. |
| `app` | built (`app`) | Blazor Server application on port 8080 (inside the network only). Contains INAV's `blackbox_decode` 9.0.0, built unmodified from the blackbox-tools release source and run as a separate program (NFR-L6). |
| `tiles` | `nginx:stable-alpine` | Cache for OpenStreetMap tiles shared by all users (NFR-E3). |
| `proxy` | `caddy:2` | HTTPS on ports 80/443 with automatic certificates; forwards `/tiles/*` to `tiles`, everything else to `app`. |
| `backup` | `postgres:18` | Daily backup of the database and the original log files to `./backups` (`etc/docker/backup.sh`). |

Volumes: `db` (database), `appdata` (original log files in `blobs/`, token certificate and cookie keys in `keys/`),
`applogs` (application log files, 31 days), `tiles` (tile cache, at most 2 GB), `caddy-data` (TLS certificates).
The backups are a folder of the repository checkout (`./backups`, ignored by Git) so they are easy to copy elsewhere.

## Server requirements

- Linux VM, e.g. Ubuntu 24.04 LTS, x86-64 or ARM64; 2 vCPU, 4 GB RAM and 40 GB disk are enough for the team.
- Docker Engine with the Compose plugin (`docker compose version` ≥ 2.20): https://docs.docker.com/engine/install/
- A DNS name pointing to the VM (for the Let's Encrypt certificate). Firewall: allow 22 (SSH), 80 and 443 (TCP, and
  443/UDP for HTTP/3) only.
- KVKK (NFR-L5): the database holds personal data (names, flight locations and times). Prefer a provider region in
  Turkey; storing the data abroad is a cross-border transfer and needs a decision of the team (and the consent text).

## First installation

```sh
git clone https://github.com/Adrift21/atmaca-ground-station.git
cd atmaca-ground-station
sh etc/docker/new-env.sh gs.example.com    # your DNS name; creates .env with random secrets
docker compose up -d --build               # the first build takes several minutes
docker compose ps                          # all services "running"/"healthy", migrator "exited (0)"
```

Open `https://gs.example.com` and sign in as `admin` with the initial password that `new-env.sh` printed
(`INITIAL_PASSWORD` in `.env`). Every seeded account (admin and, with demo data, kaan, umut, ali, supervisor) must
change this password at the first login; create the real accounts on the Users page.

**Keep a copy of `.env` in a safe place** (password manager), not on the VM only. Its secrets are needed to use a
restored database: `STRING_ENCRYPTION_PASSPHRASE` decrypts encrypted settings, and `POSTGRES_PASSWORD` only takes
effect when the database volume is created – changing it later does not change the database password.

## Configuration (`.env`)

| Variable | Default | Meaning |
|---|---|---|
| `SITE_ADDRESS` | `localhost` | DNS name of the server. `localhost` uses a certificate of Caddy's local CA (browser warning). |
| `POSTGRES_PASSWORD` | random | Database password (set once, see above). |
| `INITIAL_PASSWORD` | random | Initial password of the seeded accounts (at least 6 characters). |
| `STRING_ENCRYPTION_PASSPHRASE` | random | ABP string encryption (encrypted settings). |
| `OPENIDDICT_CERT_PASSPHRASE` | random | Protects the token signing certificate, created on the first start in `appdata/keys`. |
| `DEMO_DATA` | `true` | Seeds the mock-up data (marked synthetic, not counted on the dashboard by default). Setting it to `false` later does not remove data that was already seeded. |
| `TZ` | `Europe/Istanbul` | Time zone of the log files and the backup schedule (the database stores UTC). |
| `BACKUP_TIME`, `BACKUP_KEEP_DAYS` | `03:00`, `14` | Daily backup time and how long backups are kept. |
| `TILE_UPSTREAM`, `TILE_USER_AGENT` | OpenStreetMap | Tile server behind the cache and the User-Agent sent to it (the OSM policy asks for one that identifies the application). |

The application refuses to start outside development when a secret is missing or has a publicly known value.

## Updating

```sh
git pull
docker compose up -d --build    # rebuilds the images; the migrator applies new migrations before the app starts
docker compose pull             # from time to time: security updates of postgres, nginx and caddy (then up -d again)
```

Users stay signed in across updates (the cookie keys are on the `appdata` volume).

## Backups (NFR-R8)

The `backup` service makes one backup when it starts without a recent one, then one per day at `BACKUP_TIME`. Each
backup is a folder `./backups/<date>_<time>/` with `database.dump` (pg_dump, custom format), `blobs.tar.gz` (the
original log files) and `SHA256SUMS`. Folders older than `BACKUP_KEEP_DAYS` days are removed. The service is
"unhealthy" when the newest backup is older than 26 hours.

```sh
docker compose run --rm backup now            # backup now
docker compose run --rm backup list           # backups, newest first
docker compose run --rm backup restore-test   # restore test of the newest backup (or: restore-test <name>)
```

**Restore test** (required once before the final demonstration): checks the checksums, restores the dump into a scratch
database `atmaca_restore_test`, prints the latest migration and the row counts of the main tables, and checks that
every original log file the database refers to is in the archive. The live data is not touched; the scratch database
is dropped afterwards. Record the date and output of the test for the report. CI runs the same test on every push.

**Off-site copy:** the backups are on the same VM as the data and are lost with it. Copy them regularly to another
machine, e.g. from a team member's computer: `scp -r user@gs.example.com:atmaca-ground-station/backups ./atmaca-backups`
(or use the provider's volume snapshots in addition).

**Restore** (replaces the live database and original log files):

```sh
docker compose stop app
docker compose run --rm backup restore 2026-11-20_030000   # asks for confirmation ("RESTORE")
docker compose up -d                                        # migrator brings an older backup up to date
```

The previous log files are kept in the data volume as `blobs.before-restore-<time>` until you delete them. On a new VM,
restore `.env` first (same secrets), then start the system, then restore the backup as above.

## Operation

- Status: `docker compose ps`; health of the application: `https://gs.example.com/health-status`.
- Logs: `docker compose logs -f app` (container logs, 5 × 10 MB per service); application log files with 31 days of
  history in the `applogs` volume.
- Decoder: `docker compose exec app blackbox_decode --version`.
- Stop: `docker compose down` (keeps all volumes). `docker compose down --volumes` **deletes all data**.

## Security notes

- Secrets live in `.env` (mode 600, ignored by Git) and never in the images: `.dockerignore` excludes
  `appsettings.secrets.json`, `*.pfx` and `.env`.
- Only the proxy publishes ports. The app trusts the `X-Forwarded-*` headers of any address because its port is reachable
  from the container network only; never publish port 8080.
- The cookie keys and the token certificate are stored unencrypted in the `appdata` volume (ASP.NET Core logs a
  warning about it); the volume is readable by root only. Access to the VM is access to all data: SSH keys only.
- `/swagger` and `/health-ui` are reachable without login (API calls themselves require authentication).

## Licences of the packaged software

blackbox-tools (GPL-3.0) is built unmodified from
`https://github.com/iNavFlight/blackbox-tools/archive/refs/tags/v9.0.0.tar.gz` (SHA-256 in `Dockerfile`); its licence
is in the image at `/usr/share/doc/blackbox-tools/LICENSE`. If the image is ever given to others, the same source must be
offered with it. Caddy: Apache-2.0; nginx: BSD-2-Clause; PostgreSQL: PostgreSQL Licence.

## Docker on a development machine

Docker Desktop (Windows: with WSL 2). In Git Bash: `sh etc/docker/new-env.sh` (site `localhost`), then
`docker compose up -d --build` and open https://localhost (accept the certificate warning, or trust Caddy's root
certificate from the `caddy-data` volume). Ports 80 and 443 must be free. The usual development setup (README,
`dotnet run`) is independent of this.

## Troubleshooting

- **No certificate:** the DNS name must point to the VM and ports 80/443 must be reachable; see `docker compose logs proxy`.
- **App does not start, migrator exited with an error:** `docker compose logs migrator` (e.g. the database is not
  reachable, or `INITIAL_PASSWORD` is shorter than 6 characters).
- **App exits with "The setting … is required":** a variable is missing in `.env`; compare with `.env.example`.
- **Map without tiles:** `docker compose logs tiles`; the tile server must be reachable from the VM.

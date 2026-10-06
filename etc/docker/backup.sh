#!/usr/bin/env bash
# Backup of the ground station (NFR-R8): PostgreSQL dump + original log files (BLOB storage), one folder per run in
# /backups (bind mount ./backups), kept for BACKUP_KEEP_DAYS days. Runs in the "backup" service (postgres image, so
# pg_dump matches the server). Commands:
#
#   daemon               default: a backup at start when the last one is older than a day, then daily at BACKUP_TIME
#   now                  one backup now
#   list                 backups, newest first
#   check                health check: succeeds when the newest backup is younger than 26 hours
#   restore-test [name]  restores a backup into a scratch database and checks it; live data is not touched
#   restore <name>       replaces the live database and log files with a backup (stop the app first)
#
#   docker compose run --rm --no-deps backup restore-test   # e.g. (name defaults to the newest backup)
set -euo pipefail

BACKUP_DIR=${BACKUP_DIR:-/backups}
BLOB_ROOT=${BLOB_ROOT:-/var/lib/atmaca}
BACKUP_TIME=${BACKUP_TIME:-03:00}
BACKUP_KEEP_DAYS=${BACKUP_KEEP_DAYS:-14}
SCRATCH_DB=atmaca_restore_test

log() { echo "$(date '+%Y-%m-%d %H:%M:%S %Z') $*"; }

newest() {
  find "$BACKUP_DIR" -mindepth 1 -maxdepth 1 -type d -name '20*' -printf '%f\n' 2>/dev/null | sort | tail -n 1 || true
}

backup_now() {
  local name dir
  name=$(date +%Y-%m-%d_%H%M%S)
  dir="$BACKUP_DIR/.$name.partial"
  mkdir -p "$dir"
  log "backup $name: database"
  pg_dump --format=custom --compress=6 --file="$dir/database.dump"
  log "backup $name: original log files"
  if [ -d "$BLOB_ROOT/blobs" ]; then
    tar -C "$BLOB_ROOT" -czf "$dir/blobs.tar.gz" blobs
  else
    tar -czf "$dir/blobs.tar.gz" -T /dev/null
  fi
  (cd "$dir" && sha256sum database.dump blobs.tar.gz > SHA256SUMS)
  mv "$dir" "$BACKUP_DIR/$name"   # complete backups only ever appear under their final name
  log "backup $name: done ($(du -sh "$BACKUP_DIR/$name" | cut -f1))"
  prune
}

prune() {
  find "$BACKUP_DIR" -mindepth 1 -maxdepth 1 -type d -name '20*' -mtime +"$BACKUP_KEEP_DAYS" -print \
    -exec rm -rf {} + | sed 's/^/removed old backup /'
  find "$BACKUP_DIR" -mindepth 1 -maxdepth 1 -type d -name '.*.partial' -mmin +720 -exec rm -rf {} +
}

seconds_until_next_run() {
  local now next
  now=$(date +%s)
  next=$(date -d "today $BACKUP_TIME" +%s)
  [ "$next" -gt "$now" ] || next=$(date -d "tomorrow $BACKUP_TIME" +%s)
  echo $((next - now))
}

# Each backup runs as its own process: with "|| ..." bash would ignore "set -e" inside the function, and a failed
# pg_dump could end up as a backup that looks complete.
run_backup() { bash "$0" now || log "ERROR: backup failed"; }

daemon() {
  mkdir -p "$BACKUP_DIR"
  log "backup service: daily at $BACKUP_TIME ($(date +%Z)), keeping $BACKUP_KEEP_DAYS days in ./backups"
  check >/dev/null 2>&1 || run_backup
  while true; do
    sleep "$(seconds_until_next_run)"
    run_backup
  done
}

check() {
  local name
  name=$(newest)
  [ -n "$name" ] || { echo "no backup yet"; return 1; }
  if [ -n "$(find "$BACKUP_DIR/$name" -maxdepth 0 -mmin -1560)" ]; then
    echo "newest backup: $name"
  else
    echo "newest backup $name is older than 26 hours"
    return 1
  fi
}

resolve() {
  local name=${1:-$(newest)}
  [ -n "$name" ] && [ -d "$BACKUP_DIR/$name" ] || { echo "backup not found: ${1:-<none>}" >&2; exit 1; }
  echo "$name"
}

verify_checksums() {
  (cd "$BACKUP_DIR/$1" && sha256sum --check --quiet SHA256SUMS) || { echo "checksum mismatch in $1" >&2; exit 1; }
}

restore_test() {
  local name dir missing=0 blob
  name=$(resolve "${1:-}")
  dir="$BACKUP_DIR/$name"
  log "restore test of $name"
  verify_checksums "$name"

  psql -q -d postgres -c "DROP DATABASE IF EXISTS $SCRATCH_DB WITH (FORCE)" -c "CREATE DATABASE $SCRATCH_DB"
  trap 'psql -q -d postgres -c "DROP DATABASE IF EXISTS '"$SCRATCH_DB"' WITH (FORCE)"' EXIT
  pg_restore --no-owner --exit-on-error --dbname="$SCRATCH_DB" "$dir/database.dump"

  psql -d "$SCRATCH_DB" -At -F ' ' -c "
    SELECT 'migration ' || max(\"MigrationId\") FROM \"__EFMigrationsHistory\";
    SELECT 'users ' || count(*) FROM \"AbpUsers\";
    SELECT 'pilots ' || count(*) FROM \"AppPilots\";
    SELECT 'flight-logs ' || count(*) FROM \"AppFlightLogs\";
    SELECT 'flights ' || count(*) FROM \"AppFlights\";
    SELECT 'telemetry-samples ' || count(*) FROM \"AppTelemetrySamples\";
    SELECT 'test-sessions ' || count(*) FROM \"AppTestSessions\";
    SELECT 'parameter-sets ' || count(*) FROM \"AppSafetyParameterSets\";" | sed 's/^/  /'

  # Every stored original log file referenced by the database must be in the archive (demo logs have none).
  tar -tzf "$dir/blobs.tar.gz" > /tmp/blob-list
  while IFS= read -r blob; do
    grep -qxF "blobs/host/flight-logs/$blob" /tmp/blob-list || { echo "  missing in archive: $blob"; missing=$((missing + 1)); }
  done < <(psql -d "$SCRATCH_DB" -At -c "SELECT \"BlobName\" FROM \"AppFlightLogs\" WHERE \"BlobName\" NOT LIKE 'demo/%'" \
    | tr -d '\r')
  [ "$missing" -eq 0 ] || { echo "restore test FAILED: $missing original log file(s) missing" >&2; exit 1; }

  log "restore test of $name passed (scratch database dropped)"
}

restore() {
  local name stamp
  name=$(resolve "${1:?usage: restore <name> (see list)}")
  verify_checksums "$name"
  echo "This replaces the live database and original log files with backup $name."
  echo "Stop the app first: docker compose stop app"
  read -r -p "Type RESTORE to continue: " answer
  [ "$answer" = "RESTORE" ] || { echo "cancelled"; exit 1; }

  stamp=$(date +%Y-%m-%d_%H%M%S)
  log "restoring $name"
  psql -q -d postgres -c "DROP DATABASE IF EXISTS $PGDATABASE WITH (FORCE)" -c "CREATE DATABASE $PGDATABASE"
  pg_restore --no-owner --exit-on-error --dbname="$PGDATABASE" "$BACKUP_DIR/$name/database.dump"
  if [ -d "$BLOB_ROOT/blobs" ]; then
    mv "$BLOB_ROOT/blobs" "$BLOB_ROOT/blobs.before-restore-$stamp"
    log "previous log files kept in the data volume as blobs.before-restore-$stamp"
  fi
  tar -C "$BLOB_ROOT" -xzf "$BACKUP_DIR/$name/blobs.tar.gz"
  log "restored $name; start the system again: docker compose up -d"
}

case "${1:-daemon}" in
  daemon) daemon ;;
  now) mkdir -p "$BACKUP_DIR" && backup_now ;;
  list) ls -1 "$BACKUP_DIR" 2>/dev/null | grep '^20' | sort -r || echo "no backups" ;;
  check) check ;;
  restore-test) restore_test "${2:-}" ;;
  restore) restore "${2:-}" ;;
  *) sed -n '2,13p' "$0"; exit 2 ;;
esac

#!/bin/sh
# Creates .env for docker-compose.yml from .env.example with random secrets. Run once, from any directory:
#   sh etc/docker/new-env.sh [site-address]      e.g. gs.example.com (default: localhost)
# Demo data (with the demo accounts kaan, umut, ali, ...) is only switched on for localhost: on a server the team
# creates its real accounts, and turning the demo data off after the first start would not remove it.
set -eu
cd "$(dirname "$0")/../.."

if [ -e .env ]; then
  echo ".env exists already. Its secrets belong to the existing data: edit it instead of creating a new one." >&2
  exit 1
fi

secret() { head -c 64 /dev/urandom | base64 | tr -dc 'A-Za-z0-9' | head -c "$1"; }

site=${1:-localhost}
case "$site" in
  localhost|127.0.0.1) demo=true ;;
  *) demo=false ;;
esac

umask 077
sed -e "s|^SITE_ADDRESS=.*|SITE_ADDRESS=$site|" \
    -e "s|^POSTGRES_PASSWORD=.*|POSTGRES_PASSWORD=$(secret 32)|" \
    -e "s|^INITIAL_PASSWORD=.*|INITIAL_PASSWORD=$(secret 16)-Aa1|" \
    -e "s|^STRING_ENCRYPTION_PASSPHRASE=.*|STRING_ENCRYPTION_PASSPHRASE=$(secret 32)|" \
    -e "s|^OPENIDDICT_CERT_PASSPHRASE=.*|OPENIDDICT_CERT_PASSPHRASE=$(secret 32)|" \
    -e "s|^DEMO_DATA=.*|DEMO_DATA=$demo|" \
    .env.example > .env

echo "Created .env for https://$site"
if [ "$demo" = true ]; then
  echo "Demo data: on (demo accounts kaan, umut, ali, supervisor, test). Initial password of admin and the demo"
  echo "accounts: $(sed -n 's/^INITIAL_PASSWORD=//p' .env)"
else
  echo "Demo data: off. Initial password of admin: $(sed -n 's/^INITIAL_PASSWORD=//p' .env)"
  echo "To show the demo data on this server instead, set DEMO_DATA=true in .env BEFORE the first start."
fi
echo "Keep a copy of .env in a safe place; never commit it."

#!/bin/sh
# Creates .env for docker-compose.yml from .env.example with random secrets. Run once, from any directory:
#   sh etc/docker/new-env.sh [site-address]      e.g. gs.example.com (default: localhost)
set -eu
cd "$(dirname "$0")/../.."

if [ -e .env ]; then
  echo ".env exists already. Its secrets belong to the existing data: edit it instead of creating a new one." >&2
  exit 1
fi

secret() { head -c 64 /dev/urandom | base64 | tr -dc 'A-Za-z0-9' | head -c "$1"; }

site=${1:-localhost}
umask 077
sed -e "s|^SITE_ADDRESS=.*|SITE_ADDRESS=$site|" \
    -e "s|^POSTGRES_PASSWORD=.*|POSTGRES_PASSWORD=$(secret 32)|" \
    -e "s|^INITIAL_PASSWORD=.*|INITIAL_PASSWORD=$(secret 16)-Aa1|" \
    -e "s|^STRING_ENCRYPTION_PASSPHRASE=.*|STRING_ENCRYPTION_PASSPHRASE=$(secret 32)|" \
    -e "s|^OPENIDDICT_CERT_PASSPHRASE=.*|OPENIDDICT_CERT_PASSPHRASE=$(secret 32)|" \
    .env.example > .env

echo "Created .env for https://$site"
echo "Initial password of admin and the demo accounts: $(sed -n 's/^INITIAL_PASSWORD=//p' .env)"
echo "Keep a copy of .env in a safe place; never commit it."

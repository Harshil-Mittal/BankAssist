#!/usr/bin/env bash
# Prepares a local environment: creates the database and stores secrets with "dotnet user-secrets",
# which keeps them outside the repository. Safe to run again: existing secrets are kept.
set -euo pipefail
cd "$(dirname "$0")/../backend/BankAssist.Api"

DB_NAME=bankassist
DB_USER="${PGUSER:-$(whoami)}"
DB_HOST="${PGHOST:-localhost}"

if ! psql -h "$DB_HOST" -U "$DB_USER" -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname='$DB_NAME'" | grep -q 1; then
  createdb -h "$DB_HOST" -U "$DB_USER" "$DB_NAME"
  echo "Created database $DB_NAME"
fi

existing="$(dotnet user-secrets list 2>/dev/null || true)"
set_if_missing() { # key value
  if ! grep -q "^$1 = " <<<"$existing"; then
    dotnet user-secrets set "$1" "$2" >/dev/null
    echo "Set $1"
  fi
}
set_if_missing "ConnectionStrings:Default" "Host=$DB_HOST;Database=$DB_NAME;Username=$DB_USER"
set_if_missing "Jwt:Key" "$(openssl rand -base64 48)"
set_if_missing "Seed:DemoPassword" "Demo-$(openssl rand -hex 6)-Aa1"

echo
echo "Demo password for admin@, agent@ and customer@bankassist.example:"
dotnet user-secrets list | sed -n 's/^Seed:DemoPassword = /  /p'

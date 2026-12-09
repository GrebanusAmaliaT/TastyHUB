#!/usr/bin/env bash
# Readuce aplicatia la starea de demo: sterge baza de date si fotografiile incarcate,
# apoi API-ul recreeaza schema si reface seed-ul la urmatoarea pornire.
# Utilizare: scripts/reset-demo.sh   (opriti mai intai API-ul daca ruleaza)
set -euo pipefail
source "$(dirname "$0")/common.sh"
"$ROOT/scripts/dev-db.sh" start >/dev/null
DB="${1:-tastyhub}"
echo "[reset] Sterg baza de date $DB"
psql_cmd -h localhost -U postgres -d postgres -v ON_ERROR_STOP=1 -q \
  -c "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '$DB' AND pid <> pg_backend_pid();" \
  -c "DROP DATABASE IF EXISTS \"$DB\";" >/dev/null
rm -rf "$ROOT/server/.images" "$ROOT/server/.mail"
echo "[reset] Gata. Porniti din nou aplicatia (scripts/dev.sh) — seed-ul se reface automat."

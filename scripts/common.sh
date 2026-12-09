#!/usr/bin/env bash
# Variabile comune pentru scripturile locale (sursat de celelalte scripturi).
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export PATH="$DOTNET_ROOT:$HOME/.dotnet/tools:$PATH"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
PGCLIENT="$ROOT/tools/pgclient/bin"
PG_CONN_DB="${PG_DB:-tastyhub}"
export PGPASSWORD="${PGPASSWORD:-postgres}"

psql_cmd() {
  if command -v psql >/dev/null 2>&1; then psql "$@"; elif [ -x "$PGCLIENT/psql" ]; then "$PGCLIENT/psql" "$@";
  else echo "psql nu este disponibil (rulati scripts/setup-local.sh)" >&2; return 1; fi
}
pg_dump_cmd() {
  if [ -x "$PGCLIENT/pg_dump" ]; then "$PGCLIENT/pg_dump" "$@"; elif command -v pg_dump >/dev/null 2>&1; then pg_dump "$@";
  else echo "pg_dump nu este disponibil (rulati scripts/setup-local.sh)" >&2; return 1; fi
}
pg_restore_cmd() {
  if [ -x "$PGCLIENT/pg_restore" ]; then "$PGCLIENT/pg_restore" "$@"; elif command -v pg_restore >/dev/null 2>&1; then pg_restore "$@";
  else echo "pg_restore nu este disponibil" >&2; return 1; fi
}

# Oprește un proces împreună cu toți descendenții lui (dotnet run / npx pornesc procese copil).
kill_tree() {
  local pid="$1" child
  for child in $(pgrep -P "$pid" 2>/dev/null); do kill_tree "$child"; done
  kill "$pid" 2>/dev/null || true
}

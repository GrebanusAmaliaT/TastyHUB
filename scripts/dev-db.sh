#!/usr/bin/env bash
# Porneste / opreste PostgreSQL 18 portabil (fara Docker, fara drepturi de admin).
# Utilizare: scripts/dev-db.sh start|stop|status|reset
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PGPKG="$ROOT/tools/pg/node_modules/@embedded-postgres/darwin-arm64"
PGBIN="$PGPKG/native/bin"
PGDATA="$ROOT/.pgdata"
PGPORT="${PGPORT:-5432}"
LOG="$ROOT/.pgdata.log"

ensure_binaries() {
  if [ ! -x "$PGBIN/postgres" ]; then
    echo "[dev-db] Instalez binarele PostgreSQL portabile (npm @embedded-postgres/darwin-arm64)..."
    mkdir -p "$ROOT/tools/pg"
    (cd "$ROOT/tools/pg" && [ -f package.json ] || (cd "$ROOT/tools/pg" && npm init -y >/dev/null))
    (cd "$ROOT/tools/pg" && npm install --no-audit --no-fund @embedded-postgres/darwin-arm64@18.7.0-beta.19 >/dev/null)
    node "$PGPKG/scripts/hydrate-symlinks.js"
  fi
}

init_cluster() {
  if [ ! -f "$PGDATA/PG_VERSION" ]; then
    echo "[dev-db] Initializez clusterul in $PGDATA"
    local pw; pw="$(mktemp)"; echo "postgres" > "$pw"
    "$PGBIN/initdb" -D "$PGDATA" -U postgres --pwfile="$pw" -A scram-sha-256 -E UTF8 --locale=C >/dev/null
    rm -f "$pw"
    echo "listen_addresses = 'localhost'" >> "$PGDATA/postgresql.conf"
    echo "port = $PGPORT" >> "$PGDATA/postgresql.conf"
  fi
}

case "${1:-start}" in
  start)
    ensure_binaries; init_cluster
    if "$PGBIN/pg_ctl" -D "$PGDATA" status >/dev/null 2>&1; then echo "[dev-db] deja pornit (port $PGPORT)"; exit 0; fi
    "$PGBIN/pg_ctl" -D "$PGDATA" -l "$LOG" -o "-p $PGPORT" -w start >/dev/null
    echo "[dev-db] PostgreSQL pornit pe localhost:$PGPORT (user postgres / parola postgres)";;
  stop)
    "$PGBIN/pg_ctl" -D "$PGDATA" -m fast stop >/dev/null 2>&1 && echo "[dev-db] oprit" || echo "[dev-db] nu rula";;
  status)
    "$PGBIN/pg_ctl" -D "$PGDATA" status;;
  reset)
    "$PGBIN/pg_ctl" -D "$PGDATA" -m fast stop >/dev/null 2>&1 || true
    rm -rf "$PGDATA"; "$0" start;;
  *) echo "Utilizare: $0 start|stop|status|reset"; exit 1;;
esac

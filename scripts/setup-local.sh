#!/usr/bin/env bash
# Instaleaza tot ce trebuie pentru rularea locala fara Docker (macOS arm64 / Linux x64):
#  - .NET 10 SDK in ~/.dotnet (daca lipseste)
#  - PostgreSQL 18 portabil (prin scripts/dev-db.sh)
#  - clientul psql/pg_dump (EDB, doar macOS) in tools/pgclient
#  - pachetele npm ale clientului Angular si uneltele dotnet locale
set -euo pipefail
source "$(dirname "$0")/common.sh"

if ! dotnet --list-sdks 2>/dev/null | grep -q '^10\.'; then
  echo "[setup] Instalez .NET 10 SDK in ~/.dotnet"
  curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
  bash /tmp/dotnet-install.sh --channel 10.0 --install-dir "$HOME/.dotnet"
fi
dotnet --version

"$ROOT/scripts/dev-db.sh" start

if [ ! -x "$PGCLIENT/psql" ] && ! command -v psql >/dev/null 2>&1 && [ "$(uname)" = "Darwin" ]; then
  echo "[setup] Descarc clientul PostgreSQL (psql, pg_dump) — ~365 MB, o singura data"
  tmp="$(mktemp -d)"
  curl -sSL -o "$tmp/pg.zip" https://get.enterprisedb.com/postgresql/postgresql-18.1-1-osx-binaries.zip
  (cd "$tmp" && unzip -q pg.zip)
  mkdir -p "$ROOT/tools/pgclient/bin" "$ROOT/tools/pgclient/lib"
  cp "$tmp"/pgsql/bin/{psql,pg_dump,pg_restore} "$ROOT/tools/pgclient/bin/"
  cp -R "$tmp"/pgsql/lib/* "$ROOT/tools/pgclient/lib/"
  rm -rf "$tmp"
fi

(cd "$ROOT/server" && dotnet tool restore && dotnet restore TastyHub.slnx)
(cd "$ROOT/client" && npm install --no-audit --no-fund)
echo "[setup] Gata. Porniti aplicatia cu: scripts/dev.sh"

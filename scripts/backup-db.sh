#!/usr/bin/env bash
# Backup manual al bazei de date (pg_dump, format custom) in backups/.
#   scripts/backup-db.sh                 -> backups/tastyhub-AAAALLZZ-HHMMSS.dump
#   scripts/backup-db.sh restore FISIER  -> restaureaza (suprascrie baza tastyhub)
set -euo pipefail
source "$(dirname "$0")/common.sh"
mkdir -p "$ROOT/backups"
if [ "${1:-}" = "restore" ]; then
  f="${2:?Specificati fisierul .dump}"
  pg_restore_cmd -h localhost -U postgres -d tastyhub --clean --if-exists --no-owner "$f"
  echo "[backup] Restaurat din $f"
else
  out="$ROOT/backups/tastyhub-$(date +%Y%m%d-%H%M%S).dump"
  pg_dump_cmd -h localhost -U postgres -Fc -f "$out" tastyhub
  echo "[backup] Salvat: $out (+ copiati folderul server/.images pentru fotografii)"
fi

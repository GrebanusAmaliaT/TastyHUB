#!/usr/bin/env bash
# Porneste totul local cu o singura comanda: PostgreSQL + API (.NET) + client Angular.
#   API:     http://localhost:5080  (Swagger: http://localhost:5080/swagger)
#   Client:  http://localhost:4200
# La primul start, baza de date este creata, migrata si populata automat (seed).
# Ctrl+C opreste API-ul si clientul (baza de date ramane pornita; opriti-o cu scripts/dev-db.sh stop).
set -euo pipefail
source "$(dirname "$0")/common.sh"

command -v dotnet >/dev/null || { echo "Lipseste .NET 10 — rulati scripts/setup-local.sh"; exit 1; }
"$ROOT/scripts/dev-db.sh" start
[ -d "$ROOT/client/node_modules" ] || (cd "$ROOT/client" && npm install --no-audit --no-fund)

pids=()
cleanup() { echo; echo "[dev] Opresc..."; for p in ${pids[@]+"${pids[@]}"}; do kill_tree "$p"; done; wait 2>/dev/null || true; }
trap cleanup EXIT INT TERM

echo "[dev] Compilez si pornesc API-ul..."
(cd "$ROOT/server/src/TastyHub.Api" && ASPNETCORE_ENVIRONMENT=Development dotnet run --launch-profile http) &
pids+=($!)

echo "[dev] Astept API-ul (prima pornire face si seed-ul, poate dura ~1 minut)..."
for i in $(seq 1 180); do
  curl -sf http://localhost:5080/api/health >/dev/null 2>&1 && break
  sleep 1
done
curl -sf http://localhost:5080/api/health >/dev/null || { echo "[dev] API-ul nu a pornit"; exit 1; }
echo "[dev] API pornit: http://localhost:5080/swagger"

(cd "$ROOT/client" && npx ng serve --port 4200) &
pids+=($!)
echo "[dev] Clientul porneste pe http://localhost:4200 (conturi demo: vezi README, parola TastyHub2026)"
wait

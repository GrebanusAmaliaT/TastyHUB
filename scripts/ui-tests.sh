#!/usr/bin/env bash
# Testele UI (Selenium + Chrome) pentru S1–S4 și Modul simplu.
# 1) resetează baza de date la datele de demo, 2) pornește API-ul și clientul (dacă nu rulează deja),
# 3) rulează testele, 4) resetează din nou baza, ca demo-ul să pornească de la zero.
# Utilizare: scripts/ui-tests.sh   (HEADLESS=0 pentru a vedea browserul)
set -euo pipefail
source "$(dirname "$0")/common.sh"
"$ROOT/scripts/dev-db.sh" start >/dev/null

if curl -sf http://localhost:5080/api/health >/dev/null 2>&1; then
  echo "[ui-tests] Opriți mai întâi API-ul pornit (testele au nevoie de date de demo proaspete)."; exit 1
fi
"$ROOT/scripts/reset-demo.sh" >/dev/null

pids=()
cleanup() { for p in ${pids[@]+"${pids[@]}"}; do kill_tree "$p"; done; wait 2>/dev/null || true; }
trap cleanup EXIT

(cd "$ROOT/server/src/TastyHub.Api" && dotnet run --launch-profile http >"$ROOT/server/ui-tests-api.log" 2>&1) & pids+=($!)
if ! curl -sf http://localhost:4200 >/dev/null 2>&1; then
  (cd "$ROOT/client" && npx ng serve --port 4200 >"$ROOT/server/ui-tests-client.log" 2>&1) & pids+=($!)
fi
for i in $(seq 1 240); do
  curl -sf http://localhost:5080/api/health >/dev/null 2>&1 && curl -sf http://localhost:4200 >/dev/null 2>&1 && break; sleep 1
done
echo "[ui-tests] Aplicația rulează, pornesc testele..."
status=0
(cd "$ROOT/server" && dotnet test tests/TastyHub.UiTests --logger "console;verbosity=normal") || status=$?
cleanup; pids=()
"$ROOT/scripts/reset-demo.sh" >/dev/null
echo "[ui-tests] Baza de date a fost resetată la datele de demo."
exit $status

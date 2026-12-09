#!/usr/bin/env bash
# Rulează testele xUnit (unitare + integrare) și generează raportul de acoperire în coverage/report.
# Testele de integrare folosesc baza tastyhub_test (recreată la fiecare rulare) pe PostgreSQL local.
# Utilizare: scripts/test.sh            (testele UI: scripts/ui-tests.sh)
set -euo pipefail
source "$(dirname "$0")/common.sh"
"$ROOT/scripts/dev-db.sh" start >/dev/null
cd "$ROOT/server"
dotnet tool restore >/dev/null
rm -rf "$ROOT/coverage"
dotnet build TastyHub.slnx -warnaserror -v q
dotnet test tests/TastyHub.UnitTests --no-build --collect:"XPlat Code Coverage" --results-directory "$ROOT/coverage/raw"
dotnet test tests/TastyHub.IntegrationTests --no-build --collect:"XPlat Code Coverage" --results-directory "$ROOT/coverage/raw"
dotnet reportgenerator -reports:"$ROOT/coverage/raw/**/coverage.cobertura.xml" -targetdir:"$ROOT/coverage/report" \
  -reporttypes:"Html;TextSummary" -assemblyfilters:"+TastyHub.Domain;+TastyHub.Application;+TastyHub.Infrastructure;+TastyHub.Api" >/dev/null
echo; sed -n '1,25p' "$ROOT/coverage/report/Summary.txt"
grep -E "MatchingService|GamificationService|PointRules|LevelPolicy|ChallengeRules|BadgeRules|Rules.Matching" "$ROOT/coverage/report/Summary.txt" || true
echo; echo "Raport HTML: coverage/report/index.html"

# TastyHUB – plan de implementare (ținut la zi)

Sursa de adevăr: `docs/TastyHUB_Raport_de_proiectare_Echipa_17.pdf`; scenarii: `docs/scenarii.docx`;
cerințe inițiale: `docs/IP2026_Raport_de_analiza_Echipa_17.pdf`. Deciziile și contradicțiile: `docs/DECIZII.md`.

## Cum reiei lucrul (dacă sesiunea se întrerupe)
- Mediu: `export DOTNET_ROOT=~/.dotnet PATH=~/.dotnet:$PATH` (.NET 10 SDK local), Node 24.
- DB: `scripts/dev-db.sh start` (PostgreSQL 18 portabil din npm `@embedded-postgres/darwin-arm64`, date în `.pgdata/`).
  Client psql/pg_dump: `tools/pgclient/bin` (binare EDB, descărcate de `scripts/setup-local.sh`).
- Totul: `scripts/dev.sh` (DB + API pe :5080 + Angular pe :4200, proxy `/api` și `/images`).
- Teste: `scripts/test.sh` (xUnit unitare + integrare + coverage), `scripts/ui-tests.sh` (Selenium).
- Reset demo: `scripts/reset-demo.sh`.

## Structură
```
tastyhub/
  server/   TastyHub.slnx: src/{Domain,Application,Infrastructure,Api}, tests/{UnitTests,IntegrationTests,UiTests}
  client/   Angular 22 + Material (standalone, mobile-first)
  seed/     ingredients.csv, recipes/*.json, validate_recipes.py
  scripts/  dev-db.sh, dev.sh, setup-local.sh, reset-demo.sh, backup-db.sh, test.sh, ui-tests.sh
  docker/   nginx.conf; Dockerfile-urile sunt în server/ și client/
  docker-compose.yml, .github/workflows/ci.yml, docs/
```

## Etape
- [x] **Etapa 0** – schelet: soluție Clean Architecture, Angular, Docker Compose, Nginx, Swagger, CI, scripts/dev.sh
- [x] **Etapa 1** – model de date (22 tabele) + migrări + seed (dicționar ≥300, rețete ≥150, conturi demo, activitate)
- [x] **Etapa 2** – auth (Identity + JWT, GDPR, reset parolă, lockout), detalii rețetă, publicare în 4 pași + poză
- [x] **Etapa 3** – „Ce pot găti?” + filtre/sortare + cămară (inclusiv temporară) + mod de gătit + porții → S1
- [x] **Etapa 4** – „Am gătit-o”, evaluări, GamificationService, profil, notificări, Mod simplu → S2, S3
- [x] **Etapa 5** – provocări + Panou Influencer + „Rețeta săptămânii” + cereri Influencer → S4
- [x] **Etapa 6** – raportări + Panou Administrator, colecții, listă de cumpărături, polish responsive
- [x] **Etapa 7** – teste (≥70% pe potrivire și gamificare), Selenium S1–S4, README

## Rămas / limitări cunoscute
- [ ] Varianta Docker (`docker compose up --build`) și workflow-ul CI nu au putut fi rulate local (Docker indisponibil pe mașina de dezvoltare); fișierele sunt scrise după aceleași setări ca rularea locală verificată.
- [ ] Rețetele din seed nu au fotografii (vezi D25); se pot adăuga din formularul de editare.

## Jurnal
- 2026-12-09: documente citite; .NET 10.0.405 instalat local; PostgreSQL 18.7 portabil cu unaccent + pg_trgm OK.
- 2026-12-09: Etapele 0–1: soluția Clean Architecture, 22 de tabele, migrări, seed (352 ingrediente, 178 rețete, conturi demo, activitate simulată). Commit `70b644a`.
- 2026-12-09: Etapele 2–6: client Angular (13 ecrane, mobile-first), scripturi locale, Docker Compose, CI, teste Selenium S1–S4 + Mod simplu. Commit `c707722`.
- 2026-12-09: Etapa 7: 143 teste unitare (MatchingService 100%, GamificationService 100%, reguli de domeniu 98–100%), 19 teste de integrare pe PostgreSQL (inclusiv performanța: căutare < 2 s pe 1000 de rețete), 25 de teste UI (S1 pe 360px, S2–S4, Mod simplu, 15 ecrane fără scroll orizontal la 360px). README cu scriptul demo.
- 2026-12-10: audit hardcodări/responsive/paletă: tokeni de culoare unici (D31), breakpoints și dimensiuni centralizate (D32), etichete/praguri din `/api/meta` (D33). Toate testele trec din nou (143 + 19 + 25).

# TastyHUB — „Ce pot găti din ce am în cămară?”

Aplicație web pentru rețete, cu căutare după ingredientele din cămară, mod de gătit pas cu pas,
gamificare (puncte, niveluri, insigne, provocări) și Mod simplu.
Proiect Ingineria Programării 2026, **Echipa 17**, FMI — Universitatea din București.

- Backend: ASP.NET Core (.NET 10), Clean Architecture (Domain / Application / Infrastructure / Api), EF Core + PostgreSQL 18
  (`unaccent`, `pg_trgm`), Identity + JWT, FluentValidation, Swagger.
- Frontend: Angular 22 + Angular Material, mobile-first (pe telefon: bară de navigare jos cu 5 iconițe), client HTTP generat din OpenAPI.
- Teste: xUnit (unitare + integrare pe PostgreSQL real), Selenium (scenariile S1–S4 + Modul simplu), GitHub Actions.

Documentele de analiză și proiectare sunt în `docs/`; deciziile și contradicțiile rezolvate în `docs/DECIZII.md`;
starea lucrului în `docs/PLAN.md`.

---

## 1. Cerințe

| Variantă | Ce trebuie instalat |
|---|---|
| **Locală (recomandat pentru dezvoltare)** | .NET 10 SDK, Node.js 24 + npm, Google Chrome (doar pentru testele UI). PostgreSQL **nu** trebuie instalat: scriptul pornește un PostgreSQL 18 portabil (macOS arm64). |
| **Docker** | Docker Desktop / Docker Engine cu Compose v2. |

Totul este gratuit; aplicația nu folosește servicii externe (fonturile și iconițele sunt incluse).

## 2. Pornire locală (o singură comandă)

```bash
cd tastyhub
scripts/setup-local.sh   # doar prima dată: .NET 10 în ~/.dotnet, PostgreSQL portabil, psql/pg_dump, npm install
scripts/dev.sh           # pornește PostgreSQL + API + Angular
```

- Aplicația: **http://localhost:4200**
- API + Swagger: **http://localhost:5080/swagger**
- La prima pornire baza `tastyhub` este creată, migrată și populată automat (seed, ~30 s). `Ctrl+C` oprește API-ul și clientul.

Dacă aveți deja PostgreSQL pe portul 5432, setați conexiunea în `server/src/TastyHub.Api/appsettings.json`
(`ConnectionStrings:Default`) sau prin variabila `ConnectionStrings__Default`.

## 3. Pornire cu Docker

```bash
cd tastyhub
docker compose up --build
```

- Aplicația: **http://localhost** (Nginx servește clientul și face proxy pentru `/api`, `/images`, `/swagger`)
- Containere: `web` (Nginx, port 80 — singurul expus), `api` (8080, intern), `db` (PostgreSQL 18, 5432, intern).
- Volume: `pgdata` (baza de date) și `images` (fotografiile rețetelor).
- Variabile opționale: `DB_PASSWORD`, `JWT_KEY`, `CLIENT_URL` (într-un fișier `.env` lângă `docker-compose.yml`).
- Reset demo în Docker: `docker compose down -v && docker compose up --build`.

> Notă: imaginile Docker și workflow-ul CI sunt scrise și validate sintactic, dar pe mașina de dezvoltare nu a existat Docker,
> deci varianta Docker nu a fost rulată local (vezi `docs/PLAN.md`).

## 4. Conturi demo

Parola pentru **toate** conturile: **`TastyHub2026`**

| Cont | Rol | Starea pregătită pentru demo |
|---|---|---|
| `mihai@tastyhub.ro` — Mihai Popescu | Bucătar | Cămară salvată (26 de ingrediente), **4** rețete gătite anti-risipă → a 5-a îi aduce insigna **Anti-risipă bronz** (S2). |
| `ioana@tastyhub.ro` — Ioana Marinescu | Bucătar | **120** de puncte (nivel Ucenic), 2 rețete publicate dar negătite încă (inclusiv „Musaca de vinete ca la bunica”, 45 min). Prima gătire a unei rețete **cu poză** îi aduce +15 +20 → **nivelul Bucătar** + insigna **Prima rețetă validată** (S3). |
| `radu@tastyhub.ro` — Chef Radu | Bucătar + **Influencer** | Link Instagram, provocarea activă **„Cină în mai puțin de 30 de minute”** (regulă: ≤ 30 min, 7 rețete înscrise, gătiri reale), o provocare programată „Rețeta bunicii” (S4). |
| `admin@tastyhub.ro` — Admin TastyHUB | Bucătar + **Administrator** | O rețetă ascunsă automat după 3 raportări, o evaluare raportată de 2 ori, o cerere de Influencer în așteptare (Alexandra Pop, 5400 de urmăritori). |
| `elena`, `andrei`, `maria` (Bunica Maria), `cristina`, `vlad`, `alexandra`, `george`, `diana`, `sorin` `@tastyhub.ro` | Bucătari (figuranți) | Rețete, gătiri, evaluări, insigne; nivel Sous-chef pentru cei mai activi. |

Date: **352 de ingrediente** (cu sinonime, alergeni, ierarhie), **178 de rețete** realiste în 9 categorii,
o provocare încheiată („Deserturile bunicii”) a cărei câștigătoare apare ca **„Rețeta săptămânii”** pe pagina principală.
Verificare seed (câmpuri, unități, acoperirea top-50 ingrediente în ≥ 5 rețete): `python3 seed/validate_recipes.py`.

## 5. Scriptul demo (prezentare intermediară ≤ 10 min / finală 15 min)

Înainte de prezentare: `scripts/reset-demo.sh` (cu API-ul oprit), apoi `scripts/dev.sh`.
Pentru demo pe telefon: Chrome DevTools → Toggle device toolbar (ex. 360×780) sau telefonul din aceeași rețea.

**Intro (1 min).** Problema: „am câteva ingrediente, ce pot găti?”; 4 roluri (Vizitator, Bucătar, Influencer, Administrator);
arhitectura (Angular → API .NET → PostgreSQL), Swagger la `/swagger`.

### S1 — Ana, vizitator fără cont (2 min)
1. Pagina principală, fără cont. În câmpul „Ce ingrediente ai?” scrieți **`oua`**, **`rosii`**, **`ceapa`**, **`telemea`**
   (fără diacritice — se potrivesc cu ouă, roșii, ceapă, telemea; merge și „tomate”). Apăsați **Ce pot găti?**
2. Rezultatele sunt ordonate după **procentul de potrivire**; pe fiecare card apare „Îți lipsește: …”.
   Glisorul „Accept cel mult 2 ingrediente lipsă” (0–5) schimbă rezultatele.
3. **Filtre** → „≤ 30 min” și „Ușoară”. Deschideți o rețetă: ingredientele bifate/lipsă față de cămară.
4. **+ / −** la porții → cantitățile se recalculează (½, ¼ etc.).
5. **Mod de gătit pas cu pas**: un pas pe ecran, text mare, butoane mari, ecranul nu se stinge (Wake Lock),
   cronometru când pasul spune „N minute”.

### S2 — Mihai, bucătar cu cont: gătit anti-risipă (2 min)
1. (Opțional) „Intră în cont” → „Creează cont”: cămara temporară a vizitatorului se mută în cont; acordul GDPR e obligatoriu.
2. Autentificare **mihai@tastyhub.ro**. Meniul → **Cămara mea** (ingredientele salvate) → **Ce pot găti cu ce am?**
3. Deschideți **„Papară cu brânză”** (100% potrivire) → **Am gătit-o!** → bifa „Am gătit-o din ce aveam deja în cămară” e pusă →
   **Da, am gătit-o!** Dialogul arată **+puncte**, „Gătit anti-risipă” și insigna nouă **Anti-risipă bronz**.
4. **Profil**: contorul „gătite anti-risipă” = **5**, insigna Anti-risipă bronz colorată, progresul spre nivelul următor.
5. **Modul simplu**: Profil → tab **Setări** → comutați „Mod simplu”. Punctele, nivelul, insignele și **Provocările** dispar din
   interfață (și din bara de jos); căutarea, cămara și modul de gătit funcționează la fel. Dezactivați-l la loc.

### S3 — Ioana publică o rețetă cu poză (2,5 min)
1. Autentificare **ioana@tastyhub.ro** → **Publică**. Formular în 4 pași (validare cu mesaje lângă câmpuri):
   - *Despre rețetă*: titlu **„Paste cu dovlecei și usturoi”**, categoria „Paste, orez și cereale”, **25** de minute, 2 porții, Ușoară, Ieftină.
   - *Ingrediente* (autocompletare): paste 200 g, dovlecei 300 g, usturoi 2 cățel, parmezan 30 g (**Opțional**).
   - *Pași*: 2–3 pași (se pot reordona prin tragere sau cu săgețile).
   - *Fotografie*: orice JPEG/PNG ≤ 5 MB (ex. `server/tests/TastyHub.UiTests/assets/paste-dovlecei.jpg`); bifați confirmarea drepturilor → **Publică**.
2. Rețeta apare **imediat**, fără aprobare.
3. Deconectare → **mihai@tastyhub.ro** → Caută „Paste cu dovlecei” (sau din cămară: are paste, dovlecei, usturoi, parmezan) →
   **Am gătit-o!** → apoi o evaluare de 5 stele cu comentariu.
4. Deconectare → **ioana@tastyhub.ro**: clopoțelul are notificări noi: „Mihai Popescu a gătit rețeta…”, insigna
   **Prima rețetă validată**, **nivel nou: Bucătar** (120 + 15 pentru rețeta cu poză + 20 bonus prima gătire = 155 ≥ 150).
   Profilul arată nivelul Bucătar și insigna.

### S4 — Chef Radu organizează o provocare (2,5 min)
1. Autentificare **radu@tastyhub.ro** → meniul → **Panou Influencer** → „Provocare nouă” (arătați formularul: temă, regulă
   „Timp maxim”, durată). Provocarea pentru demo, **„Cină în mai puțin de 30 de minute”**, este deja activă, cu 7 rețete și gătiri reale.
2. Deconectare → **ioana@tastyhub.ro** → **Provocări** → „Cină în mai puțin de 30 de minute” → **Înscrie o rețetă**:
   - alegeți **„Musaca de vinete ca la bunica”** → refuz automat: „Rețeta are 45 de minute, iar regula provocării cere cel mult 30 de minute.”
   - alegeți **„Paste cu dovlecei și usturoi”** (25 min, din S3) → înscrisă, apare în clasament.
3. Alt utilizator (ex. **elena@tastyhub.ro**) deschide rețeta Ioanei → **Am gătit-o!** → în clasament numărul de gătiri crește.
4. **radu@tastyhub.ro** → pagina provocării → **Închide provocarea acum** → jurizare: primii 10 finaliști după numărul de gătiri
   → alege locurile 1, 2, 3 → **Confirmă podiumul**. Câștigătorii primesc puncte (150/100/60), insigna „Câștigător de provocare”
   și notificare.
5. **Acasă**: secțiunea **„Rețeta săptămânii”** arată câștigătoarea „Cină în mai puțin de 30 de minute”.

### Pentru prezentarea finală (+5 min)
- **Raportări**: pe o rețetă → ⋮ → „Raportează rețeta”; la 3 raportări de la utilizatori diferiți rețeta se ascunde automat.
- **Panou Administrator** (`admin@tastyhub.ro`, meniul → Panou Administrator): raportări (Ascunde / Reafișează / Șterge / Respinge),
  dicționar de ingrediente, ingrediente scrise liber (asociere la dicționar), categorii, utilizatori (roluri, suspendare),
  **cererea de Influencer a Alexandrei** → Aprobă.
- **Colecții**: pe o rețetă → **Salvează** → colecție nouă; pagina „Colecțiile mele” (colecții publice de la nivelul Bucătar).
- **Notificări**: clopoțelul (număr necitite), „Marchează toate ca citite”.
- **Lista de cumpărături**: pe o rețetă → „Adaugă ce lipsește în lista de cumpărături” → Cămara → „Am cumpărat — mută-le în cămară”.

## 6. Teste

```bash
scripts/test.sh       # xUnit: unitare + integrare (PostgreSQL local, baza tastyhub_test) + raport de acoperire în coverage/report
scripts/ui-tests.sh   # Selenium + Chrome: S1 (pe 360px), S2, S3, S4, Modul simplu (resetează baza înainte și după)
HEADLESS=0 scripts/ui-tests.sh   # cu browserul vizibil
```

- Testele de integrare pornesc API-ul real (`WebApplicationFactory`) pe o bază PostgreSQL recreată la fiecare rulare,
  inclusiv testul de performanță: căutarea pe **1000 de rețete** trebuie să răspundă în **< 2 s**.
- Acoperirea cerută (≥ 70% pe `MatchingService`, `GamificationService`, regulile de puncte/niveluri/eligibilitate) este afișată
  la finalul `scripts/test.sh`.
- CI: `.github/workflows/ci.yml` (build cu avertismente ca erori, teste unitare + integrare pe `postgres:18`, build Angular, build Docker).

## 7. Reset și backup

```bash
scripts/reset-demo.sh                          # șterge baza și fotografiile; seed-ul se reface la următoarea pornire
scripts/backup-db.sh                           # pg_dump → backups/tastyhub-AAAALLZZ-HHMMSS.dump
scripts/backup-db.sh restore backups/X.dump    # restaurare
scripts/dev-db.sh start|stop|status|reset      # PostgreSQL portabil (date în .pgdata/)
```

În Docker: `docker compose exec db pg_dump -U tastyhub -Fc tastyhub > backup.dump`.
Fotografiile sunt în `server/.images/` (local) sau în volumul `images` (Docker) — copiați-le odată cu backup-ul bazei.

## 8. Structură

```
tastyhub/
  server/    TastyHub.slnx
    src/     TastyHub.Domain (entități, reguli: puncte, niveluri, insigne, eligibilitate, potrivire — fără dependențe)
             TastyHub.Application (servicii, DTO-uri, validatori, evenimente de domeniu)
             TastyHub.Infrastructure (EF Core + Npgsql, migrări, interogarea SQL de potrivire, Identity/JWT, stocare imagini, email, seed)
             TastyHub.Api (controllere REST, Swagger, ProblemDetails în română)
    tests/   TastyHub.UnitTests, TastyHub.IntegrationTests, TastyHub.UiTests (Selenium)
  client/    Angular 22 (src/app/pages = cele 13 ecrane, core = sesiune/cămară/validatori, api = client generat din OpenAPI)
  seed/      ingredients.csv, recipes/*.json, validate_recipes.py
  scripts/   dev.sh, setup-local.sh, dev-db.sh, reset-demo.sh, backup-db.sh, test.sh, ui-tests.sh
  docker/    nginx.conf          docker-compose.yml        .github/workflows/ci.yml        docs/
```

Regenerarea clientului HTTP după schimbări în API (cu API-ul pornit):
`curl -s http://localhost:5080/swagger/v1/swagger.json > client/openapi/tastyhub-api.json && (cd client && npx ng-openapi-gen)`.

## 9. Ecrane

| | Ecran | URL |
|---|---|---|
| E1 | Acasă (căutare, provocarea activă, Rețeta săptămânii, populare) | `/` |
| E2 | Rezultate „Ce pot găti?” (potrivire, filtre, sortare) | `/cauta` |
| E3 | Detalii rețetă (porții, cămară, Am gătit-o, evaluări, colecții, raportare) | `/reteta/{id}-{slug}` |
| E4 | Mod de gătit pas cu pas | `/reteta/{id}-{slug}/gatire` |
| E5 | Publicare în 4 pași / editare | `/publica`, `/publica/{id}` |
| E6 | Cămara (+ lista de cumpărături) | `/camara` |
| E7 | Profil (nivel, insigne, istoric puncte, setări, Mod simplu, cerere Influencer, ștergere cont) | `/profil`, public: `/utilizator/{id}` |
| E8 | Provocări (active / viitoare / încheiate, clasament, înscriere) | `/provocari`, `/provocari/{id}` |
| E9 | Autentificare / înregistrare / resetare parolă | `/autentificare`, `/resetare-parola` |
| E10 | Colecții | `/colectii`, `/colectii/{id}` |
| E11 | Notificări | `/notificari` |
| E12 | Panou Influencer (provocările mele, provocare nouă, jurizare, teme propuse) | `/panou-influencer` |
| E13 | Panou Administrator | `/admin` |

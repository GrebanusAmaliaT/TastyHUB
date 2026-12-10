# Decizii de implementare și contradicții rezolvate

Ordinea de prioritate la contradicții: **scenarii > raport de proiectare > raport de analiză**.

## Contradicții între documente

| # | Contradicție | Rezolvare |
|---|---|---|
| C1 | Analiza (RF-U3, RF-M1) cere aprobarea rețetei de un moderator; proiectarea (3.2, Anexa A) o elimină. | Rețeta e vizibilă imediat (proiectarea + scenariul S3 „apare imediat, fără aprobare”). Nu există rol de Moderator. |
| C2 | Analiza are rolul Moderator; proiectarea îl înlocuiește cu Influencer. | 4 roluri cumulative: Vizitator, Bucătar, Influencer, Administrator. Raportările le rezolvă administratorul. |
| C3 | Analiza (RF-A3): administratorul definește provocările; proiectarea: Influencerul. | Influencerul creează provocări; administratorul are acces la aceleași acțiuni (poate și el închide o provocare). |
| C4 | Analiza (RF-U19, RF-M4): propunerea ingredientelor noi; proiectarea: ingredient scris liber asociat ulterior de admin. | Ingredient scris liber (`free_text_name`), nu participă la potrivire; adminul îl asociază din Panou → Dicționar. |
| C5 | Analiza (RC6) acceptă JPEG, PNG, WebP; proiectarea (3.2, 3.3): doar JPEG/PNG ≤ 5 MB. | Doar JPEG/PNG, verificate după semnătura reală a fișierului (magic bytes) + dimensiune. |
| C6 | Analiza (RF-U4, RF-U7): fotografii la „Am gătit-o”; proiectarea: o singură fotografie opțională per rețetă. | O singură fotografie per rețetă; „Am gătit-o” fără fotografie. |
| C7 | Analiza (CDOC5, RC7): limite zilnice la recompense; proiectarea: max 3 ori / săptămână același utilizator → același autor. | Limita din proiectare, pe fereastră glisantă de 7 zile. |
| C8 | Analiza (RF-U17): puncte la aprobarea rețetei; proiectarea: +20 la primul „Am gătit-o”. | Proiectarea. |
| C9 | Analiza (RF-U13): notificare la aprobare/respingere; proiectarea: notificări pentru rețetă gătită, insignă, nivel, provocare. | Proiectarea; în plus notificări pentru rețetă ștearsă de admin și decizia cererii de Influencer. |
| C10 | Proiectarea (E13) listează acțiunile Ascunde / Șterge / Respinge; diagrama 8.2 și cerința de demo spun Reafișează / Șterge / Respinge. | Toate patru: Ascunde, Reafișează, Șterge, Respinge. |
| C11 | Proiectarea: stările Programată/Activă/Jurizare se deduc din dată; singura trecere manuală e Jurizare→Încheiată. Scenariul S4: „provocarea va putea fi închisă manual în timpul prezentării”. | Buton „Închide provocarea acum” (Influencer proprietar + Admin): setează `ends_at = acum`, deci provocarea trece imediat în Jurizare. Scenariile au prioritate. |
| C12 | Analiza RC8 cere jurnale și „activitate neobișnuită”; proiectarea reține doar blocarea după 5 încercări. | Proiectarea: lockout Identity după 5 încercări (15 min). Încercările eșuate se scriu în log-ul serverului. |
| C13 | Analiza RC10: copii de siguranță zilnice; proiectarea: `pg_dump` manual înainte de demo. | Script `scripts/backup-db.sh` (pg_dump), rulat manual. |

## Decizii tehnice

| # | Decizie | Motiv |
|---|---|---|
| D1 | .NET 10 SDK instalat local în `~/.dotnet` (fără sudo); pachetele NuGet fixate pe 10.x (11.x nu suportă net10.0). | Mediul de lucru. |
| D2 | PostgreSQL 18.7 portabil din npm `@embedded-postgres/darwin-arm64` (are `unaccent` și `pg_trgm`), în `.pgdata/`, port 5432, user/parolă `postgres`. Clientul `psql`/`pg_dump` vine din arhiva EDB 18.1 (în `tools/pgclient`, ignorat de git). | Fără Docker/Homebrew/admin. Extensiile există, deci nu e nevoie de fallback. |
| D3 | Tabelele au nume snake_case (EFCore.NamingConventions); tabelele Identity sunt redenumite (`users`, `roles`, `user_roles`, …). | Coerență cu modelul de date din proiectare. |
| D4 | Cheile primare sunt `int` generate automat, inclusiv la utilizatori (`IdentityUser<int>`). | Proiectarea, cap. 6. |
| D5 | Stratul Application folosește `IAppDbContext` (DbSet-uri EF Core) în locul unui `IRepository` per entitate. | Varianta standard Clean Architecture pentru EF Core; mai puțin cod repetitiv. Domain rămâne fără dependențe. |
| D6 | Unități permise: g, kg, ml, l, lingură, linguriță, cană, bucată, cățel, legătură, felie, praf. | Lista din analiză (CA4) plus unitățile uzuale în rețetele românești (cățel de usturoi, legătură de verdeață, praf de sare). |
| D7 | `is_animal_origin` = exclus din „de post” (carne, pește, lactate, ouă); mierea e marcată ca permisă în post. `contains_meat` = carne **sau pește** (exclus din „vegetarian”). | Regimurile se deduc din marcaje (proiectarea 6.1). |
| D8 | `point_transactions` are coloana suplimentară `source_user_id` (cine a generat punctele). | Necesară pentru limita „același utilizator îi aduce aceluiași autor puncte de max 3 ori pe săptămână”. |
| D9 | „Găsită din cămară”: în dialogul „Am gătit-o!” utilizatorul bifează „Am gătit-o din ce aveam deja în cămară” (bifat implicit când potrivirea cu cămara e ≥ 70%); clientul trimite doar `fromPantry`, iar **scorul de potrivire îl calculează serverul** din cămara salvată. Anti-risipă doar dacă scorul ≥ 70%. | RC7: nimic din client nu poate seta puncte. |
| D10 | Integrare fără Docker: testele de integrare folosesc PostgreSQL-ul local (bază `tastyhub_test`), iar în GitHub Actions un serviciu `postgres:18`. Testcontainers nu e folosit. | Docker nu e instalat pe mașina de dezvoltare. |
| D11 | Email (reset parolă): `SmtpEmailSender` dacă e configurat SMTP; altfel `DevEmailSender` scrie emailul în log și în `server/.mail/`. În Development, răspunsul la „Am uitat parola” include și linkul (pentru demo). | Fără serviciu SMTP gratuit configurat. |
| D12 | Data lansării (pentru insigna „Bucătar fondator”) e configurabilă (`Gamification:LaunchDate`); rețetele din seed sunt „din faza de populare”. | Proiectarea 3.7.c. |
| D13 | Seed-ul de activitate (gătiri, evaluări, provocări) e generat prin aceleași servicii de domeniu (RecipeService/GamificationService/ChallengeService) cu un ceas simulat, deci punctele, insignele și nivelurile sunt consistente cu regulile. Datele sunt relative la momentul pornirii. | Consistență + demo „proaspăt” la fiecare reset. |
| D14 | „Rețeta săptămânii” = rețeta de pe locul 1 a ultimei provocări încheiate în ultimele 7 zile. | Proiectarea 3.7.d. |
| D15 | În Modul simplu rămâne vizibil cardul „Rețeta săptămânii” (e o recomandare, T5), dar fără referința la provocare; dispar puncte, nivel, insigne, provocări, clasamente și notificările de tip insignă/nivel/provocare. | Proiectarea 3.4 + T5. |
| D16 | `users` este o singură tabelă pentru Identity (`AppIdentityUser : IdentityUser<int>`, în Infrastructure) și entitatea de domeniu `User` (table splitting EF Core). | Domain nu depinde de Identity; modelul are o singură tabelă de utilizatori, ca în proiectare. |
| D17 | Ciorna formularului de publicare se salvează automat în `localStorage` (per utilizator), nu pe server; fotografia nu intră în ciornă. | Cea mai simplă variantă care acoperă „nu pierzi ce ai scris”; nu e nevoie de tabelă nouă. |
| D18 | „Vegetarian” și „de post” se deduc din ingredientele **principale** (cele opționale pot fi omise); alergenii se afișează din **toate** ingredientele, inclusiv cele opționale. | Siguranță la alergeni; flexibilitate la regim. |
| D19 | Email trimis cu `System.Net.Mail.SmtpClient` (MailKit a fost scos: versiunile compatibile aveau avertismente de vulnerabilitate). | Fără dependențe cu probleme de securitate. |
| D20 | Seed-ul rulează atomic: dacă eșuează, baza este ștearsă (rulează din nou la următoarea pornire). Rulează doar când baza e goală (idempotent). | Fără stări parțiale greu de depanat. |
| D21 | Niciun utilizator din seed nu are 3000 de puncte, deci pagina „Bucătarii comunității” arată starea goală explicativă. | Realism: nivelul Chef executiv nu se atinge în câteva săptămâni de activitate simulată. |
| D22 | După schimbarea rolurilor (ex. cerere de Influencer aprobată), token-ul vechi devine invalid (security stamp); `GET /api/auth/me` întoarce un token nou, iar clientul îl cere la fiecare pornire. | Rolurile sunt verificate pe server la fiecare cerere. |
| D23 | Vizitatorul are o cămară temporară în `localStorage`; la înregistrare ingredientele sunt trimise în `RegisterInput`, iar la autentificare se unesc cu cămara din cont (`POST /api/pantry/merge`). | Scenariul S1 (fără cont) + S2 (își face cont și își salvează cămara). |
| D24 | Lista de cumpărături este locală (pe dispozitiv, `localStorage`), generată din ingredientele lipsă ale unei rețete (cu cantitățile scalate); „Am cumpărat” mută ingredientele bifate în cămară. | Nu apare în modelul de date al proiectării; varianta cea mai simplă. |
| D25 | Rețetele din seed nu au fotografii (fără probleme de drepturi de autor); cardurile fără poză afișează o ilustrație simplă (iconiță + culoare) după categorie. Demo-ul S3 folosește o fotografie generată (`server/tests/TastyHub.UiTests/assets/paste-dovlecei.jpg`). | Drepturi de autor (RC: conținut propriu). |
| D26 | Fonturile și iconițele (Roboto, Material Icons) sunt incluse din npm, nu din Google Fonts. | Aplicația funcționează și fără internet la prezentare. |
| D27 | Cronometru în modul de gătit: dacă textul pasului conține „N minute”, apare butonul „Pornește un cronometru de N min”. Navigare și cu săgețile tastaturii. | Utilitate în bucătărie, fără date suplimentare. |
| D28 | Testele UI (Selenium, C#) rulează pe aplicația pornită local, pe datele de demo proaspete: `scripts/ui-tests.sh` resetează baza înainte și după. Scenariul S1 rulează în emulare de telefon (360×780). | Testele modifică datele (gătiri, înscrieri, podium). |
| D29 | „Provocare nouă”: formularul trimite durata în zile (1–30) și data de început (implicit acum); data de final se calculează pe server. | Mai puține câmpuri pe telefon. |
| D30 | În Modul simplu dispar și linkul „Provocări” din navigare (pe telefon este înlocuit cu „Cămara”), cardul provocării de pe Acasă și mențiunea provocării de lângă „Rețeta săptămânii”. | Scenariul „Modul simplu”: „provocările dispar din interfață”. |
| D31 | O singură paletă de culori, după regula 60-30-10: fundal neutru cald (~60%), suprafețe albe și text închis (~30%), culoarea brandului roșu-roșie `#e4572e` (ton 50 pe butoane) doar pe acțiuni și stări active (~10%); galbenul `#f2a900` apare punctual (stele, „Rețeta săptămânii”, provocarea). Tema Material 3 e generată în `src/styles/_theme-colors.scss`, iar toți tokenii `--th-*` din `styles.scss` derivă din ea; rețetele fără poză au culori de categorie în tonuri de mijloc. Componentele folosesc doar tokeni — nicio culoare hex/rgba în afara `styles.scss`. | Consecvență vizuală; o paletă de tip roșu+galben pe toată suprafața era prea stridentă, iar varianta pastel prea ștearsă. Recomandările pentru aplicații de mâncare: neutre calde + un singur accent pe acțiuni. |
| D32 | Punctele de întrerupere (600 / 900 / 1200 px) sunt definite o singură dată în `src/styles/_breakpoints.scss` (mixinuri `phone`, `tablet-up`, `desktop`, `wide`); înălțimile barelor, lățimile paginii și dimensiunile dialogurilor (`DIALOG` în `core/ui.service.ts`) sunt și ele centralizate. | Fără valori magice repetate; responsive uniform. |
| D33 | Etichetele și pragurile de business (dificultate, cost, prag anti-risipă, niveluri pentru colecții publice și propuneri de teme, ingredientele populare din cămară) vin de pe server prin `/api/meta`, din `GamificationOptions`, `PointRules` și `LevelPolicy`. | Regulile au o singură sursă (serverul); clientul nu dublează constante. |

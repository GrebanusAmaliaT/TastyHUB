using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TastyHub.Application;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Application.Services;
using TastyHub.Domain.Common;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Rules;
using TastyHub.Infrastructure.Persistence;

namespace TastyHub.Infrastructure.Seed;

/// <summary>
/// Popularea inițială (proiectarea 3.5): dicționarul din seed/ingredients.csv, rețetele din seed/recipes/*.json,
/// conturile demo și activitatea comunității. Rulează automat la pornire doar dacă baza de date e goală (idempotent).
/// Activitatea (gătiri, evaluări, provocări) trece prin aceleași servicii de domeniu, cu un ceas simulat,
/// astfel încât punctele, nivelurile și insignele respectă regulile.
/// </summary>
public class DataSeeder(IServiceProvider root, IConfiguration config, IHostEnvironment env, ILogger<DataSeeder> logger)
{
    public const string DemoPassword = "TastyHub2026";
    private readonly Random _rng = new(17);
    private DateTime _now;

    public static readonly (string Code, string Name)[] AllergenList =
    [
        ("gluten", "Cereale cu gluten"), ("crustacee", "Crustacee"), ("oua", "Ouă"), ("peste", "Pește"), ("arahide", "Arahide"),
        ("soia", "Soia"), ("lapte", "Lapte și lactoză"), ("nuci", "Fructe cu coajă lemnoasă"), ("telina", "Țelină"), ("mustar", "Muștar"),
        ("susan", "Semințe de susan"), ("sulfiti", "Dioxid de sulf și sulfiți"), ("lupin", "Lupin"), ("moluste", "Moluște")
    ];

    public static readonly string[] CategoryList =
    [
        "Mic dejun", "Supe și ciorbe", "Feluri principale cu carne", "Pește și fructe de mare", "Vegetariene și de post",
        "Paste, orez și cereale", "Salate", "Aperitive și gustări", "Deserturi"
    ];

    private record DemoUser(string Key, string Email, string Name, string[] Roles, string? Social = null);

    private static readonly DemoUser[] Users =
    [
        new("admin", "admin@tastyhub.ro", "Admin TastyHUB", [Domain.Entities.Roles.Cook, Domain.Entities.Roles.Admin]),
        new("mihai", "mihai@tastyhub.ro", "Mihai Popescu", [Domain.Entities.Roles.Cook]),
        new("ioana", "ioana@tastyhub.ro", "Ioana Marinescu", [Domain.Entities.Roles.Cook]),
        new("radu", "radu@tastyhub.ro", "Chef Radu", [Domain.Entities.Roles.Cook, Domain.Entities.Roles.Influencer], "https://www.instagram.com/chefradu.gateste"),
        new("elena", "elena@tastyhub.ro", "Elena Dumitru", [Domain.Entities.Roles.Cook]),
        new("andrei", "andrei@tastyhub.ro", "Andrei Stan", [Domain.Entities.Roles.Cook]),
        new("maria", "maria@tastyhub.ro", "Bunica Maria", [Domain.Entities.Roles.Cook]),
        new("cristina", "cristina@tastyhub.ro", "Cristina Ene", [Domain.Entities.Roles.Cook]),
        new("vlad", "vlad@tastyhub.ro", "Vlad Ionescu", [Domain.Entities.Roles.Cook]),
        new("alexandra", "alexandra@tastyhub.ro", "Alexandra Pop", [Domain.Entities.Roles.Cook], "https://www.tiktok.com/@alexandra.gateste"),
        new("george", "george@tastyhub.ro", "George Matei", [Domain.Entities.Roles.Cook]),
        new("diana", "diana@tastyhub.ro", "Diana Rusu", [Domain.Entities.Roles.Cook]),
        new("sorin", "sorin@tastyhub.ro", "Sorin Vasile", [Domain.Entities.Roles.Cook]),
    ];

    private static readonly string[] Founders = ["radu", "elena", "andrei", "maria", "cristina", "vlad", "alexandra", "george", "diana", "mihai"];
    private static readonly string[] Figurants = ["elena", "andrei", "maria", "cristina", "vlad", "alexandra", "george", "diana", "sorin"];

    /// <summary>Comentariu de seed, folosit doar la rețetele la care are sens (ingredient, timp, mod de preparare).</summary>
    private record SeedComment(string Text, Func<RecipeInfo, bool> Fits);

    private static readonly SeedComment[] LongComments =
    [
        new("Mi-a ieșit exact ca în descriere, toată familia a cerut porție dublă!", _ => true),
        new("Am urmat pașii întocmai și a ieșit foarte gustos. Mulțumesc pentru rețetă!", _ => true),
        new("Foarte bună rețeta, data viitoare pun puțin mai mult usturoi.", r => r.Has("usturoi")),
        new("Simplă și rapidă, perfectă pentru o cină în timpul săptămânii.",
            r => r.PrepMinutes <= 30 && r.Category is not ("Deserturi" or "Mic dejun")),
        new("Am folosit ce aveam prin frigider și a ieșit minunat, nimic aruncat.", _ => true),
        new("Cantitățile sunt corecte, porțiile chiar ajung pentru toată lumea.", _ => true),
        new("Gustul mi-a amintit de mâncarea bunicii. Recomand cu drag!", _ => true),
        new("A ieșit bine, dar am lăsat-o cu zece minute mai mult pe foc.", r => r.StepsMention("foc")),
        new("Excelentă! Am făcut-o deja de două ori săptămâna aceasta.", _ => true),
        new("Pașii sunt explicați clar, chiar și eu, începător, am reușit din prima.", _ => true),
        new("Am înlocuit smântâna cu iaurt grecesc și a ieșit la fel de bine.", r => r.Has("smântână")),
        new("Am ținut-o cu vreo zece minute mai mult în cuptor și a ieșit perfectă.", r => r.StepsMention("cuptor")),
        new("Cu roșii de grădină, coapte bine, e cu totul altceva!", r => r.Has("roșii")),
        new("Am pus mai mult mărar, ne place tare mult.", r => r.Has("mărar")),
        new("Am folosit telemea de oaie, puțin mai sărată, și s-a potrivit foarte bine.", r => r.Has("telemea"))
    ];
    private static readonly SeedComment[] ShortComments =
    [
        new("Foarte bună!", _ => true), new("Gustoasă.", _ => true), new("Bună, dar cam sărată.", r => r.Has("sare")),
        new("Rapidă și bună.", r => r.PrepMinutes <= 30), new("Recomand!", _ => true)
    ];

    /// <summary>
    /// Alege comentariul cu indicele dat dintre cele potrivite rețetei. Indicele vine din același apel _rng.Next(lista.Length)
    /// ca înainte, deci secvența aleatoare (și restul datelor demo) rămâne neschimbată.
    /// </summary>
    private static string Pick(SeedComment[] list, RecipeInfo r, int index)
    {
        var fits = list.Where(c => c.Fits(r)).ToList();
        return fits[index % fits.Count].Text;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.MigrateAsync(ct);
            if (await db.Ingredients.AnyAsync(ct)) { logger.LogInformation("Seed: baza de date este deja populată."); return; }
        }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _now = DateTime.UtcNow;
        var seedDir = FindSeedDir();
        logger.LogInformation("Seed: populez baza de date din {Dir}", seedDir);

        List<RecipeInfo> recipes;
        try
        {
            await SeedReferenceAsync(seedDir, ct);
            var users = await SeedUsersAsync(ct);
            recipes = await SeedRecipesAsync(seedDir, users, ct);
            await SeedActivityAsync(users, recipes, ct);
        }
        catch
        {
            // Seed-ul e „totul sau nimic”: la eșec ștergem baza, ca următoarea pornire să o ia de la capăt.
            logger.LogError("Seed eșuat; baza de date este ștearsă pentru a fi recreată la următoarea pornire.");
            using var scope = root.CreateScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync(CancellationToken.None);
            throw;
        }
        logger.LogInformation("Seed: gata în {Ms} ms ({Recipes} rețete).", sw.ElapsedMilliseconds, recipes.Count);
    }

    private string FindSeedDir()
    {
        var configured = config["Seed:Path"];
        if (!string.IsNullOrEmpty(configured) && File.Exists(Path.Combine(configured, "ingredients.csv"))) return Path.GetFullPath(configured);
        var dir = new DirectoryInfo(env.ContentRootPath);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "seed");
            if (File.Exists(Path.Combine(candidate, "ingredients.csv"))) return candidate;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Nu găsesc folderul seed/ (setează Seed:Path).");
    }

    // ------------------------------------------------------------------ referințe
    private async Task SeedReferenceAsync(string seedDir, CancellationToken ct)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();
        foreach (var r in new[] { Domain.Entities.Roles.Cook, Domain.Entities.Roles.Influencer, Domain.Entities.Roles.Admin })
            if (!await roles.RoleExistsAsync(r)) await roles.CreateAsync(new IdentityRole<int>(r));

        foreach (var (code, name) in AllergenList) db.Allergens.Add(new Allergen { Code = code, Name = name });
        for (var i = 0; i < CategoryList.Length; i++) db.Categories.Add(new Category { Name = CategoryList[i], SortOrder = i + 1 });
        foreach (var b in BadgeRules.All) db.Badges.Add(new Badge { Code = b.Code, Name = b.Name, Description = b.Description, Threshold = b.Threshold });
        await db.SaveChangesAsync(ct);

        var allergens = await db.Allergens.ToDictionaryAsync(a => a.Code, a => a.Id, ct);
        var lines = await File.ReadAllLinesAsync(Path.Combine(seedDir, "ingredients.csv"), ct);
        var rows = lines.Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Split(',')).ToList();
        var byName = new Dictionary<string, Ingredient>();
        foreach (var c in rows)
        {
            var ing = new Ingredient
            {
                Name = c[0].Trim(), NormalizedName = TextNormalizer.Normalize(c[0]), Category = c[1].Trim(),
                IsBasic = c[5] == "1", IsAnimalOrigin = c[6] == "1", ContainsMeat = c[7] == "1"
            };
            foreach (var s in c[3].Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).DistinctBy(TextNormalizer.Normalize))
                if (TextNormalizer.Normalize(s) != ing.NormalizedName)
                    ing.Synonyms.Add(new IngredientSynonym { Synonym = s, NormalizedSynonym = TextNormalizer.Normalize(s) });
            foreach (var a in c[4].Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                ing.Allergens.Add(new IngredientAllergen { AllergenId = allergens[a] });
            byName[ing.Name] = ing;
            db.Ingredients.Add(ing);
        }
        await db.SaveChangesAsync(ct);
        foreach (var c in rows.Where(c => !string.IsNullOrWhiteSpace(c[2])))
            byName[c[0].Trim()].ParentId = byName[c[2].Trim()].Id;
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ utilizatori
    private async Task<Dictionary<string, int>> SeedUsersAsync(CancellationToken ct)
    {
        using var scope = root.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<AppIdentityUser>>();
        var result = new Dictionary<string, int>();
        var created = _now.AddDays(-100);
        foreach (var u in Users)
        {
            var user = new AppIdentityUser
            {
                UserName = u.Email, Email = u.Email, EmailConfirmed = true,
                Profile = new User { DisplayName = u.Name, GdprConsentAt = created, CreatedAt = created, SocialLink = u.Social,
                                     IsInfluencer = u.Roles.Contains(Domain.Entities.Roles.Influencer) }
            };
            var r = await um.CreateAsync(user, DemoPassword);
            if (!r.Succeeded) throw new InvalidOperationException(string.Join("; ", r.Errors.Select(e => e.Description)));
            await um.AddToRolesAsync(user, u.Roles);
            result[u.Key] = user.Id;
        }
        return result;
    }

    // ------------------------------------------------------------------ rețete
    private record SeedIngredient(string Name, decimal Qty, string Unit, bool Optional, bool FreeText);
    private record SeedRecipe(string Key, string? Author, string Title, string Category, string Description, int PrepMinutes,
        int Difficulty, int Cost, int Servings, List<SeedIngredient> Ingredients, List<string> Steps);

    public record RecipeInfo(int Id, string Key, int AuthorId, string Category, int PrepMinutes, DateTime CreatedAt, HashSet<int> Main,
        HashSet<string> IngredientNames, string StepsText)
    {
        public bool Has(string ingredient) => IngredientNames.Contains(ingredient);
        public bool StepsMention(string word) => System.Text.RegularExpressions.Regex.IsMatch(StepsText, $@"\b{word}");
    }

    private async Task<List<RecipeInfo>> SeedRecipesAsync(string seedDir, Dictionary<string, int> users, CancellationToken ct)
    {
        var all = new List<SeedRecipe>();
        foreach (var f in Directory.GetFiles(Path.Combine(seedDir, "recipes"), "*.json").OrderBy(f => f))
        {
            using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(f, ct));
            foreach (var r in doc.RootElement.EnumerateArray())
            {
                all.Add(new SeedRecipe(
                    r.GetProperty("key").GetString()!, r.TryGetProperty("author", out var a) ? a.GetString() : null,
                    r.GetProperty("title").GetString()!, r.GetProperty("category").GetString()!, r.GetProperty("description").GetString()!,
                    r.GetProperty("prepMinutes").GetInt32(), r.GetProperty("difficulty").GetInt32(), r.GetProperty("cost").GetInt32(),
                    r.GetProperty("servings").GetInt32(),
                    r.GetProperty("ingredients").EnumerateArray().Select(i => new SeedIngredient(
                        i.GetProperty("name").GetString()!, i.GetProperty("qty").GetDecimal(), i.GetProperty("unit").GetString()!,
                        i.TryGetProperty("optional", out var o) && o.GetBoolean(),
                        i.TryGetProperty("freeText", out var ft) && ft.GetBoolean())).ToList(),
                    r.GetProperty("steps").EnumerateArray().Select(s => s.GetString()!).ToList()));
            }
        }

        Dictionary<string, int> ingredientIds, categoryIds;
        HashSet<int> basic;
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            ingredientIds = await db.Ingredients.ToDictionaryAsync(i => i.Name, i => i.Id, ct);
            basic = (await db.Ingredients.Where(i => i.IsBasic).Select(i => i.Id).ToListAsync(ct)).ToHashSet();
            categoryIds = await db.Categories.ToDictionaryAsync(c => c.Name, c => c.Id, ct);
        }

        var result = new List<RecipeInfo>();
        var rr = 0;
        // Ordine stabilă, dar amestecată, ca autorii și datele să fie variate.
        foreach (var s in all.OrderBy(_ => _rng.Next()).ToList())
        {
            var authorKey = s.Author ?? Founders[rr++ % Founders.Length];
            var created = s.Author == "ioana" ? _now.AddDays(-12).AddHours(-_rng.Next(48)) : _now.AddDays(-95 + _rng.Next(70)).AddMinutes(-_rng.Next(600));
            var input = new RecipeInput(s.Title, categoryIds[s.Category], s.PrepMinutes, s.Difficulty, s.Cost, s.Servings, s.Description,
                s.Ingredients.Select(i => new RecipeIngredientInput(i.FreeText ? null : ingredientIds[i.Name], i.FreeText ? i.Name : null, i.Qty, i.Unit, i.Optional)).ToList(),
                s.Steps, true);
            var photo = Path.Combine(seedDir, "photos", s.Key + ".jpg");
            var id = await InScopeAsync(created, async sp =>
            {
                var recipeId = (await sp.GetRequiredService<RecipeService>().CreateForAsync(users[authorKey], input, created, seedPhase: true, ct)).Id;
                // Fotografia reală a rețetei (seed/photos/<cheie>.jpg, surse în seed/photos/CREDITS.md), dacă există.
                if (File.Exists(photo))
                {
                    await using var fs = File.OpenRead(photo);
                    var db = sp.GetRequiredService<AppDbContext>();
                    var recipe = await db.Recipes.FirstAsync(r => r.Id == recipeId, ct);
                    recipe.PhotoKey = await sp.GetRequiredService<IImageStorage>().SaveAsync(fs, ".jpg", ct);
                    await db.SaveChangesAsync(ct);
                }
                return recipeId;
            });
            var main = s.Ingredients.Where(i => !i.Optional && !i.FreeText).Select(i => ingredientIds[i.Name]).Where(i => !basic.Contains(i)).ToHashSet();
            result.Add(new RecipeInfo(id, s.Key, users[authorKey], s.Category, s.PrepMinutes, created, main,
                s.Ingredients.Select(i => i.Name).ToHashSet(), string.Join(" ", s.Steps).ToLowerInvariant()));
        }
        return result;
    }

    private async Task<T> InScopeAsync<T>(DateTime at, Func<IServiceProvider, Task<T>> action)
    {
        using var scope = root.CreateScope();
        scope.ServiceProvider.GetRequiredService<ClockOverride>().Clock = new MutableClock(at);
        return await action(scope.ServiceProvider);
    }

    private Task InScopeAsync(DateTime at, Func<IServiceProvider, Task> action) =>
        InScopeAsync<int>(at, async sp => { await action(sp); return 0; });

    // ------------------------------------------------------------------ activitate
    private abstract record Act(DateTime At);
    private record CookAct(DateTime At, int UserId, int RecipeId, bool FromPantry, int? Stars, string? Comment) : Act(At);

    private async Task SeedActivityAsync(Dictionary<string, int> users, List<RecipeInfo> recipes, CancellationToken ct)
    {
        var ioanaRecipes = recipes.Where(r => r.AuthorId == users["ioana"]).Select(r => r.Id).ToHashSet();
        var basicCommon = new[] { "ceapă", "usturoi", "ouă", "făină", "lapte", "unt" };
        Dictionary<string, int> ing;
        using (var scope = root.CreateScope())
            ing = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Ingredients.ToDictionaryAsync(i => i.Name, i => i.Id, ct);

        var pantries = new Dictionary<int, HashSet<int>>();
        var acts = new List<CookAct>();
        var cookedPairs = new HashSet<(int, int)>();

        bool Eligible(RecipeInfo r, int userId) => r.AuthorId != userId && !ioanaRecipes.Contains(r.Id) && !cookedPairs.Contains((userId, r.Id));
        DateTime RandomAfter(DateTime from, DateTime to)
        {
            if (to <= from) return from.AddMinutes(30);
            return from.AddMinutes(_rng.NextDouble() * (to - from).TotalMinutes);
        }
        void AddCook(int userId, RecipeInfo r, DateTime at, bool fromPantry, bool review)
        {
            cookedPairs.Add((userId, r.Id));
            int? stars = null; string? comment = null;
            if (review)
            {
                stars = _rng.NextDouble() < 0.8 ? 4 + _rng.Next(2) : 3;
                comment = _rng.NextDouble() < 0.75 ? Pick(LongComments, r, _rng.Next(LongComments.Length)) : Pick(ShortComments, r, _rng.Next(ShortComments.Length));
            }
            acts.Add(new CookAct(at, userId, r.Id, fromPantry, stars, comment));
        }

        // --- Mihai: cămara populată; exact 4 rețete gătite din cămară cu scor ≥ 70% (a 5-a, live în S2, aduce insigna bronz).
        var mihai = users["mihai"];
        var mihaiPantry = new[] { "ouă", "lapte", "făină", "cartofi", "ceapă", "usturoi", "roșii", "telemea", "unt", "piept de pui", "orez",
            "morcovi", "ardei gras", "smântână", "paste", "dovlecei", "parmezan", "lămâie", "cașcaval", "ciuperci", "pătrunjel", "mărar",
            "boia dulce", "pastă de tomate", "pâine", "iaurt" }.Select(n => ing[n]).ToHashSet();
        pantries[mihai] = mihaiPantry;
        var mihaiMatches = recipes.Where(r => Eligible(r, mihai) && Score(r, mihaiPantry, ing) >= 0.999 && r.CreatedAt < _now.AddDays(-25))
            .OrderBy(_ => _rng.Next()).Take(4).ToList();
        foreach (var (r, i) in mihaiMatches.Select((r, i) => (r, i))) AddCook(mihai, r, _now.AddDays(-20 + i * 4).AddHours(-_rng.Next(10)), true, i % 2 == 0);
        foreach (var r in recipes.Where(r => Eligible(r, mihai) && Score(r, mihaiPantry, ing) < 0.5).OrderBy(_ => _rng.Next()).Take(2))
            AddCook(mihai, r, RandomAfter(r.CreatedAt.AddDays(1), _now.AddDays(-2)), false, false);

        // --- Ioana: ~120 puncte, nicio rețetă validată: 16 gătiri (+80), 4 din cămară (+20), 10 evaluări lungi (+20).
        var ioana = users["ioana"];
        var ioanaFromPantry = recipes.Where(r => Eligible(r, ioana) && r.Main.Count is >= 3 and <= 6).OrderBy(_ => _rng.Next()).Take(4).ToList();
        pantries[ioana] = ioanaFromPantry.SelectMany(r => r.Main).Concat(basicCommon.Select(n => ing[n])).ToHashSet();
        var ioanaCooks = 0; var ioanaReviews = 0;
        foreach (var r in ioanaFromPantry)
        {
            cookedPairs.Add((ioana, r.Id));
            acts.Add(new CookAct(RandomAfter(r.CreatedAt.AddDays(1), _now.AddDays(-3)), ioana, r.Id, true, 5, Pick(LongComments, r, ioanaReviews)));
            ioanaCooks++; ioanaReviews++;
        }
        foreach (var r in recipes.Where(r => Eligible(r, ioana) && Score(r, pantries[ioana], ing) < 0.6).OrderBy(_ => _rng.Next()).Take(16 - ioanaCooks))
        {
            var review = ioanaReviews < 10;
            cookedPairs.Add((ioana, r.Id));
            acts.Add(new CookAct(RandomAfter(r.CreatedAt.AddDays(1), _now.AddDays(-3)), ioana, r.Id, false,
                review ? 4 + _rng.Next(2) : null, review ? Pick(LongComments, r, ioanaReviews + 3) : null));
            if (review) ioanaReviews++;
        }

        // --- Figuranții: cămara = ingredientele a 6 rețete gătite „din cămară” + gătiri obișnuite.
        foreach (var key in Figurants)
        {
            var uid = users[key];
            var fromPantry = recipes.Where(r => Eligible(r, uid) && r.Main.Count <= 7).OrderBy(_ => _rng.Next()).Take(key == "sorin" ? 1 : 4 + _rng.Next(4)).ToList();
            pantries[uid] = fromPantry.SelectMany(r => r.Main).Concat(basicCommon.Select(n => ing[n])).ToHashSet();
            foreach (var r in fromPantry) AddCook(uid, r, RandomAfter(r.CreatedAt.AddDays(1), _now.AddDays(-1)), true, _rng.NextDouble() < 0.6);
            foreach (var r in recipes.Where(r => Eligible(r, uid)).OrderBy(_ => _rng.Next()).Take(key == "sorin" ? 3 : 8 + _rng.Next(8)))
                AddCook(uid, r, RandomAfter(r.CreatedAt.AddDays(1), _now.AddDays(-1)), false, _rng.NextDouble() < 0.5);
        }

        // --- Cămări salvate
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            foreach (var (uid, items) in pantries)
                foreach (var id in items.Where(id => !IsBasic(id, ing))) db.PantryItems.Add(new PantryItem { UserId = uid, IngredientId = id });
            await db.SaveChangesAsync(ct);
        }

        // --- Provocări
        var radu = users["radu"];
        var pastStart = _now.AddDays(-17); var pastEnd = _now.AddDays(-10);
        var activeStart = _now.AddDays(-3); var activeEnd = _now.AddDays(4);
        int pastId = 0, activeId = 0;
        await InScopeAsync(pastStart.AddDays(-1), async sp =>
        {
            var cs = sp.GetRequiredService<ChallengeService>();
            var dessertCat = await sp.GetRequiredService<AppDbContext>().Categories.Where(c => c.Name == "Deserturi").Select(c => c.Id).FirstAsync(ct);
            pastId = (await cs.CreateForAsync(radu, new ChallengeInput("Deserturile bunicii",
                "Arată-ne desertul copilăriei: plăcinte, prăjituri și cozonaci ca la bunica.", nameof(ChallengeRuleType.Category),
                dessertCat.ToString(), pastStart, pastEnd, null), pastStart.AddDays(-1), ct)).Id;
        });
        await InScopeAsync(activeStart.AddDays(-1), async sp =>
        {
            activeId = (await sp.GetRequiredService<ChallengeService>().CreateForAsync(radu, new ChallengeInput("Cină în mai puțin de 30 de minute",
                "Cea mai bună cină pe care o poți pune pe masă în cel mult o jumătate de oră, după o zi lungă.", nameof(ChallengeRuleType.MaxMinutes),
                "30", activeStart, activeEnd, null), activeStart.AddDays(-1), ct)).Id;
        });
        await InScopeAsync(_now, async sp =>
        {
            await sp.GetRequiredService<ChallengeService>().CreateForAsync(radu, new ChallengeInput("Rețeta bunicii",
                "Rețete noi, scrise după caietul bunicii. Doar rețete publicate după începutul provocării.", nameof(ChallengeRuleType.NewRecipesOnly),
                null, _now.AddDays(5), _now.AddDays(12), null), _now, ct);
        });

        // Înscrieri: câte o rețetă proprie potrivită pentru fiecare figurant.
        var pastEntries = new List<(int User, RecipeInfo Recipe)>();
        var activeEntries = new List<(int User, RecipeInfo Recipe)>();
        foreach (var key in Figurants.Where(k => k != "sorin"))
        {
            var uid = users[key];
            var dessert = recipes.Where(r => r.AuthorId == uid && r.Category == "Deserturi" && r.CreatedAt < pastStart).OrderBy(_ => _rng.Next()).FirstOrDefault();
            if (dessert is not null && pastEntries.Count < 6) pastEntries.Add((uid, dessert));
            // „Cină”: fără deserturi, mic dejun sau aperitive în clasament.
            var quick = recipes.Where(r => r.AuthorId == uid && r.PrepMinutes <= 30 && r.CreatedAt < activeStart
                                           && r.Category is not ("Deserturi" or "Mic dejun" or "Aperitive și gustări"))
                .OrderBy(_ => _rng.Next()).FirstOrDefault();
            if (quick is not null && activeEntries.Count < 7) activeEntries.Add((uid, quick));
        }
        // Gătiri țintite în perioada provocărilor, ca să existe un clasament real.
        void TargetedCooks(List<(int User, RecipeInfo Recipe)> entries, DateTime from, DateTime to)
        {
            var counts = new[] { 5, 4, 3, 3, 2, 1, 1 };
            for (var i = 0; i < entries.Count; i++)
            {
                var (owner, r) = entries[i];
                var cooks = Figurants.Concat(["mihai"]).Select(k => users[k]).Where(u => u != owner && !cookedPairs.Contains((u, r.Id)))
                    .OrderBy(_ => _rng.Next()).Take(counts[Math.Min(i, counts.Length - 1)]);
                foreach (var u in cooks)
                {
                    if (u == mihai) continue; // Mihai își păstrează exact 4 gătiri anti-risipă
                    AddCook(u, r, RandomAfter(from.AddHours(2), to.AddHours(-1)), false, _rng.NextDouble() < 0.7);
                }
            }
        }

        // Cronologic: gătirile înainte de provocări, înscrierile, gătirile din provocări, podiumul trecut.
        acts.Sort((a, b) => a.At.CompareTo(b.At));
        await RunCooksAsync(acts.Where(a => a.At < pastStart.AddHours(1)).ToList(), ct);
        foreach (var (u, r) in pastEntries)
            await InScopeAsync(pastStart.AddHours(1), sp => sp.GetRequiredService<ChallengeService>().EnterForAsync(u, pastId, r.Id, pastStart.AddHours(1), ct));
        var before = acts.Count;
        TargetedCooks(pastEntries, pastStart, pastEnd);
        var rest = acts.Where(a => a.At >= pastStart.AddHours(1)).Concat(acts.Skip(before)).Distinct().OrderBy(a => a.At).ToList();
        await RunCooksAsync(rest.Where(a => a.At < activeStart.AddHours(1)).ToList(), ct);

        // Podiumul provocării trecute: primele 3 din clasament; câștigătoarea devine „Rețeta săptămânii”.
        await InScopeAsync(_now.AddDays(-2), async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var entries = await db.ChallengeEntries.Include(e => e.Recipe).Where(e => e.ChallengeId == pastId).ToListAsync(ct);
            var podium = ChallengeRules.Rank(entries).Take(3).Select(e => e.Id).ToList();
            if (podium.Count > 0)
                await sp.GetRequiredService<ChallengeService>().ConfirmPodiumAtAsync(pastId, new PodiumInput(podium), _now.AddDays(-2), ct, checkManager: false);
        });

        foreach (var (u, r) in activeEntries)
            await InScopeAsync(activeStart.AddHours(1), sp => sp.GetRequiredService<ChallengeService>().EnterForAsync(u, activeId, r.Id, activeStart.AddHours(1), ct));
        var before2 = acts.Count;
        TargetedCooks(activeEntries, activeStart, _now);
        var tail = rest.Where(a => a.At >= activeStart.AddHours(1)).Concat(acts.Skip(before2)).Where(a => a.At < _now).OrderBy(a => a.At).ToList();
        await RunCooksAsync(tail, ct);

        await SeedModerationAsync(users, recipes, ct);
        await FinishNotificationsAsync(users, ct);
    }

    private static bool IsBasic(int id, Dictionary<string, int> ing) =>
        id == ing["sare"] || id == ing["piper"] || id == ing["ulei"] || id == ing["apă"] || id == ing["zahăr"];

    private static double Score(RecipeInfo r, HashSet<int> pantry, Dictionary<string, int> _) =>
        r.Main.Count == 0 ? 1 : r.Main.Count(pantry.Contains) / (double)r.Main.Count;

    private async Task RunCooksAsync(List<CookAct> list, CancellationToken ct)
    {
        foreach (var a in list)
        {
            await InScopeAsync(a.At, async sp =>
            {
                var rs = sp.GetRequiredService<RecipeService>();
                var db = sp.GetRequiredService<AppDbContext>();
                if (await db.CookedEntries.AnyAsync(c => c.UserId == a.UserId && c.RecipeId == a.RecipeId, ct)) return;
                await rs.MarkCookedForAsync(a.UserId, a.RecipeId, a.FromPantry, a.At, ct);
            });
            if (a.Stars is int stars)
                await InScopeAsync(a.At.AddHours(2), sp => sp.GetRequiredService<RecipeService>()
                    .UpsertReviewForAsync(a.UserId, a.RecipeId, new ReviewInput(stars, a.Comment), a.At.AddHours(2), ct));
        }
    }

    // ------------------------------------------------------------------ moderare
    private async Task SeedModerationAsync(Dictionary<string, int> users, List<RecipeInfo> recipes, CancellationToken ct)
    {
        var sorin = users["sorin"];
        // O rețetă slabă, ascunsă automat după 3 raportări de la utilizatori diferiți.
        int junkId = 0;
        await InScopeAsync(_now.AddDays(-4), async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var cat = await db.Categories.Where(c => c.Name == "Supe și ciorbe").Select(c => c.Id).FirstAsync(ct);
            var ing = await db.Ingredients.Where(i => i.Name == "apă" || i.Name == "supă de legume concentrată").ToDictionaryAsync(i => i.Name, i => i.Id, ct);
            junkId = (await sp.GetRequiredService<RecipeService>().CreateForAsync(sorin, new RecipeInput("Supă instant de la plic, cea mai bună",
                cat, 5, 1, 1, 1, "Copiată de pe ambalaj. Cumpărați doar marca mea preferată!",
                [new(ing["apă"], null, 300, "ml", false), new(ing["supă de legume concentrată"], null, 1, "bucată", false)],
                ["Fierbe apa și pune plicul.", "Gata, nu mai trebuie nimic."], true), _now.AddDays(-4), false, ct)).Id;
        });
        foreach (var (k, reason, d) in new[] { ("elena", "Conținut copiat de pe ambalaj", -3.0), ("andrei", "Reclamă mascată", -2.5), ("diana", "Nu este o rețetă reală", -2.0) })
            await InScopeAsync(_now.AddDays(d), sp => sp.GetRequiredService<ReportService>().CreateForAsync(users[k], new ReportInput("recipe", junkId, reason), _now.AddDays(d), ct));

        // O evaluare spam, raportată de 2 utilizatori (încă vizibilă, în așteptarea deciziei).
        var target = recipes.Where(r => r.AuthorId == users["maria"]).OrderBy(r => r.Id).First();
        await InScopeAsync(_now.AddDays(-1), async sp =>
        {
            var review = await sp.GetRequiredService<RecipeService>().UpsertReviewForAsync(sorin, target.Id,
                new ReviewInput(5, "Super! Intrați pe site-ul meu pentru rețete secrete și reduceri la robote de bucătărie!!!"), _now.AddDays(-1), ct);
            await sp.GetRequiredService<ReportService>().CreateForAsync(users["cristina"], new ReportInput("review", review.Id, "Spam / reclamă"), _now.AddHours(-20), ct);
            await sp.GetRequiredService<ReportService>().CreateForAsync(users["vlad"], new ReportInput("review", review.Id, "Reclamă"), _now.AddHours(-18), ct);
        });

        // O cerere de Influencer în așteptare.
        using var scope = root.CreateScope();
        var db2 = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db2.InfluencerApplications.Add(new InfluencerApplication
        {
            UserId = users["alexandra"], SocialLinks = "https://www.tiktok.com/@alexandra.gateste https://www.instagram.com/alexandra.gateste",
            Followers = 5400, Motivation = "Postez rețete rapide pentru studenți de doi ani și aș vrea să organizez o provocare „Gătit cu 20 de lei”.",
            Status = ApplicationStatus.Pending, CreatedAt = _now.AddDays(-1)
        });
        await db2.SaveChangesAsync(ct);
    }

    private async Task FinishNotificationsAsync(Dictionary<string, int> users, CancellationToken ct)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var demo = new[] { users["mihai"], users["ioana"] };
        var cutoff = _now.AddDays(-2);
        foreach (var n in await db.Notifications.Where(n => !n.IsRead && (demo.Contains(n.UserId) || n.CreatedAt < cutoff)).ToListAsync(ct))
            n.IsRead = true;
        await db.SaveChangesAsync(ct);
    }
}

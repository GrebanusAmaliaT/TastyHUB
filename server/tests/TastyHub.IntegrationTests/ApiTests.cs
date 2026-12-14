using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace TastyHub.IntegrationTests;

[Collection("api")]
public class SearchTests(ApiFactory api)
{
    private async Task<string> Ids(params string[] names)
    {
        var ids = new List<string>();
        foreach (var n in names) ids.Add("Ingredients=" + await api.IngredientIdAsync(n));
        return string.Join("&", ids);
    }

    [Fact]
    public async Task Cautarea_dupa_ingrediente_ordoneaza_dupa_potrivire_si_arata_ce_lipseste()
    {
        var c = api.Anonymous();
        var r = await c.GetJsonAsync($"/api/search?{await Ids("ouă", "roșii", "ceapă", "telemea")}&K=2");
        var items = r.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(items);
        Assert.False(r.GetProperty("closest").GetBoolean());
        var percents = items.Select(i => i.GetProperty("matchPercent").GetInt32()).ToList();
        Assert.Equal(percents.OrderByDescending(p => p), percents);
        Assert.All(items, i =>
        {
            Assert.True(i.GetProperty("missingCount").GetInt32() <= 2);
            Assert.Equal(i.GetProperty("missingCount").GetInt32(), i.GetProperty("missing").GetArrayLength());
        });
        Assert.True(r.GetProperty("total").GetInt32() <= 20 || items.Count == 20, "pagini de 20");
    }

    [Fact]
    public async Task K_0_cere_toate_ingredientele_principale()
    {
        var r = await api.Anonymous().GetJsonAsync($"/api/search?{await Ids("ouă", "roșii", "ceapă", "telemea", "ardei gras")}&K=0");
        Assert.All(r.GetProperty("items").EnumerateArray(), i => Assert.Equal(0, i.GetProperty("missingCount").GetInt32()));
    }

    [Fact]
    public async Task Fara_rezultate_apar_cele_mai_apropiate_10_retete()
    {
        var r = await api.Anonymous().GetJsonAsync($"/api/search?{await Ids("scorțișoară")}&K=0&MaxMinutes=600");
        if (!r.GetProperty("closest").GetBoolean()) return; // dacă există rețete doar cu scorțișoară, nu se aplică
        Assert.InRange(r.GetProperty("items").GetArrayLength(), 1, 10);
    }

    [Fact]
    public async Task Cautarea_dupa_titlu_ignora_diacriticele()
    {
        var r = await api.Anonymous().GetJsonAsync("/api/search?Q=ciorba");
        var titles = r.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()!).ToList();
        Assert.NotEmpty(titles);
        Assert.All(titles, t => Assert.Contains("ciorb", t.ToLowerInvariant().Replace("ă", "a")));
    }

    [Fact]
    public async Task Filtrele_de_timp_si_vegetarian_sunt_respectate()
    {
        var c = api.Anonymous();
        var r = await c.GetJsonAsync("/api/search?MaxMinutes=30&Vegetarian=true&Sort=time");
        var items = r.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(items);
        Assert.All(items, i => Assert.True(i.GetProperty("prepMinutes").GetInt32() <= 30));
        var times = items.Select(i => i.GetProperty("prepMinutes").GetInt32()).ToList();
        Assert.Equal(times.Order(), times);
        foreach (var i in items.Take(5))
        {
            var d = await c.GetJsonAsync($"/api/recipes/{i.GetProperty("id").GetInt32()}");
            Assert.True(d.GetProperty("isVegetarian").GetBoolean());
        }
    }

    [Theory]
    [InlineData("rosii", "roșii")]
    [InlineData("tomate", "roșii")]
    [InlineData("ceapa", "ceapă")]
    public async Task Sugestiile_tolereaza_diacritice_si_sinonime(string q, string expected)
    {
        var r = await api.Anonymous().GetJsonAsync($"/api/ingredients/suggest?q={q}");
        Assert.Equal(expected, r.EnumerateArray().First().GetProperty("name").GetString());
    }
}

[Collection("api")]
public class AuthTests(ApiFactory api)
{
    [Fact]
    public async Task Inregistrarea_invalida_intoarce_erori_in_romana_pe_campuri()
    {
        var r = await api.Anonymous().PostAsJsonAsync("/api/auth/register", new { email = "nu-e-email", password = "scurt", displayName = "", gdprConsent = false });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var errors = (await r.JsonAsync()).GetProperty("errors");
        Assert.Contains("validă", errors.GetProperty("email")[0].GetString());
        Assert.Contains("cel puțin 8 caractere", errors.GetProperty("password")[0].GetString());
        Assert.True(errors.TryGetProperty("displayName", out _));
        Assert.True(errors.TryGetProperty("gdprConsent", out _));
    }

    [Fact]
    public async Task Emailul_duplicat_este_respins()
    {
        var r = await api.Anonymous().PostAsJsonAsync("/api/auth/register", new { email = "mihai@tastyhub.ro", password = "parola2026", displayName = "Alt Mihai", gdprConsent = true });
        Assert.False(r.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Contul_se_blocheaza_dupa_5_parole_gresite()
    {
        var c = await api.RegisterAsync("Blocat");
        var me = await c.GetJsonAsync("/api/auth/me");
        var email = me.GetProperty("user").GetProperty("email").GetString();
        var anon = api.Anonymous();
        HttpResponseMessage last = null!;
        for (var i = 0; i < 5; i++) last = await anon.PostAsJsonAsync("/api/auth/login", new { email, password = "gresita123" });
        Assert.Equal((HttpStatusCode)423, last.StatusCode);
        var ok = await anon.PostAsJsonAsync("/api/auth/login", new { email, password = "parola2026" });
        Assert.Equal((HttpStatusCode)423, ok.StatusCode);
    }

    [Fact]
    public async Task Endpointurile_protejate_cer_autentificare_si_rol()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Anonymous().GetAsync("/api/profile")).StatusCode);
        var cook = await api.LoginAsync("andrei");
        Assert.Equal(HttpStatusCode.Forbidden, (await cook.GetAsync("/api/admin/stats")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cook.PostAsJsonAsync("/api/challenges", new { title = "Test" })).StatusCode);
        var admin = await api.LoginAsync("admin");
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/stats")).StatusCode);
    }

    [Fact]
    public async Task Resetarea_parolei_functioneaza_cu_linkul_primit()
    {
        var c = await api.RegisterAsync("Uituc");
        var email = (await c.GetJsonAsync("/api/auth/me")).GetProperty("user").GetProperty("email").GetString()!;
        var anon = api.Anonymous();
        var f = await anon.PostOkAsync("/api/auth/forgot-password", new { email });
        var link = new Uri(f.GetProperty("devResetLink").GetString()!);
        var q = System.Web.HttpUtility.ParseQueryString(link.Query);
        var reset = await anon.PostAsJsonAsync("/api/auth/reset-password", new { email, token = q["token"], newPassword = "nouaParola1" });
        Assert.True(reset.IsSuccessStatusCode, await reset.Content.ReadAsStringAsync());
        var login = await anon.PostAsJsonAsync("/api/auth/login", new { email, password = "nouaParola1" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Linkul_de_resetare_ignora_un_Origin_strain()
    {
        var c = await api.RegisterAsync("Tinta");
        var email = (await c.GetJsonAsync("/api/auth/me")).GetProperty("user").GetProperty("email").GetString()!;
        var anon = api.Anonymous();
        anon.DefaultRequestHeaders.Add("Origin", "https://site-strain.example");
        var f = await anon.PostOkAsync("/api/auth/forgot-password", new { email });
        var link = f.GetProperty("devResetLink").GetString()!;
        Assert.DoesNotContain("site-strain.example", link);
    }
}

[Collection("api")]
public class RecipeFlowTests(ApiFactory api)
{
    internal static async Task<int> CategoryAsync(HttpClient c, string name)
    {
        var meta = await c.GetJsonAsync("/api/meta");
        return meta.GetProperty("categories").EnumerateArray().First(x => x.GetProperty("name").GetString()!.StartsWith(name)).GetProperty("id").GetInt32();
    }

    internal static async Task<object> RecipeAsync(ApiFactory api, HttpClient c, string title, int minutes)
    {
        return new
        {
            title, categoryId = await CategoryAsync(c, "Paste"), prepMinutes = minutes, difficulty = 1, costLevel = 1, servings = 2,
            description = "Rețetă de test.",
            ingredients = new object[]
            {
                new { ingredientId = await api.IngredientIdAsync("paste"), freeTextName = (string?)null, quantity = 200, unit = "g", isOptional = false },
                new { ingredientId = await api.IngredientIdAsync("dovlecei"), freeTextName = (string?)null, quantity = 1, unit = "bucată", isOptional = false },
                new { ingredientId = (int?)null, freeTextName = "sos secret al casei", quantity = 2, unit = "lingură", isOptional = true }
            },
            steps = new[] { "Fierbe pastele în apă cu sare.", "Amestecă totul și servește." },
            rightsConfirmed = true
        };
    }

    private static readonly byte[] Jpeg = Convert.FromBase64String(
        "/9j/4AAQSkZJRgABAQEASABIAAD/2wBDAP//////////////////////////////////////////////////////////////////////////////////////wgALCAABAAEBAREA/8QAFBABAAAAAAAAAAAAAAAAAAAAAP/aAAgBAQABPxA=");

    [Fact]
    public async Task Publicarea_invalida_intoarce_erori_pe_campuri()
    {
        var c = await api.RegisterAsync("Autor");
        var r = await c.PostAsJsonAsync("/api/recipes", new
        {
            title = "", categoryId = 0, prepMinutes = 0, difficulty = 0, costLevel = 0, servings = 0,
            ingredients = new[] { new { ingredientId = (int?)null, freeTextName = "", quantity = -1, unit = "kilogram", isOptional = false } },
            steps = Array.Empty<string>(), rightsConfirmed = false
        });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var e = (await r.JsonAsync()).GetProperty("errors");
        foreach (var key in new[] { "title", "categoryId", "prepMinutes", "ingredients", "steps", "rightsConfirmed" })
            Assert.True(e.TryGetProperty(key, out _), $"lipsește eroarea pentru {key}: {e}");
        Assert.Equal("Titlul este obligatoriu.", e.GetProperty("title")[0].GetString());
    }

    [Fact]
    public async Task Publicare_fotografie_gatire_evaluare_si_punctele_autorului()
    {
        var author = await api.RegisterAsync("Autoare");
        var me = (await author.GetJsonAsync("/api/auth/me")).GetProperty("user");
        var startPoints = me.GetProperty("totalPoints").GetInt32();

        // Publicare fără aprobare; ingredientul liber este păstrat.
        var created = await author.PostOkAsync("/api/recipes", await RecipeAsync(api, author, "Paste de test cu dovlecei", 20));
        var id = created.GetProperty("id").GetInt32();
        var detail = await api.Anonymous().GetJsonAsync($"/api/recipes/{id}");
        Assert.Equal("Published", detail.GetProperty("status").GetString());
        Assert.Contains(detail.GetProperty("ingredients").EnumerateArray(), i => i.GetProperty("isFreeText").GetBoolean());

        // Fotografia se verifică după conținut, nu după extensie.
        var fake = new MultipartFormDataContent { { new ByteArrayContent("nu sunt o poza"u8.ToArray()) { Headers = { ContentType = new MediaTypeHeaderValue("image/jpeg") } }, "photo", "poza.jpg" } };
        Assert.Equal(HttpStatusCode.BadRequest, (await author.PostAsync($"/api/recipes/{id}/photo", fake)).StatusCode);
        var real = new MultipartFormDataContent { { new ByteArrayContent(Jpeg) { Headers = { ContentType = new MediaTypeHeaderValue("image/jpeg") } }, "photo", "poza.jpg" } };
        var up = await author.PostAsync($"/api/recipes/{id}/photo", real);
        Assert.True(up.IsSuccessStatusCode, await up.Content.ReadAsStringAsync());
        var photoUrl = (await api.Anonymous().GetJsonAsync($"/api/recipes/{id}")).GetProperty("photoUrl").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await api.Anonymous().GetAsync(photoUrl)).StatusCode);

        // Autorul nu își poate marca propria rețetă.
        Assert.Equal(HttpStatusCode.BadRequest, (await author.PostAsJsonAsync($"/api/recipes/{id}/cooked", new { fromPantry = false })).StatusCode);

        // Altcineva o gătește: autorul primește 15 (cu poză) + 20 (prima gătire); a doua oară → 409.
        var cook = await api.RegisterAsync("Gurmand");
        var res = await cook.PostOkAsync($"/api/recipes/{id}/cooked", new { fromPantry = false });
        Assert.Equal(5, res.GetProperty("pointsEarned").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await cook.PostAsJsonAsync($"/api/recipes/{id}/cooked", new { fromPantry = false })).StatusCode);
        var after = (await author.GetJsonAsync("/api/auth/me")).GetProperty("user").GetProperty("totalPoints").GetInt32();
        Assert.Equal(startPoints + 35, after);

        // Notificare pentru autor + insigna „Prima rețetă validată”.
        var notifs = await author.GetJsonAsync("/api/notifications");
        Assert.Contains(notifs.EnumerateArray(), n => n.GetProperty("message").GetString()!.Contains("Gurmand"));
        var profile = await author.GetJsonAsync("/api/profile");
        Assert.Contains(profile.GetProperty("badges").EnumerateArray(), b => b.GetProperty("code").GetString() == "PRIMA_RETETA_VALIDATA" && b.GetProperty("earned").GetBoolean());

        // Evaluare cu comentariu ≥ 30 de caractere după gătire → +2 pentru evaluator; media se actualizează.
        var rv = await cook.PostOkAsync($"/api/recipes/{id}/reviews", new { stars = 4, comment = "Foarte bună, am adăugat și puțin piper negru." });
        Assert.Equal(4, rv.GetProperty("stars").GetInt32());
        var d2 = await api.Anonymous().GetJsonAsync($"/api/recipes/{id}");
        Assert.Equal(1, d2.GetProperty("ratingCount").GetInt32());
        Assert.Equal(1, d2.GetProperty("cookedCount").GetInt32());
    }

    [Fact]
    public async Task Gatirea_din_camara_acorda_bonus_anti_risipa()
    {
        var cook = await api.RegisterAsync("Econom");
        var ids = new[] { "paste", "dovlecei" };
        var pantry = new List<int>();
        foreach (var n in ids) pantry.Add(await api.IngredientIdAsync(n));
        (await cook.PutAsJsonAsync("/api/pantry", new { ingredientIds = pantry })).EnsureSuccessStatusCode();
        var author = await api.RegisterAsync("AutorAW");
        var id = (await author.PostOkAsync("/api/recipes", await RecipeAsync(api, author, "Paste anti-risipă de test", 15))).GetProperty("id").GetInt32();
        var res = await cook.PostOkAsync($"/api/recipes/{id}/cooked", new { fromPantry = true });
        Assert.True(res.GetProperty("antiWaste").GetBoolean());
        Assert.Equal(100, res.GetProperty("matchPercent").GetInt32());
        Assert.Equal(10, res.GetProperty("pointsEarned").GetInt32());
    }

    [Fact]
    public async Task Trei_raportari_ascund_automat_reteta()
    {
        var author = await api.RegisterAsync("Spammer");
        var id = (await author.PostOkAsync("/api/recipes", await RecipeAsync(api, author, "Rețetă raportată de test", 10))).GetProperty("id").GetInt32();
        foreach (var name in new[] { "R1", "R2", "R3" })
        {
            var u = await api.RegisterAsync(name);
            await u.PostOkAsync("/api/reports", new { targetType = "recipe", targetId = id, reason = "Spam sau reclamă" });
        }
        Assert.Equal("Hidden", (await author.GetJsonAsync($"/api/recipes/{id}")).GetProperty("status").GetString());
        var search = await api.Anonymous().GetJsonAsync("/api/search?Q=" + Uri.EscapeDataString("Rețetă raportată de test"));
        Assert.Equal(0, search.GetProperty("total").GetInt32());

        // Administratorul o reafișează.
        var admin = await api.LoginAsync("admin");
        await admin.PostOkAsync($"/api/admin/reports/recipe/{id}/resolve", new { action = "reafiseaza" });
        Assert.Equal("Published", (await api.Anonymous().GetJsonAsync($"/api/recipes/{id}")).GetProperty("status").GetString());
    }
}

[Collection("api")]
public class ChallengeFlowTests(ApiFactory api)
{
    [Fact]
    public async Task Provocare_inscriere_cu_eligibilitate_clasament_si_podium()
    {
        var radu = await api.LoginAsync("radu");
        var ch = await radu.PostOkAsync("/api/challenges", new { title = "Paste în sub 20 de minute", description = "Test", ruleType = "MaxMinutes", ruleValue = "20", durationDays = 3 });
        var chId = ch.GetProperty("id").GetInt32();

        var cook = await api.RegisterAsync("Concurent");
        var slow = (await cook.PostOkAsync("/api/recipes", await RecipeFlowTests.RecipeAsync(api, cook, "Paste lente de test", 45))).GetProperty("id").GetInt32();
        var fast = (await cook.PostOkAsync("/api/recipes", await RecipeFlowTests.RecipeAsync(api, cook, "Paste rapide de test", 15))).GetProperty("id").GetInt32();

        // Eligibilitatea se verifică automat, cu mesaj clar.
        var bad = await cook.PostAsJsonAsync($"/api/challenges/{chId}/entries", new { recipeId = slow });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("45 de minute", await bad.Content.ReadAsStringAsync());
        var entry = await cook.PostOkAsync($"/api/challenges/{chId}/entries", new { recipeId = fast });
        var entryId = entry.GetProperty("id").GetInt32();
        var again = await cook.PostAsJsonAsync($"/api/challenges/{chId}/entries", new { recipeId = fast });
        Assert.False(again.IsSuccessStatusCode, "O singură înscriere per utilizator și provocare");

        // Clasamentul crește la fiecare „Am gătit-o”.
        foreach (var n in new[] { "Fan1", "Fan2" })
            await (await api.RegisterAsync(n)).PostOkAsync($"/api/recipes/{fast}/cooked", new { fromPantry = false });
        var detail = await api.Anonymous().GetJsonAsync($"/api/challenges/{chId}");
        var row = detail.GetProperty("ranking").EnumerateArray().First(r => r.GetProperty("id").GetInt32() == entryId);
        Assert.Equal(2, row.GetProperty("cookedInChallenge").GetInt32());

        // Influencerul închide acum provocarea și alege podiumul.
        var closed = await radu.PostOkAsync($"/api/challenges/{chId}/close-now");
        Assert.NotEqual("active", closed.GetProperty("phase").GetString());
        var finalists = await radu.GetJsonAsync($"/api/challenges/{chId}/finalists");
        Assert.Contains(finalists.EnumerateArray(), f => f.GetProperty("id").GetInt32() == entryId);
        var otherCook = await api.LoginAsync("andrei");
        Assert.Equal(HttpStatusCode.Forbidden, (await otherCook.PostAsJsonAsync($"/api/challenges/{chId}/podium", new { entryIds = new[] { entryId } })).StatusCode);
        var before = (await cook.GetJsonAsync("/api/auth/me")).GetProperty("user").GetProperty("totalPoints").GetInt32();
        await radu.PostOkAsync($"/api/challenges/{chId}/podium", new { entryIds = new[] { entryId } });
        var afterPts = (await cook.GetJsonAsync("/api/auth/me")).GetProperty("user").GetProperty("totalPoints").GetInt32();
        Assert.Equal(before + 150, afterPts);
        var profile = await cook.GetJsonAsync("/api/profile");
        Assert.Contains(profile.GetProperty("badges").EnumerateArray(), b => b.GetProperty("code").GetString() == "CASTIGATOR_PROVOCARE" && b.GetProperty("earned").GetBoolean());

        // Rețeta câștigătoare devine „Rețeta săptămânii” pe pagina principală.
        var home = await api.Anonymous().GetJsonAsync("/api/home");
        Assert.Equal(fast, home.GetProperty("weeklyRecipe").GetProperty("id").GetInt32());
    }
}

[Collection("api")]
public class PerformanceTests(ApiFactory api)
{
    /// <summary>Cerința de performanță: căutarea „Ce pot găti?” sub 2 secunde pe cel puțin 1000 de rețete.</summary>
    [Fact]
    public async Task Cautarea_ramane_sub_2_secunde_la_1000_de_retete()
    {
        _ = api.Anonymous(); // pornește aplicația (migrare + seed)
        var existing = Convert.ToInt32(await api.ScalarAsync("SELECT count(*) FROM recipes"));
        var toAdd = Math.Max(0, 1000 - existing);
        await using (var db = api.OpenDb())
        {
            await using var cmd = db.CreateCommand();
            // Copii ale rețetelor existente (cu aceleași ingrediente), marcate „[perf]”.
            cmd.CommandText = $"""
                CREATE TEMP TABLE src AS SELECT id FROM recipes WHERE status = 0 ORDER BY id;
                CREATE TEMP TABLE map AS
                  SELECT g AS n, (SELECT id FROM src OFFSET (g % (SELECT count(*) FROM src)) LIMIT 1) AS src_id FROM generate_series(1, {toAdd}) g;
                ALTER TABLE map ADD COLUMN new_id int;
                DO $$ DECLARE r record; nid int; BEGIN
                  FOR r IN SELECT * FROM map LOOP
                    INSERT INTO recipes (title, slug, description, category_id, prep_minutes, difficulty, cost_level, servings, author_id, status, main_ingredient_count, cooked_count, avg_rating, rating_count, rights_confirmed, created_at, updated_at)
                    SELECT left('[perf] ' || title || ' ' || r.n, 120), left(slug, 80) || '-' || r.n, description, category_id, prep_minutes, difficulty, cost_level, servings, author_id, 0, main_ingredient_count, 0, 0, 0, true, created_at, updated_at
                    FROM recipes WHERE id = r.src_id RETURNING id INTO nid;
                    INSERT INTO recipe_ingredients (recipe_id, ingredient_id, free_text_name, quantity, unit, is_optional, position)
                    SELECT nid, ingredient_id, free_text_name, quantity, unit, is_optional, position FROM recipe_ingredients WHERE recipe_id = r.src_id;
                  END LOOP; END $$;
                """;
            await cmd.ExecuteNonQueryAsync();
        }
        try
        {
            Assert.True(Convert.ToInt32(await api.ScalarAsync("SELECT count(*) FROM recipes")) >= 1000);
            var ids = new List<string>();
            foreach (var n in new[] { "ouă", "roșii", "ceapă", "telemea", "făină", "lapte" }) ids.Add("Ingredients=" + await api.IngredientIdAsync(n));
            var c = api.Anonymous();
            await c.GetJsonAsync($"/api/search?{string.Join("&", ids)}"); // încălzire
            var sw = Stopwatch.StartNew();
            var r = await c.GetJsonAsync($"/api/search?{string.Join("&", ids)}&K=2");
            sw.Stop();
            Assert.True(r.GetProperty("total").GetInt32() > 20);
            Assert.True(sw.ElapsedMilliseconds < 2000, $"Căutarea a durat {sw.ElapsedMilliseconds} ms");
            var text = Stopwatch.StartNew();
            await c.GetJsonAsync("/api/search?Q=ciorba&MaxMinutes=60&Vegetarian=true");
            Assert.True(text.ElapsedMilliseconds < 2000, $"Căutarea după titlu a durat {text.ElapsedMilliseconds} ms");
        }
        finally
        {
            await api.ScalarAsync("DELETE FROM recipe_ingredients WHERE recipe_id IN (SELECT id FROM recipes WHERE title LIKE '[perf]%'); DELETE FROM recipes WHERE title LIKE '[perf]%';");
        }
    }
}

using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Application.Services;
using TastyHub.Domain.Entities;

namespace TastyHub.UnitTests;

/// <summary>Interogarea SQL înlocuită de un fals care înregistrează parametrii primiți.</summary>
public sealed class FakeMatchingQuery : IMatchingQuery
{
    public List<MatchQuery> Calls { get; } = [];
    public Func<MatchQuery, MatchPage> Respond { get; set; } = _ => new MatchPage([], 0);
    public Dictionary<int, List<string>> Missing { get; set; } = new();
    public IReadOnlyCollection<int>? MissingAskedFor { get; private set; }

    public Task<MatchPage> SearchAsync(MatchQuery query, CancellationToken ct = default)
    {
        Calls.Add(query);
        return Task.FromResult(Respond(query));
    }

    public Task<Dictionary<int, List<string>>> MissingAsync(IReadOnlyCollection<int> recipeIds, IReadOnlyCollection<int> expandedPantry,
        IReadOnlyCollection<int> basic, CancellationToken ct = default)
    {
        MissingAskedFor = recipeIds;
        return Task.FromResult(Missing);
    }

    public Task<List<int>> SuggestIngredientIdsAsync(string normalizedText, int take, CancellationToken ct = default) => Task.FromResult(new List<int>());
}

public class MatchingServiceTests : IDisposable
{
    private readonly TestDb t = new();
    private readonly FakeMatchingQuery q = new();
    public void Dispose() => t.Dispose();

    // Dicționar: roșii (1) ← roșii cherry (2); ouă (3); sare (4, de bază); ulei (5, de bază); telemea (6).
    public MatchingServiceTests()
    {
        t.Db.Ingredients.AddRange(
            new Ingredient { Id = 1, Name = "roșii", NormalizedName = "rosii", Category = "Legume" },
            new Ingredient { Id = 2, Name = "roșii cherry", NormalizedName = "rosii cherry", Category = "Legume", ParentId = 1 },
            new Ingredient { Id = 3, Name = "ouă", NormalizedName = "oua", Category = "Lactate și ouă" },
            new Ingredient { Id = 4, Name = "sare", NormalizedName = "sare", Category = "Condimente", IsBasic = true },
            new Ingredient { Id = 5, Name = "ulei", NormalizedName = "ulei", Category = "Uleiuri", IsBasic = true },
            new Ingredient { Id = 6, Name = "telemea", NormalizedName = "telemea", Category = "Lactate și ouă" });
        t.User(1, "Chef Radu");
        t.Db.Members.Single(u => u.Id == 1).IsInfluencer = true;
        t.Db.Members.Single(u => u.Id == 1).SocialLink = "https://exemplu.ro/radu";
        t.User(2, "Ioana", 160);
        t.Db.SaveChanges();
        t.Recipe(10, 1, "Ouă cu roșii", photo: true);
        t.Recipe(11, 2, "Salată de roșii");
        t.Recipe(12, 1, "Omletă");
    }

    private MatchingService Service() =>
        new(t.Db, q, new IngredientGraph(t.Db), new CardMapper(t.Levels, new FakeImages()));

    [Fact]
    public async Task Fara_ingrediente_sorteaza_implicit_dupa_cele_mai_gatite_si_nu_calculeaza_potrivirea()
    {
        q.Respond = _ => new MatchPage([new MatchRow(11, 0, 0, 0), new MatchRow(10, 0, 0, 0)], 2);
        var r = await Service().SearchAsync(new SearchRequest(), default);

        var call = Assert.Single(q.Calls);
        Assert.Equal("cooked", call.Sort);
        Assert.False(call.HasIngredients);
        Assert.Null(call.MaxMissing);
        Assert.Empty(call.ExpandedPantry);
        Assert.Equal(0, call.Offset);
        Assert.Equal(20, call.Limit);
        Assert.Equal([11, 10], r.Items.Select(i => i.Id));
        Assert.All(r.Items, i => { Assert.Null(i.MatchPercent); Assert.Null(i.Missing); Assert.Null(i.MissingCount); });
        Assert.False(r.Closest);
        Assert.Equal(2, r.Total);
        Assert.Null(q.MissingAskedFor);
    }

    [Fact]
    public async Task Cu_ingrediente_sorteaza_dupa_potrivire_cu_k_implicit_2_si_camara_extinsa()
    {
        q.Respond = _ => new MatchPage([new MatchRow(10, 3, 2, 2 / 3.0), new MatchRow(11, 2, 1, 0.5)], 2);
        q.Missing = new() { [10] = ["telemea"], [11] = ["castraveți"] };
        var r = await Service().SearchAsync(new SearchRequest { Ingredients = [2, 3, 3, 999] }, default);

        var call = Assert.Single(q.Calls);
        Assert.Equal("match", call.Sort);
        Assert.True(call.HasIngredients);
        Assert.Equal(2, call.MaxMissing);
        // H' = {roșii cherry, ouă} ∪ strămoși (roșii) ∪ bază (sare, ulei); id-urile necunoscute sunt ignorate.
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, call.ExpandedPantry.OrderBy(x => x));
        Assert.Equal(new[] { 4, 5 }, call.Basic.OrderBy(x => x));

        Assert.Equal(67, r.Items[0].MatchPercent);
        Assert.Equal(["telemea"], r.Items[0].Missing!);
        Assert.Equal(1, r.Items[0].MissingCount);
        Assert.Equal(50, r.Items[1].MatchPercent);
        Assert.Equal(new[] { 10, 11 }, q.MissingAskedFor);
        Assert.Equal(2, r.K);
    }

    [Fact]
    public async Task Card_contine_autorul_nivelul_fotografia_si_eticheta_de_influencer()
    {
        q.Respond = _ => new MatchPage([new MatchRow(10, 2, 2, 1), new MatchRow(11, 2, 2, 1)], 2);
        var r = await Service().SearchAsync(new SearchRequest { Ingredients = [1] }, default);

        var a = r.Items[0];
        Assert.Equal("Ouă cu roșii", a.Title);
        Assert.Equal("/images/foto.jpg", a.PhotoUrl);
        Assert.Equal("Paste, orez și cereale", a.CategoryName);
        Assert.True(a.Author.IsInfluencer);
        Assert.Equal("https://exemplu.ro/radu", a.Author.SocialLink);
        Assert.Equal(100, a.MatchPercent);
        Assert.Empty(a.Missing!);
        var b = r.Items[1];
        Assert.Null(b.PhotoUrl);
        Assert.Equal("Bucătar", b.Author.LevelName);
        Assert.Null(b.Author.SocialLink);
    }

    [Fact]
    public async Task Fara_rezultate_cu_cel_mult_k_lipsa_intoarce_cele_mai_apropiate_10()
    {
        q.Respond = mq => mq.MaxMissing is null
            ? new MatchPage([new MatchRow(12, 5, 1, 0.2), new MatchRow(11, 4, 0, 0)], 57)
            : new MatchPage([], 0);
        var r = await Service().SearchAsync(new SearchRequest { Ingredients = [3], K = 0, Page = 3, Sort = "rating" }, default);

        Assert.Equal(2, q.Calls.Count);
        Assert.Equal(0, q.Calls[0].MaxMissing);
        Assert.Equal("rating", q.Calls[0].Sort);
        Assert.Equal(40, q.Calls[0].Offset);
        var fallback = q.Calls[1];
        Assert.Null(fallback.MaxMissing);
        Assert.Equal("match", fallback.Sort);
        Assert.Equal(0, fallback.Offset);
        Assert.Equal(10, fallback.Limit);
        Assert.True(r.Closest);
        Assert.Equal(1, r.Page);
        Assert.Equal(2, r.Total);
        Assert.Equal(20, r.Items[0].MatchPercent);
        Assert.Equal(0, r.K);
    }

    [Fact]
    public async Task Fara_rezultate_si_fara_ingrediente_nu_se_aplica_rezerva()
    {
        var r = await Service().SearchAsync(new SearchRequest { Q = "inexistent" }, default);
        Assert.Single(q.Calls);
        Assert.False(r.Closest);
        Assert.Empty(r.Items);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(-3, 0)]
    [InlineData(4, 4)]
    [InlineData(99, 5)]
    public async Task K_este_limitat_intre_0_si_5(int? k, int expected)
    {
        await Service().SearchAsync(new SearchRequest { Ingredients = [1], K = k }, default);
        Assert.Equal(expected, q.Calls[0].MaxMissing);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-5, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 20)]
    [InlineData(5, 80)]
    public async Task Pagina_este_cel_putin_1_si_are_20_de_rezultate(int page, int offset)
    {
        await Service().SearchAsync(new SearchRequest { Page = page }, default);
        Assert.Equal(offset, q.Calls[0].Offset);
        Assert.Equal(20, q.Calls[0].Limit);
    }

    [Theory]
    [InlineData("match", false, "cooked")]
    [InlineData("match", true, "match")]
    [InlineData("rating", false, "rating")]
    [InlineData("newest", true, "newest")]
    [InlineData("time", false, "time")]
    [InlineData("cooked", true, "cooked")]
    [InlineData("necunoscut", true, "match")]
    [InlineData("necunoscut", false, "cooked")]
    [InlineData(null, true, "match")]
    public async Task Sortarea_valida_este_pastrata_iar_cea_invalida_inlocuita(string? sort, bool withIngredients, string expected)
    {
        await Service().SearchAsync(new SearchRequest { Sort = sort, Ingredients = withIngredients ? [3] : [] }, default);
        Assert.Equal(expected, q.Calls[0].Sort);
    }

    [Fact]
    public async Task Filtrele_sunt_transmise_iar_valorile_invalide_eliminate()
    {
        await Service().SearchAsync(new SearchRequest
        {
            Q = "  ciorbă  ", CategoryId = 3, MaxMinutes = 30, Difficulty = [0, 1, 3, 4], Cost = [2, 9], Vegetarian = true, Fasting = true,
            ExcludeAllergens = [7, 8]
        }, default);
        var c = q.Calls[0];
        Assert.Equal("ciorbă", c.Text);
        Assert.Equal(3, c.CategoryId);
        Assert.Equal(30, c.MaxMinutes);
        Assert.Equal(new[] { 1, 3 }, c.Difficulties);
        Assert.Equal(new[] { 2 }, c.Costs);
        Assert.True(c.Vegetarian);
        Assert.True(c.Fasting);
        Assert.Equal(new[] { 7, 8 }, c.ExcludeAllergens);

        q.Calls.Clear();
        await Service().SearchAsync(new SearchRequest { Q = "   " }, default);
        Assert.Null(q.Calls[0].Text);
    }

    [Fact]
    public async Task Randurile_pentru_retete_inexistente_sunt_ignorate_si_lipsa_lipsurilor_devine_lista_goala()
    {
        q.Respond = _ => new MatchPage([new MatchRow(999, 1, 1, 1), new MatchRow(10, 2, 1, 0.5)], 2);
        var r = await Service().SearchAsync(new SearchRequest { Ingredients = [3] }, default);
        var item = Assert.Single(r.Items);
        Assert.Equal(10, item.Id);
        Assert.Empty(item.Missing!);
        Assert.Equal(0, item.MissingCount);
    }

    [Fact]
    public async Task Autorul_sters_apare_anonim_pe_card()
    {
        t.Db.Members.Single(u => u.Id == 2).DeletedAt = TestDb.Now;
        t.Db.SaveChanges();
        q.Respond = _ => new MatchPage([new MatchRow(11, 0, 0, 0)], 1);
        var r = await Service().SearchAsync(new SearchRequest(), default);
        Assert.Equal(User.DeletedDisplayName, r.Items[0].Author.DisplayName);
        Assert.True(r.Items[0].Author.IsDeleted);
    }

    [Fact]
    public async Task IngredientGraph_calculeaza_scorul_unei_retete_ignorand_optionalele_si_textul_liber()
    {
        t.Db.RecipeIngredients.AddRange(
            new RecipeIngredient { RecipeId = 10, IngredientId = 1, Quantity = 2, Unit = "bucată" },
            new RecipeIngredient { RecipeId = 10, IngredientId = 3, Quantity = 4, Unit = "bucată" },
            new RecipeIngredient { RecipeId = 10, IngredientId = 4, Quantity = 1, Unit = "praf" },
            new RecipeIngredient { RecipeId = 10, IngredientId = 6, Quantity = 100, Unit = "g", IsOptional = true },
            new RecipeIngredient { RecipeId = 10, FreeTextName = "sos chipotle", Quantity = 1, Unit = "lingură" });
        t.Db.SaveChanges();
        var g = new IngredientGraph(t.Db);
        var m = await g.ScoreRecipeAsync(10, [2], default);
        Assert.Equal(2, m.MainCount);
        Assert.Equal(0.5, m.Score);
        Assert.Equal([3], m.Missing);
        Assert.Equal(1.0, (await g.ScoreRecipeAsync(10, [2, 3], default)).Score);
    }
}

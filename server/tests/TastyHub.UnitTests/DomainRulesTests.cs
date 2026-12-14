using TastyHub.Domain.Common;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Rules;

namespace TastyHub.UnitTests;

public class PointRulesTests
{
    [Fact]
    public void Valorile_din_tabelul_de_punctaj()
    {
        Assert.Equal(10, PointRules.AuthorPointsForCook(false));
        Assert.Equal(15, PointRules.AuthorPointsForCook(true));
        Assert.Equal(20, PointRules.FirstCookBonus);
        Assert.Equal(5, PointRules.Cooked);
        Assert.Equal(5, PointRules.AntiWaste);
        Assert.Equal(2, PointRules.Review);
        Assert.Equal(15, PointRules.ChallengeEntry);
        Assert.Equal(TimeSpan.FromDays(7), PointRules.WeeklyWindow);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(10, false)]
    public void Limita_saptamanala(int already, bool ok) => Assert.Equal(ok, PointRules.AuthorWithinWeeklyLimit(already));

    [Theory]
    [InlineData(true, 0.7, true)]
    [InlineData(true, 0.6999999999, true)]
    [InlineData(true, 0.69, false)]
    [InlineData(false, 0.95, false)]
    [InlineData(true, null, false)]
    public void Anti_risipa(bool fromPantry, double? score, bool expected) => Assert.Equal(expected, PointRules.IsAntiWaste(fromPantry, score));

    [Theory]
    [InlineData("Foarte bună rețeta, o mai fac sigur!", true, true)]
    [InlineData("Foarte bună rețeta, o mai fac sigur!", false, false)]
    [InlineData("Scurt", true, false)]
    [InlineData("   ", true, false)]
    [InlineData(null, true, false)]
    public void Evaluare_cu_puncte(string? comment, bool cooked, bool expected) =>
        Assert.Equal(expected, PointRules.ReviewEarnsPoints(comment, cooked));

    [Fact]
    public void Comentariul_de_exact_30_de_caractere_dupa_trim_aduce_puncte()
    {
        Assert.True(PointRules.ReviewEarnsPoints("  " + new string('a', 30) + "  ", true));
        Assert.False(PointRules.ReviewEarnsPoints(new string('a', 29), true));
    }

    [Theory]
    [InlineData(1, 150)]
    [InlineData(2, 100)]
    [InlineData(3, 60)]
    public void Podium(int place, int pts) => Assert.Equal(pts, PointRules.PodiumPoints(place));

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Podium_loc_invalid(int place) => Assert.Throws<ArgumentOutOfRangeException>(() => PointRules.PodiumPoints(place));
}

public class LevelPolicyTests
{
    private readonly LevelPolicy p = new();

    [Theory]
    [InlineData(0, 0)]
    [InlineData(149, 0)]
    [InlineData(150, 1)]
    [InlineData(499, 1)]
    [InlineData(500, 2)]
    [InlineData(1199, 2)]
    [InlineData(1200, 3)]
    [InlineData(2999, 3)]
    [InlineData(3000, 4)]
    [InlineData(100000, 4)]
    [InlineData(-10, 0)]
    public void Nivelul_dupa_praguri(int points, int level) => Assert.Equal(level, p.LevelFor(points));

    [Fact]
    public void Numele_nivelurilor_si_beneficiile()
    {
        Assert.Equal(["Ucenic", "Bucătar", "Sous-chef", "Chef", "Chef executiv"], p.Levels.Select(l => l.Name));
        Assert.Equal([0, 150, 500, 1200, 3000], p.Levels.Select(l => l.Threshold));
        Assert.Equal("Chef executiv", p.NameOf(99));
        Assert.Equal("Ucenic", p.NameOf(-1));
        Assert.Contains("Colecții publice", p.Get(1).Unlocks);
    }

    [Theory]
    [InlineData(0, 150)]
    [InlineData(155, 500)]
    [InlineData(1200, 3000)]
    [InlineData(3000, null)]
    public void Pragul_urmator(int points, int? next) => Assert.Equal(next, p.NextThreshold(points));

    [Theory]
    [InlineData(0, 0.0)]
    [InlineData(75, 0.5)]
    [InlineData(150, 0.0)]
    [InlineData(325, 0.5)]
    [InlineData(5000, 1.0)]
    public void Progresul(int points, double expected) => Assert.Equal(expected, p.Progress(points), 3);

    [Fact]
    public void Praguri_configurabile()
    {
        var c = new LevelPolicy([0, 10, 20, 30, 40]);
        Assert.Equal(2, c.LevelFor(25));
        Assert.Equal("Sous-chef", c.Get(2).Name);
        Assert.Same(LevelPolicy.Defaults, new LevelPolicy([]).Levels);
        Assert.Same(LevelPolicy.Defaults, new LevelPolicy(null).Levels);
    }

    [Theory]
    [InlineData(new[] { 0, 150, 500, 1200 }, "exact 5")]
    [InlineData(new[] { 10, 150, 500, 1200, 3000 }, "Primul prag")]
    [InlineData(new[] { 0, 150, 150, 1200, 3000 }, "strict crescătoare")]
    [InlineData(new[] { 0, 500, 150, 1200, 3000 }, "strict crescătoare")]
    public void Praguri_invalide(int[] t, string msg) => Assert.Contains(msg, Assert.Throws<ArgumentException>(() => new LevelPolicy(t)).Message);
}

public class BadgeRulesTests
{
    [Theory]
    [InlineData(0, new string[0])]
    [InlineData(4, new string[0])]
    [InlineData(5, new[] { BadgeCodes.AntiWasteBronze })]
    [InlineData(19, new[] { BadgeCodes.AntiWasteBronze })]
    [InlineData(20, new[] { BadgeCodes.AntiWasteBronze, BadgeCodes.AntiWasteSilver })]
    [InlineData(50, new[] { BadgeCodes.AntiWasteBronze, BadgeCodes.AntiWasteSilver, BadgeCodes.AntiWasteGold })]
    public void Insigne_anti_risipa(int count, string[] expected) => Assert.Equal(expected, BadgeRules.AntiWasteBadgesFor(count));

    [Fact]
    public void Perioada_de_fondator_este_de_30_de_zile_dupa_lansare()
    {
        var launch = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.True(BadgeRules.IsFounderPeriod(launch.AddDays(-100), launch));
        Assert.True(BadgeRules.IsFounderPeriod(launch.AddDays(29.9), launch));
        Assert.False(BadgeRules.IsFounderPeriod(launch.AddDays(30), launch));
    }

    [Fact]
    public void Catalogul_are_6_insigne_unice() =>
        Assert.Equal(6, BadgeRules.All.Select(b => b.Code).Distinct().Count());
}

public class ChallengeRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
    private const int Influencer = 4, Ioana = 3;

    private static Challenge Ch(ChallengeRuleType type, string? value, ChallengeStatus status = ChallengeStatus.Published, int startDays = -3, int endDays = 4) => new()
    {
        Id = 1, InfluencerId = Influencer, Title = "Cină în mai puțin de 30 de minute", RuleType = type, RuleValue = value,
        StartsAt = Now.AddDays(startDays), EndsAt = Now.AddDays(endDays), Status = status
    };

    private static RecipeFacts R(int minutes = 25, int main = 4, int category = 2, bool fasting = false, int author = Ioana,
        RecipeStatus status = RecipeStatus.Published, int createdDays = -10) =>
        new(10, author, status, minutes, main, category, fasting, Now.AddDays(createdDays));

    [Fact]
    public void Regula_timpului_respinge_musacaua_de_45_de_minute_cu_mesaj_clar()
    {
        var r = ChallengeRules.CheckEligibility(Ch(ChallengeRuleType.MaxMinutes, "30"), R(minutes: 45), Ioana, Now, false);
        Assert.False(r.Eligible);
        Assert.Equal("Rețeta are 45 de minute, iar regula provocării cere cel mult 30 de minute.", r.Reason);
        Assert.True(ChallengeRules.CheckEligibility(Ch(ChallengeRuleType.MaxMinutes, "30"), R(minutes: 30), Ioana, Now, false).Eligible);
    }

    [Fact]
    public void Regula_numarului_de_ingrediente_principale()
    {
        var c = Ch(ChallengeRuleType.MaxMainIngredients, "5");
        Assert.True(ChallengeRules.CheckEligibility(c, R(main: 5), Ioana, Now, false).Eligible);
        var r = ChallengeRules.CheckEligibility(c, R(main: 7), Ioana, Now, false);
        Assert.Equal("Rețeta are 7 ingrediente principale, iar regula cere cel mult 5.", r.Reason);
    }

    [Fact]
    public void Regula_categoriei()
    {
        var c = Ch(ChallengeRuleType.Category, "9");
        Assert.True(ChallengeRules.CheckEligibility(c, R(category: 9), Ioana, Now, false).Eligible);
        Assert.Contains("categoria", ChallengeRules.CheckEligibility(c, R(category: 2), Ioana, Now, false).Reason);
    }

    [Fact]
    public void Regula_de_post()
    {
        var c = Ch(ChallengeRuleType.Fasting, null);
        Assert.True(ChallengeRules.CheckEligibility(c, R(fasting: true), Ioana, Now, false).Eligible);
        Assert.Contains("de post", ChallengeRules.CheckEligibility(c, R(fasting: false), Ioana, Now, false).Reason);
    }

    [Fact]
    public void Regula_retetelor_noi()
    {
        var c = Ch(ChallengeRuleType.NewRecipesOnly, null);
        Assert.True(ChallengeRules.CheckEligibility(c, R(createdDays: -1), Ioana, Now, false).Eligible);
        Assert.Contains("după începutul", ChallengeRules.CheckEligibility(c, R(createdDays: -10), Ioana, Now, false).Reason);
    }

    [Fact]
    public void Verificari_generale_inaintea_regulii()
    {
        var c = Ch(ChallengeRuleType.MaxMinutes, "30");
        Assert.Contains("activă", ChallengeRules.CheckEligibility(Ch(ChallengeRuleType.MaxMinutes, "30", startDays: 1, endDays: 8), R(), Ioana, Now, false).Reason);
        Assert.Contains("activă", ChallengeRules.CheckEligibility(Ch(ChallengeRuleType.MaxMinutes, "30", startDays: -8, endDays: -1), R(), Ioana, Now, false).Reason);
        Assert.Contains("activă", ChallengeRules.CheckEligibility(Ch(ChallengeRuleType.MaxMinutes, "30", ChallengeStatus.Cancelled), R(), Ioana, Now, false).Reason);
        Assert.Contains("proprie", ChallengeRules.CheckEligibility(c, R(author: 99), Ioana, Now, false).Reason);
        Assert.Contains("publicată", ChallengeRules.CheckEligibility(c, R(status: RecipeStatus.Hidden), Ioana, Now, false).Reason);
        Assert.Contains("singură rețetă", ChallengeRules.CheckEligibility(c, R(), Ioana, Now, true).Reason);
        Assert.Contains("Organizatorul", ChallengeRules.CheckEligibility(c, R(author: Influencer), Influencer, Now, false).Reason);
    }

    [Fact]
    public void Fazele_provocarii()
    {
        Assert.Equal(ChallengePhase.Scheduled, Ch(ChallengeRuleType.Fasting, null, startDays: 1).PhaseAt(Now));
        Assert.Equal(ChallengePhase.Active, Ch(ChallengeRuleType.Fasting, null).PhaseAt(Now));
        Assert.Equal(ChallengePhase.Judging, Ch(ChallengeRuleType.Fasting, null, startDays: -8, endDays: 0).PhaseAt(Now));
        Assert.Equal(ChallengePhase.Closed, Ch(ChallengeRuleType.Fasting, null, ChallengeStatus.Closed).PhaseAt(Now));
        Assert.Equal(ChallengePhase.Draft, Ch(ChallengeRuleType.Fasting, null, ChallengeStatus.Draft).PhaseAt(Now));
        Assert.True(ChallengeRules.IsInChallengeWindow(Ch(ChallengeRuleType.Fasting, null), Now));
        Assert.False(ChallengeRules.IsInChallengeWindow(Ch(ChallengeRuleType.Fasting, null, startDays: -8, endDays: 0), Now));
    }

    [Fact]
    public void Clasamentul_dupa_gatiri_apoi_nota_apoi_data_inscrierii()
    {
        var e = new[]
        {
            new ChallengeEntry { Id = 1, CookedInChallenge = 3, Recipe = new Recipe { AvgRating = 4.0 }, CreatedAt = Now.AddHours(2) },
            new ChallengeEntry { Id = 2, CookedInChallenge = 5, Recipe = new Recipe { AvgRating = 3.0 }, CreatedAt = Now },
            new ChallengeEntry { Id = 3, CookedInChallenge = 3, Recipe = new Recipe { AvgRating = 4.5 }, CreatedAt = Now.AddHours(3) },
            new ChallengeEntry { Id = 4, CookedInChallenge = 3, Recipe = new Recipe { AvgRating = 4.0 }, CreatedAt = Now.AddHours(1) },
            new ChallengeEntry { Id = 5, CookedInChallenge = 0, Recipe = null, CreatedAt = Now },
        };
        Assert.Equal([2, 3, 4, 1, 5], ChallengeRules.Rank(e).Select(x => x.Id));
        Assert.Equal(10, ChallengeRules.FinalistCount);
    }

    [Fact]
    public void Validarea_podiumului()
    {
        int[] finalists = [1, 2, 3, 4];
        Assert.Null(ChallengeRules.ValidatePodium([1, 2, 3], finalists));
        Assert.Null(ChallengeRules.ValidatePodium([4], finalists));
        Assert.Equal("Alege între 1 și 3 rețete pentru podium.", ChallengeRules.ValidatePodium([], finalists));
        Assert.Equal("Alege între 1 și 3 rețete pentru podium.", ChallengeRules.ValidatePodium([1, 2, 3, 4], finalists));
        Assert.Equal("O rețetă nu poate ocupa două locuri.", ChallengeRules.ValidatePodium([1, 1], finalists));
        Assert.Equal("Podiumul se alege doar dintre finaliste.", ChallengeRules.ValidatePodium([1, 9], finalists));
        // Fără rețete înscrise: provocarea se închide cu podium gol, nu rămâne blocată în jurizare.
        Assert.Null(ChallengeRules.ValidatePodium([], []));
        Assert.NotNull(ChallengeRules.ValidatePodium([1], []));
    }

    [Theory]
    [InlineData(1, "+1 punct")]
    [InlineData(15, "+15 puncte")]
    [InlineData(20, "+20 de puncte")]
    [InlineData(150, "+150 de puncte")]
    [InlineData(101, "+101 puncte")]
    public void Punctele_respecta_acordul_numeralului(int n, string expected) =>
        Assert.Equal(expected, TastyHub.Domain.Common.RomanianText.Points(n));

    [Fact]
    public void Descrierea_regulilor()
    {
        Assert.Equal("Timp de preparare de cel mult 30 de minute", ChallengeRules.Describe(ChallengeRuleType.MaxMinutes, "30"));
        Assert.Equal("Cel mult 5 ingrediente principale", ChallengeRules.Describe(ChallengeRuleType.MaxMainIngredients, "5"));
        Assert.Equal("Doar rețete din categoria „Deserturi”", ChallengeRules.Describe(ChallengeRuleType.Category, "9", "Deserturi"));
        Assert.Equal("Doar rețete din categoria „9”", ChallengeRules.Describe(ChallengeRuleType.Category, "9"));
        Assert.Equal("Doar rețete de post", ChallengeRules.Describe(ChallengeRuleType.Fasting, null));
        Assert.StartsWith("Doar rețete publicate", ChallengeRules.Describe(ChallengeRuleType.NewRecipesOnly, null));
        Assert.Equal("", ChallengeRules.Describe((ChallengeRuleType)99, null));
    }
}

public class MatchingRulesTests
{
    // roșii (1) ← roșii cherry (2) ← roșii cherry bio (7); ouă (3); sare (4, bază)
    private static readonly Dictionary<int, int?> Parents = new() { [1] = null, [2] = 1, [7] = 2, [3] = null, [4] = null, [6] = null };

    [Fact]
    public void Camara_extinsa_contine_stramosii_si_ingredientele_de_baza()
    {
        var h = Matching.ExpandPantry([7, 3], Parents, [4]);
        Assert.Equal(new[] { 1, 2, 3, 4, 7 }, h.OrderBy(x => x));
    }

    [Fact]
    public void Ingredientul_general_nu_satisface_varianta()
    {
        var h = Matching.ExpandPantry([1], Parents, []);
        Assert.DoesNotContain(2, h);
        Assert.Contains(1, h);
    }

    [Fact]
    public void Extinderea_tolereaza_cicluri_si_id_uri_necunoscute()
    {
        var cyc = new Dictionary<int, int?> { [1] = 2, [2] = 1 };
        Assert.Equal(new[] { 1, 2 }, Matching.ExpandPantry([1], cyc, []).OrderBy(x => x));
        Assert.Equal(new[] { 42 }, Matching.ExpandPantry([42], Parents, []));
    }

    [Fact]
    public void Scorul_ignora_ingredientele_de_baza_si_listeaza_lipsurile()
    {
        var basic = new HashSet<int> { 4 };
        var h = Matching.ExpandPantry([2], Parents, basic);
        var m = Matching.Score([1, 3, 4, 6, 6], h, basic);
        Assert.Equal(3, m.MainCount);
        Assert.Equal(1 / 3.0, m.Score, 6);
        Assert.Equal([3, 6], m.Missing);
    }

    [Fact]
    public void Reteta_doar_cu_ingrediente_de_baza_are_scor_1()
    {
        var basic = new HashSet<int> { 4 };
        var m = Matching.Score([4], new HashSet<int>(), basic);
        Assert.Equal(1.0, m.Score);
        Assert.Equal(0, m.MainCount);
        Assert.Empty(m.Missing);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    [InlineData(6, 5)]
    [InlineData(-1, 0)]
    public void ClampK(int? k, int expected) => Assert.Equal(expected, Matching.ClampK(k));

    [Fact]
    public void Constantele_algoritmului()
    {
        Assert.Equal(20, Matching.PageSize);
        Assert.Equal(10, Matching.FallbackCount);
        Assert.Equal(2, Matching.DefaultMaxMissing);
        Assert.Equal(5, Matching.MaxMissingLimit);
    }
}

public class TextNormalizerTests
{
    [Theory]
    [InlineData("Ciorbă de perișoare", "ciorba de perisoare")]
    [InlineData("ROȘII", "rosii")]
    [InlineData("roşii ţelină", "rosii telina")]
    [InlineData("  Mămăligă   cu   brânză ", "mamaliga cu branza")]
    [InlineData("Îngheţată", "inghetata")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    public void Normalize(string? input, string expected) => Assert.Equal(expected, TextNormalizer.Normalize(input));

    [Theory]
    [InlineData("Paste cu dovlecei și usturoi", "paste-cu-dovlecei-si-usturoi")]
    [InlineData("Ciorbă „a la grec” (rapidă)!", "ciorba-a-la-grec-rapida")]
    [InlineData("!!!", "reteta")]
    [InlineData("", "reteta")]
    [InlineData("Supă 2 în 1", "supa-2-in-1")]
    public void Slugify(string input, string expected) => Assert.Equal(expected, TextNormalizer.Slugify(input));

    [Fact]
    public void Slugul_lung_este_trunchiat_la_80_de_caractere_fara_cratima_finala()
    {
        var slug = TextNormalizer.Slugify(string.Join(" ", Enumerable.Repeat("cuvant", 30)));
        Assert.True(slug.Length <= 80);
        Assert.False(slug.EndsWith('-'));
    }
}

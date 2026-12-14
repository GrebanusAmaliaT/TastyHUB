using TastyHub.Domain.Entities;
using TastyHub.Domain.Events;
using TastyHub.Domain.Rules;

namespace TastyHub.UnitTests;

public class GamificationServiceTests : IDisposable
{
    private readonly TestDb t = new();
    private const int Author = 1, Cook = 2, Other = 3;
    public void Dispose() => t.Dispose();

    public GamificationServiceTests()
    {
        t.User(Author, "Ioana", 120);
        t.User(Cook, "Mihai", 0);
        t.User(Other, "Elena", 0);
    }

    private async Task CookAsync(int userId, int recipeId, int authorId = Author, bool fromPantry = false, double? score = null, DateTime? at = null)
    {
        var when = at ?? TestDb.Now;
        var entry = t.Cooked(userId, recipeId, fromPantry, score, when);
        await t.Gamification().HandleAsync(new RetetaGatita(entry.Id, userId, recipeId, authorId, fromPantry, score, when), default);
        await t.Db.SaveChangesAsync();
    }

    // ---------------- „Am gătit-o” ----------------

    [Fact]
    public async Task Gatire_fara_poza_autorul_primeste_10_plus_20_bonus_iar_bucatarul_5()
    {
        t.Recipe(10, Author, "Musaca");
        await CookAsync(Cook, 10);

        Assert.Equal(5, t.Points(Cook));
        Assert.Equal(120 + 10 + 20, t.Points(Author));
        var reasons = t.Tx(Author).Select(x => x.Reason).ToList();
        Assert.Equal([PointReason.CookedByOther, PointReason.FirstCookBonus], reasons);
        Assert.All(t.Tx(Author), x => Assert.Equal(Cook, x.SourceUserId));
        Assert.Equal(PointReason.Cooked, Assert.Single(t.Tx(Cook)).Reason);
    }

    [Fact]
    public async Task Gatire_cu_poza_autorul_primeste_15_plus_20_avanseaza_la_Bucatar_si_primeste_insigna()
    {
        // Scenariul S3: Ioana are 120 de puncte; prima gătire a rețetei cu poză → 155 → nivelul Bucătar.
        t.Recipe(10, Author, "Paste cu dovlecei", photo: true);
        await CookAsync(Cook, 10);

        Assert.Equal(155, t.Points(Author));
        var ioana = t.Db.Members.Single(u => u.Id == Author);
        Assert.Equal(LevelPolicy.Cook, ioana.Level);
        Assert.True(t.HasBadge(Author, BadgeCodes.FirstValidated));
        Assert.Equal("Bucătar", t.Log.LevelUpFor(Author));
        Assert.Contains("Prima rețetă validată", t.Log.BadgesFor(Author));
        Assert.Equal(35, t.Log.PointsFor(Author));

        var notes = t.Notes(Author);
        Assert.Contains(notes, n => n.Type == NotificationTypes.RecipeCooked && n.Message.Contains("Mihai") && n.Message.Contains("+35")
                                    && n.Link == "/reteta/10-paste-cu-dovlecei");
        Assert.Contains(notes, n => n.Type == NotificationTypes.Level && n.Message.Contains("Bucătar"));
        Assert.Contains(notes, n => n.Type == NotificationTypes.Badge && n.Message.Contains("Prima rețetă validată"));
    }

    [Fact]
    public async Task Bonusul_de_prima_gatire_se_acorda_o_singura_data_si_insigna_nu_se_dubleaza()
    {
        t.Recipe(10, Author);
        await CookAsync(Cook, 10);
        await CookAsync(Other, 10);

        Assert.Equal(1, t.Tx(Author).Count(x => x.Reason == PointReason.FirstCookBonus));
        Assert.Equal(120 + 10 + 20 + 10, t.Points(Author));
        Assert.Single(t.Db.UserBadges.Where(b => b.UserId == Author));
        Assert.Single(t.Notes(Author), n => n.Type == NotificationTypes.Badge);
    }

    [Fact]
    public async Task Limita_saptamanala_acelasi_bucatar_aduce_puncte_autorului_de_cel_mult_3_ori_in_7_zile()
    {
        for (var i = 0; i < 5; i++) t.Recipe(10 + i, Author, "R" + i);
        for (var i = 0; i < 4; i++) await CookAsync(Cook, 10 + i, at: TestDb.Now.AddHours(i));

        Assert.Equal(3, t.Tx(Author).Count(x => x.Reason == PointReason.CookedByOther));
        // Fiecare rețetă primește totuși bonusul de prima gătire (nu intră în limita de 3).
        Assert.Equal(4, t.Tx(Author).Count(x => x.Reason == PointReason.FirstCookBonus));
        // Bucătarul primește +5 de fiecare dată.
        Assert.Equal(20, t.Points(Cook));

        // După 7 zile de la primele gătiri, fereastra glisantă permite din nou puncte.
        await CookAsync(Cook, 14, at: TestDb.Now.AddDays(7).AddHours(1));
        Assert.Equal(4, t.Tx(Author).Count(x => x.Reason == PointReason.CookedByOther));
    }

    [Fact]
    public async Task Limita_saptamanala_se_aplica_pe_fiecare_bucatar_separat()
    {
        for (var i = 0; i < 4; i++) t.Recipe(10 + i, Author, "R" + i);
        for (var i = 0; i < 3; i++) await CookAsync(Cook, 10 + i);
        await CookAsync(Other, 13);
        Assert.Equal(4, t.Tx(Author).Count(x => x.Reason == PointReason.CookedByOther));
    }

    [Fact]
    public async Task Gatirea_propriei_retete_nu_aduce_puncte()
    {
        t.Recipe(10, Author);
        await CookAsync(Author, 10);
        Assert.Equal(120, t.Points(Author));
        Assert.Empty(t.Db.PointTransactions);
        Assert.Empty(t.Db.Notifications);
    }

    [Theory]
    [InlineData(true, 0.70, true)]
    [InlineData(true, 1.0, true)]
    [InlineData(true, 0.69, false)]
    [InlineData(false, 1.0, false)]
    [InlineData(true, null, false)]
    public async Task Anti_risipa_plus_5_doar_din_camara_cu_scor_de_cel_putin_70_la_suta(bool fromPantry, double? score, bool expected)
    {
        t.Recipe(10, Author);
        await CookAsync(Cook, 10, fromPantry: fromPantry, score: score);
        Assert.Equal(expected, t.Tx(Cook).Any(x => x.Reason == PointReason.AntiWaste));
        Assert.Equal(expected ? 10 : 5, t.Points(Cook));
    }

    [Fact]
    public async Task A_cincea_gatire_anti_risipa_aduce_insigna_bronz()
    {
        // Scenariul S2: Mihai are deja 4 gătiri anti-risipă.
        for (var i = 0; i < 5; i++) t.Recipe(10 + i, i % 2 == 0 ? Author : Other, "R" + i);
        for (var i = 0; i < 4; i++) t.Cooked(Cook, 10 + i, true, 0.9, TestDb.Now.AddDays(-20 + i));
        Assert.False(t.HasBadge(Cook, BadgeCodes.AntiWasteBronze));

        await CookAsync(Cook, 14, fromPantry: true, score: 1.0);

        Assert.True(t.HasBadge(Cook, BadgeCodes.AntiWasteBronze));
        Assert.False(t.HasBadge(Cook, BadgeCodes.AntiWasteSilver));
        Assert.Contains("Anti-risipă bronz", t.Log.BadgesFor(Cook));
        Assert.Equal(5, await t.Gamification().AntiWasteCountAsync(Cook, default));
    }

    [Fact]
    public async Task Insignele_argint_si_aur_la_20_respectiv_50_de_gatiri_anti_risipa()
    {
        t.Recipe(10, Author);
        for (var i = 0; i < 49; i++) t.Cooked(Cook, 10, true, 0.8, TestDb.Now.AddDays(-60));
        // gătiri din cămară cu scor mic nu se numără
        t.Cooked(Cook, 10, true, 0.5);
        t.Cooked(Cook, 10, false, 1.0);
        t.Recipe(11, Other);
        await CookAsync(Cook, 11, authorId: Other, fromPantry: true, score: 0.75);

        Assert.Equal(50, await t.Gamification().AntiWasteCountAsync(Cook, default));
        Assert.True(t.HasBadge(Cook, BadgeCodes.AntiWasteBronze));
        Assert.True(t.HasBadge(Cook, BadgeCodes.AntiWasteSilver));
        Assert.True(t.HasBadge(Cook, BadgeCodes.AntiWasteGold));
    }

    [Fact]
    public async Task Gatirea_actualizeaza_clasamentul_provocarii_active_in_care_e_inscrisa_reteta()
    {
        t.Recipe(10, Author);
        var active = new Challenge { Id = 1, InfluencerId = Other, Title = "Cină rapidă", RuleType = ChallengeRuleType.MaxMinutes, RuleValue = "30",
            StartsAt = TestDb.Now.AddDays(-2), EndsAt = TestDb.Now.AddDays(2), Status = ChallengeStatus.Published };
        var ended = new Challenge { Id = 2, InfluencerId = Other, Title = "Veche", StartsAt = TestDb.Now.AddDays(-20), EndsAt = TestDb.Now.AddDays(-10),
            Status = ChallengeStatus.Published };
        t.Db.Challenges.AddRange(active, ended);
        t.Db.ChallengeEntries.AddRange(
            new ChallengeEntry { Id = 1, ChallengeId = 1, RecipeId = 10, UserId = Author, CookedInChallenge = 2 },
            new ChallengeEntry { Id = 2, ChallengeId = 2, RecipeId = 10, UserId = Author, CookedInChallenge = 7 });
        t.Db.SaveChanges();

        await CookAsync(Cook, 10);

        Assert.Equal(3, t.Db.ChallengeEntries.Single(e => e.Id == 1).CookedInChallenge);
        Assert.Equal(7, t.Db.ChallengeEntries.Single(e => e.Id == 2).CookedInChallenge);
    }

    [Fact]
    public async Task Notificarea_fara_puncte_cand_limita_e_atinsa_si_bonusul_deja_dat()
    {
        t.Recipe(10, Author);
        for (var i = 0; i < 3; i++)
            t.Db.PointTransactions.Add(new PointTransaction { UserId = Author, Amount = 10, Reason = PointReason.CookedByOther, SourceUserId = Cook, CreatedAt = TestDb.Now.AddDays(-1) });
        t.Db.PointTransactions.Add(new PointTransaction { UserId = Author, Amount = 20, Reason = PointReason.FirstCookBonus, RecipeId = 10, CreatedAt = TestDb.Now.AddDays(-1) });
        t.Db.SaveChanges();

        await CookAsync(Cook, 10);

        var n = Assert.Single(t.Notes(Author), x => x.Type == NotificationTypes.RecipeCooked);
        Assert.Equal("Mihai a gătit rețeta ta „Rețetă”.", n.Message);
    }

    // ---------------- Evaluare ----------------

    private async Task ReviewAsync(int userId, int recipeId, string? comment, int stars = 5, int authorId = Author)
    {
        await t.Gamification().HandleAsync(new EvaluareAdaugata(1, userId, recipeId, authorId, stars, comment, TestDb.Now), default);
        await t.Db.SaveChangesAsync();
    }

    private const string LongComment = "Mi-a ieșit foarte bine, am pus mai mult usturoi.";

    [Fact]
    public async Task Evaluarea_cu_comentariu_lung_dupa_gatire_aduce_2_puncte_o_singura_data()
    {
        t.Recipe(10, Author);
        t.Cooked(Cook, 10, false, null);
        await ReviewAsync(Cook, 10, LongComment);
        await ReviewAsync(Cook, 10, LongComment + " Actualizare.");

        Assert.Equal(2, t.Points(Cook));
        Assert.Single(t.Tx(Cook), x => x.Reason == PointReason.Review);
        var notes = t.Notes(Author).Where(n => n.Type == NotificationTypes.NewReview).ToList();
        Assert.Equal(2, notes.Count);
        Assert.Contains("cu 5 stele", notes[0].Message);
    }

    [Fact]
    public async Task Evaluarea_fara_gatire_sau_cu_comentariu_scurt_nu_aduce_puncte()
    {
        t.Recipe(10, Author);
        await ReviewAsync(Cook, 10, LongComment, stars: 1);
        Assert.Equal(0, t.Points(Cook));
        Assert.Contains(t.Notes(Author), n => n.Message.Contains("cu 1 stea"));

        t.Cooked(Other, 10, false, null);
        await ReviewAsync(Other, 10, "Bună!");
        await ReviewAsync(Other, 10, null);
        Assert.Equal(0, t.Points(Other));
    }

    [Fact]
    public async Task Evaluarea_propriei_retete_este_ignorata()
    {
        t.Recipe(10, Author);
        await ReviewAsync(Author, 10, LongComment);
        Assert.Empty(t.Db.Notifications);
        Assert.Empty(t.Db.PointTransactions);
    }

    // ---------------- Provocări ----------------

    private Challenge Challenge(int id = 1)
    {
        var c = new Challenge { Id = id, InfluencerId = Other, Title = "Cină în mai puțin de 30 de minute", RuleType = ChallengeRuleType.MaxMinutes,
            RuleValue = "30", StartsAt = TestDb.Now.AddDays(-3), EndsAt = TestDb.Now.AddDays(4), Status = ChallengeStatus.Published };
        t.Db.Challenges.Add(c);
        t.Db.SaveChanges();
        return c;
    }

    [Fact]
    public async Task Inscrierea_in_provocare_aduce_15_puncte_o_singura_data()
    {
        Challenge();
        t.Recipe(10, Author);
        var g = t.Gamification();
        await g.HandleAsync(new InscriereProvocare(1, 1, Author, 10, TestDb.Now), default);
        await t.Db.SaveChangesAsync();
        await t.Gamification().HandleAsync(new InscriereProvocare(1, 1, Author, 10, TestDb.Now), default);
        await t.Db.SaveChangesAsync();

        var tx = Assert.Single(t.Tx(Author));
        Assert.Equal(PointRules.ChallengeEntry, tx.Amount);
        Assert.Equal(1, tx.ChallengeId);
        Assert.Contains("Cină în mai puțin de 30 de minute", tx.Description);
    }

    [Fact]
    public async Task Podiumul_aduce_150_100_60_insigna_castigator_si_notificari()
    {
        Challenge();
        t.User(4, "Andrei");
        t.User(5, "Maria");
        for (var i = 0; i < 4; i++) t.Recipe(10 + i, new[] { Author, Cook, 4, 5 }[i], "R" + i);
        t.Db.ChallengeEntries.AddRange(
            new ChallengeEntry { Id = 1, ChallengeId = 1, RecipeId = 10, UserId = Author },
            new ChallengeEntry { Id = 2, ChallengeId = 1, RecipeId = 11, UserId = Cook },
            new ChallengeEntry { Id = 3, ChallengeId = 1, RecipeId = 12, UserId = 4 },
            new ChallengeEntry { Id = 4, ChallengeId = 1, RecipeId = 13, UserId = 5 });
        t.Db.SaveChanges();

        await t.Gamification().HandleAsync(new ProvocareIncheiata(1, [(2, Cook, 11, 2), (1, Author, 10, 1), (3, 4, 12, 3)], TestDb.Now), default);
        await t.Db.SaveChangesAsync();

        Assert.Equal(120 + 150, t.Points(Author));
        Assert.Equal(100, t.Points(Cook));
        Assert.Equal(60, t.Points(4));
        Assert.Equal(0, t.Points(5));
        foreach (var u in new[] { Author, Cook, 4 }) Assert.True(t.HasBadge(u, BadgeCodes.ChallengeWinner));
        Assert.False(t.HasBadge(5, BadgeCodes.ChallengeWinner));
        Assert.Contains(t.Notes(Author), n => n.Type == NotificationTypes.Challenge && n.Message.Contains("locul 1") && n.Message.Contains("Rețeta săptămânii"));
        Assert.Contains(t.Notes(Cook), n => n.Message.Contains("locul 2") && n.Message.Contains("+100"));
        Assert.Contains(t.Notes(5), n => n.Type == NotificationTypes.Challenge && n.Message.Contains("s-a încheiat"));
        Assert.Equal(LevelPolicy.Cook, t.Db.Members.Single(u => u.Id == Author).Level);
    }

    [Fact]
    public async Task Al_doilea_podium_actualizeaza_nota_insignei_fara_a_o_dubla()
    {
        Challenge(1);
        var c2 = Challenge(2);
        c2.Title = "Deserturile bunicii";
        t.Recipe(10, Cook);
        await t.Gamification().HandleAsync(new ProvocareIncheiata(1, [(1, Cook, 10, 1)], TestDb.Now), default);
        await t.Db.SaveChangesAsync();
        await t.Gamification().HandleAsync(new ProvocareIncheiata(2, [(2, Cook, 10, 3)], TestDb.Now), default);
        await t.Db.SaveChangesAsync();

        var ub = Assert.Single(t.Db.UserBadges.Where(b => b.UserId == Cook));
        Assert.Equal("Deserturile bunicii", ub.Note);
        Assert.Equal(210, t.Points(Cook));
    }

    // ---------------- Rețetă publicată ----------------

    [Fact]
    public async Task Bucatar_fondator_in_faza_de_seed_sau_in_primele_30_de_zile_dupa_lansare()
    {
        t.Options.LaunchDate = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
        var g = t.Gamification();
        await g.HandleAsync(new RetetaPublicata(10, Author, new DateTime(2026, 10, 20, 0, 0, 0, DateTimeKind.Utc)), default);
        await g.HandleAsync(new RetetaPublicata(11, Cook, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)), default);
        await g.HandleAsync(new RetetaPublicata(12, Other, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), SeedPhase: true), default);
        await g.HandleAsync(new RetetaPublicata(13, Author, new DateTime(2026, 10, 21, 0, 0, 0, DateTimeKind.Utc)), default);
        await t.Db.SaveChangesAsync();

        Assert.True(t.HasBadge(Author, BadgeCodes.Founder));
        Assert.False(t.HasBadge(Cook, BadgeCodes.Founder));
        Assert.True(t.HasBadge(Other, BadgeCodes.Founder));
        Assert.Single(t.Db.UserBadges.Where(b => b.UserId == Author));
    }

    // ---------------- Primitive ----------------

    [Fact]
    public async Task Recalcularea_reface_totalul_si_nivelul_din_istoric_fara_valori_negative()
    {
        var u = t.Db.Members.Single(x => x.Id == Cook);
        u.TotalPoints = 999; u.Level = LevelPolicy.SousChef;
        t.Db.PointTransactions.AddRange(
            new PointTransaction { UserId = Cook, Amount = 100, Reason = PointReason.Cooked, CreatedAt = TestDb.Now },
            new PointTransaction { UserId = Cook, Amount = 60, Reason = PointReason.ChallengePodium, CreatedAt = TestDb.Now });
        t.Db.SaveChanges();

        await t.Gamification().RecalculateAsync(Cook, default);
        Assert.Equal(160, u.TotalPoints);
        Assert.Equal(LevelPolicy.Cook, u.Level);

        t.Db.PointTransactions.Add(new PointTransaction { UserId = Cook, Amount = -500, Reason = PointReason.Cooked, CreatedAt = TestDb.Now });
        t.Db.SaveChanges();
        await t.Gamification().RecalculateAsync(Cook, default);
        Assert.Equal(0, u.TotalPoints);
        Assert.Equal(LevelPolicy.Apprentice, u.Level);

        await t.Gamification().RecalculateAsync(Other, default);
        Assert.Equal(0, t.Points(Other));
    }

    [Fact]
    public async Task Avansarea_peste_mai_multe_niveluri_notifica_nivelul_final()
    {
        var g = t.Gamification();
        await g.AddPointsAsync(Cook, 1300, PointReason.ChallengePodium, "test", null, null, null, TestDb.Now, default);
        await t.Db.SaveChangesAsync();
        Assert.Equal(LevelPolicy.Chef, t.Db.Members.Single(u => u.Id == Cook).Level);
        Assert.Equal("Chef", t.Log.LevelUpFor(Cook));
        Assert.Single(t.Notes(Cook), n => n.Type == NotificationTypes.Level);
        Assert.Null(t.Log.LevelUpFor(Author));
        Assert.Empty(t.Log.BadgesFor(Author));
    }

    [Fact]
    public async Task Insigna_inexistenta_in_baza_produce_eroare_explicita()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => t.Gamification().AwardBadgeAsync(Cook, "NU_EXISTA", null, TestDb.Now, default));
        Assert.Contains("NU_EXISTA", ex.Message);
    }

    [Fact]
    public async Task AwardBadge_intoarce_false_daca_insigna_exista_deja()
    {
        var g = t.Gamification();
        Assert.True(await g.AwardBadgeAsync(Cook, BadgeCodes.Founder, null, TestDb.Now, default));
        Assert.False(await g.AwardBadgeAsync(Cook, BadgeCodes.Founder, null, TestDb.Now, default));
        await t.Db.SaveChangesAsync();
        Assert.False(await t.Gamification().AwardBadgeAsync(Cook, BadgeCodes.Founder, null, TestDb.Now, default));
    }

    [Fact]
    public void RecipeLink_foloseste_id_si_slug()
    {
        Assert.Equal("/reteta/7-ciorba-de-burta", TastyHub.Application.Services.GamificationService.RecipeLink(new Recipe { Id = 7, Slug = "ciorba-de-burta" }));
    }
}

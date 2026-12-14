using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Events;
using TastyHub.Domain.Rules;

namespace TastyHub.Application.Services;

/// <summary>Provocările organizate de Influenceri (proiectarea 3.7.d și diagrama de stări 8.3).</summary>
public class ChallengeService(IAppDbContext db, IClock clock, ICurrentUser current, CardMapper mapper, IDomainEventDispatcher events,
    NotificationService notifications, LevelPolicy levels)
{
    private int Me => current.UserId ?? throw new UnauthorizedAppException();
    private bool IsAdmin => current.IsInRole(Roles.Admin);

    public static string PhaseLabel(ChallengePhase p) => p switch
    {
        ChallengePhase.Draft => "Ciornă", ChallengePhase.Scheduled => "Programată", ChallengePhase.Active => "Activă",
        ChallengePhase.Judging => "Jurizare", ChallengePhase.Closed => "Încheiată", ChallengePhase.Cancelled => "Anulată", _ => ""
    };

    private async Task<string?> CategoryNameAsync(Challenge c, CancellationToken ct) =>
        c.RuleType == ChallengeRuleType.Category && int.TryParse(c.RuleValue, out var id)
            ? await db.Categories.Where(x => x.Id == id).Select(x => x.Name).FirstOrDefaultAsync(ct) : null;

    private async Task<ChallengeDto> ToDtoAsync(Challenge c, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var phase = c.PhaseAt(now);
        var participants = await db.ChallengeEntries.CountAsync(e => e.ChallengeId == c.Id, ct);
        var cooked = await db.ChallengeEntries.Where(e => e.ChallengeId == c.Id).SumAsync(e => (int?)e.CookedInChallenge, ct) ?? 0;
        RecipeCardDto? winner = null;
        if (c.WinnerRecipeId is int wid)
            winner = (await mapper.CardsAsync(db.Recipes.Where(r => r.Id == wid && r.Status == RecipeStatus.Published), ct)).FirstOrDefault();
        var influencer = c.Influencer ?? await db.Members.FirstAsync(u => u.Id == c.InfluencerId, ct);
        return new ChallengeDto(c.Id, c.Title, c.Description, c.RuleType.ToString(), c.RuleValue,
            ChallengeRules.Describe(c.RuleType, c.RuleValue, await CategoryNameAsync(c, ct)),
            c.StartsAt, c.EndsAt, phase.ToString(), PhaseLabel(phase), mapper.User(influencer), participants, cooked, winner,
            current.UserId == c.InfluencerId);
    }

    /// <summary>Lista pe filtre: active (inclusiv în jurizare), viitoare, încheiate.</summary>
    public async Task<List<ChallengeDto>> ListAsync(string? filter, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var q = db.Challenges.Include(c => c.Influencer).AsQueryable();
        q = filter switch
        {
            "viitoare" or "upcoming" => q.Where(c => c.Status == ChallengeStatus.Published && c.StartsAt > now),
            "incheiate" or "closed" => q.Where(c => c.Status == ChallengeStatus.Closed),
            _ => q.Where(c => c.Status == ChallengeStatus.Published && c.StartsAt <= now)
        };
        var list = await q.OrderByDescending(c => c.Status == ChallengeStatus.Closed ? c.ClosedAt : c.StartsAt).Take(50).ToListAsync(ct);
        if (filter is null or "active" or "activa")
            list = list.OrderBy(c => c.EndsAt <= now ? 1 : 0).ThenBy(c => c.EndsAt).ToList();
        var result = new List<ChallengeDto>();
        foreach (var c in list) result.Add(await ToDtoAsync(c, ct));
        return result;
    }

    public async Task<List<ChallengeDto>> MineAsync(CancellationToken ct)
    {
        var me = Me;
        var list = await db.Challenges.Include(c => c.Influencer).Where(c => c.InfluencerId == me)
            .OrderByDescending(c => c.CreatedAt).ToListAsync(ct);
        var result = new List<ChallengeDto>();
        foreach (var c in list) result.Add(await ToDtoAsync(c, ct));
        return result;
    }

    private async Task<Challenge> LoadAsync(int id, CancellationToken ct) =>
        await db.Challenges.Include(c => c.Influencer).FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Provocarea nu există.");

    public async Task<List<ChallengeEntryDto>> RankingAsync(Challenge c, CancellationToken ct)
    {
        var entries = await db.ChallengeEntries.Include(e => e.Recipe).Include(e => e.User).Where(e => e.ChallengeId == c.Id)
            .Where(e => e.Recipe!.Status == RecipeStatus.Published).ToListAsync(ct);
        var ordered = c.Status == ChallengeStatus.Closed
            ? entries.OrderBy(e => e.Place ?? 99).ThenByDescending(e => e.CookedInChallenge).ThenByDescending(e => e.Recipe!.AvgRating).ToList()
            : ChallengeRules.Rank(entries).ToList();
        var ids = ordered.Select(e => e.RecipeId).ToList();
        var cards = (await CardMapper.Project(db.Recipes.Where(r => ids.Contains(r.Id))).ToListAsync(ct)).ToDictionary(r => r.Id);
        var me = current.UserId;
        return ordered.Select((e, i) => new ChallengeEntryDto(e.Id, i + 1, mapper.Card(cards[e.RecipeId]), mapper.User(e.User!),
            e.CookedInChallenge, e.IsFinalist || (c.PhaseAt(clock.UtcNow) == ChallengePhase.Judging && i < ChallengeRules.FinalistCount),
            e.Place, e.UserId == me)).ToList();
    }

    public async Task<ChallengeDetailDto> GetAsync(int id, CancellationToken ct)
    {
        var c = await LoadAsync(id, ct);
        if (c.Status == ChallengeStatus.Draft && c.InfluencerId != current.UserId && !IsAdmin) throw new NotFoundException("Provocarea nu există.");
        var ranking = await RankingAsync(c, ct);
        var me = current.UserId;
        return new ChallengeDetailDto(await ToDtoAsync(c, ct), ranking, PointRules.Podium,
            me.HasValue && ranking.Any(r => r.User.Id == me), me == c.InfluencerId || IsAdmin);
    }

    // ------------------------------------------------------------ Creare (Influencer)
    public Task<ChallengeDto> CreateAsync(ChallengeInput input, CancellationToken ct) => CreateForAsync(Me, input, clock.UtcNow, ct);

    public async Task<ChallengeDto> CreateForAsync(int influencerId, ChallengeInput input, DateTime now, CancellationToken ct)
    {
        var type = Enum.Parse<ChallengeRuleType>(input.RuleType);
        if (type == ChallengeRuleType.Category && !await db.Categories.AnyAsync(x => x.Id.ToString() == input.RuleValue, ct))
            throw ValidationAppException.For("ruleValue", "Categoria aleasă nu există.");
        var starts = input.StartsAt?.ToUniversalTime() ?? now;
        if (starts < now.AddMinutes(-5)) starts = now;
        var ends = input.EndsAt?.ToUniversalTime() ?? starts.AddDays(input.DurationDays ?? (int)ChallengeRules.DefaultDuration.TotalDays);
        if (ends <= starts) throw ValidationAppException.For("endsAt", "Data de final trebuie să fie după data de început.");
        var c = new Challenge
        {
            InfluencerId = influencerId, Title = input.Title.Trim(), Description = input.Description?.Trim() ?? "", RuleType = type,
            RuleValue = type is ChallengeRuleType.Fasting or ChallengeRuleType.NewRecipesOnly ? null : input.RuleValue?.Trim(),
            StartsAt = starts, EndsAt = ends, Status = ChallengeStatus.Published, CreatedAt = now
        };
        db.Challenges.Add(c);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(await LoadAsync(c.Id, ct), ct);
    }

    private async Task<Challenge> LoadManagedAsync(int id, CancellationToken ct)
    {
        var c = await LoadAsync(id, ct);
        if (c.InfluencerId != Me && !IsAdmin) throw new ForbiddenException("Doar organizatorul poate gestiona provocarea.");
        return c;
    }

    /// <summary>Pentru demo (S4): trece provocarea direct în Jurizare, setând data de final la momentul curent.</summary>
    public async Task<ChallengeDto> CloseNowAsync(int id, CancellationToken ct)
    {
        var c = await LoadManagedAsync(id, ct);
        var now = clock.UtcNow;
        if (c.PhaseAt(now) != ChallengePhase.Active) throw new AppException("Doar o provocare activă poate fi închisă.");
        c.EndsAt = now;
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(c, ct);
    }

    public async Task<ChallengeDto> CancelAsync(int id, CancellationToken ct)
    {
        var c = await LoadManagedAsync(id, ct);
        if (c.PhaseAt(clock.UtcNow) is not (ChallengePhase.Scheduled or ChallengePhase.Draft))
            throw new AppException("O provocare poate fi anulată doar înainte de început.");
        c.Status = ChallengeStatus.Cancelled;
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(c, ct);
    }

    // ------------------------------------------------------------ Înscriere (Bucătar)
    private static RecipeFacts Facts(Recipe r, bool fasting) =>
        new(r.Id, r.AuthorId, r.Status, r.PrepMinutes, r.MainIngredientCount, r.CategoryId, fasting, r.CreatedAt);

    private async Task<Dictionary<int, bool>> FastingAsync(IEnumerable<int> recipeIds, CancellationToken ct)
    {
        var ids = recipeIds.ToList();
        var animal = await db.RecipeIngredients.Where(ri => ids.Contains(ri.RecipeId) && !ri.IsOptional && ri.Ingredient!.IsAnimalOrigin)
            .Select(ri => ri.RecipeId).Distinct().ToListAsync(ct);
        return ids.ToDictionary(id => id, id => !animal.Contains(id));
    }

    public async Task<List<EligibleRecipeDto>> EligibleRecipesAsync(int id, CancellationToken ct)
    {
        var me = Me;
        var c = await LoadAsync(id, ct);
        var recipes = await db.Recipes.Where(r => r.AuthorId == me && r.Status == RecipeStatus.Published).OrderByDescending(r => r.CreatedAt).ToListAsync(ct);
        var fasting = await FastingAsync(recipes.Select(r => r.Id), ct);
        var entered = await db.ChallengeEntries.AnyAsync(e => e.ChallengeId == id && e.UserId == me, ct);
        var cards = (await CardMapper.Project(db.Recipes.Where(r => r.AuthorId == me && r.Status == RecipeStatus.Published)).ToListAsync(ct)).ToDictionary(x => x.Id);
        return recipes.Select(r =>
        {
            var res = ChallengeRules.CheckEligibility(c, Facts(r, fasting[r.Id]), me, clock.UtcNow, entered);
            return new EligibleRecipeDto(mapper.Card(cards[r.Id]), res.Eligible, res.Reason);
        }).ToList();
    }

    public Task<ChallengeEntryDto> EnterAsync(int id, EnterChallengeInput input, CancellationToken ct) =>
        EnterForAsync(Me, id, input.RecipeId, clock.UtcNow, ct);

    public async Task<ChallengeEntryDto> EnterForAsync(int userId, int challengeId, int recipeId, DateTime now, CancellationToken ct)
    {
        var c = await LoadAsync(challengeId, ct);
        var recipe = await db.Recipes.FirstOrDefaultAsync(r => r.Id == recipeId, ct) ?? throw new NotFoundException("Rețeta nu există.");
        var fasting = (await FastingAsync([recipe.Id], ct))[recipe.Id];
        var entered = await db.ChallengeEntries.AnyAsync(e => e.ChallengeId == challengeId && e.UserId == userId, ct);
        var res = ChallengeRules.CheckEligibility(c, Facts(recipe, fasting), userId, now, entered);
        if (!res.Eligible) throw ValidationAppException.For("recipeId", res.Reason!);

        await using var tx = await db.BeginTransactionAsync(ct);
        // „Am gătit-o” primite de la alți utilizatori în perioada provocării, până acum.
        var cookedSoFar = await db.CookedEntries.CountAsync(x => x.RecipeId == recipeId && x.UserId != userId
                                                                  && x.CreatedAt >= c.StartsAt && x.CreatedAt < c.EndsAt, ct);
        var entry = new ChallengeEntry { ChallengeId = challengeId, RecipeId = recipeId, UserId = userId, CookedInChallenge = cookedSoFar, CreatedAt = now };
        db.ChallengeEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        await events.DispatchAsync(new InscriereProvocare(entry.Id, challengeId, userId, recipeId, now), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var ranking = await RankingAsync(c, ct);
        return ranking.First(r => r.Id == entry.Id);
    }

    // ------------------------------------------------------------ Jurizare (Influencer)
    public async Task<List<ChallengeEntryDto>> FinalistsAsync(int id, CancellationToken ct)
    {
        var c = await LoadManagedAsync(id, ct);
        if (c.PhaseAt(clock.UtcNow) != ChallengePhase.Judging) throw new AppException("Finalistele sunt disponibile după data de final a provocării.");
        return (await RankingAsync(c, ct)).Take(ChallengeRules.FinalistCount).ToList();
    }

    public Task<ChallengeDetailDto> ConfirmPodiumAsync(int id, PodiumInput input, CancellationToken ct) =>
        ConfirmPodiumAtAsync(id, input, clock.UtcNow, ct, checkManager: true);

    public async Task<ChallengeDetailDto> ConfirmPodiumAtAsync(int id, PodiumInput input, DateTime now, CancellationToken ct, bool checkManager)
    {
        var c = checkManager ? await LoadManagedAsync(id, ct) : await LoadAsync(id, ct);
        if (c.PhaseAt(now) != ChallengePhase.Judging) throw new AppException("Podiumul se confirmă doar în etapa de jurizare.");
        var entries = await db.ChallengeEntries.Include(e => e.Recipe).Where(e => e.ChallengeId == id && e.Recipe!.Status == RecipeStatus.Published).ToListAsync(ct);
        var finalists = ChallengeRules.Rank(entries).Take(ChallengeRules.FinalistCount).ToList();
        var error = ChallengeRules.ValidatePodium(input.EntryIds, finalists.Select(f => f.Id).ToList());
        if (error is not null) throw ValidationAppException.For("entryIds", error);

        await using var tx = await db.BeginTransactionAsync(ct);
        foreach (var f in finalists) f.IsFinalist = true;
        var podium = new List<(int EntryId, int UserId, int RecipeId, int Place)>();
        for (var i = 0; i < input.EntryIds.Count; i++)
        {
            var e = finalists.First(f => f.Id == input.EntryIds[i]);
            e.Place = i + 1;
            podium.Add((e.Id, e.UserId, e.RecipeId, i + 1));
        }
        c.Status = ChallengeStatus.Closed;
        c.ClosedAt = now;
        c.WinnerRecipeId = podium.Count > 0 ? podium[0].RecipeId : null;
        await db.SaveChangesAsync(ct);
        await events.DispatchAsync(new ProvocareIncheiata(c.Id, podium, now), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    // ------------------------------------------------------------ Propunere de temă (nivel Sous-chef)
    public async Task ProposeThemeAsync(ThemeProposalInput input, CancellationToken ct)
    {
        var me = await db.Members.FirstAsync(u => u.Id == Me, ct);
        if (me.Level < LevelPolicy.ThemeProposalLevel) throw new ForbiddenException($"Poți propune teme de la nivelul {levels.NameOf(LevelPolicy.ThemeProposalLevel)}.");
        var influencer = await db.Members.FirstOrDefaultAsync(u => u.Id == input.InfluencerId && u.IsInfluencer, ct)
                         ?? throw new NotFoundException("Influencerul nu există.");
        notifications.Notify(influencer.Id, NotificationTypes.ThemeProposal, $"{me.DisplayName} îți propune tema de provocare: „{input.Theme.Trim()}”.", "/panou-influencer");
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------ Acasă
    public async Task<ChallengeDto?> ActiveForHomeAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var c = await db.Challenges.Include(x => x.Influencer)
            .Where(x => x.Status == ChallengeStatus.Published && x.StartsAt <= now && x.EndsAt > now)
            .OrderBy(x => x.EndsAt).FirstOrDefaultAsync(ct);
        return c is null ? null : await ToDtoAsync(c, ct);
    }

    /// <summary>„Rețeta săptămânii” = locul 1 al ultimei provocări încheiate în ultimele 7 zile.</summary>
    public async Task<(RecipeCardDto Card, string Challenge)?> WeeklyRecipeAsync(CancellationToken ct)
    {
        var since = clock.UtcNow.AddDays(-7);
        var c = await db.Challenges.Where(x => x.Status == ChallengeStatus.Closed && x.ClosedAt >= since && x.WinnerRecipeId != null)
            .OrderByDescending(x => x.ClosedAt).FirstOrDefaultAsync(ct);
        if (c is null) return null;
        var card = (await mapper.CardsAsync(db.Recipes.Where(r => r.Id == c.WinnerRecipeId && r.Status == RecipeStatus.Published), ct)).FirstOrDefault();
        return card is null ? null : (card, c.Title);
    }
}

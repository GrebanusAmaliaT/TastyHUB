using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TastyHub.Application.Common;
using TastyHub.Domain.Common;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Events;
using TastyHub.Domain.Rules;

namespace TastyHub.Application.Services;

/// <summary>Ce a câștigat fiecare utilizator în cererea curentă (afișat imediat celui care acționează).</summary>
public class RewardLog
{
    public Dictionary<int, int> Points { get; } = new();
    public Dictionary<int, List<string>> Badges { get; } = new();
    public Dictionary<int, string> LevelUps { get; } = new();

    public int PointsFor(int userId) => Points.GetValueOrDefault(userId);
    public string[] BadgesFor(int userId) => Badges.TryGetValue(userId, out var l) ? l.ToArray() : [];
    public string? LevelUpFor(int userId) => LevelUps.GetValueOrDefault(userId);
}

/// <summary>
/// Gamificarea (proiectarea 3.7): puncte, niveluri, insigne, clasamentul provocării și notificările.
/// Reacționează la evenimentele de domeniu; rulează în tranzacția deschisă de serviciul care a publicat evenimentul.
/// Nimic din client nu poate seta puncte (RC7).
/// </summary>
public class GamificationService(
    IAppDbContext db, LevelPolicy levels, NotificationService notifications, RewardLog log,
    IOptions<GamificationOptions> options)
    : IDomainEventHandler<RetetaGatita>, IDomainEventHandler<EvaluareAdaugata>, IDomainEventHandler<InscriereProvocare>,
      IDomainEventHandler<ProvocareIncheiata>, IDomainEventHandler<RetetaPublicata>
{
    private readonly Dictionary<string, Badge> _badgeCache = new();

    // ---------------- „Am gătit-o” ----------------
    public async Task HandleAsync(RetetaGatita ev, CancellationToken ct)
    {
        if (ev.UserId == ev.AuthorId) return; // fără puncte pentru propriile rețete
        var recipe = await db.Recipes.FirstAsync(r => r.Id == ev.RecipeId, ct);
        var cook = await db.Members.FirstAsync(u => u.Id == ev.UserId, ct);
        var now = ev.OccurredAt;

        // 1. Cel care gătește: +5, plus +5 anti-risipă dacă rețeta a fost găsită din cămară cu scor ≥ 70%.
        await AddPointsAsync(cook.Id, PointRules.Cooked, PointReason.Cooked, $"Ai gătit „{recipe.Title}”", recipe.Id, null, null, now, ct);
        var antiWaste = PointRules.IsAntiWaste(ev.FromPantry, ev.MatchScore);
        if (antiWaste)
            await AddPointsAsync(cook.Id, PointRules.AntiWaste, PointReason.AntiWaste, $"Anti-risipă: „{recipe.Title}” gătită din cămară", recipe.Id, null, null, now, ct);

        // 2. Autorul: +10 / +15 (cu fotografie), în limita de 3 ori pe săptămână de la același utilizator.
        var authorPoints = 0;
        var since = now - PointRules.WeeklyWindow;
        var fromSameCook = await db.PointTransactions.CountAsync(t => t.UserId == ev.AuthorId && t.Reason == PointReason.CookedByOther
                                                                     && t.SourceUserId == cook.Id && t.CreatedAt >= since, ct);
        if (PointRules.AuthorWithinWeeklyLimit(fromSameCook))
        {
            authorPoints = PointRules.AuthorPointsForCook(recipe.HasPhoto);
            await AddPointsAsync(ev.AuthorId, authorPoints, PointReason.CookedByOther,
                $"{cook.DisplayName} a gătit „{recipe.Title}”" + (recipe.HasPhoto ? " (bonus fotografie)" : ""), recipe.Id, null, cook.Id, now, ct);
        }

        // 3. Primul „Am gătit-o” al rețetei: +20 (rețetă validată de comunitate), o singură dată.
        var firstBonus = !await db.PointTransactions.AnyAsync(t => t.RecipeId == recipe.Id && t.Reason == PointReason.FirstCookBonus, ct);
        if (firstBonus)
        {
            authorPoints += PointRules.FirstCookBonus;
            await AddPointsAsync(ev.AuthorId, PointRules.FirstCookBonus, PointReason.FirstCookBonus,
                $"Prima confirmare pentru „{recipe.Title}” (rețetă validată)", recipe.Id, null, cook.Id, now, ct);
        }

        // 4. Insigne legate de acest eveniment.
        await AwardBadgeAsync(ev.AuthorId, BadgeCodes.FirstValidated, recipe.Title, now, ct);
        if (antiWaste)
        {
            var count = await AntiWasteCountAsync(cook.Id, ct);
            foreach (var code in BadgeRules.AntiWasteBadgesFor(count))
                await AwardBadgeAsync(cook.Id, code, null, now, ct);
        }

        // 5. Clasamentul provocării active în care e înscrisă rețeta.
        var entries = await db.ChallengeEntries.Include(e => e.Challenge)
            .Where(e => e.RecipeId == recipe.Id && e.Challenge!.Status == ChallengeStatus.Published
                        && e.Challenge.StartsAt <= now && e.Challenge.EndsAt > now)
            .ToListAsync(ct);
        foreach (var e in entries) e.CookedInChallenge++;

        // 6. Notificarea autorului.
        // În Modul simplu autorul nu vede puncte (3.4), nici în textul notificării.
        var authorSimple = await db.Members.Where(u => u.Id == ev.AuthorId).Select(u => u.SimpleMode).FirstOrDefaultAsync(ct);
        var msg = $"{cook.DisplayName} a gătit rețeta ta „{recipe.Title}”."
                  + (authorPoints > 0 && !authorSimple
                      ? $" {RomanianText.Points(authorPoints)}" + (firstBonus ? " (inclusiv bonusul de rețetă validată)." : ".") : "");
        notifications.Notify(ev.AuthorId, NotificationTypes.RecipeCooked, msg, RecipeLink(recipe));
    }

    public Task<int> AntiWasteCountAsync(int userId, CancellationToken ct) =>
        db.CookedEntries.CountAsync(c => c.UserId == userId && c.FromPantry && c.MatchScore >= PointRules.AntiWasteMinScore - 1e-9, ct);

    // ---------------- Evaluare ----------------
    public async Task HandleAsync(EvaluareAdaugata ev, CancellationToken ct)
    {
        if (ev.UserId == ev.AuthorId) return;
        var recipe = await db.Recipes.FirstAsync(r => r.Id == ev.RecipeId, ct);
        var hasCooked = await db.CookedEntries.AnyAsync(c => c.UserId == ev.UserId && c.RecipeId == ev.RecipeId, ct);
        var reviewer = await db.Members.Where(u => u.Id == ev.UserId).Select(u => u.DisplayName).FirstAsync(ct);
        notifications.Notify(ev.AuthorId, NotificationTypes.NewReview,
            $"{reviewer} a evaluat rețeta ta „{recipe.Title}” cu {ev.Stars} {(ev.Stars == 1 ? "stea" : "stele")}.", RecipeLink(recipe));
        if (PointRules.ReviewEarnsPoints(ev.Comment, hasCooked)
            && !await db.PointTransactions.AnyAsync(t => t.UserId == ev.UserId && t.RecipeId == ev.RecipeId && t.Reason == PointReason.Review, ct))
        {
            await AddPointsAsync(ev.UserId, PointRules.Review, PointReason.Review, $"Evaluare utilă pentru „{recipe.Title}”", recipe.Id, null, null, ev.OccurredAt, ct);
        }
    }

    // ---------------- Înscriere în provocare ----------------
    public async Task HandleAsync(InscriereProvocare ev, CancellationToken ct)
    {
        if (await db.PointTransactions.AnyAsync(t => t.UserId == ev.UserId && t.ChallengeId == ev.ChallengeId && t.Reason == PointReason.ChallengeEntry, ct))
            return;
        var title = await db.Challenges.Where(c => c.Id == ev.ChallengeId).Select(c => c.Title).FirstAsync(ct);
        await AddPointsAsync(ev.UserId, PointRules.ChallengeEntry, PointReason.ChallengeEntry, $"Înscriere în provocarea „{title}”",
            ev.RecipeId, ev.ChallengeId, null, ev.OccurredAt, ct);
    }

    // ---------------- Provocare încheiată ----------------
    public async Task HandleAsync(ProvocareIncheiata ev, CancellationToken ct)
    {
        var challenge = await db.Challenges.FirstAsync(c => c.Id == ev.ChallengeId, ct);
        var winners = new HashSet<int>();
        foreach (var (_, userId, recipeId, place) in ev.Podium.OrderBy(p => p.Place))
        {
            var pts = PointRules.PodiumPoints(place);
            await AddPointsAsync(userId, pts, PointReason.ChallengePodium, $"Locul {place} în provocarea „{challenge.Title}”",
                recipeId, challenge.Id, null, ev.OccurredAt, ct);
            await AwardBadgeAsync(userId, BadgeCodes.ChallengeWinner, challenge.Title, ev.OccurredAt, ct, forceNoteUpdate: true);
            notifications.Notify(userId, NotificationTypes.Challenge,
                $"Felicitări! Ai obținut locul {place} în provocarea „{challenge.Title}”: {RomanianText.Points(pts)}."
                + (place == 1 ? " Rețeta ta este „Rețeta săptămânii” pe pagina principală." : ""),
                $"/provocari/{challenge.Id}");
            winners.Add(userId);
        }
        var others = await db.ChallengeEntries.Where(e => e.ChallengeId == challenge.Id).Select(e => e.UserId).Distinct().ToListAsync(ct);
        foreach (var u in others.Where(u => !winners.Contains(u)))
            notifications.Notify(u, NotificationTypes.Challenge, $"Provocarea „{challenge.Title}” s-a încheiat. Vezi podiumul!", $"/provocari/{challenge.Id}");
    }

    // ---------------- Rețetă publicată ----------------
    public async Task HandleAsync(RetetaPublicata ev, CancellationToken ct)
    {
        if (ev.SeedPhase || BadgeRules.IsFounderPeriod(ev.OccurredAt, options.Value.LaunchDate))
            await AwardBadgeAsync(ev.AuthorId, BadgeCodes.Founder, null, ev.OccurredAt, ct);
    }

    // ---------------- Primitive ----------------
    public async Task AddPointsAsync(int userId, int amount, PointReason reason, string description, int? recipeId, int? challengeId,
        int? sourceUserId, DateTime at, CancellationToken ct)
    {
        var user = await db.Members.FirstAsync(u => u.Id == userId, ct);
        db.PointTransactions.Add(new PointTransaction
        {
            UserId = userId, Amount = amount, Reason = reason, Description = description, RecipeId = recipeId,
            ChallengeId = challengeId, SourceUserId = sourceUserId, CreatedAt = at
        });
        user.TotalPoints += amount;
        log.Points[userId] = log.PointsFor(userId) + amount;
        var newLevel = levels.LevelFor(user.TotalPoints);
        if (newLevel > user.Level)
        {
            var name = levels.NameOf(newLevel);
            notifications.Notify(userId, NotificationTypes.Level, $"Ai avansat la nivelul {name}! Deblochezi: {levels.Get(newLevel).Unlocks}.", "/profil");
            log.LevelUps[userId] = name;
        }
        user.Level = newLevel;
    }

    public async Task<bool> AwardBadgeAsync(int userId, string code, string? note, DateTime at, CancellationToken ct, bool forceNoteUpdate = false)
    {
        var badge = await GetBadgeAsync(code, ct);
        var existing = db.UserBadges.Local.FirstOrDefault(b => b.UserId == userId && b.BadgeId == badge.Id)
                       ?? await db.UserBadges.FirstOrDefaultAsync(b => b.UserId == userId && b.BadgeId == badge.Id, ct);
        if (existing is not null)
        {
            if (forceNoteUpdate) existing.Note = note;
            return false;
        }
        db.UserBadges.Add(new UserBadge { UserId = userId, BadgeId = badge.Id, AwardedAt = at, Note = note });
        notifications.Notify(userId, NotificationTypes.Badge, $"Ai primit insigna „{badge.Name}”!" + (note is null ? "" : $" ({note})"), "/profil");
        if (!log.Badges.TryGetValue(userId, out var l)) log.Badges[userId] = l = [];
        l.Add(badge.Name);
        return true;
    }

    private async Task<Badge> GetBadgeAsync(string code, CancellationToken ct)
    {
        if (_badgeCache.TryGetValue(code, out var b)) return b;
        b = await db.Badges.FirstOrDefaultAsync(x => x.Code == code, ct)
            ?? throw new InvalidOperationException($"Insigna {code} lipsește din baza de date.");
        return _badgeCache[code] = b;
    }

    /// <summary>Recalculează totalul și nivelul din istoricul punctelor (după ștergerea unei rețete de către admin).</summary>
    public async Task RecalculateAsync(int userId, CancellationToken ct)
    {
        var user = await db.Members.FirstAsync(u => u.Id == userId, ct);
        var dbSum = await db.PointTransactions.Where(t => t.UserId == userId).SumAsync(t => (int?)t.Amount, ct) ?? 0;
        user.TotalPoints = Math.Max(0, dbSum);
        user.Level = levels.LevelFor(user.TotalPoints);
    }

    public static string RecipeLink(Recipe r) => $"/reteta/{r.Id}-{r.Slug}";
}

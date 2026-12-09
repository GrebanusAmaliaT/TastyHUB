using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Entities;

namespace TastyHub.Application.Services;

/// <summary>Raportarea de către comunitate, cu ascundere automată la 3 raportări de la utilizatori diferiți (RC9).</summary>
public class ReportService(IAppDbContext db, IClock clock, ICurrentUser current, NotificationService notifications, GamificationService gamification)
{
    public const int AutoHideThreshold = 3;
    private int Me => current.UserId ?? throw new UnauthorizedAppException();

    public static ReportTargetType ParseType(string t) => t switch
    {
        "recipe" => ReportTargetType.Recipe, "review" => ReportTargetType.Review,
        _ => throw ValidationAppException.For("targetType", "Tip de conținut invalid.")
    };

    public static string TypeName(ReportTargetType t) => t == ReportTargetType.Recipe ? "recipe" : "review";

    public Task<bool> CreateAsync(ReportInput input, CancellationToken ct) => CreateForAsync(Me, input, clock.UtcNow, ct);

    /// <summary>Întoarce true dacă raportarea a ascuns conținutul.</summary>
    public async Task<bool> CreateForAsync(int reporterId, ReportInput input, DateTime at, CancellationToken ct)
    {
        var type = ParseType(input.TargetType);
        int authorId;
        if (type == ReportTargetType.Recipe)
        {
            var r = await db.Recipes.FirstOrDefaultAsync(x => x.Id == input.TargetId && x.Status != RecipeStatus.Deleted, ct) ?? throw new NotFoundException("Rețeta nu există.");
            authorId = r.AuthorId;
        }
        else
        {
            var rv = await db.Reviews.FirstOrDefaultAsync(x => x.Id == input.TargetId && x.Status != ReviewStatus.Deleted, ct) ?? throw new NotFoundException("Evaluarea nu există.");
            authorId = rv.UserId;
        }
        if (authorId == reporterId) throw new AppException("Nu poți raporta propriul conținut.");
        if (await db.Reports.AnyAsync(x => x.ReporterId == reporterId && x.TargetType == type && x.TargetId == input.TargetId, ct))
            throw new ConflictException("Ai raportat deja acest conținut. Mulțumim!");

        db.Reports.Add(new Report { ReporterId = reporterId, TargetType = type, TargetId = input.TargetId, Reason = input.Reason.Trim(), CreatedAt = at });
        await db.SaveChangesAsync(ct);

        var distinct = await db.Reports.Where(x => x.TargetType == type && x.TargetId == input.TargetId && x.Status == ReportStatus.Pending)
            .Select(x => x.ReporterId).Distinct().CountAsync(ct);
        if (distinct < AutoHideThreshold) return false;

        if (type == ReportTargetType.Recipe)
        {
            var r = await db.Recipes.FirstAsync(x => x.Id == input.TargetId, ct);
            if (r.Status == RecipeStatus.Published)
            {
                r.Status = RecipeStatus.Hidden;
                notifications.Notify(r.AuthorId, NotificationTypes.System,
                    $"Rețeta ta „{r.Title}” a fost ascunsă temporar după mai multe raportări, până la decizia administratorului.", GamificationService.RecipeLink(r));
            }
        }
        else
        {
            var rv = await db.Reviews.Include(x => x.Recipe).FirstAsync(x => x.Id == input.TargetId, ct);
            if (rv.Status == ReviewStatus.Visible)
            {
                rv.Status = ReviewStatus.Hidden;
                await db.SaveChangesAsync(ct);
                await RefreshRatingAsync(rv.RecipeId, ct);
            }
        }
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task RefreshRatingAsync(int recipeId, CancellationToken ct)
    {
        var recipe = await db.Recipes.FirstAsync(r => r.Id == recipeId, ct);
        var stats = await db.Reviews.Where(r => r.RecipeId == recipeId && r.Status == ReviewStatus.Visible)
            .GroupBy(r => 1).Select(g => new { Avg = g.Average(r => (double)r.Stars), Count = g.Count() }).FirstOrDefaultAsync(ct);
        recipe.AvgRating = stats?.Avg ?? 0;
        recipe.RatingCount = stats?.Count ?? 0;
    }

    // ------------------------------------------------------------ Administrator
    public async Task<List<ReportGroupDto>> ListAsync(string? status, CancellationToken ct)
    {
        var pendingOnly = status != "toate";
        var reports = await db.Reports.Include(r => r.Reporter).Where(r => !pendingOnly || r.Status == ReportStatus.Pending)
            .OrderBy(r => r.CreatedAt).ToListAsync(ct);
        var groups = reports.GroupBy(r => (r.TargetType, r.TargetId)).ToList();
        var recipeIds = groups.Where(g => g.Key.TargetType == ReportTargetType.Recipe).Select(g => g.Key.TargetId).ToList();
        var reviewIds = groups.Where(g => g.Key.TargetType == ReportTargetType.Review).Select(g => g.Key.TargetId).ToList();
        var recipes = await db.Recipes.Where(r => recipeIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
        var reviews = await db.Reviews.Include(r => r.Recipe).Include(r => r.User).Where(r => reviewIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
        var result = new List<ReportGroupDto>();
        foreach (var g in groups)
        {
            string title, link, st; string? text = null;
            if (g.Key.TargetType == ReportTargetType.Recipe)
            {
                if (!recipes.TryGetValue(g.Key.TargetId, out var r)) continue;
                title = r.Title; link = GamificationService.RecipeLink(r);
                st = r.Status switch { RecipeStatus.Published => "Publicată", RecipeStatus.Hidden => "Ascunsă", _ => "Ștearsă" };
                text = r.Description;
            }
            else
            {
                if (!reviews.TryGetValue(g.Key.TargetId, out var rv)) continue;
                title = $"Evaluare de {rv.User!.DisplayName} la „{rv.Recipe!.Title}”"; link = GamificationService.RecipeLink(rv.Recipe);
                st = rv.Status switch { ReviewStatus.Visible => "Vizibilă", ReviewStatus.Hidden => "Ascunsă", _ => "Ștearsă" };
                text = $"{rv.Stars}★ {rv.Comment}";
            }
            var groupStatus = g.Any(x => x.Status == ReportStatus.Pending) ? "În așteptare" : g.All(x => x.Status == ReportStatus.Rejected) ? "Respinsă" : "Rezolvată";
            result.Add(new ReportGroupDto(TypeName(g.Key.TargetType), g.Key.TargetId, title, text, link, st,
                g.Select(x => x.ReporterId).Distinct().Count(), g.Select(x => x.Reason).Distinct().ToArray(),
                g.Select(x => x.Reporter!.DisplayName).Distinct().ToArray(), g.Min(x => x.CreatedAt), groupStatus));
        }
        return result.OrderByDescending(r => r.ReportCount).ThenBy(r => r.FirstReportedAt).ToList();
    }

    /// <summary>Acțiuni: ascunde, reafiseaza, sterge, respinge.</summary>
    public async Task ResolveAsync(string targetType, int targetId, string action, CancellationToken ct)
    {
        var type = ParseType(targetType);
        var reports = await db.Reports.Where(r => r.TargetType == type && r.TargetId == targetId && r.Status == ReportStatus.Pending).ToListAsync(ct);
        var now = clock.UtcNow;
        void Close(ReportStatus s) { foreach (var r in reports) { r.Status = s; r.ResolvedById = Me; r.ResolvedAt = now; } }

        await using var tx = await db.BeginTransactionAsync(ct);
        switch (action)
        {
            case "ascunde":
                await SetVisibilityAsync(type, targetId, visible: false, ct);
                Close(ReportStatus.Upheld);
                break;
            case "reafiseaza":
            case "respinge":
                await SetVisibilityAsync(type, targetId, visible: true, ct);
                Close(ReportStatus.Rejected);
                break;
            case "sterge":
                if (type == ReportTargetType.Recipe) await DeleteRecipeAsync(targetId, ct);
                else await DeleteReviewAsync(targetId, ct);
                Close(ReportStatus.Upheld);
                break;
            default:
                throw ValidationAppException.For("action", "Acțiune necunoscută.");
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task SetVisibilityAsync(ReportTargetType type, int id, bool visible, CancellationToken ct)
    {
        if (type == ReportTargetType.Recipe)
        {
            var r = await db.Recipes.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Rețeta nu există.");
            if (r.Status == RecipeStatus.Deleted) return;
            r.Status = visible ? RecipeStatus.Published : RecipeStatus.Hidden;
        }
        else
        {
            var rv = await db.Reviews.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Evaluarea nu există.");
            if (rv.Status == ReviewStatus.Deleted) return;
            rv.Status = visible ? ReviewStatus.Visible : ReviewStatus.Hidden;
            await db.SaveChangesAsync(ct);
            await RefreshRatingAsync(rv.RecipeId, ct);
        }
    }

    /// <summary>Ștergerea de către administrator: punctele obținute cu rețeta sunt retrase, iar autorul este notificat (8.2).</summary>
    public async Task DeleteRecipeAsync(int recipeId, CancellationToken ct)
    {
        var r = await db.Recipes.FirstOrDefaultAsync(x => x.Id == recipeId, ct) ?? throw new NotFoundException("Rețeta nu există.");
        r.Status = RecipeStatus.Deleted;
        var tx = await db.PointTransactions.Where(t => t.RecipeId == recipeId).ToListAsync(ct);
        var affected = tx.Select(t => t.UserId).Append(r.AuthorId).Distinct().ToList();
        db.PointTransactions.RemoveRange(tx);
        notifications.Notify(r.AuthorId, NotificationTypes.RecipeRemoved,
            $"Rețeta ta „{r.Title}” a fost ștearsă de administrator în urma raportărilor. Punctele obținute cu ea au fost retrase.");
        await db.SaveChangesAsync(ct);
        foreach (var u in affected) await gamification.RecalculateAsync(u, ct);
        // Raportările pentru rețetă se închid indiferent de calea de ștergere.
        foreach (var rep in await db.Reports.Where(x => x.TargetType == ReportTargetType.Recipe && x.TargetId == recipeId && x.Status == ReportStatus.Pending).ToListAsync(ct))
        { rep.Status = ReportStatus.Upheld; rep.ResolvedById = Me; rep.ResolvedAt = clock.UtcNow; }
    }

    private async Task DeleteReviewAsync(int reviewId, CancellationToken ct)
    {
        var rv = await db.Reviews.FirstOrDefaultAsync(x => x.Id == reviewId, ct) ?? throw new NotFoundException("Evaluarea nu există.");
        rv.Status = ReviewStatus.Deleted;
        var tx = await db.PointTransactions.Where(t => t.UserId == rv.UserId && t.RecipeId == rv.RecipeId && t.Reason == PointReason.Review).ToListAsync(ct);
        db.PointTransactions.RemoveRange(tx);
        await db.SaveChangesAsync(ct);
        await gamification.RecalculateAsync(rv.UserId, ct);
        await RefreshRatingAsync(rv.RecipeId, ct);
    }
}

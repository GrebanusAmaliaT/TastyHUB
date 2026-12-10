using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Rules;

namespace TastyHub.Application.Services;

public class ProfileService(IAppDbContext db, IClock clock, ICurrentUser current, CardMapper mapper, LevelPolicy levels,
    IIdentityService identity, IOptions<GamificationOptions> options)
{
    private int Me => current.UserId ?? throw new UnauthorizedAppException();

    public static string ReasonLabel(PointReason r) => r switch
    {
        PointReason.CookedByOther => "Rețeta ta a fost gătită",
        PointReason.FirstCookBonus => "Rețetă validată",
        PointReason.Cooked => "Ai gătit o rețetă",
        PointReason.AntiWaste => "Anti-risipă",
        PointReason.Review => "Evaluare",
        PointReason.ChallengeEntry => "Înscriere în provocare",
        PointReason.ChallengePodium => "Podium în provocare",
        _ => r.ToString()
    };

    public async Task<List<BadgeStatusDto>> BadgesAsync(int userId, CancellationToken ct)
    {
        var all = await db.Badges.AsNoTracking().OrderBy(b => b.Id).ToListAsync(ct);
        var mine = await db.UserBadges.AsNoTracking().Where(b => b.UserId == userId).ToListAsync(ct);
        return all.Select(b =>
        {
            var m = mine.FirstOrDefault(x => x.BadgeId == b.Id);
            return new BadgeStatusDto(b.Code, b.Name, b.Description, m is not null, m?.AwardedAt, m?.Note);
        }).ToList();
    }

    public async Task<ProfileDto> GetAsync(CancellationToken ct)
    {
        var me = Me;
        var u = await db.Members.AsNoTracking().FirstAsync(x => x.Id == me, ct);
        var acc = (await identity.GetAccountsAsync([me], ct))[me];
        var antiWaste = await db.CookedEntries.CountAsync(c => c.UserId == me && c.FromPantry && c.MatchScore >= PointRules.AntiWasteMinScore - 1e-9, ct);
        var cooked = await db.CookedEntries.CountAsync(c => c.UserId == me, ct);
        var recipes = await mapper.CardsAsync(db.Recipes.Where(r => r.AuthorId == me && r.Status != RecipeStatus.Deleted).OrderByDescending(r => r.CreatedAt), ct);
        var app = await db.InfluencerApplications.Include(a => a.User).Where(a => a.UserId == me).OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync(ct);
        var next = levels.NextThreshold(u.TotalPoints);
        var isInfluencer = acc.Roles.Contains(Roles.Influencer);
        return new ProfileDto(u.Id, u.DisplayName, acc.Email, acc.Roles, u.SimpleMode, u.SocialLink, u.TotalPoints, u.Level, levels.NameOf(u.Level),
            next, next is null ? null : levels.NameOf(u.Level + 1), levels.Progress(u.TotalPoints), antiWaste, cooked,
            await BadgesAsync(me, ct), recipes, app is null ? null : AppDto(app),
            !isInfluencer && (app is null || app.Status != ApplicationStatus.Pending),
            u.Level >= LevelPolicy.ThemeProposalLevel, u.Level >= LevelPolicy.PublicCollectionsLevel);
    }

    public InfluencerApplicationDto AppDto(InfluencerApplication a) =>
        new(a.Id, mapper.User(a.User!), a.SocialLinks, a.Followers, a.Motivation, a.Status switch
        {
            ApplicationStatus.Pending => "În așteptare", ApplicationStatus.Approved => "Aprobată", _ => "Respinsă"
        }, a.CreatedAt, a.DecidedAt, a.User!.TotalPoints);

    public async Task<PagedResult<PointTransactionDto>> PointsAsync(int page, CancellationToken ct)
    {
        var me = Me;
        page = Math.Max(1, page);
        var q = db.PointTransactions.Where(t => t.UserId == me);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id).Skip((page - 1) * 50).Take(50).ToListAsync(ct);
        return new PagedResult<PointTransactionDto>(rows.Select(t => new PointTransactionDto(t.Id, t.Amount, ReasonLabel(t.Reason), t.Description, t.RecipeId, t.CreatedAt)).ToList(),
            total, page, 50);
    }

    public async Task<ProfileDto> UpdateAsync(ProfileUpdate input, CancellationToken ct)
    {
        var u = await db.Members.FirstAsync(x => x.Id == Me, ct);
        u.DisplayName = input.DisplayName.Trim();
        u.SocialLink = string.IsNullOrWhiteSpace(input.SocialLink) ? null : input.SocialLink.Trim();
        u.SimpleMode = input.SimpleMode;
        await db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }

    /// <summary>GDPR: ștergerea contului anonimizează datele personale; rețetele rămân sub „Utilizator șters”.</summary>
    public async Task DeleteAccountAsync(CancellationToken ct)
    {
        var me = Me;
        var u = await db.Members.FirstAsync(x => x.Id == me, ct);
        u.DisplayName = User.DeletedDisplayName;
        u.SocialLink = null;
        u.DeletedAt = clock.UtcNow;
        u.IsInfluencer = false;
        db.PantryItems.RemoveRange(await db.PantryItems.Where(p => p.UserId == me).ToListAsync(ct));
        db.Notifications.RemoveRange(await db.Notifications.Where(p => p.UserId == me).ToListAsync(ct));
        db.Collections.RemoveRange(await db.Collections.Where(c => c.UserId == me).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        await identity.AnonymizeAsync(me, ct);
    }

    public async Task<InfluencerApplicationDto> ApplyInfluencerAsync(InfluencerApplicationInput input, CancellationToken ct)
    {
        var me = Me;
        var u = await db.Members.FirstAsync(x => x.Id == me, ct);
        if (u.IsInfluencer) throw new AppException("Ai deja statutul de Influencer.");
        if (await db.InfluencerApplications.AnyAsync(a => a.UserId == me && a.Status == ApplicationStatus.Pending, ct))
            throw new ConflictException("Ai deja o cerere în așteptare.");
        var minFollowers = options.Value.InfluencerMinFollowers;
        if (u.Level < LevelPolicy.Chef && (input.Followers ?? 0) < minFollowers)
            throw ValidationAppException.For("followers",
                $"Poți cere statutul de Influencer de la nivelul {levels.NameOf(LevelPolicy.Chef)} sau dacă ai cel puțin {minFollowers} de urmăritori.");
        var app = new InfluencerApplication
        {
            UserId = me, SocialLinks = input.SocialLinks.Trim(), Followers = input.Followers, Motivation = input.Motivation.Trim(),
            Status = ApplicationStatus.Pending, CreatedAt = clock.UtcNow
        };
        db.InfluencerApplications.Add(app);
        if (string.IsNullOrEmpty(u.SocialLink)) u.SocialLink = input.SocialLinks.Split([' ', ',', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        await db.SaveChangesAsync(ct);
        app.User = u;
        return AppDto(app);
    }

    public async Task<PublicProfileDto> PublicAsync(int userId, CancellationToken ct)
    {
        var u = await db.Members.AsNoTracking().FirstOrDefaultAsync(x => x.Id == userId, ct) ?? throw new NotFoundException("Utilizatorul nu există.");
        var recipes = await mapper.CardsAsync(db.Recipes.Where(r => r.AuthorId == userId && r.Status == RecipeStatus.Published).OrderByDescending(r => r.CreatedAt), ct);
        var cols = u.DeletedAt is null
            ? await db.Collections.Where(c => c.UserId == userId && c.IsPublic).OrderBy(c => c.Name)
                .Select(c => new CollectionDto(c.Id, c.Name, c.IsPublic, c.Recipes.Count, c.Recipes.Select(r => r.Recipe!.PhotoKey).FirstOrDefault(k => k != null), c.UserId, u.DisplayName))
                .ToListAsync(ct)
            : [];
        cols = cols.Select(c => c with { CoverPhotoUrl = mapper.Photo(c.CoverPhotoUrl) }).ToList();
        var cooked = await db.CookedEntries.CountAsync(c => c.UserId == userId, ct);
        return new PublicProfileDto(mapper.User(u), u.DeletedAt is null ? u.TotalPoints : 0,
            u.DeletedAt is null ? (await BadgesAsync(userId, ct)).Where(b => b.Earned).ToList() : [], recipes, cols, cooked);
    }

    /// <summary>Pagina „Bucătarii comunității” (nivel Chef executiv).</summary>
    public async Task<List<UserSummaryDto>> CommunityChefsAsync(CancellationToken ct)
    {
        var list = await db.Members.AsNoTracking().Where(u => u.Level >= LevelPolicy.CommunityChefLevel && u.DeletedAt == null && !u.IsSuspended)
            .OrderByDescending(u => u.TotalPoints).Take(50).ToListAsync(ct);
        return list.Select(mapper.User).ToList();
    }

    public async Task<List<UserSummaryDto>> InfluencersAsync(CancellationToken ct)
    {
        var list = await db.Members.AsNoTracking().Where(u => u.IsInfluencer && u.DeletedAt == null).OrderBy(u => u.DisplayName).ToListAsync(ct);
        return list.Select(mapper.User).ToList();
    }
}

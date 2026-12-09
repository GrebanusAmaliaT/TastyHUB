using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using TastyHub.Application.Common;
using TastyHub.Application.Services;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Rules;
using TastyHub.Infrastructure.Persistence;

namespace TastyHub.UnitTests;

/// <summary>AppDbContext pe EF Core InMemory + fabrici pentru datele de test.</summary>
public sealed class TestDb : IDisposable
{
    public static readonly DateTime Now = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
    public AppDbContext Db { get; }
    public MutableClock Clock { get; } = new(Now);
    public LevelPolicy Levels { get; } = new();
    public RewardLog Log { get; } = new();
    public GamificationOptions Options { get; } = new();

    public TestDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase("tastyhub-" + Guid.NewGuid())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        Db = new AppDbContext(opts);
        foreach (var b in BadgeRules.All)
            Db.Badges.Add(new Badge { Code = b.Code, Name = b.Name, Description = b.Description, Threshold = b.Threshold });
        Db.Categories.Add(new Category { Id = 1, Name = "Paste, orez și cereale", SortOrder = 1 });
        Db.SaveChanges();
    }

    public GamificationService Gamification() =>
        new(Db, Levels, new NotificationService(Db, Clock, new FakeCurrentUser(null)), Log, Microsoft.Extensions.Options.Options.Create(Options));

    public User User(int id, string name, int points = 0)
    {
        var u = new User { Id = id, DisplayName = name, TotalPoints = points, Level = Levels.LevelFor(points), CreatedAt = Now.AddMonths(-2) };
        Db.Members.Add(u);
        Db.SaveChanges();
        return u;
    }

    public Recipe Recipe(int id, int authorId, string title = "Rețetă", bool photo = false, int minutes = 30,
        RecipeStatus status = RecipeStatus.Published)
    {
        var r = new Recipe
        {
            Id = id, AuthorId = authorId, CategoryId = 1, Title = title, Slug = TastyHub.Domain.Common.TextNormalizer.Slugify(title),
            PrepMinutes = minutes, Difficulty = 1, CostLevel = 1, Servings = 2, PhotoKey = photo ? "foto.jpg" : null,
            Status = status, CreatedAt = Now.AddDays(-10), UpdatedAt = Now.AddDays(-10), RightsConfirmed = true
        };
        Db.Recipes.Add(r);
        Db.SaveChanges();
        return r;
    }

    public CookedEntry Cooked(int userId, int recipeId, bool fromPantry, double? score, DateTime? at = null)
    {
        var c = new CookedEntry { UserId = userId, RecipeId = recipeId, FromPantry = fromPantry, MatchScore = score, CreatedAt = at ?? Now };
        Db.CookedEntries.Add(c);
        Db.SaveChanges();
        return c;
    }

    public int Points(int userId) => Db.Members.Single(u => u.Id == userId).TotalPoints;
    public List<PointTransaction> Tx(int userId) => Db.PointTransactions.Where(t => t.UserId == userId).OrderBy(t => t.Id).ToList();
    public bool HasBadge(int userId, string code) =>
        Db.UserBadges.Any(ub => ub.UserId == userId && Db.Badges.Any(b => b.Id == ub.BadgeId && b.Code == code));
    public List<Notification> Notes(int userId) => Db.Notifications.Where(n => n.UserId == userId).ToList();

    public void Dispose() => Db.Dispose();
}

public sealed class FakeCurrentUser(int? id) : ICurrentUser
{
    public int? UserId => id;
    public bool IsAuthenticated => id.HasValue;
    public bool IsInRole(string role) => false;
}

public sealed class FakeImages : IImageStorage
{
    public Task<string> SaveAsync(Stream content, string extension, CancellationToken ct = default) => Task.FromResult("k" + extension);
    public Task DeleteAsync(string key, CancellationToken ct = default) => Task.CompletedTask;
    public string UrlFor(string key) => "/images/" + key;
}

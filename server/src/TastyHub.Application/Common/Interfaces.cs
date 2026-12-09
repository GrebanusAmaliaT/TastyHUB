using Microsoft.EntityFrameworkCore;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Events;

namespace TastyHub.Application.Common;

/// <summary>Contextul de date văzut de cazurile de utilizare (implementat de AppDbContext în Infrastructure).</summary>
public interface IAppDbContext
{
    DbSet<User> Members { get; }
    DbSet<Ingredient> Ingredients { get; }
    DbSet<IngredientSynonym> IngredientSynonyms { get; }
    DbSet<Allergen> Allergens { get; }
    DbSet<IngredientAllergen> IngredientAllergens { get; }
    DbSet<Category> Categories { get; }
    DbSet<Recipe> Recipes { get; }
    DbSet<RecipeIngredient> RecipeIngredients { get; }
    DbSet<RecipeStep> RecipeSteps { get; }
    DbSet<PantryItem> PantryItems { get; }
    DbSet<CookedEntry> CookedEntries { get; }
    DbSet<Review> Reviews { get; }
    DbSet<Collection> Collections { get; }
    DbSet<CollectionRecipe> CollectionRecipes { get; }
    DbSet<Challenge> Challenges { get; }
    DbSet<ChallengeEntry> ChallengeEntries { get; }
    DbSet<PointTransaction> PointTransactions { get; }
    DbSet<Badge> Badges { get; }
    DbSet<UserBadge> UserBadges { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<Report> Reports { get; }
    DbSet<InfluencerApplication> InfluencerApplications { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct = default);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
}

public interface IClock { DateTime UtcNow { get; } }

public sealed class SystemClock : IClock { public DateTime UtcNow => DateTime.UtcNow; }

/// <summary>Ceas reglabil (seed-ul de activitate și testele).</summary>
public sealed class MutableClock(DateTime start) : IClock
{
    public DateTime UtcNow { get; set; } = start;
}

public interface ICurrentUser
{
    int? UserId { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(string role);
}

public interface IImageStorage
{
    /// <summary>Salvează fotografia și întoarce cheia (numele fișierului).</summary>
    Task<string> SaveAsync(Stream content, string extension, CancellationToken ct = default);
    Task DeleteAsync(string key, CancellationToken ct = default);
    string UrlFor(string key);
}

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default);
}

public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent ev, CancellationToken ct);
}

public interface IDomainEventDispatcher
{
    Task DispatchAsync<TEvent>(TEvent ev, CancellationToken ct = default) where TEvent : IDomainEvent;
}

/// <summary>Interogarea agregată SQL a algoritmului „Ce pot găti?” (implementată în Infrastructure).</summary>
public interface IMatchingQuery
{
    Task<MatchPage> SearchAsync(MatchQuery query, CancellationToken ct = default);
    Task<Dictionary<int, List<string>>> MissingAsync(IReadOnlyCollection<int> recipeIds, IReadOnlyCollection<int> expandedPantry,
        IReadOnlyCollection<int> basic, CancellationToken ct = default);
    /// <summary>Sugestii de ingrediente tolerante la greșeli (pg_trgm); textul e deja normalizat.</summary>
    Task<List<int>> SuggestIngredientIdsAsync(string normalizedText, int take, CancellationToken ct = default);
}

public record MatchQuery(
    IReadOnlyCollection<int> ExpandedPantry,
    IReadOnlyCollection<int> Basic,
    bool HasIngredients,
    int? MaxMissing,
    string? Text,
    int? CategoryId,
    int? MaxMinutes,
    IReadOnlyCollection<int> Difficulties,
    IReadOnlyCollection<int> Costs,
    bool Vegetarian,
    bool Fasting,
    IReadOnlyCollection<int> ExcludeAllergens,
    string Sort,
    int Offset,
    int Limit);

public record MatchRow(int RecipeId, int MainCount, int Have, double Score);
public record MatchPage(List<MatchRow> Rows, int Total);

/// <summary>Operațiile pe conturile ASP.NET Core Identity (implementate în Infrastructure).</summary>
public interface IIdentityService
{
    Task<Dictionary<int, AccountInfo>> GetAccountsAsync(IEnumerable<int> userIds, CancellationToken ct = default);
    Task<List<int>> SearchAsync(string? q, CancellationToken ct = default);
    Task SetRolesAsync(int userId, bool influencer, bool admin, CancellationToken ct = default);
    Task SetSuspendedAsync(int userId, bool suspended, CancellationToken ct = default);
    /// <summary>GDPR: anonimizează datele personale (email, parolă) și blochează contul.</summary>
    Task AnonymizeAsync(int userId, CancellationToken ct = default);
}

public record AccountInfo(string Email, string[] Roles);

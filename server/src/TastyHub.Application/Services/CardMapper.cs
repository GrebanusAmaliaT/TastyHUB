using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Rules;

namespace TastyHub.Application.Services;

public record CardRow(int Id, string Slug, string Title, string? PhotoKey, int CategoryId, string CategoryName, int PrepMinutes,
    int Difficulty, int CostLevel, int Servings, int CookedCount, double AvgRating, int RatingCount, DateTime CreatedAt,
    int AuthorId, string AuthorName, int AuthorLevel, bool AuthorIsInfluencer, string? AuthorSocial, bool AuthorDeleted);

/// <summary>Transformă entitățile în DTO-uri (cardurile de rețetă, rezumatul utilizatorului).</summary>
public class CardMapper(LevelPolicy levels, IImageStorage images)
{
    public static IQueryable<CardRow> Project(IQueryable<Recipe> q) => q.Select(r => new CardRow(
        r.Id, r.Slug, r.Title, r.PhotoKey, r.CategoryId, r.Category!.Name, r.PrepMinutes, r.Difficulty, r.CostLevel, r.Servings,
        r.CookedCount, r.AvgRating, r.RatingCount, r.CreatedAt, r.AuthorId, r.Author!.DisplayName, r.Author.Level,
        r.Author.IsInfluencer, r.Author.SocialLink, r.Author.DeletedAt != null));

    public async Task<List<RecipeCardDto>> CardsAsync(IQueryable<Recipe> q, CancellationToken ct) =>
        (await Project(q).ToListAsync(ct)).Select(r => Card(r)).ToList();

    public RecipeCardDto Card(CardRow r, int? matchPercent = null, string[]? missing = null) => new(
        r.Id, r.Slug, r.Title, Photo(r.PhotoKey), r.CategoryId, r.CategoryName, r.PrepMinutes, r.Difficulty, r.CostLevel, r.Servings,
        r.CookedCount, Math.Round(r.AvgRating, 1), r.RatingCount,
        User(r.AuthorId, r.AuthorName, r.AuthorLevel, r.AuthorIsInfluencer, r.AuthorSocial, r.AuthorDeleted),
        r.CreatedAt, matchPercent, missing, missing?.Length);

    public string? Photo(string? key) => string.IsNullOrEmpty(key) ? null : images.UrlFor(key);

    public UserSummaryDto User(int id, string name, int level, bool influencer, string? social, bool deleted) =>
        deleted ? new UserSummaryDto(id, Domain.Entities.User.DeletedDisplayName, 0, levels.NameOf(0), false, null, true)
                : new UserSummaryDto(id, name, level, levels.NameOf(level), influencer, influencer ? social : null, false);

    public UserSummaryDto User(User u) => User(u.Id, u.DisplayName, u.Level, u.IsInfluencer, u.SocialLink, u.DeletedAt != null);
}

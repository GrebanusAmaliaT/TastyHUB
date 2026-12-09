using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Entities;

namespace TastyHub.Application.Services;

public class HomeService(IAppDbContext db, ChallengeService challenges, CardMapper mapper)
{
    public async Task<HomeDto> GetAsync(CancellationToken ct)
    {
        var active = await challenges.ActiveForHomeAsync(ct);
        var weekly = await challenges.WeeklyRecipeAsync(ct);
        var popular = await mapper.CardsAsync(db.Recipes.Where(r => r.Status == RecipeStatus.Published)
            .OrderByDescending(r => r.CookedCount).ThenByDescending(r => r.AvgRating).Take(8), ct);
        return new HomeDto(active, weekly?.Card, weekly?.Challenge,
            await db.Recipes.CountAsync(r => r.Status == RecipeStatus.Published, ct),
            await db.Ingredients.CountAsync(ct),
            await db.CookedEntries.CountAsync(ct), popular);
    }
}

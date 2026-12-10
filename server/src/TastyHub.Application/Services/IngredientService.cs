using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Common;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Rules;

namespace TastyHub.Application.Services;

public class IngredientService(IAppDbContext db, LevelPolicy levels, IMatchingQuery matching)
{
    public static IQueryable<IngredientDto> ProjectDto(IQueryable<Ingredient> q) => q.Select(i => new IngredientDto(
        i.Id, i.Name, i.Category, i.ParentId, i.IsBasic, i.IsAnimalOrigin, i.ContainsMeat,
        i.Synonyms.Select(s => s.Synonym).ToArray(), i.Allergens.Select(a => a.AllergenId).ToArray()));

    /// <summary>Dicționarul complet, încărcat o dată în client pentru autocompletare (RC4).</summary>
    public Task<List<IngredientDto>> AllAsync(CancellationToken ct) =>
        ProjectDto(db.Ingredients.AsNoTracking().OrderBy(i => i.Name)).ToListAsync(ct);

    public async Task<MetaDto> MetaAsync(CancellationToken ct)
    {
        var cats = await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Name).Select(c => new CategoryDto(c.Id, c.Name)).ToArrayAsync(ct);
        var allergens = await db.Allergens.AsNoTracking().OrderBy(a => a.Name).Select(a => new AllergenDto(a.Id, a.Code, a.Name)).ToArrayAsync(ct);
        var basic = await db.Ingredients.AsNoTracking().Where(i => i.IsBasic).Select(i => i.Id).ToArrayAsync(ct);
        // Cele mai folosite ingrediente din rețetele publicate (adăugare rapidă în cămară).
        var popular = await db.RecipeIngredients.AsNoTracking()
            .Where(ri => ri.IngredientId != null && !ri.Ingredient!.IsBasic && db.Recipes.Any(r => r.Id == ri.RecipeId && r.Status == RecipeStatus.Published))
            .GroupBy(ri => ri.IngredientId!.Value).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => g.Key).Take(16).ToArrayAsync(ct);
        int[] options = [1, 2, 3];
        return new MetaDto(Units.All, cats, allergens,
            levels.Levels.Select(l => new LevelDto(l.Index, l.Name, l.Threshold, l.Unlocks)).ToArray(), basic,
            options.Select(v => new OptionDto(v, Labels.Difficulty(v))).ToArray(),
            options.Select(v => new OptionDto(v, Labels.Cost(v))).ToArray(),
            (int)Math.Round(PointRules.AntiWasteMinScore * 100), popular,
            LevelPolicy.PublicCollectionsLevel, LevelPolicy.ThemeProposalLevel);
    }

    /// <summary>Sugestii tolerante la diacritice și la greșeli de tastare (pg_trgm).</summary>
    public async Task<List<IngredientDto>> SuggestAsync(string q, int take, CancellationToken ct)
    {
        var n = TextNormalizer.Normalize(q);
        if (n.Length == 0) return [];
        var ids = await matching.SuggestIngredientIdsAsync(n, Math.Clamp(take, 1, 30), ct);
        var list = await ProjectDto(db.Ingredients.Where(i => ids.Contains(i.Id))).ToListAsync(ct);
        return list.OrderBy(i => ids.IndexOf(i.Id)).ToList();
    }
}

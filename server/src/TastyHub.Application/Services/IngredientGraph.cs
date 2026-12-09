using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Domain.Rules;

namespace TastyHub.Application.Services;

/// <summary>Ierarhia dicționarului (variantă → ingredient general) și lista fixă de ingrediente de bază.</summary>
public class IngredientGraph(IAppDbContext db)
{
    private Dictionary<int, int?>? _parents;
    private HashSet<int>? _basic;

    private async Task LoadAsync(CancellationToken ct)
    {
        if (_parents is not null) return;
        var rows = await db.Ingredients.AsNoTracking().Select(i => new { i.Id, i.ParentId, i.IsBasic }).ToListAsync(ct);
        _parents = rows.ToDictionary(r => r.Id, r => r.ParentId);
        _basic = rows.Where(r => r.IsBasic).Select(r => r.Id).ToHashSet();
    }

    public async Task<HashSet<int>> BasicAsync(CancellationToken ct) { await LoadAsync(ct); return _basic!; }

    /// <summary>H' = H ∪ strămoși(H) ∪ B.</summary>
    public async Task<HashSet<int>> ExpandAsync(IEnumerable<int> have, CancellationToken ct)
    {
        await LoadAsync(ct);
        return Matching.ExpandPantry(have.Where(_parents!.ContainsKey), _parents!, _basic!);
    }

    /// <summary>Scorul de potrivire al unei rețete pentru o cămară (calculat pe server).</summary>
    public async Task<MatchResult> ScoreRecipeAsync(int recipeId, IEnumerable<int> pantry, CancellationToken ct)
    {
        var expanded = await ExpandAsync(pantry, ct);
        var main = await db.RecipeIngredients.Where(ri => ri.RecipeId == recipeId && !ri.IsOptional && ri.IngredientId != null)
            .Select(ri => ri.IngredientId!.Value).ToListAsync(ct);
        return Matching.Score(main, expanded, _basic!);
    }
}

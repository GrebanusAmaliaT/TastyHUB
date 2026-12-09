using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Entities;

namespace TastyHub.Application.Services;

/// <summary>Cămara salvată a Bucătarului (cămara temporară a vizitatorului stă în localStorage și e mutată aici la înregistrare).</summary>
public class PantryService(IAppDbContext db, ICurrentUser current)
{
    private int Me => current.UserId ?? throw new UnauthorizedAppException();

    public async Task<PantryDto> GetAsync(CancellationToken ct)
    {
        var me = Me;
        var items = await IngredientService.ProjectDto(db.PantryItems.Where(p => p.UserId == me).Select(p => p.Ingredient!).OrderBy(i => i.Name)).ToListAsync(ct);
        var basic = await IngredientService.ProjectDto(db.Ingredients.Where(i => i.IsBasic).OrderBy(i => i.Name)).ToListAsync(ct);
        return new PantryDto(items, basic);
    }

    public Task<List<int>> IdsAsync(int userId, CancellationToken ct) =>
        db.PantryItems.Where(p => p.UserId == userId).Select(p => p.IngredientId).ToListAsync(ct);

    public async Task<PantryDto> ReplaceAsync(PantryUpdate input, CancellationToken ct)
    {
        var me = Me;
        var valid = await ValidIdsAsync(input.IngredientIds, ct);
        var existing = await db.PantryItems.Where(p => p.UserId == me).ToListAsync(ct);
        db.PantryItems.RemoveRange(existing.Where(e => !valid.Contains(e.IngredientId)));
        foreach (var id in valid.Where(id => existing.All(e => e.IngredientId != id)))
            db.PantryItems.Add(new PantryItem { UserId = me, IngredientId = id });
        await db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }

    /// <summary>Adaugă ingredientele din cămara temporară (vizitator) la cămara contului.</summary>
    public async Task<PantryDto> MergeAsync(PantryUpdate input, CancellationToken ct)
    {
        var me = Me;
        var valid = await ValidIdsAsync(input.IngredientIds, ct);
        var existing = await IdsAsync(me, ct);
        foreach (var id in valid.Where(id => !existing.Contains(id)))
            db.PantryItems.Add(new PantryItem { UserId = me, IngredientId = id });
        await db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }

    public async Task AddAsync(int ingredientId, CancellationToken ct)
    {
        var me = Me;
        if (!await db.Ingredients.AnyAsync(i => i.Id == ingredientId, ct)) throw new NotFoundException("Ingredientul nu există în dicționar.");
        if (await db.PantryItems.AnyAsync(p => p.UserId == me && p.IngredientId == ingredientId, ct)) return;
        db.PantryItems.Add(new PantryItem { UserId = me, IngredientId = ingredientId });
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveAsync(int ingredientId, CancellationToken ct)
    {
        var me = Me;
        var item = await db.PantryItems.FirstOrDefaultAsync(p => p.UserId == me && p.IngredientId == ingredientId, ct);
        if (item is null) return;
        db.PantryItems.Remove(item);
        await db.SaveChangesAsync(ct);
    }

    private async Task<HashSet<int>> ValidIdsAsync(IEnumerable<int> ids, CancellationToken ct)
    {
        var list = ids.Distinct().Take(300).ToList();
        return (await db.Ingredients.Where(i => list.Contains(i.Id) && !i.IsBasic).Select(i => i.Id).ToListAsync(ct)).ToHashSet();
    }
}

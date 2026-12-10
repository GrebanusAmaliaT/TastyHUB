using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Rules;

namespace TastyHub.Application.Services;

/// <summary>Colecții de rețete; colecțiile publice se deblochează de la nivelul Bucătar.</summary>
public class CollectionService(IAppDbContext db, IClock clock, ICurrentUser current, CardMapper mapper, LevelPolicy levels)
{
    private int Me => current.UserId ?? throw new UnauthorizedAppException();

    public async Task<List<CollectionDto>> MineAsync(CancellationToken ct)
    {
        var me = Me;
        var name = await db.Members.Where(u => u.Id == me).Select(u => u.DisplayName).FirstAsync(ct);
        var rows = await db.Collections.Where(c => c.UserId == me).OrderBy(c => c.Name)
            .Select(c => new CollectionDto(c.Id, c.Name, c.IsPublic,
                c.Recipes.Count(r => r.Recipe!.Status == RecipeStatus.Published),
                c.Recipes.Where(r => r.Recipe!.PhotoKey != null).Select(r => r.Recipe!.PhotoKey).FirstOrDefault(), c.UserId, name))
            .ToListAsync(ct);
        return rows.Select(c => c with { CoverPhotoUrl = mapper.Photo(c.CoverPhotoUrl) }).ToList();
    }

    public async Task<CollectionDetailDto> GetAsync(int id, CancellationToken ct)
    {
        var c = await db.Collections.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Colecția nu există.");
        var mine = c.UserId == current.UserId;
        if (!mine && !c.IsPublic) throw new NotFoundException("Colecția nu există sau este privată.");
        var owner = await db.Members.Where(u => u.Id == c.UserId).Select(u => u.DisplayName).FirstAsync(ct);
        var recipes = await mapper.CardsAsync(db.CollectionRecipes.Where(cr => cr.CollectionId == id && cr.Recipe!.Status == RecipeStatus.Published)
            .OrderByDescending(cr => cr.AddedAt).Select(cr => cr.Recipe!), ct);
        return new CollectionDetailDto(c.Id, c.Name, c.IsPublic, c.UserId, owner, mine, recipes);
    }

    private async Task EnsureCanPublishAsync(bool isPublic, CancellationToken ct)
    {
        if (!isPublic) return;
        var level = await db.Members.Where(u => u.Id == Me).Select(u => u.Level).FirstAsync(ct);
        if (level < LevelPolicy.PublicCollectionsLevel)
            throw ValidationAppException.For("isPublic", $"Colecțiile publice se deblochează de la nivelul {levels.NameOf(LevelPolicy.PublicCollectionsLevel)}.");
    }

    public async Task<CollectionDto> CreateAsync(CollectionInput input, CancellationToken ct)
    {
        await EnsureCanPublishAsync(input.IsPublic, ct);
        var me = Me;
        if (await db.Collections.CountAsync(c => c.UserId == me, ct) >= 50) throw new AppException("Poți avea cel mult 50 de colecții.");
        var c = new Collection { UserId = me, Name = input.Name.Trim(), IsPublic = input.IsPublic, CreatedAt = clock.UtcNow };
        db.Collections.Add(c);
        await db.SaveChangesAsync(ct);
        return (await MineAsync(ct)).First(x => x.Id == c.Id);
    }

    private async Task<Collection> OwnAsync(int id, CancellationToken ct)
    {
        var me = Me;
        return await db.Collections.FirstOrDefaultAsync(x => x.Id == id && x.UserId == me, ct) ?? throw new NotFoundException("Colecția nu există.");
    }

    public async Task<CollectionDto> UpdateAsync(int id, CollectionInput input, CancellationToken ct)
    {
        var c = await OwnAsync(id, ct);
        if (input.IsPublic && !c.IsPublic) await EnsureCanPublishAsync(true, ct);
        c.Name = input.Name.Trim();
        c.IsPublic = input.IsPublic;
        await db.SaveChangesAsync(ct);
        return (await MineAsync(ct)).First(x => x.Id == c.Id);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var c = await OwnAsync(id, ct);
        db.Collections.Remove(c);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddRecipeAsync(int id, int recipeId, CancellationToken ct)
    {
        var c = await OwnAsync(id, ct);
        if (!await db.Recipes.AnyAsync(r => r.Id == recipeId && r.Status == RecipeStatus.Published, ct)) throw new NotFoundException("Rețeta nu există.");
        if (await db.CollectionRecipes.AnyAsync(x => x.CollectionId == c.Id && x.RecipeId == recipeId, ct)) return;
        db.CollectionRecipes.Add(new CollectionRecipe { CollectionId = c.Id, RecipeId = recipeId, AddedAt = clock.UtcNow });
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveRecipeAsync(int id, int recipeId, CancellationToken ct)
    {
        var c = await OwnAsync(id, ct);
        var x = await db.CollectionRecipes.FirstOrDefaultAsync(x => x.CollectionId == c.Id && x.RecipeId == recipeId, ct);
        if (x is null) return;
        db.CollectionRecipes.Remove(x);
        await db.SaveChangesAsync(ct);
    }
}

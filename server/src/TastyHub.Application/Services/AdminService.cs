using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Common;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Rules;

namespace TastyHub.Application.Services;

/// <summary>Panoul Administrator: conturi și roluri, cereri de Influencer, dicționar, categorii.</summary>
public class AdminService(IAppDbContext db, IClock clock, ICurrentUser current, IIdentityService identity, LevelPolicy levels,
    NotificationService notifications, ProfileService profiles)
{
    private int Me => current.UserId ?? throw new UnauthorizedAppException();

    public async Task<AdminStatsDto> StatsAsync(CancellationToken ct) => new(
        await db.Members.CountAsync(u => u.DeletedAt == null, ct),
        await db.Recipes.CountAsync(r => r.Status == RecipeStatus.Published, ct),
        await db.Recipes.CountAsync(r => r.Status == RecipeStatus.Hidden, ct),
        await db.Reports.Where(r => r.Status == ReportStatus.Pending).Select(r => new { r.TargetType, r.TargetId }).Distinct().CountAsync(ct),
        await db.InfluencerApplications.CountAsync(a => a.Status == ApplicationStatus.Pending, ct),
        await db.CookedEntries.CountAsync(ct),
        await db.RecipeIngredients.Where(ri => ri.IngredientId == null && ri.FreeTextName != null).Select(ri => ri.FreeTextName).Distinct().CountAsync(ct));

    // ------------------------------------------------------------ Utilizatori
    public async Task<PagedResult<AdminUserDto>> UsersAsync(string? q, int page, CancellationToken ct)
    {
        page = Math.Max(1, page);
        var ids = await identity.SearchAsync(q, ct);
        var nameMatches = string.IsNullOrWhiteSpace(q) ? [] :
            await db.Members.Where(u => u.DisplayName.ToLower().Contains(q.Trim().ToLower())).Select(u => u.Id).ToListAsync(ct);
        var all = ids.Union(nameMatches).Distinct().ToList();
        var users = await db.Members.Where(u => all.Contains(u.Id)).OrderBy(u => u.DeletedAt != null).ThenByDescending(u => u.TotalPoints)
            .Skip((page - 1) * 25).Take(25).ToListAsync(ct);
        var acc = await identity.GetAccountsAsync(users.Select(u => u.Id), ct);
        var counts = await db.Recipes.Where(r => r.Status != RecipeStatus.Deleted).GroupBy(r => r.AuthorId).Select(g => new { g.Key, C = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.C, ct);
        return new PagedResult<AdminUserDto>(users.Select(u => new AdminUserDto(u.Id, u.DisplayName, acc.TryGetValue(u.Id, out var a) ? a.Email : "",
            a?.Roles ?? [], u.TotalPoints, levels.NameOf(u.Level), u.IsSuspended, u.DeletedAt != null, u.CreatedAt, counts.GetValueOrDefault(u.Id))).ToList(),
            all.Count, page, 25);
    }

    public async Task SetSuspendedAsync(int userId, bool suspended, CancellationToken ct)
    {
        if (userId == Me) throw new AppException("Nu îți poți suspenda propriul cont.");
        var u = await db.Members.FirstOrDefaultAsync(x => x.Id == userId, ct) ?? throw new NotFoundException("Utilizatorul nu există.");
        u.IsSuspended = suspended;
        await db.SaveChangesAsync(ct);
        await identity.SetSuspendedAsync(userId, suspended, ct);
    }

    public async Task SetRolesAsync(int userId, RolesInput input, CancellationToken ct)
    {
        if (userId == Me && !input.Admin) throw new AppException("Nu îți poți retrage propriul rol de administrator.");
        var u = await db.Members.FirstOrDefaultAsync(x => x.Id == userId, ct) ?? throw new NotFoundException("Utilizatorul nu există.");
        await identity.SetRolesAsync(userId, input.Influencer, input.Admin, ct);
        u.IsInfluencer = input.Influencer;
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------ Cereri de Influencer
    public async Task<List<InfluencerApplicationDto>> ApplicationsAsync(string? status, CancellationToken ct)
    {
        var q = db.InfluencerApplications.Include(a => a.User).AsQueryable();
        if (status != "toate") q = q.Where(a => a.Status == ApplicationStatus.Pending);
        var list = await q.OrderByDescending(a => a.CreatedAt).ToListAsync(ct);
        return list.Select(profiles.AppDto).ToList();
    }

    public async Task DecideApplicationAsync(int id, bool approve, CancellationToken ct)
    {
        var app = await db.InfluencerApplications.Include(a => a.User).FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Cererea nu există.");
        if (app.Status != ApplicationStatus.Pending) throw new AppException("Cererea a fost deja procesată.");
        app.Status = approve ? ApplicationStatus.Approved : ApplicationStatus.Rejected;
        app.DecidedById = Me;
        app.DecidedAt = clock.UtcNow;
        if (approve)
        {
            var acc = (await identity.GetAccountsAsync([app.UserId], ct))[app.UserId];
            await identity.SetRolesAsync(app.UserId, true, acc.Roles.Contains(Roles.Admin), ct);
            app.User!.IsInfluencer = true;
            if (string.IsNullOrEmpty(app.User.SocialLink))
                app.User.SocialLink = app.SocialLinks.Split([' ', ',', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        }
        notifications.Notify(app.UserId, NotificationTypes.Influencer, approve
            ? "Cererea ta de Influencer a fost aprobată! Poți crea provocări din Panoul Influencer (reconectează-te dacă nu vezi panoul)."
            : "Cererea ta de Influencer a fost respinsă. Poți încerca din nou mai târziu.", approve ? "/panou-influencer" : "/profil");
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------ Dicționar
    public async Task<PagedResult<IngredientDto>> IngredientsAsync(string? q, int page, CancellationToken ct)
    {
        page = Math.Max(1, page);
        var query = db.Ingredients.AsQueryable();
        var n = TextNormalizer.Normalize(q);
        if (n.Length > 0) query = query.Where(i => i.NormalizedName.Contains(n) || i.Synonyms.Any(s => s.NormalizedSynonym.Contains(n)));
        var total = await query.CountAsync(ct);
        var items = await IngredientService.ProjectDto(query.OrderBy(i => i.Name).Skip((page - 1) * 50).Take(50)).ToListAsync(ct);
        return new PagedResult<IngredientDto>(items, total, page, 50);
    }

    public async Task<IngredientDto> SaveIngredientAsync(int? id, AdminIngredientInput input, CancellationToken ct)
    {
        var name = input.Name.Trim().ToLowerInvariant();
        var norm = TextNormalizer.Normalize(name);
        if (await db.Ingredients.AnyAsync(i => i.NormalizedName == norm && i.Id != id, ct))
            throw ValidationAppException.For("name", "Există deja un ingredient cu acest nume.");
        if (input.ParentId is int pid)
        {
            if (pid == id) throw ValidationAppException.For("parentId", "Un ingredient nu poate fi propriul părinte.");
            // fără cicluri în ierarhie
            var cur = (int?)pid; var guard = 0;
            while (cur.HasValue && guard++ < 50)
            {
                if (cur == id) throw ValidationAppException.For("parentId", "Ierarhia ar deveni circulară.");
                cur = await db.Ingredients.Where(i => i.Id == cur).Select(i => i.ParentId).FirstOrDefaultAsync(ct);
            }
            if (!await db.Ingredients.AnyAsync(i => i.Id == pid, ct)) throw ValidationAppException.For("parentId", "Ingredientul părinte nu există.");
        }
        Ingredient ing;
        bool basicChanged;
        if (id is int existingId)
        {
            ing = await db.Ingredients.Include(i => i.Synonyms).Include(i => i.Allergens).FirstOrDefaultAsync(i => i.Id == existingId, ct)
                  ?? throw new NotFoundException("Ingredientul nu există.");
            basicChanged = ing.IsBasic != input.IsBasic;
            db.IngredientSynonyms.RemoveRange(ing.Synonyms);
            db.IngredientAllergens.RemoveRange(ing.Allergens);
            ing.Synonyms = []; ing.Allergens = [];
        }
        else
        {
            ing = new Ingredient();
            db.Ingredients.Add(ing);
            basicChanged = false;
        }
        ing.Name = name; ing.NormalizedName = norm; ing.Category = input.Category.Trim(); ing.ParentId = input.ParentId;
        ing.IsBasic = input.IsBasic; ing.IsAnimalOrigin = input.IsAnimalOrigin; ing.ContainsMeat = input.ContainsMeat;
        foreach (var s in input.Synonyms.Select(s => s.Trim().ToLowerInvariant()).Where(s => s.Length > 0).Distinct())
            ing.Synonyms.Add(new IngredientSynonym { Synonym = s, NormalizedSynonym = TextNormalizer.Normalize(s) });
        var validAllergens = await db.Allergens.Where(a => input.AllergenIds.Contains(a.Id)).Select(a => a.Id).ToListAsync(ct);
        foreach (var a in validAllergens) ing.Allergens.Add(new IngredientAllergen { AllergenId = a });
        await db.SaveChangesAsync(ct);
        if (basicChanged) await RecomputeMainCountsAsync(db.RecipeIngredients.Where(ri => ri.IngredientId == ing.Id).Select(ri => ri.RecipeId), ct);
        return await IngredientService.ProjectDto(db.Ingredients.Where(i => i.Id == ing.Id)).FirstAsync(ct);
    }

    public async Task DeleteIngredientAsync(int id, CancellationToken ct)
    {
        var ing = await db.Ingredients.FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Ingredientul nu există.");
        if (await db.RecipeIngredients.AnyAsync(ri => ri.IngredientId == id, ct))
            throw new AppException("Ingredientul este folosit în rețete și nu poate fi șters.");
        if (await db.Ingredients.AnyAsync(i => i.ParentId == id, ct))
            throw new AppException("Ingredientul are variante în ierarhie; mută-le întâi.");
        db.PantryItems.RemoveRange(await db.PantryItems.Where(p => p.IngredientId == id).ToListAsync(ct));
        db.Ingredients.Remove(ing);
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<FreeTextIngredientDto>> FreeTextAsync(CancellationToken ct)
    {
        var rows = await db.RecipeIngredients.Where(ri => ri.IngredientId == null && ri.FreeTextName != null && ri.FreeTextName != "")
            .Select(ri => new { ri.FreeTextName, ri.RecipeId }).ToListAsync(ct);
        return rows.GroupBy(r => r.FreeTextName!.Trim().ToLowerInvariant())
            .Select(g => new FreeTextIngredientDto(g.Key, g.Count(), g.Select(x => x.RecipeId).Distinct().ToArray()))
            .OrderByDescending(x => x.Occurrences).ThenBy(x => x.Name).ToList();
    }

    /// <summary>Asociază un ingredient scris liber cu o intrare din dicționar; rețetele afectate participă de acum la potrivire.</summary>
    public async Task<int> MapFreeTextAsync(MapFreeTextInput input, CancellationToken ct)
    {
        var ing = await db.Ingredients.Include(i => i.Synonyms).FirstOrDefaultAsync(i => i.Id == input.IngredientId, ct)
                  ?? throw new NotFoundException("Ingredientul nu există.");
        var key = input.FreeTextName.Trim().ToLowerInvariant();
        var rows = await db.RecipeIngredients.Where(ri => ri.IngredientId == null && ri.FreeTextName != null).ToListAsync(ct);
        rows = rows.Where(r => r.FreeTextName!.Trim().ToLowerInvariant() == key).ToList();
        if (rows.Count == 0) throw new NotFoundException("Nu există rețete cu acest ingredient scris liber.");
        foreach (var r in rows)
        {
            // dacă rețeta are deja ingredientul din dicționar, rândul liber devine redundant
            if (await db.RecipeIngredients.AnyAsync(x => x.RecipeId == r.RecipeId && x.IngredientId == ing.Id, ct)) db.RecipeIngredients.Remove(r);
            else { r.IngredientId = ing.Id; r.FreeTextName = null; }
        }
        var norm = TextNormalizer.Normalize(key);
        if (norm != ing.NormalizedName && ing.Synonyms.All(s => s.NormalizedSynonym != norm))
            ing.Synonyms.Add(new IngredientSynonym { Synonym = key, NormalizedSynonym = norm });
        await db.SaveChangesAsync(ct);
        await RecomputeMainCountsAsync(rows.Select(r => r.RecipeId).Distinct().AsQueryable(), ct);
        return rows.Count;
    }

    public async Task RecomputeMainCountsAsync(IQueryable<int> recipeIdsQuery, CancellationToken ct)
    {
        var ids = recipeIdsQuery is IAsyncEnumerable<int> ? await recipeIdsQuery.Distinct().ToListAsync(ct) : recipeIdsQuery.Distinct().ToList();
        var basic = (await db.Ingredients.Where(i => i.IsBasic).Select(i => i.Id).ToListAsync(ct)).ToHashSet();
        var recipes = await db.Recipes.Include(r => r.Ingredients).Where(r => ids.Contains(r.Id)).ToListAsync(ct);
        foreach (var r in recipes) r.MainIngredientCount = RecipeService.MainCount(r.Ingredients, basic);
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------ Categorii
    public async Task<CategoryDto> SaveCategoryAsync(int? id, CategoryInput input, CancellationToken ct)
    {
        var name = input.Name.Trim();
        if (await db.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower() && c.Id != id, ct))
            throw ValidationAppException.For("name", "Există deja o categorie cu acest nume.");
        Category c;
        if (id is int cid) c = await db.Categories.FirstOrDefaultAsync(x => x.Id == cid, ct) ?? throw new NotFoundException("Categoria nu există.");
        else
        {
            c = new Category { SortOrder = (await db.Categories.MaxAsync(x => (int?)x.SortOrder, ct) ?? 0) + 1 };
            db.Categories.Add(c);
        }
        c.Name = name;
        await db.SaveChangesAsync(ct);
        return new CategoryDto(c.Id, c.Name);
    }

    public async Task DeleteCategoryAsync(int id, CancellationToken ct)
    {
        var c = await db.Categories.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Categoria nu există.");
        if (await db.Recipes.AnyAsync(r => r.CategoryId == id, ct)) throw new AppException("Categoria conține rețete și nu poate fi ștearsă.");
        db.Categories.Remove(c);
        await db.SaveChangesAsync(ct);
    }
}

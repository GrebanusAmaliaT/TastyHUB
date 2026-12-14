using Microsoft.EntityFrameworkCore;
using TastyHub.Application.Common;
using TastyHub.Application.Dtos;
using TastyHub.Domain.Common;
using TastyHub.Domain.Entities;
using TastyHub.Domain.Events;
using TastyHub.Domain.Rules;

namespace TastyHub.Application.Services;

public class RecipeService(
    IAppDbContext db, IClock clock, ICurrentUser current, CardMapper mapper, IngredientGraph graph,
    IDomainEventDispatcher events, IImageStorage images, RewardLog rewards)
{
    public const long MaxPhotoBytes = 5 * 1024 * 1024;

    private int Me => current.UserId ?? throw new UnauthorizedAppException();
    private bool IsAdmin => current.IsInRole(Roles.Admin);

    // ------------------------------------------------------------ Detalii
    public async Task<RecipeDetailDto> GetAsync(int id, CancellationToken ct)
    {
        var r = await db.Recipes.AsNoTracking()
            .Include(x => x.Author).Include(x => x.Category)
            .Include(x => x.Ingredients).ThenInclude(i => i.Ingredient).ThenInclude(i => i!.Allergens).ThenInclude(a => a.Allergen)
            .Include(x => x.Steps)
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Rețeta nu există.");
        var me = current.UserId;
        var isOwner = me == r.AuthorId;
        if (r.Status == RecipeStatus.Deleted || (r.Status == RecipeStatus.Hidden && !isOwner && !IsAdmin))
            throw new NotFoundException("Rețeta nu există sau a fost ascunsă.");

        var main = r.Ingredients.Where(i => !i.IsOptional && i.Ingredient is not null).Select(i => i.Ingredient!).ToList();
        var allergens = r.Ingredients.Where(i => i.Ingredient is not null).SelectMany(i => i.Ingredient!.Allergens)
            .Select(a => a.Allergen!.Name).Distinct().OrderBy(n => n).ToArray();

        var hasCooked = false; ReviewDto? myReview = null; int[] myCollections = [];
        if (me is int uid)
        {
            hasCooked = await db.CookedEntries.AnyAsync(c => c.UserId == uid && c.RecipeId == id, ct);
            myReview = (await ReviewQuery(db.Reviews.Where(rv => rv.UserId == uid && rv.RecipeId == id && rv.Status != ReviewStatus.Deleted), ct)).FirstOrDefault();
            myCollections = await db.CollectionRecipes.Where(cr => cr.RecipeId == id && db.Collections.Any(c => c.Id == cr.CollectionId && c.UserId == uid))
                .Select(cr => cr.CollectionId).ToArrayAsync(ct);
        }

        return new RecipeDetailDto(
            r.Id, r.Slug, r.Title, r.Description, mapper.Photo(r.PhotoKey), r.CategoryId, r.Category!.Name,
            r.PrepMinutes, r.Difficulty, r.CostLevel, r.Servings, r.CookedCount, Math.Round(r.AvgRating, 1), r.RatingCount,
            r.Status.ToString(), r.CreatedAt, mapper.User(r.Author!),
            r.Ingredients.OrderBy(i => i.Position).Select(i => new RecipeIngredientDto(i.Id, i.IngredientId,
                i.Ingredient?.Name ?? i.FreeTextName ?? "", i.Quantity, i.Unit, i.IsOptional, i.Ingredient?.IsBasic ?? false, i.IngredientId is null)).ToList(),
            r.Steps.OrderBy(s => s.StepNumber).Select(s => new RecipeStepDto(s.StepNumber, s.Text)).ToList(),
            !main.Any(i => i.ContainsMeat), !main.Any(i => i.IsAnimalOrigin), allergens,
            isOwner || IsAdmin, hasCooked, myReview, myCollections);
    }

    // ------------------------------------------------------------ Publicare / editare
    public async Task<RecipeDetailDto> CreateAsync(RecipeInput input, CancellationToken ct)
    {
        var recipe = await CreateForAsync(Me, input, clock.UtcNow, seedPhase: false, ct);
        return await GetAsync(recipe.Id, ct);
    }

    /// <summary>Publică imediat (fără aprobare) după validarea automată. Folosit și de seed.</summary>
    public async Task<Recipe> CreateForAsync(int authorId, RecipeInput input, DateTime at, bool seedPhase, CancellationToken ct)
    {
        var author = await db.Members.FirstOrDefaultAsync(u => u.Id == authorId, ct) ?? throw new UnauthorizedAppException();
        if (author.IsSuspended) throw new ForbiddenException("Contul tău este suspendat.");
        var recipe = new Recipe { AuthorId = authorId, CreatedAt = at, Status = RecipeStatus.Published };
        await ApplyAsync(recipe, input, at, ct);
        db.Recipes.Add(recipe);
        await db.SaveChangesAsync(ct);
        await events.DispatchAsync(new RetetaPublicata(recipe.Id, authorId, at, seedPhase), ct);
        await db.SaveChangesAsync(ct);
        return recipe;
    }

    public async Task<RecipeDetailDto> UpdateAsync(int id, RecipeInput input, CancellationToken ct)
    {
        var recipe = await db.Recipes.Include(r => r.Ingredients).Include(r => r.Steps).FirstOrDefaultAsync(r => r.Id == id, ct)
                     ?? throw new NotFoundException("Rețeta nu există.");
        if (recipe.Status == RecipeStatus.Deleted) throw new NotFoundException("Rețeta nu există.");
        if (recipe.AuthorId != Me && !IsAdmin) throw new ForbiddenException("Poți edita doar rețetele tale.");
        db.RecipeIngredients.RemoveRange(recipe.Ingredients);
        db.RecipeSteps.RemoveRange(recipe.Steps);
        recipe.Ingredients = []; recipe.Steps = [];
        await ApplyAsync(recipe, input, clock.UtcNow, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task ApplyAsync(Recipe recipe, RecipeInput input, DateTime at, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == input.CategoryId, ct))
            throw ValidationAppException.For("categoryId", "Categoria aleasă nu există.");
        var ids = input.Ingredients.Where(i => i.IngredientId.HasValue).Select(i => i.IngredientId!.Value).Distinct().ToList();
        var known = await db.Ingredients.Where(i => ids.Contains(i.Id)).Select(i => new { i.Id, i.IsBasic }).ToListAsync(ct);
        if (known.Count != ids.Count) throw ValidationAppException.For("ingredients", "Unul dintre ingrediente nu mai există în dicționar.");
        var basic = known.Where(k => k.IsBasic).Select(k => k.Id).ToHashSet();

        recipe.Title = input.Title.Trim();
        recipe.Slug = TextNormalizer.Slugify(input.Title);
        recipe.CategoryId = input.CategoryId;
        recipe.PrepMinutes = input.PrepMinutes;
        recipe.Difficulty = input.Difficulty;
        recipe.CostLevel = input.CostLevel;
        recipe.Servings = input.Servings;
        recipe.Description = input.Description?.Trim() ?? "";
        recipe.RightsConfirmed = input.RightsConfirmed;
        recipe.UpdatedAt = at;
        var pos = 0;
        foreach (var i in input.Ingredients)
            recipe.Ingredients.Add(new RecipeIngredient
            {
                IngredientId = i.IngredientId,
                FreeTextName = i.IngredientId.HasValue ? null : i.FreeTextName!.Trim(),
                Quantity = i.Quantity, Unit = i.Unit, IsOptional = i.IsOptional, Position = pos++
            });
        var n = 1;
        foreach (var s in input.Steps.Where(s => !string.IsNullOrWhiteSpace(s)))
            recipe.Steps.Add(new RecipeStep { StepNumber = n++, Text = s.Trim() });
        // Precalculat la salvare (RC4): principalele din dicționar, fără cele de bază; cele scrise liber nu participă.
        recipe.MainIngredientCount = MainCount(recipe.Ingredients, basic);
    }

    public static int MainCount(IEnumerable<RecipeIngredient> ingredients, ISet<int> basic) =>
        ingredients.Where(i => !i.IsOptional && i.IngredientId.HasValue && !basic.Contains(i.IngredientId.Value))
            .Select(i => i.IngredientId).Distinct().Count();

    public async Task DeleteOwnAsync(int id, CancellationToken ct)
    {
        var recipe = await db.Recipes.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Rețeta nu există.");
        if (recipe.AuthorId != Me) throw new ForbiddenException("Poți șterge doar rețetele tale.");
        recipe.Status = RecipeStatus.Deleted;
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------ Fotografie
    /// <summary>O singură fotografie JPEG/PNG de cel mult 5 MB; tipul se verifică după semnătura reală a fișierului.</summary>
    public async Task<string> SetPhotoAsync(int id, Stream content, long length, CancellationToken ct)
    {
        var recipe = await db.Recipes.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Rețeta nu există.");
        if (recipe.AuthorId != Me && !IsAdmin) throw new ForbiddenException("Poți schimba doar fotografia rețetelor tale.");
        if (length <= 0) throw ValidationAppException.For("photo", "Alege o fotografie.");
        if (length > MaxPhotoBytes) throw ValidationAppException.For("photo", "Fotografia poate avea cel mult 5 MB.");
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (buffer.Length > MaxPhotoBytes) throw ValidationAppException.For("photo", "Fotografia poate avea cel mult 5 MB.");
        var ext = DetectImageType(buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, 16)))
                  ?? throw ValidationAppException.For("photo", "Sunt acceptate doar fotografii JPEG sau PNG.");
        buffer.Position = 0;
        var key = await images.SaveAsync(buffer, ext, ct);
        var old = recipe.PhotoKey;
        recipe.PhotoKey = key;
        await db.SaveChangesAsync(ct);
        if (!string.IsNullOrEmpty(old)) await images.DeleteAsync(old, ct);
        return images.UrlFor(key);
    }

    public async Task RemovePhotoAsync(int id, CancellationToken ct)
    {
        var recipe = await db.Recipes.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Rețeta nu există.");
        if (recipe.AuthorId != Me && !IsAdmin) throw new ForbiddenException();
        if (recipe.PhotoKey is null) return;
        var old = recipe.PhotoKey; recipe.PhotoKey = null;
        await db.SaveChangesAsync(ct);
        await images.DeleteAsync(old, ct);
    }

    public static string? DetectImageType(ReadOnlySpan<byte> h)
    {
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return ".jpg";
        if (h.Length >= 8 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47 && h[4] == 0x0D && h[5] == 0x0A && h[6] == 0x1A && h[7] == 0x0A) return ".png";
        return null;
    }

    // ------------------------------------------------------------ „Am gătit-o”
    public async Task<CookResultDto> MarkCookedAsync(int recipeId, CookInput input, CancellationToken ct) =>
        await MarkCookedForAsync(Me, recipeId, input.FromPantry, clock.UtcNow, ct);

    /// <summary>Diagrama 8.4: verifică (nu e rețeta proprie, nu a fost marcată deja), salvează și publică RetetaGatita.</summary>
    public async Task<CookResultDto> MarkCookedForAsync(int userId, int recipeId, bool fromPantry, DateTime at, CancellationToken ct)
    {
        var recipe = await db.Recipes.FirstOrDefaultAsync(r => r.Id == recipeId && r.Status == RecipeStatus.Published, ct)
                     ?? throw new NotFoundException("Rețeta nu există.");
        if (recipe.AuthorId == userId) throw new AppException("Nu poți marca „Am gătit-o” la propria rețetă.");
        if (await db.CookedEntries.AnyAsync(c => c.UserId == userId && c.RecipeId == recipeId, ct))
            throw new ConflictException("Ai marcat deja această rețetă ca „Am gătit-o”.");

        // Scorul de potrivire îl calculează serverul din cămara salvată (RC7).
        var pantry = await db.PantryItems.Where(p => p.UserId == userId).Select(p => p.IngredientId).ToListAsync(ct);
        double? score = null;
        if (pantry.Count > 0) score = (await graph.ScoreRecipeAsync(recipeId, pantry, ct)).Score;
        var usedPantry = fromPantry && pantry.Count > 0;

        await using var tx = await db.BeginTransactionAsync(ct);
        var entry = new CookedEntry { UserId = userId, RecipeId = recipeId, FromPantry = usedPantry, MatchScore = score, CreatedAt = at };
        db.CookedEntries.Add(entry);
        recipe.CookedCount++;
        await db.SaveChangesAsync(ct);
        await events.DispatchAsync(new RetetaGatita(entry.Id, userId, recipeId, recipe.AuthorId, usedPantry, score, at), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var antiWaste = PointRules.IsAntiWaste(usedPantry, score);
        var pts = rewards.PointsFor(userId);
        var msg = antiWaste
            ? "Bravo! Ai gătit din cămară și ai evitat risipa."
            : "Mulțumim! Autorul a aflat că rețeta lui funcționează.";
        // Punctele nu intră în mesaj: clientul le afișează separat și le ascunde în Modul simplu (3.4).
        return new CookResultDto(pts, antiWaste, Matching.Percent(score ?? 0), rewards.BadgesFor(userId), rewards.LevelUpFor(userId), msg);
    }

    // ------------------------------------------------------------ Evaluări
    private async Task<List<ReviewDto>> ReviewQuery(IQueryable<Review> q, CancellationToken ct)
    {
        var me = current.UserId;
        var rows = await q.OrderByDescending(r => r.CreatedAt).Select(r => new
        {
            r.Id, r.Stars, r.Comment, r.CreatedAt, r.User, Cooked = db.CookedEntries.Any(c => c.UserId == r.UserId && c.RecipeId == r.RecipeId)
        }).ToListAsync(ct);
        return rows.Select(r => new ReviewDto(r.Id, r.Stars, r.Comment, r.CreatedAt, mapper.User(r.User!), r.Cooked, r.User!.Id == me)).ToList();
    }

    public async Task<List<ReviewDto>> ReviewsAsync(int recipeId, CancellationToken ct) =>
        await ReviewQuery(db.Reviews.Where(r => r.RecipeId == recipeId && r.Status == ReviewStatus.Visible), ct);

    public Task<ReviewDto> UpsertReviewAsync(int recipeId, ReviewInput input, CancellationToken ct) =>
        UpsertReviewForAsync(Me, recipeId, input, clock.UtcNow, ct);

    public async Task<ReviewDto> UpsertReviewForAsync(int userId, int recipeId, ReviewInput input, DateTime at, CancellationToken ct)
    {
        var recipe = await db.Recipes.FirstOrDefaultAsync(r => r.Id == recipeId && r.Status == RecipeStatus.Published, ct)
                     ?? throw new NotFoundException("Rețeta nu există.");
        if (recipe.AuthorId == userId) throw new AppException("Nu îți poți evalua propria rețetă.");
        var comment = string.IsNullOrWhiteSpace(input.Comment) ? null : input.Comment.Trim();
        await using var tx = await db.BeginTransactionAsync(ct);
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.UserId == userId && r.RecipeId == recipeId, ct);
        if (review is null)
        {
            review = new Review { UserId = userId, RecipeId = recipeId, CreatedAt = at };
            db.Reviews.Add(review);
        }
        else if (review.Status == ReviewStatus.Deleted) throw new ForbiddenException("Evaluarea ta a fost ștearsă de administrator.");
        review.Stars = input.Stars;
        review.Comment = comment;
        await db.SaveChangesAsync(ct);
        await RefreshRatingAsync(recipe, ct);
        await events.DispatchAsync(new EvaluareAdaugata(review.Id, userId, recipeId, recipe.AuthorId, review.Stars, comment, at), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (await ReviewQuery(db.Reviews.Where(r => r.Id == review.Id), ct)).First();
    }

    public async Task RefreshRatingAsync(Recipe recipe, CancellationToken ct)
    {
        var stats = await db.Reviews.Where(r => r.RecipeId == recipe.Id && r.Status == ReviewStatus.Visible)
            .GroupBy(r => 1).Select(g => new { Avg = g.Average(r => (double)r.Stars), Count = g.Count() }).FirstOrDefaultAsync(ct);
        recipe.AvgRating = stats?.Avg ?? 0;
        recipe.RatingCount = stats?.Count ?? 0;
    }
}

namespace TastyHub.Domain.Entities;

public class Recipe
{
    public int Id { get; set; }
    public int AuthorId { get; set; }
    public User? Author { get; set; }
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
    public string Title { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Description { get; set; } = "";
    public int PrepMinutes { get; set; }
    /// <summary>1 = ușor, 2 = mediu, 3 = dificil.</summary>
    public int Difficulty { get; set; }
    public int Servings { get; set; }
    /// <summary>1 = ieftin, 2 = mediu, 3 = scump.</summary>
    public int CostLevel { get; set; }
    public string? PhotoKey { get; set; }
    public RecipeStatus Status { get; set; } = RecipeStatus.Published;
    /// <summary>Numărul ingredientelor principale din dicționar, fără cele de bază (precalculat la salvare).</summary>
    public int MainIngredientCount { get; set; }
    public int CookedCount { get; set; }
    public double AvgRating { get; set; }
    public int RatingCount { get; set; }
    public bool RightsConfirmed { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<RecipeIngredient> Ingredients { get; set; } = [];
    public List<RecipeStep> Steps { get; set; } = [];

    public bool HasPhoto => !string.IsNullOrEmpty(PhotoKey);
}

public class RecipeIngredient
{
    public int Id { get; set; }
    public int RecipeId { get; set; }
    /// <summary>Nul pentru ingredientele scrise liber (nu participă la potrivire).</summary>
    public int? IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }
    public string? FreeTextName { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "";
    public bool IsOptional { get; set; }
    public int Position { get; set; }
}

public class RecipeStep
{
    public int Id { get; set; }
    public int RecipeId { get; set; }
    public int StepNumber { get; set; }
    public string Text { get; set; } = "";
}

public class PantryItem
{
    public int UserId { get; set; }
    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }
}

namespace TastyHub.Domain.Entities;

public class Ingredient
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Numele fără diacritice, cu litere mici (index trigram).</summary>
    public string NormalizedName { get; set; } = "";
    public int? ParentId { get; set; }
    public Ingredient? Parent { get; set; }
    public string Category { get; set; } = "";
    public bool IsBasic { get; set; }
    public bool IsAnimalOrigin { get; set; }
    public bool ContainsMeat { get; set; }
    public List<IngredientSynonym> Synonyms { get; set; } = [];
    public List<IngredientAllergen> Allergens { get; set; } = [];
}

public class IngredientSynonym
{
    public int Id { get; set; }
    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }
    public string Synonym { get; set; } = "";
    public string NormalizedSynonym { get; set; } = "";
}

public class Allergen
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}

public class IngredientAllergen
{
    public int IngredientId { get; set; }
    public int AllergenId { get; set; }
    public Allergen? Allergen { get; set; }
}

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
}

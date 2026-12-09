namespace TastyHub.Domain.Entities;

/// <summary>
/// Profilul de domeniu al utilizatorului. Este mapat pe aceeași tabelă <c>users</c> ca și contul ASP.NET Core Identity
/// (table splitting), astfel încât Domain nu depinde de Identity.
/// </summary>
public class User
{
    public int Id { get; set; }
    public string DisplayName { get; set; } = "";
    public int TotalPoints { get; set; }
    public int Level { get; set; }
    public bool SimpleMode { get; set; }
    public string? SocialLink { get; set; }
    public DateTime? GdprConsentAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public bool IsSuspended { get; set; }
    /// <summary>Copie denormalizată a rolului Influencer, pentru eticheta de lângă nume.</summary>
    public bool IsInfluencer { get; set; }
    public DateTime CreatedAt { get; set; }

    public const string DeletedDisplayName = "Utilizator șters";
}

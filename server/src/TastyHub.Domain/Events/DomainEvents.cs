namespace TastyHub.Domain.Events;

/// <summary>Eveniment de domeniu publicat în același proces (fără coadă de mesaje).</summary>
public interface IDomainEvent { DateTime OccurredAt { get; } }

/// <summary>Un utilizator a marcat „Am gătit-o”.</summary>
public record RetetaGatita(int CookedEntryId, int UserId, int RecipeId, int AuthorId, bool FromPantry, double? MatchScore, DateTime OccurredAt) : IDomainEvent;

/// <summary>O evaluare nouă a fost adăugată.</summary>
public record EvaluareAdaugata(int ReviewId, int UserId, int RecipeId, int AuthorId, int Stars, string? Comment, DateTime OccurredAt) : IDomainEvent;

/// <summary>O rețetă a fost înscrisă eligibil într-o provocare.</summary>
public record InscriereProvocare(int EntryId, int ChallengeId, int UserId, int RecipeId, DateTime OccurredAt) : IDomainEvent;

/// <summary>Influencerul a confirmat podiumul; provocarea este încheiată.</summary>
public record ProvocareIncheiata(int ChallengeId, IReadOnlyList<(int EntryId, int UserId, int RecipeId, int Place)> Podium, DateTime OccurredAt) : IDomainEvent;

/// <summary>O rețetă a fost publicată (folosit pentru insigna „Bucătar fondator”).</summary>
public record RetetaPublicata(int RecipeId, int AuthorId, DateTime OccurredAt, bool SeedPhase = false) : IDomainEvent;

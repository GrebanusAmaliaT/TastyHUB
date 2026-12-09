namespace TastyHub.Domain.Entities;

public class CookedEntry
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public int RecipeId { get; set; }
    public Recipe? Recipe { get; set; }
    public bool FromPantry { get; set; }
    /// <summary>Scorul de potrivire (0..1) calculat de server din cămara salvată în momentul marcajului.</summary>
    public double? MatchScore { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Review
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public int RecipeId { get; set; }
    public Recipe? Recipe { get; set; }
    public int Stars { get; set; }
    public string? Comment { get; set; }
    public ReviewStatus Status { get; set; } = ReviewStatus.Visible;
    public DateTime CreatedAt { get; set; }
}

public class Collection
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public bool IsPublic { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<CollectionRecipe> Recipes { get; set; } = [];
}

public class CollectionRecipe
{
    public int CollectionId { get; set; }
    public int RecipeId { get; set; }
    public Recipe? Recipe { get; set; }
    public DateTime AddedAt { get; set; }
}

public class Challenge
{
    public int Id { get; set; }
    public int InfluencerId { get; set; }
    public User? Influencer { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public ChallengeRuleType RuleType { get; set; }
    /// <summary>Valoarea regulii: n (ingrediente), t (minute), id-ul categoriei; gol pentru „de post” / „doar rețete noi”.</summary>
    public string? RuleValue { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public ChallengeStatus Status { get; set; } = ChallengeStatus.Published;
    public DateTime? ClosedAt { get; set; }
    public int? WinnerRecipeId { get; set; }
    public Recipe? WinnerRecipe { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<ChallengeEntry> Entries { get; set; } = [];

    public ChallengePhase PhaseAt(DateTime nowUtc) => Status switch
    {
        ChallengeStatus.Draft => ChallengePhase.Draft,
        ChallengeStatus.Cancelled => ChallengePhase.Cancelled,
        ChallengeStatus.Closed => ChallengePhase.Closed,
        _ when nowUtc < StartsAt => ChallengePhase.Scheduled,
        _ when nowUtc < EndsAt => ChallengePhase.Active,
        _ => ChallengePhase.Judging
    };
}

public class ChallengeEntry
{
    public int Id { get; set; }
    public int ChallengeId { get; set; }
    public Challenge? Challenge { get; set; }
    public int RecipeId { get; set; }
    public Recipe? Recipe { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    /// <summary>Numărul de „Am gătit-o” primite de la alți utilizatori în perioada provocării.</summary>
    public int CookedInChallenge { get; set; }
    public bool IsFinalist { get; set; }
    public int? Place { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PointTransaction
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int Amount { get; set; }
    public PointReason Reason { get; set; }
    public int? RecipeId { get; set; }
    public int? ChallengeId { get; set; }
    /// <summary>Utilizatorul care a generat punctele (pentru limita de 3 / săptămână).</summary>
    public int? SourceUserId { get; set; }
    public string Description { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class Badge
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int? Threshold { get; set; }
}

public class UserBadge
{
    public int UserId { get; set; }
    public int BadgeId { get; set; }
    public Badge? Badge { get; set; }
    public DateTime AwardedAt { get; set; }
    /// <summary>Detaliu (ex. numele provocării câștigate).</summary>
    public string? Note { get; set; }
}

public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Type { get; set; } = NotificationTypes.System;
    public string Message { get; set; } = "";
    public string? Link { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Report
{
    public int Id { get; set; }
    public int ReporterId { get; set; }
    public User? Reporter { get; set; }
    public ReportTargetType TargetType { get; set; }
    public int TargetId { get; set; }
    public string Reason { get; set; } = "";
    public ReportStatus Status { get; set; } = ReportStatus.Pending;
    public int? ResolvedById { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class InfluencerApplication
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public string SocialLinks { get; set; } = "";
    public int? Followers { get; set; }
    public string Motivation { get; set; } = "";
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Pending;
    public int? DecidedById { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

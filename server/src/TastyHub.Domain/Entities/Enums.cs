namespace TastyHub.Domain.Entities;

public enum RecipeStatus { Published = 0, Hidden = 1, Deleted = 2 }
public enum ReviewStatus { Visible = 0, Hidden = 1, Deleted = 2 }

/// <summary>Starea memorată a provocării. Programată / Activă / Jurizare se deduc din date (vezi ChallengePhase).</summary>
public enum ChallengeStatus { Draft = 0, Published = 1, Closed = 2, Cancelled = 3 }

/// <summary>Starea afișată (diagrama de stări din proiectare, Figura 10).</summary>
public enum ChallengePhase { Draft, Scheduled, Active, Judging, Closed, Cancelled }

public enum ChallengeRuleType { MaxMainIngredients = 0, MaxMinutes = 1, Category = 2, Fasting = 3, NewRecipesOnly = 4 }

public enum PointReason
{
    CookedByOther = 0,      // altcineva a gătit rețeta ta (+10 / +15 cu fotografie)
    FirstCookBonus = 1,     // primul „Am gătit-o” al rețetei (+20)
    Cooked = 2,             // ai gătit rețeta altcuiva (+5)
    AntiWaste = 3,          // ... găsită din cămară cu scor ≥ 70% (+5)
    Review = 4,             // evaluare cu comentariu ≥ 30 caractere la o rețetă gătită (+2)
    ChallengeEntry = 5,     // înscriere eligibilă (+15)
    ChallengePodium = 6     // locul 1/2/3 (+150/+100/+60)
}

public enum ReportTargetType { Recipe = 0, Review = 1 }
public enum ReportStatus { Pending = 0, Upheld = 1, Rejected = 2 }
public enum ApplicationStatus { Pending = 0, Approved = 1, Rejected = 2 }

public static class NotificationTypes
{
    public const string RecipeCooked = "reteta_gatita";
    public const string NewReview = "evaluare_noua";
    public const string Badge = "insigna";
    public const string Level = "nivel";
    public const string Challenge = "provocare";
    public const string RecipeRemoved = "reteta_stearsa";
    public const string Influencer = "influencer";
    public const string ThemeProposal = "propunere_tema";
    public const string System = "sistem";

    /// <summary>Tipuri ascunse în Modul simplu (componente de gamificare).</summary>
    public static readonly string[] Gamification = [Badge, Level, Challenge];
}

public static class BadgeCodes
{
    public const string Founder = "BUCATAR_FONDATOR";
    public const string FirstValidated = "PRIMA_RETETA_VALIDATA";
    public const string AntiWasteBronze = "ANTIRISIPA_BRONZ";
    public const string AntiWasteSilver = "ANTIRISIPA_ARGINT";
    public const string AntiWasteGold = "ANTIRISIPA_AUR";
    public const string ChallengeWinner = "CASTIGATOR_PROVOCARE";
}

public static class Roles
{
    public const string Cook = "Bucatar";
    public const string Influencer = "Influencer";
    public const string Admin = "Admin";
}

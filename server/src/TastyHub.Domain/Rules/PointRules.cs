namespace TastyHub.Domain.Rules;

/// <summary>Regulile de punctare din raportul de proiectare (3.7.a). Calculate exclusiv pe server.</summary>
public static class PointRules
{
    public const int CookedByOther = 10;
    public const int CookedByOtherWithPhoto = 15;
    public const int FirstCookBonus = 20;
    public const int Cooked = 5;
    public const int AntiWaste = 5;
    public const int Review = 2;
    public const int ReviewMinCommentLength = 30;
    public const int ChallengeEntry = 15;
    public const int WeeklyLimitPerCook = 3;
    public static readonly TimeSpan WeeklyWindow = TimeSpan.FromDays(7);
    public const double AntiWasteMinScore = 0.70;
    public static readonly int[] Podium = [150, 100, 60];

    /// <summary>Punctele autorului pentru un „Am gătit-o” de la altcineva.</summary>
    public static int AuthorPointsForCook(bool recipeHasPhoto) => recipeHasPhoto ? CookedByOtherWithPhoto : CookedByOther;

    /// <summary>Același utilizator aduce aceluiași autor puncte de cel mult 3 ori pe săptămână.</summary>
    public static bool AuthorWithinWeeklyLimit(int pointsFromSameCookInLastWeek) => pointsFromSameCookInLastWeek < WeeklyLimitPerCook;

    public static bool IsAntiWaste(bool fromPantry, double? matchScore) =>
        fromPantry && matchScore.HasValue && matchScore.Value >= AntiWasteMinScore - 1e-9;

    public static bool ReviewEarnsPoints(string? comment, bool hasCooked) =>
        hasCooked && (comment?.Trim().Length ?? 0) >= ReviewMinCommentLength;

    public static int PodiumPoints(int place) =>
        place is >= 1 and <= 3 ? Podium[place - 1] : throw new ArgumentOutOfRangeException(nameof(place));
}

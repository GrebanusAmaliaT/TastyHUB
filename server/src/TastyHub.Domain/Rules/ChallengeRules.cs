using TastyHub.Domain.Entities;

namespace TastyHub.Domain.Rules;

/// <summary>Datele structurate ale unei rețete necesare verificării automate a eligibilității.</summary>
public record RecipeFacts(int RecipeId, int AuthorId, RecipeStatus Status, int PrepMinutes, int MainIngredientCount,
    int CategoryId, bool IsFasting, DateTime CreatedAt);

public record EligibilityResult(bool Eligible, string? Reason)
{
    public static readonly EligibilityResult Ok = new(true, null);
    public static EligibilityResult No(string reason) => new(false, reason);
}

public static class ChallengeRules
{
    public const int FinalistCount = 10;
    public static readonly TimeSpan DefaultDuration = TimeSpan.FromDays(7);

    public static string Describe(ChallengeRuleType type, string? value, string? categoryName = null) => type switch
    {
        ChallengeRuleType.MaxMainIngredients => $"Cel mult {value} ingrediente principale",
        ChallengeRuleType.MaxMinutes => $"Timp de preparare de cel mult {value} de minute",
        ChallengeRuleType.Category => $"Doar rețete din categoria „{categoryName ?? value}”",
        ChallengeRuleType.Fasting => "Doar rețete de post",
        ChallengeRuleType.NewRecipesOnly => "Doar rețete publicate după începutul provocării",
        _ => ""
    };

    /// <summary>Verifică automat dacă o rețetă poate fi înscrisă (proiectarea 3.7.d, pasul 2).</summary>
    public static EligibilityResult CheckEligibility(Challenge challenge, RecipeFacts recipe, int userId, DateTime nowUtc,
        bool userAlreadyEntered)
    {
        if (challenge.PhaseAt(nowUtc) != ChallengePhase.Active)
            return EligibilityResult.No("Înscrierile sunt deschise doar cât timp provocarea este activă.");
        if (recipe.AuthorId != userId)
            return EligibilityResult.No("Poți înscrie doar o rețetă proprie.");
        if (recipe.Status != RecipeStatus.Published)
            return EligibilityResult.No("Rețeta trebuie să fie publicată.");
        if (userAlreadyEntered)
            return EligibilityResult.No("Ai înscris deja o rețetă în această provocare (este permisă o singură rețetă).");
        if (challenge.InfluencerId == userId)
            return EligibilityResult.No("Organizatorul nu se poate înscrie în propria provocare.");

        switch (challenge.RuleType)
        {
            case ChallengeRuleType.MaxMinutes:
                var t = int.Parse(challenge.RuleValue ?? "0");
                if (recipe.PrepMinutes > t)
                    return EligibilityResult.No($"Rețeta are {recipe.PrepMinutes} de minute, iar regula provocării cere cel mult {t} de minute.");
                break;
            case ChallengeRuleType.MaxMainIngredients:
                var n = int.Parse(challenge.RuleValue ?? "0");
                if (recipe.MainIngredientCount > n)
                    return EligibilityResult.No($"Rețeta are {recipe.MainIngredientCount} ingrediente principale, iar regula cere cel mult {n}.");
                break;
            case ChallengeRuleType.Category:
                if (recipe.CategoryId.ToString() != challenge.RuleValue)
                    return EligibilityResult.No("Rețeta nu face parte din categoria cerută de provocare.");
                break;
            case ChallengeRuleType.Fasting:
                if (!recipe.IsFasting)
                    return EligibilityResult.No("Rețeta conține ingrediente de origine animală, iar provocarea cere rețete de post.");
                break;
            case ChallengeRuleType.NewRecipesOnly:
                if (recipe.CreatedAt < challenge.StartsAt)
                    return EligibilityResult.No("Provocarea acceptă doar rețete publicate după începutul ei.");
                break;
        }
        return EligibilityResult.Ok;
    }

    /// <summary>Clasament: după „Am gătit-o” în perioada provocării, la egalitate după nota medie.</summary>
    public static IEnumerable<ChallengeEntry> Rank(IEnumerable<ChallengeEntry> entries) =>
        entries.OrderByDescending(e => e.CookedInChallenge)
               .ThenByDescending(e => e.Recipe?.AvgRating ?? 0)
               .ThenBy(e => e.CreatedAt);

    public static bool IsInChallengeWindow(Challenge c, DateTime atUtc) => atUtc >= c.StartsAt && atUtc < c.EndsAt;

    /// <summary>
    /// Validează podiumul ales de Influencer: 1–3 finaliste distincte. O provocare fără nicio rețetă înscrisă se închide
    /// cu podium gol (altfel ar rămâne la nesfârșit în jurizare).
    /// </summary>
    public static string? ValidatePodium(IReadOnlyList<int> podiumEntryIds, IReadOnlyCollection<int> finalistEntryIds)
    {
        if (finalistEntryIds.Count == 0)
            return podiumEntryIds.Count == 0 ? null : "Provocarea nu are rețete înscrise, deci nici podium.";
        if (podiumEntryIds.Count is < 1 or > 3) return "Alege între 1 și 3 rețete pentru podium.";
        if (podiumEntryIds.Distinct().Count() != podiumEntryIds.Count) return "O rețetă nu poate ocupa două locuri.";
        if (podiumEntryIds.Any(id => !finalistEntryIds.Contains(id))) return "Podiumul se alege doar dintre finaliste.";
        return null;
    }
}

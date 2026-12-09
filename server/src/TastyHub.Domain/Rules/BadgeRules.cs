using TastyHub.Domain.Entities;

namespace TastyHub.Domain.Rules;

public record BadgeDefinition(string Code, string Name, string Description, int? Threshold);

public static class BadgeRules
{
    public static readonly BadgeDefinition[] All =
    [
        new(BadgeCodes.Founder, "Bucătar fondator", "Rețetă publicată în faza de populare sau în primele 30 de zile după lansare", null),
        new(BadgeCodes.FirstValidated, "Prima rețetă validată", "Prima ta rețetă gătită de alt utilizator", 1),
        new(BadgeCodes.AntiWasteBronze, "Anti-risipă bronz", "5 rețete gătite din cămară, cu potrivire de cel puțin 70%", 5),
        new(BadgeCodes.AntiWasteSilver, "Anti-risipă argint", "20 de rețete gătite din cămară, cu potrivire de cel puțin 70%", 20),
        new(BadgeCodes.AntiWasteGold, "Anti-risipă aur", "50 de rețete gătite din cămară, cu potrivire de cel puțin 70%", 50),
        new(BadgeCodes.ChallengeWinner, "Câștigător de provocare", "Locul 1, 2 sau 3 într-o provocare", null),
    ];

    /// <summary>Insignele anti-risipă câștigate pentru un contor dat.</summary>
    public static IEnumerable<string> AntiWasteBadgesFor(int antiWasteCount)
    {
        if (antiWasteCount >= 5) yield return BadgeCodes.AntiWasteBronze;
        if (antiWasteCount >= 20) yield return BadgeCodes.AntiWasteSilver;
        if (antiWasteCount >= 50) yield return BadgeCodes.AntiWasteGold;
    }

    public static bool IsFounderPeriod(DateTime publishedAtUtc, DateTime launchDateUtc) =>
        publishedAtUtc < launchDateUtc.AddDays(30);
}

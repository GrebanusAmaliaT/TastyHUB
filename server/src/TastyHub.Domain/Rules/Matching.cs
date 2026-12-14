namespace TastyHub.Domain.Rules;

public record MatchResult(double Score, IReadOnlyList<int> Missing, int MainCount);

/// <summary>Algoritmul „Ce pot găti?” din proiectare (3.6), varianta în memorie.
/// Interogarea SQL din Infrastructure implementează aceeași logică agregat pentru căutare.</summary>
public static class Matching
{
    public const int DefaultMaxMissing = 2;
    public const int MaxMissingLimit = 5;
    public const int FallbackCount = 10;
    public const int PageSize = 20;

    /// <summary>Scorul (0..1) ca procent întreg, rotunjit „de la jumătate în sus”, la fel ca Math.round din client.</summary>
    public static int Percent(double score) => (int)Math.Round(score * 100, MidpointRounding.AwayFromZero);

    /// <summary>H' = H ∪ strămoși(H) ∪ B. O variantă satisface ingredientul general, nu invers.</summary>
    public static HashSet<int> ExpandPantry(IEnumerable<int> have, IReadOnlyDictionary<int, int?> parentOf, IEnumerable<int> basic)
    {
        var result = new HashSet<int>(basic);
        foreach (var id in have)
        {
            var cur = (int?)id;
            var guard = 0;
            while (cur.HasValue && guard++ < 32 && result.Add(cur.Value) | true)
            {
                parentOf.TryGetValue(cur.Value, out var p);
                cur = p;
            }
        }
        return result;
    }

    /// <summary>P = principale \ B; L = P \ H'; scor = (|P|−|L|)/|P| (1 dacă |P| = 0).</summary>
    public static MatchResult Score(IEnumerable<int> mainIngredients, ISet<int> expandedPantry, ISet<int> basic)
    {
        var p = mainIngredients.Where(i => !basic.Contains(i)).Distinct().ToList();
        var missing = p.Where(i => !expandedPantry.Contains(i)).ToList();
        var score = p.Count == 0 ? 1.0 : (p.Count - missing.Count) / (double)p.Count;
        return new MatchResult(score, missing, p.Count);
    }

    public static int ClampK(int? k) => Math.Clamp(k ?? DefaultMaxMissing, 0, MaxMissingLimit);
}

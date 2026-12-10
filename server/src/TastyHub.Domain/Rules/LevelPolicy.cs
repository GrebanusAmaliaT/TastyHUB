namespace TastyHub.Domain.Rules;

public record LevelDefinition(int Index, string Name, int Threshold, string Unlocks);

/// <summary>nivel(x) = max { i : total(x) ≥ prag(i) }. Pragurile vin din configurația serverului.</summary>
public class LevelPolicy
{
    public const int Apprentice = 0, Cook = 1, SousChef = 2, Chef = 3, ExecutiveChef = 4;
    /// <summary>Beneficiile nivelurilor (3.7.b): colecții publice de la Bucătar, propuneri de teme de la Sous-chef.</summary>
    public const int PublicCollectionsLevel = Cook, ThemeProposalLevel = SousChef, CommunityChefLevel = ExecutiveChef;

    public static readonly LevelDefinition[] Defaults =
    [
        new(0, "Ucenic", 0, "Toate funcționalitățile de bază"),
        new(1, "Bucătar", 150, "Colecții publice, vizibile și altor utilizatori"),
        new(2, "Sous-chef", 500, "Poți propune unui Influencer o temă de provocare"),
        new(3, "Chef", 1200, "Rama „Chef” la avatar și pe rețete; poți cere statutul de Influencer"),
        new(4, "Chef executiv", 3000, "Apari în pagina „Bucătarii comunității”"),
    ];

    public IReadOnlyList<LevelDefinition> Levels { get; }

    public LevelPolicy(IEnumerable<int>? thresholds = null)
    {
        var t = thresholds?.ToArray();
        if (t is null || t.Length == 0) { Levels = Defaults; return; }
        if (t.Length != Defaults.Length) throw new ArgumentException("Sunt necesare exact 5 praguri de nivel.");
        if (t[0] != 0) throw new ArgumentException("Primul prag trebuie să fie 0.");
        for (var i = 1; i < t.Length; i++)
            if (t[i] <= t[i - 1]) throw new ArgumentException("Pragurile trebuie să fie strict crescătoare.");
        Levels = Defaults.Select((d, i) => d with { Threshold = t[i] }).ToArray();
    }

    public int LevelFor(int totalPoints)
    {
        var level = 0;
        foreach (var l in Levels) if (totalPoints >= l.Threshold) level = l.Index;
        return level;
    }

    public LevelDefinition Get(int index) => Levels[Math.Clamp(index, 0, Levels.Count - 1)];
    public string NameOf(int index) => Get(index).Name;

    /// <summary>Pragul următor sau null dacă nivelul maxim e atins.</summary>
    public int? NextThreshold(int totalPoints)
    {
        var lvl = LevelFor(totalPoints);
        return lvl + 1 < Levels.Count ? Levels[lvl + 1].Threshold : null;
    }

    /// <summary>Progresul (0..1) între pragul curent și cel următor.</summary>
    public double Progress(int totalPoints)
    {
        var lvl = LevelFor(totalPoints);
        var next = NextThreshold(totalPoints);
        if (next is null) return 1;
        var cur = Levels[lvl].Threshold;
        return Math.Clamp((totalPoints - cur) / (double)(next.Value - cur), 0, 1);
    }
}

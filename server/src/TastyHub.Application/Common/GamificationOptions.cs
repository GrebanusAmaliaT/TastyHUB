namespace TastyHub.Application.Common;

public class GamificationOptions
{
    public const string Section = "Gamification";
    /// <summary>Pragurile celor 5 niveluri (Ucenic, Bucătar, Sous-chef, Chef, Chef executiv).</summary>
    public int[] LevelThresholds { get; set; } = []; // gol = pragurile implicite 0/150/500/1200/3000
    /// <summary>Data lansării; rețetele publicate în primele 30 de zile primesc insigna „Bucătar fondator”.</summary>
    public DateTime LaunchDate { get; set; } = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
    /// <summary>Numărul minim de urmăritori declarați pentru cererea de Influencer fără nivelul Chef.</summary>
    public int InfluencerMinFollowers { get; set; } = 1000;
}

public static class Units
{
    public static readonly string[] All = ["g", "kg", "ml", "l", "lingură", "linguriță", "cană", "bucată", "cățel", "legătură", "felie", "praf"];
    public static bool IsValid(string? u) => u is not null && All.Contains(u);
}

public static class Labels
{
    // Etichetele pentru rețete (substantiv feminin: „rețetă ușoară”), trimise clientului prin /api/meta.
    public static string Difficulty(int d) => d switch { 1 => "Ușoară", 2 => "Medie", 3 => "Dificilă", _ => "" };
    public static string Cost(int c) => c switch { 1 => "Ieftină", 2 => "Medie", 3 => "Scumpă", _ => "" };
}

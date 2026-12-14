namespace TastyHub.Domain.Common;

/// <summary>Acordul numeralelor în română: „1 punct”, „5 puncte”, „25 de puncte” (la fel ca plural() din client).</summary>
public static class RomanianText
{
    public static string Count(int n, string one, string many)
    {
        if (n == 1) return $"1 {one}";
        var r = Math.Abs(n) % 100;
        return n == 0 || r is >= 1 and <= 19 ? $"{n} {many}" : $"{n} de {many}";
    }

    /// <summary>„+15 puncte”, „+20 de puncte”.</summary>
    public static string Points(int n) => "+" + Count(n, "punct", "puncte");
}

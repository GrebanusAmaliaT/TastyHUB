using System.Globalization;
using System.Text;

namespace TastyHub.Domain.Common;

public static class TextNormalizer
{
    /// <summary>Litere mici, fără diacritice (inclusiv ș/ş, ț/ţ), spații comprimate.</summary>
    public static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        var s = input.Trim().ToLowerInvariant()
            .Replace('ş', 's').Replace('ș', 's').Replace('ţ', 't').Replace('ț', 't');
        var formD = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        var prevSpace = false;
        foreach (var c in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsWhiteSpace(c)) { if (!prevSpace) sb.Append(' '); prevSpace = true; continue; }
            prevSpace = false; sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public static string Slugify(string? input)
    {
        var n = Normalize(input);
        var sb = new StringBuilder();
        foreach (var c in n)
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9') sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        var slug = sb.ToString().Trim('-');
        if (slug.Length > 80) slug = slug[..80].Trim('-');
        return slug.Length == 0 ? "reteta" : slug;
    }
}

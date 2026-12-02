using System.Globalization;
using System.Text;

namespace Energize.Services;

public static class SearchText
{
    public static string Normalize(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(c));
        }
        return builder.ToString();
    }

    public static bool Contains(string source, string query) =>
        Normalize(source).Contains(Normalize(query), StringComparison.Ordinal);

    public static IReadOnlyList<string> Tokenize(string query) =>
        Normalize(query)
            .Split(new[] { " ", "-", "_", "/", ",", ".", "(", ")", "—" }, StringSplitOptions.RemoveEmptyEntries)
            .Where(token => token.Length >= 3)
            .Distinct()
            .ToArray();

    public static bool ContainsAllTokens(string source, string query)
    {
        var tokens = Tokenize(query);
        if (tokens.Count == 0)
            return false;
        var normalizedSource = Normalize(source);
        return tokens.All(normalizedSource.Contains);
    }

    public static bool MatchesQuery(string source, string query)
    {
        if (Contains(source, query))
            return true;

        var tokens = Normalize(query)
            .Split(new[] { " ", "-", "_", "/", ",", ".", "(", ")", "—" }, StringSplitOptions.RemoveEmptyEntries)
            .Where(token => token.Length >= 3)
            .Distinct()
            .ToArray();
        if (tokens.Length == 0)
            return false;

        var normalizedSource = Normalize(source);
        var matches = tokens.Count(normalizedSource.Contains);
        return matches >= Math.Max(1, (int)Math.Ceiling(tokens.Length * 0.6));
    }
}

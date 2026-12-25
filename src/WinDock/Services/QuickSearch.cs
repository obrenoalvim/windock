using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WinDock.Services;

public static class QuickSearch
{
    public const int Max = 8;
    public const string EnvironmentKind = "Environment", TextKind = "Text";

    static readonly Regex Words = new(@"[^\p{L}\p{N}]+", RegexOptions.Compiled);

    public sealed record Candidate<T>(T Item, string Name, string Key);

    public static bool IsSum(string query) => query.Trim().Any(c => !char.IsDigit(c) && c is not ('.' or ',' or ' '));

    public static string KeyOf(string kind, string name) => kind + "|" + name;

    public static (string Label, string Key) EnvironmentEntry(string name) => (Loc.T("searchEnvironment"), KeyOf(EnvironmentKind, name));

    public static (string Label, string Key) TextEntry(string name) => (Loc.T("searchText"), KeyOf(TextKind, name));

    public static (string Label, string Key) ProgramEntry(CatalogEntry entry) =>
        (Loc.T(entry.Category == Catalog.Programs ? "searchApp" : "cat" + entry.Category), KeyOf(entry.Category, entry.Name));

    public static string Fold(string text)
    {
        var plain = text.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string(plain.ToArray()).ToLowerInvariant().Trim();
    }

    public static int? Score(string name, string foldedQuery)
    {
        if (foldedQuery.Length == 0) return 0;
        var folded = Fold(name);
        var words = Words.Split(folded).Where(w => w.Length > 0).ToArray();
        if (folded.StartsWith(foldedQuery, StringComparison.Ordinal)) return 0;
        if (words.Any(w => w.StartsWith(foldedQuery, StringComparison.Ordinal))) return 1;
        if (string.Concat(words.Select(w => w[0])).StartsWith(foldedQuery, StringComparison.Ordinal)) return 2;
        return folded.Contains(foldedQuery, StringComparison.Ordinal) ? 3 : null;
    }

    public static List<Candidate<T>> Rank<T>(IEnumerable<Candidate<T>> candidates, IReadOnlyDictionary<string, int> uses, string query, int max = Max)
    {
        var folded = Fold(query);
        return candidates
            .Select(c => (Candidate: c, Score: Score(c.Name, folded), Uses: uses.GetValueOrDefault(c.Key)))
            .Where(x => x.Score is not null)
            .OrderBy(x => x.Score)
            .ThenByDescending(x => x.Uses)
            .ThenBy(x => x.Candidate.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(max)
            .Select(x => x.Candidate)
            .ToList();
    }
}

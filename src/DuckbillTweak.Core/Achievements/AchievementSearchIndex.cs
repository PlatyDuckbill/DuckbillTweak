using System.Text;

namespace DuckbillTweak.Core.Achievements;

public sealed record AchievementEntry(uint Id, string Name, string Description, string Title,
    string Reward, string Category, uint Icon, byte Points);

/// <summary>A managed text index; it never reads game state or infers completion.</summary>
public sealed class AchievementSearchIndex
{
    private sealed record Indexed(AchievementEntry Entry, string Name, string Title, string[] Fields);
    private readonly Indexed[] rows;

    public AchievementSearchIndex(IEnumerable<AchievementEntry> entries) => rows = entries.Select(entry =>
        new Indexed(entry, Normalize(entry.Name), Normalize(entry.Title),
            [Normalize(entry.Name), Normalize(entry.Description), Normalize(entry.Title),
                Normalize(entry.Reward), Normalize(entry.Category)]))
        .OrderBy(row => row.Entry.Id).ToArray();

    public int Count => rows.Length;

    public IReadOnlyList<AchievementEntry> Search(string query)
    {
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(Normalize).Where(term => term.Length > 0).Distinct(StringComparer.Ordinal).ToArray();
        if (terms.Length == 0) return [];
        var whole = Normalize(query);
        return rows.Where(row => terms.All(term => row.Fields.Any(field => field.Contains(term, StringComparison.Ordinal))))
            .OrderBy(row => row.Name == whole ? 0 : row.Name.Contains(whole, StringComparison.Ordinal) ? 1
                : row.Title.Contains(whole, StringComparison.Ordinal) ? 2 : 3)
            .ThenBy(row => row.Entry.Id).Select(row => row.Entry).ToArray();
    }

    private static string Normalize(string value) => string.Concat(value.Normalize(NormalizationForm.FormKC)
        .Where(character => !char.IsWhiteSpace(character))).ToUpperInvariant();
}

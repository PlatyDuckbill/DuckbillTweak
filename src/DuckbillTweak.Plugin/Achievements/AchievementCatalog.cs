using DuckbillTweak.Core.Achievements;
using Lumina.Excel.Sheets;

namespace DuckbillTweak.Plugin.Achievements;

/// <summary>KR sheet text only. Both title variants are retained, without player ownership assumptions.</summary>
internal static class AchievementCatalog
{
    public static IReadOnlyList<AchievementEntry> Build(IEnumerable<Achievement> achievements)
    {
        var entries = new List<AchievementEntry>();
        foreach (var row in achievements)
        {
            if (row.RowId == 0 || row.Name.IsEmpty || row.AchievementCategory.RowId == 0) continue;
            var category = row.AchievementCategory.ValueNullable
                ?? throw new InvalidDataException($"Missing achievement category: {row.RowId}");
            var title = row.Title.RowId == 0 ? "" : row.Title.ValueNullable is { } titles
                ? string.Join(" / ", new[] { titles.Masculine.ExtractText(), titles.Feminine.ExtractText() }
                    .Where(text => text.Length > 0).Distinct(StringComparer.Ordinal))
                : throw new InvalidDataException($"Missing achievement title: {row.RowId}");
            var reward = row.Item.RowId == 0 ? "" : row.Item.ValueNullable?.Name.ExtractText()
                ?? throw new InvalidDataException($"Missing achievement reward: {row.RowId}");
            entries.Add(new(row.RowId, row.Name.ExtractText(), row.Description.ExtractText(), title, reward,
                category.Name.ExtractText(), row.Icon, row.Points));
        }
        return entries;
    }
}

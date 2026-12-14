using DuckbillTweak.Core.Social;
using Lumina.Excel.Sheets;

namespace DuckbillTweak.Plugin.Social;

/// <summary>Builds managed location names from sheets once, including broad labels for minigames.</summary>
internal static class DutyLocationCatalog
{
    public static IReadOnlyDictionary<uint, DutyLocationArea> Build(IEnumerable<TerritoryType> territories,
        IEnumerable<ContentFinderCondition> conditions)
    {
        var rows = territories.ToDictionary(row => row.RowId);
        var areas = rows.ToDictionary(pair => pair.Key,
            pair => new DutyLocationArea(pair.Value.PlaceName.ValueNullable?.Name.ExtractText() ?? "", []));
        foreach (var group in conditions.Where(row => row.TerritoryType.RowId != 0 && !row.Name.IsEmpty)
                     .GroupBy(row => row.TerritoryType.RowId))
        {
            if (!rows.TryGetValue(group.Key, out var territory)) continue;
            areas[group.Key] = new(areas[group.Key].Name, Names(territory, group.ToArray()));
        }
        return areas;
    }

    private static IReadOnlyList<string> Names(TerritoryType territory, ContentFinderCondition[] rows)
    {
        var names = rows.Select(row => row.Name.ExtractText()).Where(name => name.Length != 0)
            .Distinct(StringComparer.Ordinal).ToArray();
        if (names.Length <= 1) return names;
        // KR sheet classifications, inspected with GameDataProbe duty-location-data.
        // Summarize only known minigames; other shared territories retain every candidate.
        if (rows.All(row => row.ContentType.RowId == 27))
        {
            var labels = rows.Select(row => row.ContentType.ValueNullable?.Name.ExtractText() ?? "")
                .Distinct(StringComparer.Ordinal).ToArray();
            if (labels is [{ Length: > 0 }]) return labels;
        }
        if (!rows.All(row => row.ContentType.RowId == 19)) return names;
        foreach (var category in new uint[] { 5, 29 })
        {
            if (!rows.All(row => row.ContentUICategory.RowId == category)) continue;
            var labels = rows.Select(row => row.ContentUICategory.ValueNullable?.Name.ExtractText() ?? "")
                .Distinct(StringComparer.Ordinal).ToArray();
            if (labels is [{ Length: > 0 }]) return labels;
        }
        if (territory.TerritoryIntendedUse.RowId == 20)
        {
            var courses = names.Where(name => name.StartsWith("초코보 경주: ", StringComparison.Ordinal)).ToArray();
            if (courses.Length == 1) return courses;
        }
        return names;
    }
}

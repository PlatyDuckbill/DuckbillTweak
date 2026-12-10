namespace DuckbillTweak.Core.Shops;

public sealed record ExchangeDisplayRow(uint Entry, uint RewardIndex, uint RawItemId);
public sealed record ExchangeRowReference(int SourceIndex, int RewardIndex);

/// <summary>Connects expanded native reward rows to exchanges without charging a bundle twice.</summary>
public static class ExchangeRowMap
{
    public static IReadOnlyList<ExchangeRowReference>? Match(IReadOnlyList<ExchangeObservation> page,
        IReadOnlyList<ResolvedExchange?> exchanges, IReadOnlyList<int> compactSources, IReadOnlyList<ExchangeDisplayRow> rows)
    {
        if (page.Count != exchanges.Count || rows.Count == 0 || compactSources.Count == 0 ||
            compactSources.Any(source => source < 0 || source >= page.Count) ||
            compactSources.Distinct().Count() != compactSources.Count) return null;
        var result = new List<ExchangeRowReference>();
        var seen = new HashSet<(int Source, int Reward)>();
        foreach (var row in rows)
        {
            if (row.Entry >= compactSources.Count || row.RewardIndex > 1) return null;
            var source = compactSources[(int)row.Entry];
            var rewards = exchanges[source]?.Rewards;
            if (rewards is not null && (rewards.Count == 0 || rewards[0].RawItemId != page[source].RawItemId)) return null;
            var expected = rewards is null
                ? row.RewardIndex == 0 ? page[source].RawItemId : 0
                : row.RewardIndex < rewards.Count ? rewards[(int)row.RewardIndex].RawItemId : 0;
            if (expected == 0 || expected != row.RawItemId || !seen.Add((source, (int)row.RewardIndex))) return null;
            result.Add(new(source, (int)row.RewardIndex));
        }
        // A partially populated bundle cannot certify its filtering or exchange cost yet.
        foreach (var source in compactSources)
        {
            var count = exchanges[source]?.Rewards?.Count ?? 1;
            if (count is < 1 or > 2 || Enumerable.Range(0, count).Any(reward => !seen.Contains((source, reward)))) return null;
        }
        return result;
    }
}

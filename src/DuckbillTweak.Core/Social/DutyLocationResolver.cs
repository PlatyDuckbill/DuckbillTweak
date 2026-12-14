namespace DuckbillTweak.Core.Social;

public enum DutyLocationKind { Unknown, Received, Estimated, Candidates, OutsideDuty }
public enum DutyLocationBasis { None, ReceivedTerritory, SharedDuty, SimilarDuty }
public sealed record DutyLocationArea(string Name, IReadOnlyList<string> Duties);
public readonly record struct DutyLocationObservation(uint Territory, bool InDuty, bool SharedDuty, bool SimilarDuty,
    uint OwnTerritory, bool OwnInDuty);
public sealed record DutyLocationResult(DutyLocationKind Kind, DutyLocationBasis Basis, string Area, IReadOnlyList<string> Duties);

/// <summary>Uses only received territory or explicit shared-duty evidence; hidden locations stay unknown.</summary>
public static class DutyLocationResolver
{
    public static DutyLocationResult Resolve(DutyLocationObservation observed, IReadOnlyDictionary<uint, DutyLocationArea> areas)
    {
        if (observed.Territory != 0 && areas.TryGetValue(observed.Territory, out var received))
        {
            if (received.Duties.Count != 0)
                return Result(received, DutyLocationBasis.ReceivedTerritory, false);
            // An outside location may be an older public value while the player is in a hidden duty.
            if (!observed.InDuty && !observed.SharedDuty && !observed.SimilarDuty && received.Name.Length != 0)
                return new(DutyLocationKind.OutsideDuty, DutyLocationBasis.ReceivedTerritory, received.Name, []);
        }
        if (observed.SharedDuty && observed.OwnInDuty && observed.OwnTerritory != 0 &&
            areas.TryGetValue(observed.OwnTerritory, out var own) && own.Duties.Count != 0)
            return Result(own, DutyLocationBasis.SharedDuty, true);
        // Similar-duty status identifies a relationship, not a particular dungeon or raid.
        return new(DutyLocationKind.Unknown, observed.SimilarDuty ? DutyLocationBasis.SimilarDuty : DutyLocationBasis.None, "", []);
    }

    private static DutyLocationResult Result(DutyLocationArea area, DutyLocationBasis basis, bool estimated) =>
        new(area.Duties.Count > 1 ? DutyLocationKind.Candidates : estimated ? DutyLocationKind.Estimated : DutyLocationKind.Received,
            basis, area.Name, area.Duties);
}

using Dalamud.Game.Gui.PartyFinder.Types;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace DuckbillTweak.Plugin.Social;

// Owned value copies only. No row references, native spans or member identities reach Draw.
internal sealed record PartyFinderSlotData(byte Job, ulong? Accepting, bool? Occupied);
internal sealed record PartyFinderRoster(PartyFinderSlotData[] Slots, byte Parties, bool Detailed);
internal sealed record PartyFinderSlotView(uint[] Icons, bool? Occupied, bool Uncertain = false, byte Role = 0);
internal sealed record PartyFinderRosterView(PartyFinderSlotView[][] Groups, string Notice, bool PartyGroups = false);

internal sealed class PartyFinderRosterPresenter(IDataManager data)
{
    private sealed record Job(uint Id, byte Role, ulong Flag);
    private Dictionary<uint, Job>? jobs;
    private ulong knownFlags;

    // Called on Framework, never during drawing or the receive callback.
    private void EnsureJobs()
    {
        if (jobs is not null) return;
        var next = new Dictionary<uint, Job>();
        ulong flags = 0;
        foreach (var flag in Enum.GetValues<JobFlags>())
        {
            var bit = (ulong)flag;
            if (bit == 0 || (bit & (bit - 1)) != 0) continue;
            var row = flag.ClassJob(data);
            if (row is not { } job || job.RowId == 0 || job.Name.IsEmpty || job.Role is < 1 or > 4) continue;
            next[job.RowId] = new(job.RowId, job.Role, bit);
            flags |= bit;
        }
        knownFlags = flags;
        jobs = next;
    }

    public PartyFinderRosterView Present(PartyFinderRoster? roster, byte total, byte filled, bool english)
    {
        string Text(string ko, string en) => english ? en : ko;
        if (roster is null || roster.Slots.Length == 0 || total is 0 or > 48 || filled > total)
            return new([], Text("파티 구성 미확인", "Party composition unknown"));
        EnsureJobs();
        // The native layout uses groups of eight. Do not invent group boundaries for other shapes.
        var fullLayout = total <= roster.Slots.Length &&
            (total <= 8 && roster.Parties == 1 || total > 8 && total == roster.Parties * 8 && roster.Parties <= 6);
        var relevant = fullLayout ? roster.Slots.Take(total).ToArray() : roster.Slots;
        var countMatches = fullLayout && relevant.Count(s => roster.Detailed ? s.Occupied == true : s.Job != 0) == filled;
        var coherent = countMatches && relevant.All(s => !roster.Detailed || s.Occupied == (s.Job != 0));
        if (!fullLayout)
        {
            // The public list has only eight job bytes, even for a larger alliance listing.
            var present = relevant.Where(s => roster.Detailed ? s.Occupied == true : s.Job != 0).Select(s => Member(s.Job)).ToArray();
            if (present.Length > filled)
                return new([], Text("파티 구성 미확인", "Party composition unknown"));
            return new(present.Chunk(8).ToArray(), Text("전체 구성·모집 조건 미확인", "Full composition and requirements unknown"));
        }
        var slots = relevant.Select(s =>
        {
            var occupied = roster.Detailed ? s.Occupied : s.Job != 0 ? true : coherent ? false : (bool?)null;
            if (roster.Detailed && s.Occupied != (s.Job != 0)) occupied = null;
            if (occupied == true) return Member(s.Job);
            if (occupied is null || !coherent)
                return new PartyFinderSlotView([], null, true);
            if (s.Accepting is not { } accepting)
                return new PartyFinderSlotView([], false, true);
            var accepted = jobs!.Values.Where(j => (accepting & j.Flag) != 0).ToArray();
            var roles = accepted.Select(j => j.Role == 1 ? 62581u : j.Role == 4 ? 62582u : 62583u).Distinct().ToArray();
            var known = accepting != 0 && (accepting & ~knownFlags) == 0;
            var icons = accepted.Length == 1 ? new[] { 62000 + accepted[0].Id } : roles;
            // Public Accepting is a subset: its installed implementation truncates flags above bit 31.
            // Tint describes the recognized icon(s), not whether the recruitment mask is complete.
            var role = roles.Length == 1 ? accepted[0].Role : (byte)0;
            return new PartyFinderSlotView(icons, false, !known || !roster.Detailed, role);
        }).ToArray();
        var notice = !coherent ? Text("파티 구성 일부 미확인", "Some party slots unknown")
            : !roster.Detailed ? Text("모집 조건 일부 미확인", "Some recruitment requirements unknown")
            : slots.Any(s => s.Uncertain) ? Text("직업·모집 조건 일부 미확인", "Some jobs or requirements unknown") : "";
        return new(slots.Chunk(8).ToArray(), notice, total > 8);

        PartyFinderSlotView Member(byte id) => jobs!.TryGetValue(id, out var job)
            ? new([62000 + job.Id], true, Role: job.Role)
            : new([], true, true);
    }
}

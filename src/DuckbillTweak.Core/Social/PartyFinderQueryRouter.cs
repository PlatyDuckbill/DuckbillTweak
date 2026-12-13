namespace DuckbillTweak.Core.Social;

public enum PartyFinderQueryKind { Listing, Content, Account }
public readonly record struct PartyFinderReplyIdentity(ulong Listing, ulong Content, ulong Account);
public readonly record struct PartyFinderReplyRoute(bool Forward, bool CapturePreview, bool PreviewUnavailable,
    ulong PreviewId, bool Ambiguous = false, bool ObserveNative = false);
public readonly record struct PartyFinderOutstanding(ulong Id, long Sent);

/// <summary>
/// Transport ownership outlives the visible preview. Native requests take precedence.
/// Anonymous failures have no correlation key: the native-first fallback is not proof of ownership.
/// </summary>
public sealed class PartyFinderQueryRouter
{
    public const long PreviewTimeoutMs = 2_000;
    public const long OwnershipLifetimeMs = 120_000;
    private const int Capacity = 64;
    private sealed record NativeRequest(long Token, PartyFinderQueryKind Kind, ulong Key, long Sent, long Generation, bool Observe);
    private readonly List<NativeRequest> native = [];
    private readonly List<PartyFinderOutstanding> previews = [];
    private readonly HashSet<ulong> usable = [];
    private ulong preview;
    private long sequence, generation;
    public bool Pending => preview != 0;
    public bool HasOutstanding => previews.Count != 0;
    public int NativePending => native.Count;
    public ulong PreviewId => preview;

    public bool TryGetExclusiveOutstanding(out PartyFinderOutstanding request)
    {
        request = default;
        if (native.Count != 0 || previews.Count != 1) return false;
        request = previews[0];
        return true;
    }

    public bool Begin(ulong id, long now)
    {
        if (Pending || id == 0 || native.Count != 0 || previews.Count >= Capacity || previews.Any(p => p.Id == id)) return false;
        previews.Add(new(id, now)); usable.Add(id); preview = id;
        return true;
    }

    public long TrackNative(PartyFinderQueryKind kind, ulong key, long now, bool observe = false)
    {
        if (native.Count >= 256) throw new InvalidOperationException("Too many outstanding native Party Finder requests");
        var token = ++sequence;
        native.Add(new(token, kind, kind == PartyFinderQueryKind.Account ? (uint)key : key, now, generation, observe));
        return token;
    }

    public void CancelNative(long token) => native.RemoveAll(request => request.Token == token);

    public ulong Advance(long now)
    {
        var expired = Pending && previews.Any(p => p.Id == preview && now - p.Sent >= PreviewTimeoutMs) ? preview : 0;
        if (expired != 0) preview = 0;
        foreach (var old in previews.Where(p => now - p.Sent >= OwnershipLifetimeMs)) usable.Remove(old.Id);
        previews.RemoveAll(p => now - p.Sent >= OwnershipLifetimeMs);
        native.RemoveAll(p => now - p.Sent >= OwnershipLifetimeMs);
        return expired;
    }

    // Session changes erase display data, not the identity of a response which has already been requested.
    public void RetirePreview() { preview = 0; usable.Clear(); generation++; }

    public PartyFinderReplyRoute Receive(PartyFinderReplyIdentity reply, bool nativeIntent)
    {
        var capture = reply.Listing != 0 && usable.Contains(reply.Listing);
        var id = capture ? reply.Listing : preview;
        if (reply.Listing == 0)
        {
            // Never retain native error payloads or hang the game waiting for a second response.
            if (native.Count > 0 || nativeIntent)
            {
                if (native.Count > 0) native.RemoveAt(0);
                return new(true, false, false, 0, previews.Count > 0);
            }
            if (previews.Count == 0) return new(true, false, false, 0);
            // With multiple retired previews, removing an arbitrary ID would let its late success reach the UI.
            if (previews.Count > 1) return new(false, false, false, 0, true);
            var first = previews[0]; previews.RemoveAt(0);
            usable.Remove(first.Id);
            var unavailable = first.Id == preview;
            if (unavailable) preview = 0;
            return new(false, false, unavailable, first.Id, previews.Count > 0);
        }
        var index = native.FindIndex(request => request.Key == (request.Kind switch
        {
            PartyFinderQueryKind.Listing => reply.Listing,
            PartyFinderQueryKind.Content => reply.Content,
            PartyFinderQueryKind.Account => (uint)reply.Account,
            _ => 0,
        }));
        if (index >= 0)
        {
            var request = native[index];
            native.RemoveAt(index);
            // This response may supply the preview, but our own response is still in flight.
            if (capture) { usable.Remove(reply.Listing); if (preview == reply.Listing) preview = 0; }
            return new(true, capture, false, id, ObserveNative: request.Observe && request.Generation == generation);
        }
        var own = previews.FindIndex(p => p.Id == reply.Listing);
        if (own < 0) return new(true, false, false, 0);
        previews.RemoveAt(own);
        usable.Remove(reply.Listing);
        if (preview == reply.Listing) preview = 0;
        return new(false, capture, false, id);
    }

    public PartyFinderOutstanding[] Snapshot() => previews.ToArray();
    public void Restore(IEnumerable<PartyFinderOutstanding> outstanding, long now)
    {
        foreach (var entry in outstanding)
            if (entry.Id != 0 && entry.Sent <= now && now - entry.Sent < OwnershipLifetimeMs &&
                previews.Count < Capacity && previews.All(p => p.Id != entry.Id)) previews.Add(entry);
    }

    public void CancelPreview(ulong id) { previews.RemoveAll(p => p.Id == id); usable.Remove(id); if (preview == id) preview = 0; }
    public void Clear() { preview = 0; previews.Clear(); usable.Clear(); native.Clear(); }
}

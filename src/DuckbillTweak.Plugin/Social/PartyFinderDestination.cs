using Dalamud;
using System.Runtime.InteropServices;
using Dalamud.Game.Chat;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using DuckbillTweak.Plugin.Native;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;

namespace DuckbillTweak.Plugin.Social;

internal sealed record PartyFinderDestinationValue(string? Name, long Tick, PartyFinderNotice? Notice = null);

/// <summary>
/// Observes new chat links and decorates only temporary display strings. Original log records, timestamps,
/// sender relations and link payloads remain owned by the game. All requests use the shared preview transport.
/// </summary>
internal sealed unsafe class PartyFinderDestination : IDisposable
{
    private const int Capacity = 256, QueueCapacity = 32, MaximumMessageBytes = 16_384;
    private const long QueueLifetimeMs = 30_000, LabelLifetimeMs = 600_000;
    private sealed class Entry(long tick)
    {
        public readonly long Tick = tick;
        public string? Name;
        public PartyFinderNotice? Notice;
        public bool Attempted;
        public long LastResult = long.MinValue;
    }
    private delegate uint FormatDelegate(RaptureLogModule* module, uint kind, Utf8String* sender,
        Utf8String* message, int* timestamp, void* context, Utf8String* output, int tab);
    private readonly IChatGui chat;
    private readonly IGameGui gui;
    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly Configuration config;
    private readonly Hook<FormatDelegate>? format;
    private readonly object gate = new();
    private readonly HashSet<uint> incoming = [];
    private readonly Dictionary<uint, Entry> entries = [];
    private readonly Dictionary<uint, int> linkTabs = [];
    private readonly HashSet<uint> visibleSeen = [];
    // Replaced as a unit; a published dictionary is never mutated.
    private Dictionary<uint, string> labels = [];
    private bool accepting, active, failed, disposed;
    private int seenTabs, reloadTabs;
    private string labelLanguage = "";
#if DEBUG
    private long formatCalls, linkMessages, decoratedMessages, readFailures;
    private long lastTraceTick;
    private string lastTrace = "";
#endif
    public bool Available => format is not null;
    public bool Failed => failed;
    public string Diagnostic { get; private set; }

    public PartyFinderDestination(IChatGui chat, IGameGui gui, IFramework framework, IGameInteropProvider interop,
        Configuration config, IPluginLog log, NativeCodeResult<ChatLogRefreshLayout> contract)
    {
        this.chat = chat; this.gui = gui; this.framework = framework; this.config = config; this.log = log;
        Diagnostic = contract.Reason;
        if (contract.Value is not { } layout) return;
        // Compare actual local storage, never an address expression on a fabricated game pointer.
        RaptureLogModule local = default;
        var module = &local;
        int reloadOffset, tabsOffset;
        fixed (bool* reload = module->ChatTabIsPendingReload)
        fixed (RaptureLogModuleTab* tabs = module->ChatTabs)
        { reloadOffset = (int)((byte*)reload - (byte*)module); tabsOffset = (int)((byte*)tabs - (byte*)module); }
        if (RaptureLogModule.Addresses.FormatLogMessage.Value != layout.FormatMessage ||
            reloadOffset != layout.ReloadOffset || tabsOffset != layout.TabsOffset ||
            sizeof(RaptureLogModuleTab) != layout.TabStride || module->ChatTabIsPendingReload.Length != 4)
        { Diagnostic += "; ClientStructs chat formatter/tab layout mismatch"; return; }
        try
        {
            format = interop.HookFromAddress<FormatDelegate>(layout.FormatMessage, Format);
            chat.ChatMessageUnhandled += Observe;
        }
        catch { format?.Dispose(); throw; }
    }

    private void Observe(IChatMessage message)
    {
        lock (gate)
        {
            if (!accepting || disposed || !config.PartyFinderDestination) return;
            // This is a receive notification only: never suppress, replace, defer or print a chat message.
            foreach (var link in message.Message.Payloads.OfType<PartyFinderPayload>().Take(8))
                if (link.ListingId != 0 && link.LinkType != PartyFinderPayload.PartyFinderLinkType.PartyFinderNotification &&
                    incoming.Count < QueueCapacity) incoming.Add(link.ListingId);
        }
    }

    /// <summary>Framework only. A hover reserves the transport before the request dwell completes.</summary>
    public void Update(bool wanted, bool reset, uint hoveredId, int hoveredTabs, IReadOnlyList<ChatLinkHover>? visibleLinks,
        Func<uint, PartyFinderDestinationValue?> destination,
        Func<uint, PartyFinderRequestState> request)
    {
        try { UpdateCore(wanted, reset, hoveredId, hoveredTabs, visibleLinks, destination, request); }
        catch (Exception exception) { Stop(exception); }
    }

    private void UpdateCore(bool wanted, bool reset, uint hoveredId, int hoveredTabs, IReadOnlyList<ChatLinkHover>? visibleLinks,
        Func<uint, PartyFinderDestinationValue?> destination,
        Func<uint, PartyFinderRequestState> request)
    {
        if (disposed) return;
        wanted &= Available && !failed;
        if (reset || active != wanted)
        {
            lock (gate) { accepting = false; incoming.Clear(); }
            entries.Clear();
            Publish([]);
            linkTabs.Clear();
            visibleSeen.Clear();
        }
        if (wanted != active)
        {
            if (wanted) format!.Enable(); else format?.Disable();
            active = wanted;
        }
        lock (gate) accepting = wanted;
        var now = Environment.TickCount64;
        if (wanted)
        {
            uint[] observed;
            lock (gate) { observed = incoming.ToArray(); incoming.Clear(); }
            var changed = false;
            foreach (var id in entries.Where(p => now - p.Value.Tick >= LabelLifetimeMs).Select(p => p.Key).ToArray())
            { changed |= entries[id].Name is not null || entries[id].Notice is not null; entries.Remove(id); }
            foreach (var id in observed)
                if (!entries.ContainsKey(id) && entries.Count < Capacity) entries.Add(id, new(now));
            if (visibleLinks is not null)
            {
                foreach (var visible in visibleLinks)
                {
                    RememberTabs(visible.ListingId, visible.Tabs);
                    if (!visibleSeen.Contains(visible.ListingId) && !entries.ContainsKey(visible.ListingId) && entries.Count < Capacity)
                        entries.Add(visible.ListingId, new(now));
                }
                // Cache expiry does not turn a link left on screen into a periodic background lookup.
                visibleSeen.Clear();
                foreach (var visible in visibleLinks) visibleSeen.Add(visible.ListingId);
            }
            // A link can predate plugin load/enable. The hover transport must still publish its result here.
            // Merely encountering an old link never enrolls it for a later background request.
            if (hoveredId != 0 && !entries.ContainsKey(hoveredId) && entries.Count < Capacity)
                entries.Add(hoveredId, new(now) { Attempted = true });
            if (hoveredId != 0) RememberTabs(hoveredId, hoveredTabs);
            foreach (var (id, entry) in entries)
            {
                if (destination(id) is not { } value || entry.LastResult == value.Tick) continue;
                entry.LastResult = value.Tick;
                if (entry.Name != value.Name || entry.Notice != value.Notice)
                { entry.Name = value.Name; entry.Notice = value.Notice; changed = true; }
            }
            if (changed || labelLanguage != config.UiLanguage)
            {
                labelLanguage = config.UiLanguage;
                Publish(entries.Where(p => p.Value.Name is not null || p.Value.Notice is not null)
                    .ToDictionary(p => p.Key, p => Label(p.Value)));
            }
            if (hoveredId == 0)
            {
                foreach (var (id, entry) in entries)
                {
                    if (entry.Name is not null || entry.Notice is not null || entry.Attempted || now - entry.Tick > QueueLifetimeMs) continue;
                    var state = request(id);
                    if (state is PartyFinderRequestState.Sent or PartyFinderRequestState.Pending or PartyFinderRequestState.Unavailable)
                        entry.Attempted = true;
                    // Busy/cooldown stay queued until the bounded deadline; no background retry after dispatch.
                    break;
                }
            }
        }
        RefreshTabs();
#if DEBUG
        if (now - lastTraceTick >= 1000)
        {
            var trace = $"Active={active}; Entries={entries.Count}; Labels={Volatile.Read(ref labels).Count}; Format={formatCalls}; Links={linkMessages}; Decorated={decoratedMessages}; ReadFailures={readFailures}; SeenTabs={seenTabs:X}; PendingReload={reloadTabs:X}; {DescribeRefreshGate()}";
            if (trace != lastTrace) { log.Information("Party Finder destination state: {State}", trace); lastTrace = trace; }
            lastTraceTick = now;
        }
#endif
    }

    private string Label(Entry entry) => entry.Notice switch
    {
        PartyFinderNotice.Ended => config.UiLanguage == "en" ? "Recruitment ended" : "모집 종료",
        PartyFinderNotice.Unavailable => config.UiLanguage == "en" ? "Unavailable" : "조회 불가",
        _ => entry.Name ?? "",
    };

#if DEBUG
    private string DescribeRefreshGate()
    {
        var module = RaptureLogModule.Instance();
        var root = gui.GetAddonByName("ChatLog");
        var rootReady = !root.IsNull && ReadUnmanaged(root.Address, out AtkUnitBase value) && value.IsReady;
        var panels = new List<string>();
        for (var tab = 0; tab < 4; tab++)
        {
            var panel = gui.GetAddonByName($"ChatLogPanel_{tab}");
            if (panel.IsNull) { panels.Add($"{tab}:absent"); continue; }
            var pointer = (AddonChatLogPanel*)panel.Address;
            if (!ReadUnmanaged(panel.Address, out AtkUnitBase addon) ||
                !ReadUnmanaged((nint)(&pointer->LogViewer), out LogViewer viewer))
            { panels.Add($"{tab}:unreadable"); continue; }
            panels.Add($"{tab}:ready={addon.IsReady},visible={addon.IsVisible},own={(nint)viewer.ChatLogPanel == panel.Address},bottom={viewer.IsScrolledBottom},select={viewer.IsSelectingText},menu={viewer.IsContextMenuShown}");
        }
        return $"Module={module != null}; Root={!root.IsNull}/{rootReady}; Owner={module != null && module->UIModule == UIModule.Instance()}; Panels={string.Join("|", panels)}";
    }
#endif

    private void Stop(Exception exception)
    {
        failed = true; Diagnostic += "; destination update failed";
        lock (gate) { accepting = false; incoming.Clear(); }
        entries.Clear(); Publish([]); active = false; format?.Disable();
        visibleSeen.Clear();
        log.Error(exception, "Party Finder destination display stopped; hover preview and original chat remain active");
    }

    private void Publish(Dictionary<uint, string> next)
    {
        var previous = Volatile.Read(ref labels);
        Volatile.Write(ref labels, next);
        foreach (var id in previous.Keys.Concat(next.Keys).Distinct())
        {
            previous.TryGetValue(id, out var before);
            next.TryGetValue(id, out var after);
            if (before == after) continue;
            // A hover supplies a tab even for a line that predates this hook. Unknown placement still
            // falls back to all four tabs so already displayed links cannot miss an update.
            reloadTabs |= linkTabs.TryGetValue(id, out var tabs) ? tabs : 0xF;
        }
    }

    private void RememberTabs(uint id, int tabs)
    {
        tabs &= 0xF;
        if (id == 0 || tabs == 0) return;
        if (linkTabs.TryGetValue(id, out var previous)) linkTabs[id] = previous | tabs;
        else if (linkTabs.Count < Capacity) linkTabs.Add(id, tabs);
    }

    private bool ObserveFormattedLinks(byte[] bytes, int tab)
    {
        var found = false;
        // Walk the immutable macro view first. Ordinary messages never need a managed SeString tree
        // or a re-encode when the native tab rebuilds thousands of lines.
        foreach (var payload in new ReadOnlySeString(bytes))
        {
            if (payload.MacroCode != MacroCode.Link) continue;
            var expressions = payload.GetEnumerator();
            if (!expressions.MoveNext() || !expressions.Current.TryGetUInt(out var kind) || kind != (uint)LinkMacroPayloadType.PartyFinder ||
                !expressions.MoveNext() || !expressions.Current.TryGetUInt(out var id) || id == 0) continue;
            RememberTabs(id, 1 << tab);
            found = true;
        }
        return found;
    }

    private uint Format(RaptureLogModule* module, uint kind, Utf8String* sender, Utf8String* message,
        int* timestamp, void* context, Utf8String* output, int tab)
    {
        Utf8String* copy = null;
        try
        {
#if DEBUG
            formatCalls++;
#endif
            if (active && !failed && config.PartyFinderDestination && framework.IsInFrameworkUpdateThread &&
                tab is >= 0 and < 4 && module != null && message != null && output != null &&
                RaptureLogModule.Instance() == module)
            {
                if (!TryReadMessage(message, out var bytes))
                {
#if DEBUG
                    readFailures++;
#endif
                }
                else if (bytes.Contains((byte)2) && ObserveFormattedLinks(bytes, tab))
                {
                    Interlocked.Or(ref seenTabs, 1 << tab);
                    var names = Volatile.Read(ref labels);
                    var decorated = names.Count == 0 ? null : Decorate(bytes, names, out _);
                    if (decorated is not null) copy = Utf8String.FromSequence(decorated);
#if DEBUG
                    linkMessages++;
                    if (copy != null) decoratedMessages++;
#endif
                }
            }
        }
        catch (Exception exception)
        {
            // Native original is called exactly once, outside this catch, with its untouched input on failure.
            failed = true; Diagnostic += "; display formatting failed";
            log.Error(exception, "Party Finder destination display failed; original chat is preserved");
        }
        try { return format!.Original(module, kind, sender, copy == null ? message : copy, timestamp, context, output, tab); }
        finally { if (copy != null) copy->Dtor(true); }
    }

    private static bool ReadUnmanaged<T>(nint address, out T value) where T : unmanaged
    {
        // SafeMemory.Read<T> marshals bool as a four-byte Windows BOOL. ClientStructs uses native one-byte bools.
        if (!SafeMemory.ReadBytes(address, sizeof(T), out var bytes) || bytes is null || bytes.Length != sizeof(T))
        { value = default; return false; }
        value = MemoryMarshal.Read<T>(bytes);
        return true;
    }

    private static bool TryReadMessage(Utf8String* pointer, out byte[] bytes)
    {
        bytes = [];
        if (!ReadUnmanaged((nint)pointer, out Utf8String value) || value.BufUsed is < 1 or > MaximumMessageBytes ||
            value.BufUsed > value.BufSize || value.StringPtr.Value == null ||
            !SafeMemory.ReadBytes((nint)value.StringPtr.Value, (int)value.BufUsed, out var buffer) ||
            buffer is null || buffer.Length != value.BufUsed || buffer[^1] != 0) return false;
        bytes = buffer[..^1];
        return true;
    }

    private static byte[]? Decorate(byte[] bytes, IReadOnlyDictionary<uint, string> names, out bool hasLink)
    {
        hasLink = false;
        var result = new List<Payload>();
        uint pending = 0;
        ushort foreground = 0;
        var changed = false;
        var original = SeString.Parse(bytes);
        if (!original.Encode().AsSpan().SequenceEqual(bytes)) return null;
        foreach (var payload in original.Payloads)
        {
            result.Add(payload);
            if (payload is UIForegroundPayload color) foreground = color.ColorKey;
            if (payload is PartyFinderPayload link)
            {
                if (pending != 0) return null;
                if (link.LinkType != PartyFinderPayload.PartyFinderLinkType.PartyFinderNotification) pending = link.ListingId;
            }
            else if (payload is RawPayload raw && raw.Equals(RawPayload.LinkTerminator) && pending != 0)
            {
                hasLink = true;
                if (names.TryGetValue(pending, out var name))
                {
                    // UIColor 3: the game's secondary gray (KR dark A0A0A0). Restore any caller color.
                    result.Add(new UIForegroundPayload(3));
                    result.Add(new TextPayload($" ({name})"));
                    result.Add(new UIForegroundPayload(foreground));
                    changed = true;
                }
                pending = 0;
            }
        }
        if (!changed || pending != 0) return null;
        var encoded = new SeString(result).Encode();
        return encoded.Length < MaximumMessageBytes ? encoded : null;
    }

    private void RefreshTabs(bool force = false)
    {
        if (reloadTabs == 0 || !framework.IsInFrameworkUpdateThread) return;
        var module = RaptureLogModule.Instance();
        var root = gui.GetAddonByName("ChatLog");
        if (module == null || root.IsNull || !ReadUnmanaged(root.Address, out AtkUnitBase rootValue) || !rootValue.IsReady) return;
        // Only touch the ClientStructs-named reload flags after checking the native UI shape and ownership.
        if (module->UIModule != UIModule.Instance()) return;
        for (var tab = 0; tab < 4; tab++)
        {
            if ((reloadTabs & (1 << tab)) == 0) continue;
            var panel = gui.GetAddonByName($"ChatLogPanel_{tab}");
            if (!panel.IsNull)
            {
                if (!ReadUnmanaged(panel.Address, out AtkUnitBase addon) || !addon.IsReady) continue;
                var pointer = (AddonChatLogPanel*)panel.Address;
                if (!ReadUnmanaged((nint)(&pointer->LogViewer), out LogViewer viewer) || (nint)viewer.ChatLogPanel != panel.Address) continue;
                // Let the game's own tab rebuild manage scroll position. Being above the bottom is
                // not an active input operation and must not delay a result indefinitely.
                if (!force && addon.IsVisible && (viewer.IsSelectingText || viewer.IsContextMenuShown)) continue;
            }
            module->ChatTabIsPendingReload[tab] = true;
            reloadTabs &= ~(1 << tab);
        }
    }

    public void Clear()
    {
        lock (gate) { accepting = false; incoming.Clear(); }
        entries.Clear(); Publish([]);
        linkTabs.Clear();
        visibleSeen.Clear();
        active = false; format?.Disable();
        // The next game update rebuilds from the original log, including after our hook has been disposed.
        RefreshTabs(force: true);
    }

    public void Dispose()
    {
        if (disposed) return;
        Clear(); disposed = true;
        chat.ChatMessageUnhandled -= Observe;
        format?.Dispose();
    }
}

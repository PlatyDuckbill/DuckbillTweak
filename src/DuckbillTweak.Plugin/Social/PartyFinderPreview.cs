using Dalamud;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Gui.PartyFinder.Types;
using Dalamud.Plugin.Services;
using DuckbillTweak.Plugin.Native;
using Lumina.Excel.Sheets;

namespace DuckbillTweak.Plugin.Social;

/// <summary>Uses received listings or a separate direct query, without opening the Party Finder UI.</summary>
internal sealed unsafe class PartyFinderPreview : IDisposable
{
    private const long ListingLifetimeMs = 10_000;
    private sealed record Listing(ulong Id, string Name, string Description, uint World, uint Duty, DutyType DutyType,
        byte Filled, byte Total, ushort ItemLevel, uint? RemainingSeconds, ObjectiveFlags Objective,
        ConditionFlags Conditions, LootRuleFlags Loot, bool Beginners, long Tick, PartyFinderRoster? Roster, uint Category);
    private sealed record Preview(PartyFinderCard Card, long Tick, long Generation);
    private sealed record MouseCapture(bool Captured, long Tick);
    private readonly IPartyFinderGui partyFinder;
    private readonly IFramework framework;
    private readonly IClientState client;
    private readonly IPlayerState player;
    private readonly ICondition conditions;
    private readonly IDataManager data;
    private readonly Configuration config;
    private readonly IPluginLog log;
    private readonly ChatLinkReader reader;
    private readonly PartyFinderQuery? query;
    private readonly PartyFinderRosterPresenter rosterPresenter;
    private readonly PartyFinderPreviewUi ui;
    private readonly PartyFinderDestination? destinations;
    private readonly string queryFailure = "";
    private readonly object gate = new();
    private readonly Dictionary<ulong, Listing> listings = [];
    private readonly Dictionary<ulong, PartyFinderDestinationValue> lookupFailures = [];
    private Preview? preview;
    private MouseCapture? mouseCapture;
    private bool accepting, disposed, stopping;
    private ulong character;
    private uint territory, lastHovered;
    private long lastRead, lastCleanup, lastDescription, hoverStarted, failedAt, lastVisibleScan;
    private ulong failedId;
    private PartyFinderRequestState lastRequestState;
    private long previewGeneration;
    private PartyFinderCard? lastCard;
    private string lastLanguage = "";
    public bool Available => reader.Available;
    public bool DestinationAvailable => destinations?.Available == true && query is not null;
    public bool DestinationFailed => destinations?.Failed == true || query?.Failed == true;
    public string DestinationDiagnostic => (destinations?.Diagnostic ?? "NotInitialized") + "; Query=" + (query?.Diagnostic ?? queryFailure);
    public string Diagnostic => reader.Diagnostic + "; Query=" + (query?.Diagnostic ?? queryFailure);
    public bool ObservationFailed { get; private set; }
#if DEBUG
    private string lastDiagnostic = "";
    private long lastDiagnosticTick;
#endif

    public PartyFinderPreview(IPartyFinderGui partyFinder, IFramework framework, IClientState client,
        IPlayerState player, ICondition conditions, IGameGui gui, IDataManager data, Configuration config,
        IPluginLog log, NativeCodeResult<ChatTextLayout> contract, IGameInteropProvider interop,
        NativeCodeResult<PartyFinderQueryLayout> queryContract, ITextureProvider textures, IChatGui chat,
        NativeCodeResult<ChatLogRefreshLayout> refreshContract, IToastGui toast)
    {
        this.partyFinder = partyFinder; this.framework = framework; this.client = client; this.player = player;
        this.conditions = conditions; this.data = data; this.config = config; this.log = log;
        rosterPresenter = new(data);
        ui = new(textures, config);
        reader = new(gui, contract);
        try { query = new(interop, queryContract, log, chat, data, toast); }
        catch (Exception exception)
        {
            queryFailure = exception.Message;
            log.Error(exception, "Party Finder direct query unavailable; received cache remains usable");
        }
        try { destinations = new(chat, gui, framework, interop, config, log, refreshContract); }
        catch (Exception exception) { log.Error(exception, "Party Finder destination display unavailable; hover preview remains active"); }
        log.Information("Party Finder destination display: Available={Available}; {Diagnostic}", DestinationAvailable, DestinationDiagnostic);
        log.Information("Party Finder preview contract: Available={Available}; Hover={HoverReason}; DirectQuery={Query}",
            Available, reader.Diagnostic, query is not null);
        try { partyFinder.ReceiveListing += ReceiveListing; framework.Update += Update; }
        catch { Dispose(); throw; }
    }

    private void ReceiveListing(IPartyFinderListing listing, IPartyFinderListingEventArgs args)
    {
        lock (gate)
        {
            if (!accepting || listing.Id == 0) return;
            if (listings.Count >= 1000 && !listings.ContainsKey(listing.Id)) return;
            // No sheet/native access in the callback. In particular, RowRef.Value is resolved on Framework.
            var jobs = listing.RawJobsPresent.Take(8).ToArray();
            var acceptedJobs = listing.Slots.Take(8).Select(slot => slot.Accepting.Aggregate(0UL, (mask, job) => mask | (ulong)job)).ToArray();
            var slots = jobs.Select((job, i) => new PartyFinderSlotData(job, i < acceptedJobs.Length ? acceptedJobs[i] : null, null)).ToArray();
            listings[listing.Id] = new(listing.Id, listing.Name.TextValue, listing.Description.TextValue,
                listing.HomeWorld.RowId, listing.RawDuty, listing.DutyType, listing.SlotsFilled, listing.SlotsAvailable,
                listing.MinimumItemLevel, listing.SecondsRemaining, listing.Objective, listing.Conditions, listing.LootRules,
                listing.BeginnersWelcome, Environment.TickCount64, new(slots, listing.Parties, false), (uint)listing.Category);
        }
    }

    private void Update(IFramework _)
    {
        if (disposed) return;
        var inSession = client.IsLoggedIn && player.IsLoaded &&
            !conditions[ConditionFlag.BetweenAreas] && !conditions[ConditionFlag.BetweenAreas51] &&
            !conditions[ConditionFlag.BoundByDuty];
        var nextCharacter = inSession ? player.ContentId : 0;
        var nextTerritory = inSession ? client.TerritoryType : 0;
        var sessionChanged = character != nextCharacter || territory != nextTerritory;
        var ready = !stopping && inSession &&
            ((config.PartyFinderPreview && Available) || (config.PartyFinderDestination && DestinationAvailable && !DestinationFailed));
        if (!ready || sessionChanged)
        {
            Clear();
            character = nextCharacter; territory = nextTerritory;
        }
        lock (gate) accepting = ready;
        var now = Environment.TickCount64;
        var generation = Volatile.Read(ref previewGeneration);
        try
        {
            query?.Update(ready, sessionChanged);
            if (!ready)
            {
                destinations?.Update(false, sessionChanged, 0, 0, [], DestinationFor, Request);
                return;
            }
            if (now - lastRead < 50) return;
            lastRead = now;
            while (query?.TryTake(out var result) == true && result is not null)
            {
                if (!result.Available)
                {
                    failedId = result.Id; failedAt = now; lastDescription = 0;
                    if (result.Id != 0 && (lookupFailures.Count < 256 || lookupFailures.ContainsKey(result.Id)))
                        lookupFailures[result.Id] = new(null, result.Tick, PartyFinderNotice.Unavailable);
                    continue;
                }
                lookupFailures.Remove(result.Id);
                lock (gate) listings[result.Id] = new(result.Id, result.Leader, result.Comment, result.World,
                    result.Duty, result.Roulette ? DutyType.Roulette : DutyType.Normal, result.Filled, result.Total,
                    result.ItemLevel, null, (ObjectiveFlags)result.Objective, (ConditionFlags)result.Conditions,
                    (LootRuleFlags)result.Loot, result.Beginners, result.Tick, result.Roster, result.Category);
                if (failedId == result.Id) failedId = 0;
                lastDescription = 0;
            }
            if (now - lastCleanup >= 1000)
            {
                lock (gate)
                    foreach (var id in listings.Where(pair => now - pair.Value.Tick > ListingLifetimeMs).Select(pair => pair.Key).ToArray())
                        listings.Remove(id);
                lastCleanup = now;
                foreach (var id in lookupFailures.Where(pair => now - pair.Value.Tick > ListingLifetimeMs).Select(pair => pair.Key).ToArray())
                    lookupFailures.Remove(id);
            }
            var capture = Volatile.Read(ref mouseCapture);
            var captured = capture is { Captured: true } && now - capture.Tick <= 250;
            var scanVisible = Available && config.PartyFinderDestination && DestinationAvailable && !DestinationFailed && now - lastVisibleScan >= 250;
            var observedHover = Available && (scanVisible || !captured) ? reader.Read(scanVisible) : null;
            if (scanVisible) lastVisibleScan = now;
            var hover = captured ? null : observedHover;
            destinations?.Update(config.PartyFinderDestination && DestinationAvailable && !DestinationFailed,
                sessionChanged, hover?.ListingId ?? 0, hover?.Tabs ?? 0, scanVisible ? reader.VisibleLinks : null, DestinationFor, Request);
            ObservationFailed = reader.ReadFailed || query is null || query.Failed;
#if DEBUG
            if (reader.LastRead != lastDiagnostic && now - lastDiagnosticTick >= 1000)
            {
                lastDiagnostic = reader.LastRead; lastDiagnosticTick = now;
                log.Information("Party Finder preview read-only hit: {State}", lastDiagnostic);
            }
#endif
            if (hover is null)
            {
                Volatile.Write(ref preview, null); lastHovered = 0; return;
            }
            if (lastHovered != hover.ListingId)
            {
                hoverStarted = now; lastHovered = hover.ListingId; lastDescription = 0;
                Volatile.Write(ref preview, null);
            }
            var requestDwell = config.PartyFinderDestination && DestinationAvailable && !DestinationFailed ? 100 : 350;
            if (now - hoverStarted < requestDwell) return;
            Listing? listing;
            lock (gate) listings.TryGetValue(hover.ListingId, out listing);
            var hasFreshListing = listing is not null && now - listing.Tick <= ListingLifetimeMs;
            var requestState = !hasFreshListing ? query?.TryRequest(hover.ListingId) ?? PartyFinderRequestState.Unavailable
                : PartyFinderRequestState.Unavailable;
            if (requestState == PartyFinderRequestState.Sent)
            {
                failedId = 0; lastDescription = 0;
            }
            // The inline destination may be fetched sooner; the detailed card keeps its original dwell.
            if (now - hoverStarted < 350) return;
            if (lastDescription == 0 || lastRequestState != requestState || lastLanguage != config.UiLanguage || now - lastDescription >= 500)
            {
                if (hasFreshListing) lastCard = Describe(listing!);
                else
                {
                    var waiting = requestState is PartyFinderRequestState.Sent or PartyFinderRequestState.Pending;
                    var unavailable = (failedId == hover.ListingId && now - failedAt < ListingLifetimeMs) || requestState == PartyFinderRequestState.Unavailable;
                    var busy = requestState == PartyFinderRequestState.Busy;
                    var notice = waiting ? PartyFinderNotice.Loading : unavailable ? PartyFinderNotice.Unavailable
                        : busy ? PartyFinderNotice.Busy : PartyFinderNotice.Cooldown;
                    lastCard = new(config.UiLanguage == "en" ? "Party Finder" : "파티 모집", 0, "", "", "", [], null,
                        PartyFinderPreviewMessages.Get(notice, config.UiLanguage == "en"), PartyFinderCardKind.Status);
                }
                lastHovered = hover.ListingId; lastLanguage = config.UiLanguage; lastDescription = now; lastRequestState = requestState;
            }
            if (lastCard is not null && generation == Volatile.Read(ref previewGeneration))
                Volatile.Write(ref preview, new(lastCard, now, generation));
        }
        catch (Exception exception)
        {
            Volatile.Write(ref preview, null);
            if (!ObservationFailed) log.Error(exception, "Read-only Party Finder preview failed");
            ObservationFailed = true;
        }
    }

    private PartyFinderRequestState Request(uint id) => query?.TryRequest(id) ?? PartyFinderRequestState.Unavailable;

    private PartyFinderDestinationValue? DestinationFor(uint id)
    {
        Listing? listing;
        lock (gate) listings.TryGetValue(id, out listing);
        if (lookupFailures.TryGetValue(id, out var failure) && (listing is null || failure.Tick >= listing.Tick)) return failure;
        if (listing is null || Environment.TickCount64 - listing.Tick > ListingLifetimeMs) return null;
        if (listing.RemainingSeconds is 0) return new(null, listing.Tick, PartyFinderNotice.Ended);
        if (listing.DutyType == DutyType.Normal && data.GetExcelSheet<ContentFinderCondition>().TryGetRow(listing.Duty, out var duty) && !duty.Name.IsEmpty)
            return new(duty.Name.ExtractText(), listing.Tick);
        if (listing.DutyType == DutyType.Roulette && data.GetExcelSheet<ContentRoulette>().TryGetRow(listing.Duty, out var roulette) && !roulette.Name.IsEmpty)
            return new(roulette.Name.ExtractText(), listing.Tick);
        return new(null, listing.Tick);
    }

    private PartyFinderCard Describe(Listing listing)
    {
        string Text(string ko, string en) => config.UiLanguage == "en" ? en : ko;
        if (listing.RemainingSeconds is 0)
            return new(Text("파티 모집", "Party Finder"), 0, "", "", "", [], null,
                PartyFinderPreviewMessages.Get(PartyFinderNotice.Ended, config.UiLanguage == "en"), PartyFinderCardKind.Status);
        var world = data.GetExcelSheet<World>().TryGetRow(listing.World, out var w) ? w.Name.ExtractText() : Text("서버 미확인", "World unknown");
        var duty = Text("기타 모집/콘텐츠 미확인", "Other recruitment / duty unknown");
        uint contentType = 0;
        if (listing.DutyType == DutyType.Normal && data.GetExcelSheet<ContentFinderCondition>().TryGetRow(listing.Duty, out var d) && !d.Name.IsEmpty)
        { duty = d.Name.ExtractText(); contentType = d.ContentType.RowId; }
        else if (listing.DutyType == DutyType.Roulette && data.GetExcelSheet<ContentRoulette>().TryGetRow(listing.Duty, out var r) && !r.Name.IsEmpty)
        { duty = r.Name.ExtractText(); contentType = r.ContentType.RowId; }
        if (contentType == 0)
            contentType = listing.Category switch
            {
                2 => 1, 4 => 2, 8 => 3, 16 => 4, 32 or 64 => 5, 128 => 6, 256 => 19,
                512 => 8, 1024 => 9, 2048 => 33, 4096 => 16, 8192 => 21, 32768 => 30, _ => 0,
            };
        var icon = contentType != 0 && data.GetExcelSheet<ContentType>().TryGetRow(contentType, out var type) ? type.Icon : 0;
        var count = listing.Total is > 0 and <= 48 && listing.Filled <= listing.Total
            ? $"{listing.Filled}/{listing.Total}" : "?/?";
        var flags = new List<string>();
        if (listing.Objective.HasFlag(ObjectiveFlags.Practice)) flags.Add(Text("연습", "Practice"));
        if (listing.Objective.HasFlag(ObjectiveFlags.DutyCompletion)) flags.Add(Text("임무 완료", "Duty completion"));
        if (listing.Objective.HasFlag(ObjectiveFlags.Loot)) flags.Add(Text("아이템 획득", "Loot"));
        if (listing.Conditions.HasFlag(ConditionFlags.DutyComplete)) flags.Add(Text("완료자", "Duty complete"));
        if (listing.Conditions.HasFlag(ConditionFlags.DutyIncomplete)) flags.Add(Text("미완료자", "Duty incomplete"));
        if (listing.Conditions.HasFlag(ConditionFlags.DutyCompleteWeeklyUnclaimed)) flags.Add(Text("주간 보상 미획득", "Weekly reward unclaimed"));
        if (listing.Beginners) flags.Add(Text("초행 환영", "Newcomers welcome"));
        if (listing.Loot == LootRuleFlags.GreedOnly) flags.Add(Text("선입찰 불가", "Greed only"));
        if (listing.Loot == LootRuleFlags.Lootmaster) flags.Add(Text("분배 담당자", "Lootmaster"));
        // A received zero is the native listing's absence of a minimum item-level requirement.
        var itemLevel = listing.ItemLevel == 0 ? "" : $"{Text("최소 IL", "Min. IL")} {listing.ItemLevel}";
        return new(duty, icon, $"{listing.Name}@{world}", count, itemLevel,
            flags.ToArray(), rosterPresenter.Present(listing.Roster, listing.Total, listing.Filled, config.UiLanguage == "en"), listing.Description);
    }

    public void Draw()
    {
        // ImGui state is sampled only on the draw thread. Framework reads a managed, short-lived copy.
        var captured = ImGui.GetIO().WantCaptureMouse;
        Volatile.Write(ref mouseCapture, new(captured, Environment.TickCount64));
        var current = Volatile.Read(ref preview);
        if (disposed || stopping || captured || !config.PartyFinderPreview || current is null || Environment.TickCount64 - current.Tick > 250) return;
        ui.Draw(current.Card, current.Generation);
    }

    private void Clear()
    {
        reader.Clear();
        lookupFailures.Clear();
        lock (gate) { accepting = false; listings.Clear(); }
        Volatile.Write(ref preview, null);
        ui.Clear(Interlocked.Increment(ref previewGeneration));
        lastHovered = 0; lastRead = 0; lastVisibleScan = 0; lastCard = null; lastDescription = 0; hoverStarted = 0;
        failedId = 0; failedAt = 0; lastRequestState = PartyFinderRequestState.Unavailable; ObservationFailed = false;
    }

    public void BeginShutdown()
    {
        stopping = true;
        Clear();
        query?.BeginShutdown();
        destinations?.Clear();
    }

    public bool TransportPending => query?.TransportPending == true;

    public void Dispose()
    {
        disposed = true;
        partyFinder.ReceiveListing -= ReceiveListing; framework.Update -= Update;
        query?.Dispose();
        destinations?.Dispose();
        Clear();
    }
}

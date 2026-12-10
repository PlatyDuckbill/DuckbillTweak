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
        ConditionFlags Conditions, LootRuleFlags Loot, bool Beginners, long Tick);
    private sealed record Preview(string Text, long Tick);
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
    private readonly string queryFailure = "";
    private readonly object gate = new();
    private readonly Dictionary<ulong, Listing> listings = [];
    private Preview? preview;
    private MouseCapture? mouseCapture;
    private bool accepting, disposed, stopping;
    private ulong character;
    private uint territory, lastHovered;
    private long lastRead, lastCleanup, lastDescription, hoverStarted, lastRequestAt, failedAt;
    private ulong requestedId, failedId;
    private string lastText = "", lastLanguage = "";
    public bool Available => reader.Available;
    public string Diagnostic => reader.Diagnostic + "; Query=" + (query?.Diagnostic ?? queryFailure);
    public bool ObservationFailed { get; private set; }
#if DEBUG
    private string lastDiagnostic = "";
    private long lastDiagnosticTick;
#endif

    public PartyFinderPreview(IPartyFinderGui partyFinder, IFramework framework, IClientState client,
        IPlayerState player, ICondition conditions, IGameGui gui, IDataManager data, Configuration config,
        IPluginLog log, NativeCodeResult<ChatTextLayout> contract, IGameInteropProvider interop,
        NativeCodeResult<PartyFinderQueryLayout> queryContract)
    {
        this.partyFinder = partyFinder; this.framework = framework; this.client = client; this.player = player;
        this.conditions = conditions; this.data = data; this.config = config; this.log = log;
        reader = new(gui, contract);
        try { query = new(interop, queryContract, log); }
        catch (Exception exception)
        {
            queryFailure = exception.Message;
            log.Error(exception, "Party Finder direct query unavailable; received cache remains usable");
        }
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
            listings[listing.Id] = new(listing.Id, listing.Name.TextValue, listing.Description.TextValue,
                listing.HomeWorld.RowId, listing.RawDuty, listing.DutyType, listing.SlotsFilled, listing.SlotsAvailable,
                listing.MinimumItemLevel, listing.SecondsRemaining, listing.Objective, listing.Conditions, listing.LootRules,
                listing.BeginnersWelcome, Environment.TickCount64);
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
        var ready = !stopping && config.PartyFinderPreview && Available && inSession;
        if (!ready || sessionChanged)
        {
            Clear();
            character = nextCharacter; territory = nextTerritory;
        }
        lock (gate) accepting = ready;
        var now = Environment.TickCount64;
        try
        {
            query?.Update(ready, sessionChanged);
            if (!ready) return;
            if (now - lastRead < 50) return;
            lastRead = now;
            while (query?.TryTake(out var result) == true && result is not null)
            {
                if (!result.Available)
                {
                    failedId = result.Id; failedAt = now;
                    continue;
                }
                lock (gate) listings[result.Id] = new(result.Id, result.Leader, result.Comment, result.World,
                    result.Duty, result.Roulette ? DutyType.Roulette : DutyType.Normal, result.Filled, result.Total,
                    result.ItemLevel, null, (ObjectiveFlags)result.Objective, (ConditionFlags)result.Conditions,
                    (LootRuleFlags)result.Loot, result.Beginners, result.Tick);
                if (failedId == result.Id) failedId = 0;
                lastDescription = 0;
            }
            if (now - lastCleanup >= 1000)
            {
                lock (gate)
                    foreach (var id in listings.Where(pair => now - pair.Value.Tick > ListingLifetimeMs).Select(pair => pair.Key).ToArray())
                        listings.Remove(id);
                lastCleanup = now;
            }
            var capture = Volatile.Read(ref mouseCapture);
            var hover = capture is { Captured: true } && now - capture.Tick <= 250 ? null : reader.Read();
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
            if (now - hoverStarted < 350) return;
            Listing? listing;
            lock (gate) listings.TryGetValue(hover.ListingId, out listing);
            var hasFreshListing = listing is not null && now - listing.Tick <= ListingLifetimeMs;
            if (!hasFreshListing && query?.TryRequest(hover.ListingId) == true)
            {
                requestedId = hover.ListingId; lastRequestAt = now; failedId = 0; lastDescription = 0;
            }
            if (lastDescription == 0 || lastLanguage != config.UiLanguage || now - lastDescription >= 500)
            {
                if (hasFreshListing) lastText = Describe(listing!);
                else
                {
                    var waiting = requestedId == hover.ListingId && query?.Pending == true && now - lastRequestAt < 2000;
                    var unavailable = failedId == hover.ListingId && now - failedAt < ListingLifetimeMs;
                    lastText = config.UiLanguage == "en"
                        ? "Party Finder\n" + (waiting ? "Retrieving listing details…" : unavailable
                            ? "This listing has ended or its details could not be retrieved."
                            : "Listing details have not been received yet.")
                        : "파티 모집\n" + (waiting ? "모집 정보를 확인하고 있습니다…" : unavailable
                            ? "모집이 종료됐거나 상세 정보를 조회할 수 없습니다."
                            : "모집 상세 정보를 아직 받지 못했습니다.");
                }
                lastHovered = hover.ListingId; lastLanguage = config.UiLanguage; lastDescription = now;
            }
            Volatile.Write(ref preview, new(lastText, now));
        }
        catch (Exception exception)
        {
            Volatile.Write(ref preview, null);
            if (!ObservationFailed) log.Error(exception, "Read-only Party Finder preview failed");
            ObservationFailed = true;
        }
    }

    private string Describe(Listing listing)
    {
        string Text(string ko, string en) => config.UiLanguage == "en" ? en : ko;
        if (listing.RemainingSeconds is 0)
            return Text($"파티 모집 · 모집 #{listing.Id}\n모집이 종료됐거나 더 이상 참여할 수 없습니다.",
                $"Party Finder · listing #{listing.Id}\nThis listing has ended or is no longer available.");
        var world = data.GetExcelSheet<World>().TryGetRow(listing.World, out var w) ? w.Name.ExtractText() : Text("서버 미확인", "World unknown");
        var duty = listing.DutyType == DutyType.Normal && data.GetExcelSheet<ContentFinderCondition>().TryGetRow(listing.Duty, out var d)
            ? d.Name.ExtractText() : listing.DutyType == DutyType.Roulette && data.GetExcelSheet<ContentRoulette>().TryGetRow(listing.Duty, out var r)
                ? r.Name.ExtractText() : Text("기타 모집/콘텐츠 미확인", "Other recruitment / duty unknown");
        var count = listing.Total is > 0 and <= 48 && listing.Filled <= listing.Total
            ? $"{listing.Filled}/{listing.Total}" : Text("인원 미확인", "Members unknown");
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
        return $"{duty}\n{listing.Name}@{world} · {count} · {Text("아이템 레벨", "Item level")} {listing.ItemLevel}\n" +
            (flags.Count > 0 ? string.Join(" · ", flags) + "\n" : "") +
            listing.Description;
    }

    public void Draw()
    {
        // ImGui state is sampled only on the draw thread. Framework reads a managed, short-lived copy.
        var captured = ImGui.GetIO().WantCaptureMouse;
        Volatile.Write(ref mouseCapture, new(captured, Environment.TickCount64));
        var current = Volatile.Read(ref preview);
        if (disposed || stopping || captured || !config.PartyFinderPreview || current is null || Environment.TickCount64 - current.Tick > 250) return;
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 32);
        ImGui.TextUnformatted(current.Text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    private void Clear()
    {
        lock (gate) { accepting = false; listings.Clear(); }
        Volatile.Write(ref preview, null);
        lastHovered = 0; lastRead = 0; lastText = ""; lastDescription = 0; hoverStarted = 0;
        requestedId = 0; failedId = 0; lastRequestAt = 0; failedAt = 0; ObservationFailed = false;
    }

    public void BeginShutdown()
    {
        stopping = true;
        Clear();
        query?.BeginShutdown();
    }

    public bool TransportPending => query?.TransportPending == true;

    public void Dispose()
    {
        disposed = true;
        partyFinder.ReceiveListing -= ReceiveListing; framework.Update -= Update;
        query?.Dispose();
        Clear();
    }
}

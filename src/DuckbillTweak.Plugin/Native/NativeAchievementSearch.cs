using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using DuckbillTweak.Core.Achievements;
using DuckbillTweak.Plugin.Achievements;
using DuckbillTweak.Plugin.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Controllers;
using KamiToolKit.Nodes;
using Lumina.Data.Files;
using Lumina.Excel.Sheets;
using T = DuckbillTweak.Plugin.UI.TextKey;

namespace DuckbillTweak.Plugin.Native;

/// <summary>Search controls and virtual results inside Achievement; native source rows are never reordered.</summary>
internal sealed unsafe class NativeAchievementSearch : IDisposable
{
    private const NodeFlags MouseFlags = NodeFlags.HasCollision | NodeFlags.RespondToMouse;
    private readonly IFramework framework;
    private readonly IClientState client;
    private readonly IPlayerState player;
    private readonly ICondition conditions;
    private readonly IGameGui gui;
    private readonly IDataManager data;
    private readonly IUnlockState unlocks;
    private readonly Configuration config;
    private readonly IPluginLog log;
    private readonly IAddonLifecycle lifecycle;
    private readonly AchievementAppearance? appearance;
    private readonly AddonController controller;
    private readonly NativeCollisionRefresh collisions;
    private readonly Dictionary<nint, NodeFlags> inputFlags = [];
    private readonly Dictionary<uint, (nint Node, bool Visible)> visibility = [];
    private AchievementSearchIndex? index;
    private IReadOnlyList<AchievementEntry> matches = [];
    private Dictionary<uint, bool?> completion = [];
    private long nextCompletionRead;
    private bool completionReadFailed;
    private SearchInputNode? input;
    private AchievementSearchButton? open, clear, back;
    private ResNode? panel;
    private TextNode? summary;
    private ListNode<AchievementResult, AchievementResultNode>? results;
    private nint bound;
    private ulong character;
    private uint territory, pendingOpen;
    private string query = "", appliedQuery = "", language = "";
    private long searchAfter;
    private bool disposed, sessionReady, resetRequested, resultsAttached, searchOpen, openRequested, closeRequested, focusRequested;
#if DEBUG
    private string lastTrace = "";
    private long lastTraceTick;
#endif
    public bool Available { get; }
    public bool Failed { get; private set; }
    public string Diagnostic { get; private set; } = "";

    public NativeAchievementSearch(IFramework framework, IClientState client, IPlayerState player,
        ICondition conditions, IGameGui gui, IDataManager data, IUnlockState unlocks, Configuration config, IPluginLog log, IAddonLifecycle lifecycle)
    {
        this.framework = framework; this.client = client; this.player = player; this.conditions = conditions;
        this.gui = gui; this.data = data; this.unlocks = unlocks; this.config = config; this.log = log; this.lifecycle = lifecycle;
        var uld = data.GetFile<UldFile>("ui/uld/Achievement.uld");
        Available = AchievementLayout.Validate(uld) && AgentAchievement.MemberFunctionPointers.OpenById != null &&
            AtkComponentTextInput.MemberFunctionPointers.SetMaxByte != null &&
            AtkComponentTextInput.MemberFunctionPointers.SetMaxChar != null &&
            AtkComponentTextInput.MemberFunctionPointers.SetMaxLine != null;
        if (Available) appearance = AchievementLayout.Appearance(uld!);
        if (!Available) Diagnostic = "Achievement ULD or input/open bindings unavailable";
        log.Information("Achievement search initialized: Available={Available}; Layout={Layout}; Open={Open}; InputLimits={Bytes}/{Characters}/{Lines}",
            Available, AchievementLayout.Validate(uld), AgentAchievement.MemberFunctionPointers.OpenById != null,
            AtkComponentTextInput.MemberFunctionPointers.SetMaxByte != null, AtkComponentTextInput.MemberFunctionPointers.SetMaxChar != null,
            AtkComponentTextInput.MemberFunctionPointers.SetMaxLine != null);
        collisions = new(lifecycle, "Achievement");
        controller = new() { AddonName = "Achievement", OnUpdate = Update, OnPreUpdate = BeforeUpdate,
            OnPreRefresh = BeforeUpdate, OnFinalize = Detach };
        try
        {
            controller.Enable(); framework.Update += Poll;
            lifecycle.RegisterListener(AddonEvent.PreReceiveEvent, "Achievement", BeforeReceiveEvent);
        }
        catch { controller.Dispose(); collisions.Dispose(); framework.Update -= Poll; lifecycle.UnregisterListener(BeforeReceiveEvent); throw; }
    }

    private string Text(T key, params object[] args) => UiText.GetForLanguage(key, config.UiLanguage, args);

    private bool Ready => config.AchievementSearch && client.IsLoggedIn && player.IsLoaded &&
        !conditions[ConditionFlag.BetweenAreas] && !conditions[ConditionFlag.BetweenAreas51];

    private void Poll(IFramework _)
    {
        if (disposed) return;
        var ready = Ready;
        var nextCharacter = ready ? player.ContentId : 0;
        var nextTerritory = ready ? client.TerritoryType : 0;
        if (ready != sessionReady || character != nextCharacter || territory != nextTerritory)
        {
            if (bound != 0) Detach((AtkUnitBase*)bound);
            character = nextCharacter; territory = nextTerritory; sessionReady = ready;
            if (!config.AchievementSearch) { index = null; Failed = false; if (Available) Diagnostic = ""; }
        }
    }

    private bool Shape(AtkUnitBase* addon)
    {
        if (addon->RootNode is null || addon->RootNode->NodeId != 1 || addon->RootNode->Width != 970 || addon->RootNode->Height != 660) return false;
        foreach (var id in AchievementLayout.ContentRoots)
        {
            var node = addon->GetNodeById(id);
            if (node is null || node->Type != NodeType.Res || node->ParentNode != addon->RootNode) return false;
        }
        var list = addon->GetNodeById(39);
        var window = addon->GetNodeById(121);
        if (list is null || (int)list->Type < 1000 || list->ParentNode != addon->GetNodeById(21) ||
            list->Width != 624 || list->Height != 454 || ((AtkComponentNode*)list)->Component is null ||
            ((AtkComponentNode*)list)->Component->GetComponentType() != ComponentType.TreeList ||
            window is null || (int)window->Type < 1000 || window->ParentNode != addon->RootNode ||
            ((AtkComponentNode*)window)->Component is null ||
            ((AtkComponentNode*)window)->Component->GetComponentType() != ComponentType.Window) return false;
        var agent = AgentAchievement.Instance();
        return agent is not null && agent->AddonId == addon->Id && gui.FindAgentInterface("Achievement").Address == (nint)agent;
    }

    private void BeforeUpdate(AtkUnitBase* addon)
    {
        if (bound == (nint)addon) RestoreContent(addon);
    }

    private void BeforeReceiveEvent(AddonEvent _, AddonArgs args)
    {
        if (!searchOpen || bound != args.Addon.Address || args is not AddonReceiveEventArgs received || received.AtkEvent == 0) return;
        var type = (AtkEventType)received.AtkEventType;
        if (type is not (AtkEventType.ButtonClick or AtkEventType.MouseDown)) return;
        var addon = (AtkUnitBase*)bound;
        var target = ((AtkEvent*)received.AtkEvent)->Node;
        // Restore before the game's own tab callback, so its newly selected page stays selected.
        for (var depth = 0; target is not null && depth < 16; depth++, target = target->ParentNode)
            if (target == addon->GetNodeById(2)) { CloseSearch(addon); return; }
    }

    private void Update(AtkUnitBase* addon)
    {
        if (disposed) return;
        try { UpdateCore(addon); }
        catch (Exception exception)
        {
            Detach(addon); Failed = true; Diagnostic = "Achievement search update failed";
            log.Error(exception, "Achievement search stopped; original achievement screen restored");
        }
    }

    private void UpdateCore(AtkUnitBase* addon)
    {
        if (!Ready || !Available || Failed || !addon->IsVisible)
        { if (bound == (nint)addon) Detach(addon); return; }
        // An update/event must not carry a search or pending click across a session boundary,
        // even when addon callbacks precede the Framework polling callback on that frame.
        if (!sessionReady || player.ContentId != character || client.TerritoryType != territory)
        { if (bound == (nint)addon) Detach(addon); return; }
        if (!Shape(addon))
        {
            if (bound == (nint)addon) Detach(addon);
            Failed = true; Diagnostic = "Achievement live layout/agent mismatch";
            log.Warning("Achievement search unavailable: {Diagnostic}", Diagnostic);
            return;
        }
        if (bound != 0 && bound != (nint)addon) throw new InvalidOperationException("Achievement lifetime changed");
        if (bound == 0) Attach(addon);
        if (openRequested)
        {
            openRequested = false;
            if (!searchOpen)
            { panel!.AttachNode(addon); resultsAttached = true; panel.IsVisible = true; searchOpen = true; }
            AtkStage.Instance()->TooltipManager.HideTooltip(addon->Id);
            focusRequested = true; ApplyResults(addon); collisions.Request(addon);
        }
        if (closeRequested) { CloseSearch(addon); closeRequested = false; }
        if (resetRequested) { ClearSearch(addon); resetRequested = false; }
        if (pendingOpen != 0)
        {
            var id = pendingOpen; pendingOpen = 0;
            // Retain the original achievement ID; a recycled result row is never a native row index.
            if (!matches.Any(entry => entry.Id == id)) return;
            CloseSearch(addon);
            if (Ready && Shape(addon) && data.GetExcelSheet<Achievement>().GetRowOrDefault(id) is { } row &&
                row.RowId == id && !row.Name.IsEmpty && row.AchievementCategory.RowId != 0)
                AgentAchievement.Instance()->OpenById(id);
            return;
        }
        if (language != config.UiLanguage)
        {
            language = config.UiLanguage;
            input!.PlaceholderString = Text(T.AchievementSearchPlaceholder);
            open!.String = Text(T.AchievementSearchOpen);
            clear!.String = Text(T.AchievementSearchClear);
            back!.String = Text(T.AchievementSearchBack);
            ApplyResults(addon);
        }
        if (!searchOpen) return;
        if (focusRequested)
        {
            focusRequested = false;
            // The outer component owner is not the editable hit node. Keep keyboard focus on our own collision node.
            AtkStage.Instance()->AtkInputManager->SetFocus((AtkResNode*)input!.CollisionNode.Node, addon, 0);
        }
        // Read back the native edit buffer as well; callbacks are an acceleration, not the only source of input.
        var edited = input!.String.ExtractText();
        if (edited != query) { query = edited; searchAfter = Environment.TickCount64 + 150; }
        if (query != appliedQuery && Environment.TickCount64 >= searchAfter)
        {
            matches = index!.Search(query); appliedQuery = query;
            nextCompletionRead = 0; ReadCompletion();
            ApplyResults(addon);
            results!.ResetScroll();
        }
        else if (Environment.TickCount64 >= nextCompletionRead && ReadCompletion()) ApplyResults(addon);
        input.ShowLimitText = false;
        results!.Update();
        if (!SuppressContent(addon)) throw new InvalidDataException("Achievement content tree changed");
        collisions.Request(addon);
#if DEBUG
        TraceInput(addon);
#endif
    }

    private void Attach(AtkUnitBase* addon)
    {
        index ??= new(AchievementCatalog.Build(data.GetExcelSheet<Achievement>()));
        if (index.Count == 0) throw new InvalidDataException("Achievement catalog is empty");
        bound = (nint)addon;
        open = new AchievementSearchButton { Position = new(748, 62), Size = new(128, 26), OnClick = () => openRequested = true };
        open.AttachNode(addon);
        panel = new ResNode { Position = new(80, 94), Size = new(810, 508), IsVisible = false };
        input = new SearchInputNode { Position = new(0, 0), Size = new(594, 28),
            ShowLimitText = false, EnableCompletion = false, AutoSelectAll = false };
        // KTK's MaxCharacters property only writes the copied data field. The native setters
        // also configure the input buffers and byte/line limits used by the edit handler.
        input.Component->SetMaxByte(512);
        input.Component->SetMaxChar(128);
        input.Component->SetMaxLine(1);
        input.ShowLimitText = false;
        input.PlaceholderStringId = 0;
        input.OnInputReceived = value => { query = value.ExtractText(); searchAfter = Environment.TickCount64 + 150; };
        input.OnInputComplete = value => { query = value.ExtractText(); searchAfter = 0; };
        input.OnEscapeEntered = () => closeRequested = true;
        input.CollisionNode.AddEvent(AtkEventType.MouseDown, (_, _, _, _, eventData) =>
        {
            if (eventData is not null && eventData->MouseData.ButtonId == 0) focusRequested = true;
        });
        input.AttachNode(panel);
        clear = new AchievementSearchButton { Position = new(602, 0), Size = new(100, 28), OnClick = () => resetRequested = true };
        clear.AttachNode(panel);
        back = new AchievementSearchButton { Position = new(710, 0), Size = new(100, 28), OnClick = () => closeRequested = true };
        back.AttachNode(panel);
        summary = new TextNode { Position = new(4, 40), Size = new(796, 20), FontSize = 13,
            TextColor = AchievementResultNode.BodyInk, TextFlags = TextFlags.Ellipsis };
        summary.AttachNode(panel);
        // The entire search panel is detached while closed; no pooled collision covers the original UI.
        results = new() { Position = new(0, 66), Size = new(810, 430), OptionsList = [], AutoResetScroll = false,
            OnItemSelected = row => { if (row is not null) pendingOpen = row.Id; } };
        results.NoResultsTextNode.TextColor = AchievementResultNode.BodyInk;
        results.NoResultsTextNode.RemoveTextFlags(TextFlags.Emboss);
        results.NoResultsTextNode.FontSize = 14;
        results.NoResultsTextNode.TextFlags = TextFlags.MultiLine | TextFlags.WordWrap;
        results.AttachNode(panel);
        language = ""; collisions.Request(addon);
#if DEBUG
        log.Information("Achievement search attached: Catalog={Count}; MaxByte={Bytes}; MaxChar={Characters}; MaxLine={Lines}",
            index.Count, input.Component->ComponentTextData.MaxByte, input.Component->ComponentTextData.MaxChar, input.Component->ComponentTextData.MaxLine);
#endif
    }

    private void ApplyResults(AtkUnitBase* addon)
    {
        if (results is null || summary is null) return;
        results.OptionsList = matches.Select(entry =>
        {
            var rewards = new List<string>();
            if (entry.Title.Length > 0) rewards.Add(Text(T.AchievementSearchTitle, entry.Title));
            if (entry.Reward.Length > 0) rewards.Add(Text(T.AchievementSearchReward, entry.Reward));
            var rewardText = string.Join(" · ", rewards);
            var completed = completion.GetValueOrDefault(entry.Id);
            var status = Text(completed switch { true => T.AchievementComplete, false => T.AchievementIncomplete, _ => T.AchievementCompletionUnknown });
            return new AchievementResult(entry.Id, entry.Icon, entry.Name, entry.Description,
                rewardText,
                Text(T.AchievementSearchPoints, entry.Points), entry.Category, completed, status, appearance!);
        }).ToList();
        var empty = string.IsNullOrWhiteSpace(appliedQuery);
        summary.String = Text(empty ? T.AchievementSearchStart : T.AchievementSearchCount, matches.Count);
        results.NoResultsTextNode.String = Text(empty ? T.AchievementSearchHint : T.AchievementSearchEmpty);
        results.ClearSelection(); collisions.Request(addon);
    }

    // Public received-list API only. An unloaded or unreadable list is never evidence of incompletion.
    private bool ReadCompletion()
    {
        nextCompletionRead = Environment.TickCount64 + 500;
        var next = matches.ToDictionary(entry => entry.Id, _ => (bool?)null);
        try
        {
            if (unlocks.IsAchievementListLoaded)
            {
                var sheet = data.GetExcelSheet<Achievement>();
                foreach (var entry in matches)
                    if (sheet.GetRowOrDefault(entry.Id) is { } row && row.Name.ExtractText() == entry.Name)
                        next[entry.Id] = unlocks.IsAchievementComplete(row);
                if (!unlocks.IsAchievementListLoaded)
                    foreach (var id in next.Keys) next[id] = null;
            }
            completionReadFailed = false;
        }
        catch (Exception exception)
        {
            foreach (var id in next.Keys) next[id] = null;
            if (!completionReadFailed) log.Warning(exception, "Achievement completion unavailable; results retain Unknown");
            completionReadFailed = true;
        }
        var changed = completion.Count != next.Count || next.Any(pair => !completion.TryGetValue(pair.Key, out var value) || value != pair.Value);
        completion = next;
        return changed;
    }

    private void ClearSearch(AtkUnitBase* addon)
    {
        input?.ClearFocus();
        if (input is not null) input.String = "";
        query = appliedQuery = ""; matches = []; pendingOpen = 0; searchAfter = 0;
        completion.Clear(); nextCompletionRead = 0; completionReadFailed = false;
        if (results is not null) results.OptionsList = [];
        if (searchOpen) { ApplyResults(addon); focusRequested = true; }
    }

    private void CloseSearch(AtkUnitBase* addon)
    {
        searchOpen = false;
        ClearSearch(addon); RestoreContent(addon);
        if (panel is not null && resultsAttached) { panel.IsVisible = false; panel.DetachNode(); resultsAttached = false; }
        openRequested = focusRequested = resetRequested = closeRequested = false;
        collisions.Request(addon);
    }

    // Walk only live nodes owned by the original three content roots, including component collision nodes.
    private static bool CollectContent(AtkUnitBase* addon, out HashSet<nint> nodes)
    {
        nodes = [];
        var uld = &addon->UldManager;
        if (uld->NodeListCount > 2048 || uld->NodeList is null) return false;
        var roots = AchievementLayout.ContentRoots.Select(id => (nint)addon->GetNodeById(id)).ToHashSet();
        if (roots.Contains(0)) return false;
        var components = new Queue<nint>();
        for (var i = 0; i < uld->NodeListCount; i++)
        {
            var node = uld->NodeList[i];
            var parent = node;
            for (var depth = 0; parent is not null && depth < 64; depth++, parent = parent->ParentNode)
                if (roots.Contains((nint)parent))
                {
                    nodes.Add((nint)node);
                    if ((int)node->Type >= 1000) components.Enqueue((nint)((AtkComponentNode*)node)->Component);
                    break;
                }
        }
        var visited = new HashSet<nint>();
        while (components.TryDequeue(out var address))
        {
            if (address == 0) return false;
            if (!visited.Add(address)) continue;
            if (visited.Count > 1024) return false;
            var nested = &((AtkComponentBase*)address)->UldManager;
            if (nested->NodeListCount > 2048 || (nested->NodeListCount > 0 && nested->NodeList is null)) return false;
            for (var i = 0; i < nested->NodeListCount; i++)
            {
                var node = nested->NodeList[i];
                if (node is null || !nodes.Add((nint)node)) continue;
                if (nodes.Count > 8192) return false;
                if ((int)node->Type >= 1000) components.Enqueue((nint)((AtkComponentNode*)node)->Component);
            }
        }
        return true;
    }

    private bool SuppressContent(AtkUnitBase* addon)
    {
        if (!CollectContent(addon, out var nodes)) return false;
        foreach (var address in nodes)
        {
            var node = (AtkResNode*)address;
            inputFlags.TryAdd(address, node->NodeFlags & MouseFlags);
            node->NodeFlags &= ~MouseFlags;
        }
        foreach (var id in AchievementLayout.ContentRoots)
        {
            var node = addon->GetNodeById(id);
            visibility.TryAdd(id, ((nint)node, (node->NodeFlags & NodeFlags.Visible) != 0));
            node->ToggleVisibility(false);
        }
        return true;
    }

    private void RestoreContent(AtkUnitBase* addon)
    {
        if (visibility.Count == 0 && inputFlags.Count == 0) return;
        // Refresh can replace pooled renderers. Never dereference a saved address unless it is still live.
        if (CollectContent(addon, out var live))
            foreach (var address in live)
                if (inputFlags.TryGetValue(address, out var flags))
                {
                    var node = (AtkResNode*)address;
                    node->NodeFlags = (node->NodeFlags & ~MouseFlags) | flags;
                }
        foreach (var (id, state) in visibility)
        {
            var node = addon->GetNodeById(id);
            if (node is not null && (nint)node == state.Node) node->ToggleVisibility(state.Visible);
        }
        inputFlags.Clear(); visibility.Clear(); collisions.Request(addon);
    }

    private void Detach(AtkUnitBase* addon)
    {
        if (bound != (nint)addon) return;
        CloseSearch(addon);
        panel?.Dispose(); panel = null;
        results = null; summary = null; clear = back = null; input = null;
        open?.Dispose(); open = null;
        collisions.Request(addon); collisions.Clear();
        bound = 0; language = ""; resetRequested = false;
    }

    public void Dispose()
    {
        disposed = true; framework.Update -= Poll;
        lifecycle.UnregisterListener(BeforeReceiveEvent);
        controller.Dispose();
        if (bound != 0) Detach((AtkUnitBase*)bound);
        collisions.Dispose(); index = null;
    }

#if DEBUG
    private void TraceInput(AtkUnitBase* addon)
    {
        if (Environment.TickCount64 - lastTraceTick < 1000 || input is null || open is null) return;
        lastTraceTick = Environment.TickCount64;
        var hit = false;
        if (addon->CollisionNodeList is not null && addon->CollisionNodeListCount < 4096)
            for (var i = 0; i < addon->CollisionNodeListCount; i++)
                hit |= (nint)addon->CollisionNodeList[i] == (nint)input.CollisionNode.Node;
        var knownComplete = completion.Values.Count(value => value == true);
        var knownIncomplete = completion.Values.Count(value => value == false);
        var trace = $"Open={searchOpen}; InputCollision={hit}; Focused={input.IsFocused}; Characters={query.Length}; Results={matches.Count}; Complete={knownComplete}; Incomplete={knownIncomplete}; Unknown={completion.Count - knownComplete - knownIncomplete}";
        if (trace == lastTrace) return;
        lastTrace = trace;
        log.Information("Achievement search input: {State}", trace);
    }
#endif
}

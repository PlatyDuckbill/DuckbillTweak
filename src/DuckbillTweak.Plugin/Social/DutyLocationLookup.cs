using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using DuckbillTweak.Core.Social;
using DuckbillTweak.Plugin.UI;
using Lumina.Excel.Sheets;
using T = DuckbillTweak.Plugin.UI.TextKey;
using OnlineStatus = FFXIVClientStructs.FFXIV.Client.UI.Info.InfoProxyCommonList.CharacterData.OnlineStatus;

namespace DuckbillTweak.Plugin.Social;

/// <summary>Resolves already received locations while hovering a social list's location cell.</summary>
internal sealed class DutyLocationLookup : IDisposable
{
    private sealed record Preview(DutyLocationResult Result, long Tick);
    private sealed record MouseCapture(bool Captured, long Tick);
    private readonly IFramework framework;
    private readonly IClientState client;
    private readonly IPlayerState player;
    private readonly ICondition conditions;
    private readonly Configuration config;
    private readonly IPluginLog log;
    private readonly IReadOnlyDictionary<uint, DutyLocationArea> areas;
    private readonly SocialLocationHoverReader reader;
    private bool disposed, wasEnabled;
    private ulong character;
    private uint territory;
    private long lastRead, hoverStarted;
    private SocialLocationHover? hovered;
    private Preview? preview;
    private MouseCapture? mouseCapture;
#if DEBUG
    private string lastTrace = "";
    private long lastTraceTick;
#endif
    public bool Available => reader.Available;
    public bool Failed { get; private set; }
    public string Diagnostic => !Available ? "SocialList ULD location/name layout changed" : Failed
        ? "Social location hover failed" : reader.Diagnostic;

    public DutyLocationLookup(IFramework framework, IClientState client, IPlayerState player,
        ICondition conditions, IGameGui gui, IDataManager data, Configuration config, IPluginLog log)
    {
        this.framework = framework; this.client = client; this.player = player;
        this.conditions = conditions; this.config = config; this.log = log;
        areas = DutyLocationCatalog.Build(data.GetExcelSheet<TerritoryType>(), data.GetExcelSheet<ContentFinderCondition>());
        reader = new(gui, data);
        log.Information("Duty location hover initialized: Available={Available}; {Diagnostic}", Available, Diagnostic);
        framework.Update += Update;
    }

    private void Update(IFramework _)
    {
        if (disposed) return;
        var enabled = config.DutyLocationLookup && Available && !Failed && client.IsLoggedIn && player.IsLoaded &&
            !conditions[ConditionFlag.BetweenAreas] && !conditions[ConditionFlag.BetweenAreas51];
        var nextCharacter = enabled ? player.ContentId : 0;
        var nextTerritory = enabled ? client.TerritoryType : 0;
        if (enabled != wasEnabled || nextCharacter != character || nextTerritory != territory)
        { Clear(); wasEnabled = enabled; character = nextCharacter; territory = nextTerritory; }
        if (!enabled) return;
        var now = Environment.TickCount64;
        if (now - lastRead < 50) return;
        lastRead = now;
        try
        {
            var capture = Volatile.Read(ref mouseCapture);
            var current = capture is { Captured: true } && now - capture.Tick < 250 ? null : reader.Read(player.ContentId);
            if (current is null)
            { hovered = null; hoverStarted = 0; Volatile.Write(ref preview, null); }
            else
            {
                if (hovered != current)
                { hovered = current; hoverStarted = now; Volatile.Write(ref preview, null); }
                if (now - hoverStarted >= 250)
                {
                    var state = (OnlineStatus)current.State;
                    var unavailable = current.HasLocationData && (state == OnlineStatus.Offline ||
                        (state & (OnlineStatus.Disconnected | OnlineStatus.NotFound | OnlineStatus.OfflineExd |
                            OnlineStatus.WaitingForFriendListApproval)) != 0);
                    var observation = new DutyLocationObservation(current.Territory, state.HasFlag(OnlineStatus.InDuty),
                        state.HasFlag(OnlineStatus.SharingDuty), state.HasFlag(OnlineStatus.SimilarDuty), territory,
                        conditions[ConditionFlag.BoundByDuty]);
                    var result = unavailable || !current.HasLocationData ? new DutyLocationResult(DutyLocationKind.Unknown, DutyLocationBasis.None, "", [])
                        : DutyLocationResolver.Resolve(observation, areas);
                    var dutyStatus = current.HasLocationData &&
                        (state & (OnlineStatus.InDuty | OnlineStatus.SharingDuty | OnlineStatus.SimilarDuty)) != 0;
                    var show = !unavailable && result.Kind != DutyLocationKind.OutsideDuty &&
                        (result.Kind != DutyLocationKind.Unknown || dutyStatus);
                    Volatile.Write(ref preview, show ? new(result, now) : null);
                }
            }
#if DEBUG
            var idle = current is null && reader.LastRead is "Idle" or "WindowUnfocused" or "NoCollisionOwner" or "OutsideLocationCellOrCovered" or "GameUiHidden";
            var trace = idle ? "Idle" : $"{reader.LastRead}; Source={current?.Source ?? "none"}; Territory={current?.Territory ?? 0}; Ready={Volatile.Read(ref preview) is not null}";
            if (trace != lastTrace && now - lastTraceTick >= 1000)
            { lastTrace = trace; lastTraceTick = now; log.Information("Duty location hover: {State}", trace); }
#endif
        }
        catch (Exception exception)
        {
            Failed = true; Clear();
            log.Error(exception, "Duty location hover stopped; original social lists preserved");
        }
    }

    public void Draw()
    {
        var captured = ImGui.GetIO().WantCaptureMouse;
        Volatile.Write(ref mouseCapture, new(captured, Environment.TickCount64));
        var current = Volatile.Read(ref preview);
        if (disposed || captured || !config.DutyLocationLookup || current is null || Environment.TickCount64 - current.Tick > 250) return;
        // Framework supplies managed results only; no game data, pointers, sheets or files are read in Draw.
        var result = current.Result;
        if (result.Kind == DutyLocationKind.OutsideDuty) return;
        var font = ImGui.GetFontSize();
        var columns = result.Duties.Count > 12 ? 2 : 1;
        var width = Math.Min(font * (columns == 2 ? 46 : 27), ImGui.GetIO().DisplaySize.X * .85f);
        using var theme = new ThemeScope(ThemeScope.IsLight(config.Theme), config.ThemeBrightness, config.ThemeDepth, config.ThemeTransparency);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(font * .5f, font * .4f));
        ImGui.BeginTooltip();
        try
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            try
            {
                if (result.Kind == DutyLocationKind.Unknown)
                {
                    ImGui.TextWrapped(UiText.Get(T.DutyLocationUnknown));
                    return;
                }
                if (result.Duties.Count > 1)
                    UiWidgets.Secondary(result.Basis == DutyLocationBasis.SharedDuty ? T.DutyLocationEstimatedCandidates : T.DutyLocationCandidates);
                if (columns == 1)
                {
                    foreach (var duty in result.Duties)
                        ImGui.TextWrapped(result.Kind == DutyLocationKind.Estimated ? UiText.Get(T.DutyLocationEstimate, duty) : duty);
                }
                else if (ImGui.BeginTable("##DutyLocationCandidates", 2, ImGuiTableFlags.SizingStretchSame, new Vector2(width, 0)))
                {
                    try
                    {
                        var half = (result.Duties.Count + 1) / 2;
                        for (var row = 0; row < half; row++)
                        {
                            ImGui.TableNextRow(); ImGui.TableNextColumn(); ImGui.TextWrapped(result.Duties[row]);
                            ImGui.TableNextColumn();
                            if (row + half < result.Duties.Count) ImGui.TextWrapped(result.Duties[row + half]);
                        }
                    }
                    finally { ImGui.EndTable(); }
                }
            }
            finally { ImGui.PopTextWrapPos(); }
        }
        finally { ImGui.EndTooltip(); ImGui.PopStyleVar(); }
    }

    private void Clear()
    { hovered = null; hoverStarted = 0; lastRead = 0; Volatile.Write(ref preview, null); }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true; framework.Update -= Update; Clear();
        character = 0; territory = 0;
    }
}

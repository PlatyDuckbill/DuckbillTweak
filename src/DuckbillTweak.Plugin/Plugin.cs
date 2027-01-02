using System.Numerics;
using Dalamud.Interface.Windowing;
using DuckbillTweak.Plugin.UI;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using DuckbillTweak.Plugin.Chat;
using DuckbillTweak.Plugin.Combat;
using DuckbillTweak.Plugin.Emotes;
using DuckbillTweak.Plugin.Food;
using DuckbillTweak.Plugin.Loot;
using DuckbillTweak.Plugin.Native;
using DuckbillTweak.Plugin.Shops;
using DuckbillTweak.Plugin.Social;
using KamiToolKit;

namespace DuckbillTweak.Plugin;

public sealed class Plugin : IAsyncDalamudPlugin
{
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commands;
    private readonly IFramework framework;
    private readonly IClientState client;
    private readonly IPluginLog log;
    private readonly IGameGui gui;
    private readonly IPartyList party;
    private readonly IAddonEventManager events;
    private readonly IAddonLifecycle addonLifecycle;
    private readonly IContextMenu contextMenu;
    private readonly IChatGui chat;
#if DEBUG
    private readonly PositionalProbe probe;
    private readonly EmoteProbe emoteProbe;
    private readonly EmoteSyncExperiment emoteSync;
#endif
    private readonly IGameInteropProvider interop;
    private readonly IFlyTextGui flyText;
    private readonly IObjectTable objects;
    private readonly IPlayerState playerState;
    private readonly IUnlockState unlocks;
    private readonly ITextureProvider textures;
    private readonly IDataManager data;
    private readonly ICondition conditions;
    private readonly ITargetManager targets;
    private readonly Configuration config;
    private readonly MerchantService merchants;
    private readonly OwnershipExporter ownershipExporter;
    private readonly LootService loot;
    private readonly List<string> registeredCommands = [];
    private readonly ISigScanner scanner;
    private readonly WindowSystem windows = new("DuckbillTweak");
    private SettingsWindow? settings;
    private ChangelogWindow? changelog;
    private NativeCurrencyAddon? currency;
    private NativeLootAddon? lootPopup;
    private NativeShopController? shop;
    private readonly List<NativeExchangeController> exchanges = [];
    private NativeLootInteraction? lootInteraction;
    private NativePvpBubbles? bubbles;
    private NativeBubbleOrder? bubbleOrder;
    private PositionalFlyText? positional;
    private EmoteFollow? emoteFollow;
    private EmoteStatusObserver? emoteStatus;
    private NativeEmoteStatus? nativeEmoteStatus;
    private FoodReminder? food;
    private NativeFoodReadyCheck? foodReadyCheck;
    private readonly IToastGui toast;
    private bool toolkitInitialized;
    private bool disposed;
    private FeatureStatuses? featureStatuses;
    private readonly IPartyFinderGui partyFinderGui;
    private PartyFinderPreview? partyFinderPreview;
    private NativeCameraWheelZoom? cameraWheelZoom;
    private DutyLocationLookup? dutyLocationLookup;
    private NativeAchievementSearch? achievementSearch;
    private ChatItemCount? chatItemCount;
    private readonly IGameInventory inventory;
    private readonly IKeyState keys;
    private string pvpContractReason = "", exchangeContractReason = "";
    private bool exchangeContractAvailable;

    // Framework copies current runtime facts. Draw only reads this immutable managed snapshot.
    private void UpdateFeatureStatuses(IFramework _)
    {
        if (disposed) return;
        ownershipExporter.Update(config.OwnershipExport);
        FeatureStatus Status(bool enabled, Func<FeatureStatus> current) => !enabled ? new(FeatureState.Off)
            : !client.IsLoggedIn ? new(FeatureState.LoginRequired)
            : conditions[Dalamud.Game.ClientState.Conditions.ConditionFlag.BetweenAreas] || conditions[Dalamud.Game.ClientState.Conditions.ConditionFlag.BetweenAreas51]
                ? new(FeatureState.Loading) : current();
        var foodStatus = Status(config.FoodReminder, () => food is null ? new(FeatureState.InitializationFailed)
            : food.ObservationFailed ? new(FeatureState.ObservationFailed)
            : foodReadyCheck?.ObservationFailed == true ? new(FeatureState.ReadyCheckFailed)
            : client.IsPvP ? new(FeatureState.ExcludedArea)
            : food.Ready ? new(FeatureState.Observing) : new(FeatureState.WaitingFood));
        var positionalStatus = Status(config.PositionalFlyText, () => positional?.Available != true ? new(FeatureState.ContractUnavailable, positional?.UnavailableReason ?? "NotInitialized")
            : client.IsPvP || !positional.AreaAllowed ? new(FeatureState.ExcludedArea)
            : positional.IsActive ? new(FeatureState.Observing) : new(FeatureState.NoActions));
        var pvpStatus = Status(config.PvpBubbles, () => bubbles?.Available != true ? new(FeatureState.ContractUnavailable, pvpContractReason)
            : bubbles.PatchFailed ? new(FeatureState.PvpPatchFailed)
            : bubbles.IsActive ? new(FeatureState.Observing) : new(FeatureState.PvpOnly));
        var shopStatus = Status(config.MerchantTools, () => !exchangeContractAvailable ? new(FeatureState.ShopPartial, exchangeContractReason) : new(FeatureState.Ready));
        var lootStatus = Status(config.LootRolls, () => new(FeatureState.Ready));
        var emoteStatus = Status(config.EmoteFollow, () => emoteFollow is null ? new(FeatureState.InitializationFailed)
            : conditions[Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat] ? new(FeatureState.CombatBlocked)
            : new(emoteFollow.SyncInProgress ? FeatureState.Syncing : FeatureState.WaitingEmote));
        var emoteHudStatus = Status(config.EmoteStatusIcons, () => nativeEmoteStatus is null ? new(FeatureState.InitializationFailed)
            : !nativeEmoteStatus.Available ? new(FeatureState.ContractUnavailable, nativeEmoteStatus.Diagnostic)
            : nativeEmoteStatus.HasFailure ? new(FeatureState.HudPartial, nativeEmoteStatus.Diagnostic)
            : new(nativeEmoteStatus.WaitingSlot ? FeatureState.HudFull : FeatureState.Ready));
        var finderStatus = Status(config.PartyFinderPreview, () => partyFinderPreview is null ? new(FeatureState.InitializationFailed)
            : !partyFinderPreview.Available ? new(FeatureState.ContractUnavailable, partyFinderPreview.Diagnostic)
            : conditions[Dalamud.Game.ClientState.Conditions.ConditionFlag.BoundByDuty] ? new(FeatureState.ExcludedArea)
            : partyFinderPreview.ObservationFailed ? new(FeatureState.ObservationFailed, partyFinderPreview.Diagnostic) : new(FeatureState.Ready));
        var destinationStatus = Status(config.PartyFinderDestination, () => partyFinderPreview is null ? new(FeatureState.InitializationFailed)
            : !partyFinderPreview.DestinationAvailable ? new(FeatureState.ContractUnavailable, partyFinderPreview.DestinationDiagnostic)
            : conditions[Dalamud.Game.ClientState.Conditions.ConditionFlag.BoundByDuty] ? new(FeatureState.ExcludedArea)
            : partyFinderPreview.DestinationFailed ? new(FeatureState.ObservationFailed, partyFinderPreview.DestinationDiagnostic) : new(FeatureState.Ready));
        var cameraStatus = Status(config.CameraWheelZoom, () => cameraWheelZoom?.Status ?? new(FeatureState.InitializationFailed));
        var dutyLocationStatus = Status(config.DutyLocationLookup, () => dutyLocationLookup is null ? new(FeatureState.InitializationFailed)
            : !dutyLocationLookup.Available ? new(FeatureState.ContractUnavailable, dutyLocationLookup.Diagnostic)
            : dutyLocationLookup.Failed ? new(FeatureState.ObservationFailed, dutyLocationLookup.Diagnostic) : new(FeatureState.Ready));
        var itemCountStatus = Status(config.ChatItemCount, () => chatItemCount is null ? new(FeatureState.InitializationFailed)
            : !chatItemCount.Available ? new(FeatureState.ContractUnavailable, chatItemCount.Diagnostic)
            : chatItemCount.Failed ? new(FeatureState.ObservationFailed, chatItemCount.Diagnostic) : new(FeatureState.Ready));
        var achievementStatus = Status(config.AchievementSearch, () => achievementSearch is null ? new(FeatureState.InitializationFailed)
            : !achievementSearch.Available ? new(FeatureState.ContractUnavailable, achievementSearch.Diagnostic)
            : achievementSearch.Failed ? new(FeatureState.ObservationFailed, achievementSearch.Diagnostic) : new(FeatureState.Ready));
        Volatile.Write(ref featureStatuses, new(foodStatus, positionalStatus, pvpStatus, shopStatus, lootStatus, emoteStatus, emoteHudStatus,
            finderStatus, destinationStatus, cameraStatus, dutyLocationStatus, itemCountStatus, achievementStatus, Environment.TickCount64));
    }

    public Plugin(IDalamudPluginInterface pluginInterface, ICommandManager commands, IDataManager data,
        IUnlockState unlocks, IGameInventory inventory, IClientState client, IPlayerState player,
        ICondition conditions, ITargetManager target, IGameGui gameGui, IFramework framework,
        IPluginLog log, IChatGui chat, IPartyList party, IAddonEventManager events, IAddonLifecycle addonLifecycle, IContextMenu contextMenu,
        IGameInteropProvider interop, IFlyTextGui flyText, IObjectTable objects, ISigScanner scanner, IToastGui toast, ITextureProvider textures, IPartyFinderGui partyFinderGui, IKeyState keys)
    {
        this.scanner = scanner;
        this.partyFinderGui = partyFinderGui;
        this.inventory = inventory; this.keys = keys;
        this.toast = toast;
        this.pluginInterface = pluginInterface; this.commands = commands; this.framework = framework;
        this.client = client; this.log = log; this.gui = gameGui; this.party = party; this.events = events;
        playerState = player; this.unlocks = unlocks;
        this.textures = textures;
        this.addonLifecycle = addonLifecycle;
        this.contextMenu = contextMenu;
        this.chat = chat; this.interop = interop; this.flyText = flyText; this.objects = objects; this.data = data; this.conditions = conditions; this.targets = target;
#if DEBUG
        probe = new(interop, flyText, objects, data, log, framework);
        emoteProbe = new(framework, objects, target, log);
        emoteSync = new(framework, objects, target, chat, log);
#endif
        config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        if (config.Version is < 1 or > 3) throw new InvalidOperationException("Unsupported configuration version.");
        config.Version = 3;
        config.LastSeenChangelogVersion ??= "";
        config.Theme = ThemeScope.IsLight(config.Theme) ? "pearl" : "smoke";
        config.ThemeBrightness = GameThemePalette.NormalizeBrightness(config.ThemeBrightness);
        config.ThemeDepth = GameThemePalette.NormalizeDepth(config.ThemeDepth);
        config.ThemeTransparency = GameThemePalette.NormalizeTransparency(config.ThemeTransparency);
        config.UiLanguage = config.UiLanguage == "en" ? "en" : "ko";
        // The read-only implementation starts disabled even if the withdrawn event-based build was enabled.
        var migrateChatPreview = config.PartyFinderPreviewVersion != 1;
        if (migrateChatPreview) { config.PartyFinderPreview = false; config.PartyFinderPreviewVersion = 1; }
        if (MigratePositionalDisplay(config) || migrateChatPreview) pluginInterface.SavePluginConfig(config);
        merchants = new(data, unlocks, inventory, client, player, conditions, target, gameGui, framework, log, config, pluginInterface);
        ownershipExporter = new(data, unlocks, inventory, client, player, conditions, pluginInterface, log);
        try { loot = new(chat, data, client, player, party, framework, config, log); }
        catch { merchants.Dispose(); throw; }
    }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            // No global DLL/game gate: Dalamud decides loadability, and each feature checks its own contract.
            // Executable-specific code (PvP patch, currency exchange fields) is resolved from KR signatures in the
            // running game; a failed contract disables only its own feature.
            var environment = await Task.Run(NativeEnvironment.Inspect, cancellationToken);
            log.Information("{Environment}", environment.Diagnostic);
            var code = await Task.Run(() => NativeRuntimeCode.Inspect(scanner), cancellationToken);
            pvpContractReason = code.Pvp.Reason;
            exchangeContractReason = $"ShopExchangeCurrency: {code.Exchange.Reason}; ShopExchangeItem: {code.ExchangeItem.Reason}";
            exchangeContractAvailable = code.Exchange.Available && code.ExchangeItem.Available;
            log.Information("Native code contract: PvpBubbles={Pvp} ({PvpReason}); ShopExchangeCurrency={Exchange} ({ExchangeReason})",
                code.Pvp.Available, code.Pvp.Reason, code.Exchange.Available, code.Exchange.Reason);
            toolkitInitialized = true;
            await KamiToolKitLibrary.InitializeAsync(pluginInterface);
            await framework.Run(() =>
            {
                merchants.NativeOwnershipEnabled = true;
                loot.NativeObservationEnabled = true;
                bubbles = new(framework, client, log, config, code.Pvp);
                positional = new(interop, framework, flyText, objects, client, data, log, config);
                currency = new NativeCurrencyAddon(merchants) { InternalName = "DuckbillTweakCurrency", Title = "필요 재화", Size = new Vector2(760, 586) };
                lootPopup = new NativeLootAddon(loot, config) { InternalName = "DuckbillTweakRolls", Title = "입찰 현황", Size = new Vector2(420, 420) };
                shop = new(merchants, currency, log, addonLifecycle);
                exchanges.Add(new("InclusionShop", merchants, currency, log, addonLifecycle));
                if (code.ExchangeItem.Value is { } itemLayout)
                    exchanges.Add(new("ShopExchangeItem", merchants, currency, log, addonLifecycle, itemLayout: itemLayout));
                else log.Warning("ShopExchangeItem tools disabled: {Reason}", code.ExchangeItem.Reason);
                log.Information("ShopExchangeItem code contract: {Available} ({Reason})", code.ExchangeItem.Available, code.ExchangeItem.Reason);
                // The compact row map, page count, records and selected tab are addon fields read from KR instructions.
                if (code.Exchange.Value is { } layout) exchanges.Add(new("ShopExchangeCurrency", merchants, currency, log, addonLifecycle, layout));
                else log.Warning("ShopExchangeCurrency tools disabled: {Reason}", code.Exchange.Reason);
                lootInteraction = new(events, addonLifecycle, contextMenu, gui, config, lootPopup, log);
                bubbleOrder = new(framework, client, log);
                try { partyFinderPreview = new(partyFinderGui, framework, client, playerState, conditions, gui, data, config, log,
                    code.ChatText, interop, code.PartyFinderQuery, textures, chat, code.ChatRefresh, toast); }
                catch (Exception exception) { log.Error(exception, "Read-only Party Finder preview initialization failed; other features remain active"); }
                try { cameraWheelZoom = new(framework, client, conditions, interop, config, log); }
                catch (Exception exception) { log.Error(exception, "Camera wheel adjustment initialization failed; other features remain active"); }
                try { dutyLocationLookup = new(framework, client, playerState, conditions, gui, data, config, log); }
                catch (Exception exception) { log.Error(exception, "Duty location lookup initialization failed; other features remain active"); }
                try { achievementSearch = new(framework, client, playerState, conditions, gui, data, unlocks, config, log, addonLifecycle); }
                catch (Exception exception) { log.Error(exception, "Achievement search initialization failed; other features remain active"); }
                try { chatItemCount = new(framework, client, playerState, conditions, gui, keys, inventory, addonLifecycle,
                    pluginInterface, interop, config, log, code.ChatRefresh); }
                catch (Exception exception) { log.Error(exception, "Chat item count initialization failed; other features remain active"); }
                emoteFollow = new(contextMenu, framework, objects, client, targets, conditions, data, chat, log, config, Save);
                try
                {
                    emoteStatus = new(framework, client, playerState, objects, targets, unlocks, data, conditions, config);
                    nativeEmoteStatus = new(framework, gui, emoteStatus, config, log, textures);
                }
                catch (Exception exception)
                {
                    nativeEmoteStatus?.Dispose(); emoteStatus?.Dispose(); nativeEmoteStatus = null; emoteStatus = null;
                    log.Error(exception, "Emote status HUD initialization failed; other features remain active");
                }
                try
                {
                    food = new(framework, client, objects, party, conditions, data, chat, toast, log, config);
                    foodReadyCheck = new(food, log, framework, gui);
                }
                catch (Exception exception)
                {
                    foodReadyCheck?.Dispose(); food?.Dispose(); foodReadyCheck = null; food = null;
                    log.Error(exception, "Food reminder initialization failed; other features remain active");
                }
            });
            changelog = new ChangelogWindow(config, ChangeSettings);
            settings = new SettingsWindow(config, ChangeSettings, () => changelog.Open(), () => changelog.IsUnread,
                bubbles?.Available == true, code.Exchange.Available, positional?.Available == true, food is not null, DrawGameIcon,
                () => Volatile.Read(ref featureStatuses), () => ownershipExporter.Current,
                (path, scope, session) => _ = framework.Run(() =>
                {
                    if (!disposed && config.OwnershipExport) ownershipExporter.Start(path, scope, session);
                }));
            await framework.Run(() => { UpdateFeatureStatuses(framework); framework.Update += UpdateFeatureStatuses; });
            windows.AddWindow(settings);
            windows.AddWindow(changelog);
            pluginInterface.UiBuilder.Draw += Draw;
            foreach (var command in new[] { "/duckbilltweak", "/dbtw" })
            {
                if (!commands.AddHandler(command, new CommandInfo(OnCommand) { HelpMessage = "DuckbillTweak 기능 설정" }))
                    throw new InvalidOperationException($"Command already registered: {command}");
                registeredCommands.Add(command);
            }
            pluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
            pluginInterface.UiBuilder.OpenMainUi += OpenSettings;
        }
        catch { await DisposeAsync(); throw; }
    }

    private void Save() => pluginInterface.SavePluginConfig(config);
    // Public SeString renderer previews the same BitmapFontIcon used by the native FlyText.
    private static readonly IReadOnlyDictionary<uint, byte[]> IconPreviews = PositionalDisplaySettings.IconChoices
        .ToDictionary(icon => icon.Id, icon => new Dalamud.Game.Text.SeStringHandling.SeStringBuilder()
            .AddIcon((Dalamud.Game.Text.SeStringHandling.BitmapFontIcon)icon.Id).Build().Encode());
    private static void DrawGameIcon(uint id, Vector2 position)
    {
        if (IconPreviews.TryGetValue(id, out var encoded))
        {
            var parameters = new Dalamud.Interface.ImGuiSeStringRenderer.SeStringDrawParams
            {
                TargetDrawList = Dalamud.Bindings.ImGui.ImGui.GetWindowDrawList(),
                ScreenOffset = position,
                Font = Dalamud.Bindings.ImGui.ImGui.GetFont(),
                FontSize = Dalamud.Bindings.ImGui.ImGui.GetFontSize(),
            };
            Dalamud.Interface.Utility.ImGuiHelpers.SeStringWrapped(encoded, parameters);
        }
    }

    /// <summary>
    /// Moves positional/combo display values that still equal an earlier default or preset to the current ones.
    /// Values the user picked by hand are left alone. Returns true when anything changed.
    /// </summary>
    private static bool MigratePositionalDisplay(Configuration config)
    {
        var changed = false;
        if (PositionalDisplaySettings.PreviousDefaults.Contains((config.PositionalHitColor, config.PositionalMissColor)))
        {
            (config.PositionalHitColor, config.PositionalMissColor) = (PositionalDisplaySettings.DefaultHit, PositionalDisplaySettings.DefaultMiss);
            changed = true;
        }
        if (config.ComboFailColor == PositionalDisplaySettings.PreviousDefaultCombo)
        {
            config.ComboFailColor = PositionalDisplaySettings.DefaultCombo;
            changed = true;
        }
        var colors = (config.PositionalHitColor, config.PositionalMissColor, config.ComboFailColor);
        foreach (var (old, current) in PositionalDisplaySettings.PreviousPresets)
            if (colors == old)
            {
                (config.PositionalHitColor, config.PositionalMissColor, config.ComboFailColor) = current;
                changed = true;
                break;
            }
        foreach (var (old, current) in PositionalDisplaySettings.PreviousHitIcons)
            if (config.PositionalHitIcon == old) { config.PositionalHitIcon = current; changed = true; }
        foreach (var (old, current) in PositionalDisplaySettings.PreviousMissIcons)
            if (config.PositionalMissIcon == old) { config.PositionalMissIcon = current; changed = true; }
        return changed;
    }
    // All configuration writes stay on Framework, including saves from ImGui.
    // Pending callbacks cannot reopen screens or save after unload.
    private void ChangeSettings(Action<Configuration> change) => _ = framework.Run(() =>
    {
        if (disposed) return;
        change(config);
        try { Save(); if (settings is not null) settings.SaveFailed = false; }
        catch (Exception exception)
        {
            if (settings is not null) settings.SaveFailed = true;
            log.Error(exception, "Could not save settings");
        }
    });
    private void Draw()
    {
        if (disposed) return;
        UiText.English = config.UiLanguage == "en";
        var appearance = settings?.ResolveAppearance() ?? (Brightness: config.ThemeBrightness, Depth: config.ThemeDepth, Transparency: config.ThemeTransparency);
        using var theme = new ThemeScope(ThemeScope.IsLight(config.Theme), appearance.Brightness, appearance.Depth, appearance.Transparency);
        windows.Draw();
        partyFinderPreview?.Draw();
        dutyLocationLookup?.Draw();
    }
    private void OpenSettings() => _ = framework.Run(() => { if (!disposed && settings is not null) settings.IsOpen = true; });
    private void OnCommand(string command, string arguments)
    {
        var argument = arguments.Trim();
        if (argument.Equals("changelog", StringComparison.OrdinalIgnoreCase))
            _ = framework.Run(() => { if (!disposed) changelog?.Open(); });
#if DEBUG
        else if (argument.Equals("probe", StringComparison.OrdinalIgnoreCase))
            _ = framework.Run(() =>
            {
                // Research-only toggle (Debug builds only): logs own statuses, target names and positions to dalamud.log.
                var enabled = probe.Toggle();
                chat.Print(enabled ? "측후 조사 로그 켜짐: dalamud.log에 [PositionalProbe]로 기록합니다." : "측후 조사 로그 꺼짐.", "DuckbillTweak");
            });
        else if (argument.Equals("emoteprobe", StringComparison.OrdinalIgnoreCase))
            _ = framework.Run(() =>
            {
                // Research-only toggle (Debug builds only): logs own/target emote timelines to dalamud.log.
                var enabled = emoteProbe.Toggle();
                chat.Print(enabled ? "감정표현 조사 로그 켜짐: dalamud.log에 [EmoteProbe]로 기록합니다." : "감정표현 조사 로그 꺼짐.", "DuckbillTweak");
            });
        else if (argument.StartsWith("emotesync", StringComparison.OrdinalIgnoreCase))
        {
            // Research experiment (Debug builds only): "/dbtw emotesync [leadMs]".
            var parts = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var lead = parts.Length > 1 && int.TryParse(parts[1], out var value) ? value : 0;
            _ = framework.Run(() => emoteSync.Start(lead));
        }
#endif
        else OpenSettings();
    }

    public async ValueTask DisposeAsync()
    {
        if (disposed) return;
        disposed = true;
        framework.Update -= UpdateFeatureStatuses;
        pluginInterface.UiBuilder.Draw -= Draw;
        windows.RemoveAllWindows();
        pluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        pluginInterface.UiBuilder.OpenMainUi -= OpenSettings;
        foreach (var command in registeredCommands) commands.RemoveHandler(command);
        if (chatItemCount is { } itemCounts)
        {
            await framework.Run(itemCounts.BeginShutdown);
            // Keep scroll restoration subscribed until the game's requested array update has run.
            var until = Environment.TickCount64 + 1000;
            while (itemCounts.RefreshPending && Environment.TickCount64 < until) await Task.Delay(20);
            if (itemCounts.RefreshPending) log.Warning("Chat item display cleanup deferred by unavailable/busy chat UI; no forced scroll");
        }
        if (partyFinderPreview is { } finder)
        {
            await framework.Run(finder.BeginShutdown);
            // Let an ordinary in-flight reply drain before removing its receiver hook on a dev reload.
            // A bounded ID-only handoff covers replies arriving after the next instance has loaded.
            var until = Environment.TickCount64 + 2000;
            while (finder.TransportPending && Environment.TickCount64 < until) await Task.Delay(50);
        }
        await framework.Run(() =>
        {
            ownershipExporter.Reset();
#if DEBUG
            probe.Dispose(); emoteProbe.Dispose(); emoteSync.Dispose();
#endif
            chatItemCount?.Dispose(); partyFinderPreview?.Dispose(); cameraWheelZoom?.Dispose(); dutyLocationLookup?.Dispose(); achievementSearch?.Dispose(); positional?.Dispose(); emoteFollow?.Dispose(); nativeEmoteStatus?.Dispose(); emoteStatus?.Dispose(); foodReadyCheck?.Dispose(); food?.Dispose(); bubbleOrder?.Dispose(); bubbles?.Dispose(); lootInteraction?.Dispose(); shop?.Dispose();
            foreach (var exchange in exchanges) exchange.Dispose();
            merchants.Dispose(); loot.Dispose();
        });
        if (currency is not null) await currency.DisposeAsync();
        if (lootPopup is not null) await lootPopup.DisposeAsync();
        if (toolkitInitialized) await KamiToolKitLibrary.DisposeAsync();
    }
}

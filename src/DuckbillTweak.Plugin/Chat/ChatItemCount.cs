using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Game.Inventory;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using DuckbillTweak.Plugin.Native;
using DuckbillTweak.Plugin.Shops;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;

namespace DuckbillTweak.Plugin.Chat;

public enum ChatItemCountKey { Ctrl, Alt, Shift }

[Flags]
public enum ChatItemCountScope
{
    None = 0, Bags = 1, Equipment = 2, Saddlebag = 4, Retainers = 8,
    All = Bags | Equipment | Saddlebag | Retainers,
}

/// <summary>Framework inventory snapshots; only temporary chat display strings are decorated.</summary>
internal sealed class ChatItemCount : IDisposable
{
    private static readonly GameInventoryType[] Bags = [GameInventoryType.Inventory1, GameInventoryType.Inventory2,
        GameInventoryType.Inventory3, GameInventoryType.Inventory4, GameInventoryType.Currency, GameInventoryType.Crystals];
    private static readonly GameInventoryType[] Equipment = [GameInventoryType.EquippedItems,
        GameInventoryType.ArmoryMainHand, GameInventoryType.ArmoryOffHand, GameInventoryType.ArmoryHead,
        GameInventoryType.ArmoryBody, GameInventoryType.ArmoryHands, GameInventoryType.ArmoryLegs,
        GameInventoryType.ArmoryFeets, GameInventoryType.ArmoryEar, GameInventoryType.ArmoryNeck,
        GameInventoryType.ArmoryWrist, GameInventoryType.ArmoryRings, GameInventoryType.ArmorySoulCrystal];
    private readonly IFramework framework;
    private readonly IClientState client;
    private readonly IPlayerState player;
    private readonly ICondition conditions;
    private readonly IGameGui gui;
    private readonly IKeyState keys;
    private readonly IGameInventory inventory;
    private readonly Configuration config;
    private readonly IPluginLog log;
    private readonly StoredInventoryBridge storage;
    private readonly NativeChatDisplay display;
    private Dictionary<uint, long> quantities = [];
    private bool complete, active, disposed, failed, stopping;
    private ulong character;
    private uint territory;
    private long lastRead;
    private ChatItemCountScope scope;
    public bool Available => display.Available;
    public bool Failed => failed || display.Failed;
    public string Diagnostic => display.Diagnostic;
    public bool RefreshPending => display.RefreshPending;

    public ChatItemCount(IFramework framework, IClientState client, IPlayerState player, ICondition conditions,
        IGameGui gui, IKeyState keys, IGameInventory inventory, IAddonLifecycle lifecycle, IDalamudPluginInterface plugin,
        IGameInteropProvider interop, Configuration config, IPluginLog log, NativeCodeResult<ChatLogRefreshLayout> contract)
    {
        this.framework = framework; this.client = client; this.player = player; this.conditions = conditions;
        this.gui = gui; this.keys = keys; this.inventory = inventory; this.config = config; this.log = log;
        storage = new(plugin, log);
        display = new(gui, framework, lifecycle, interop, log, contract, Decorate);
        framework.Update += Update;
        log.Information("Chat item counts initialized: Available={Available}; {Diagnostic}", Available, Diagnostic);
    }

    private void Update(IFramework _)
    {
        if (disposed) return;
        try
        {
            var ready = !stopping && config.ChatItemCount && Available && !Failed && client.IsLoggedIn && player.IsLoaded &&
                !conditions[ConditionFlag.BetweenAreas] && !conditions[ConditionFlag.BetweenAreas51];
            var nextCharacter = ready ? player.ContentId : 0;
            var nextTerritory = ready ? client.TerritoryType : 0;
            if (character != nextCharacter || territory != nextTerritory)
            {
                Clear(); character = nextCharacter; territory = nextTerritory;
            }
            var nextScope = config.ChatItemCountScope & ChatItemCountScope.All;
            var wanted = ready && nextCharacter != 0 && nextScope != ChatItemCountScope.None && !gui.GameUiHidden && KeyHeld();
            if (!wanted)
            {
                if (active) Clear(clearStorage: false);
                display.SetActive(false);
                display.RefreshTabs();
                return;
            }
            var now = Environment.TickCount64;
            if (!active || now - lastRead >= 500 || scope != nextScope)
            {
                ReadInventory(nextScope);
                lastRead = now;
            }
            active = true;
            display.SetActive(true);
            display.RefreshTabs();
        }
        catch (Exception exception)
        {
            failed = true; Clear(); display.RefreshTabs();
            log.Error(exception, "Chat item counts stopped; original chat is preserved");
        }
    }

    private bool KeyHeld()
    {
        var key = config.ChatItemCountKey switch
        {
            ChatItemCountKey.Ctrl => VirtualKey.CONTROL,
            ChatItemCountKey.Alt => VirtualKey.MENU,
            ChatItemCountKey.Shift => VirtualKey.SHIFT,
            _ => VirtualKey.NO_KEY,
        };
        // Read the public service without consuming or synthesizing input. Do not retain a pressed
        // modifier after switching windows, even if the game's key buffer has not received key-up yet.
        return key != VirtualKey.NO_KEY && keys.IsVirtualKeyValid(key) && keys[key] && NativeChatDisplay.GameFocused;
    }

    private void ReadInventory(ChatItemCountScope nextScope)
    {
        var next = new Dictionary<uint, long>();
        var nextComplete = nextScope != ChatItemCountScope.None;
        var containers = new List<GameInventoryType>();
        if (nextScope.HasFlag(ChatItemCountScope.Bags)) containers.AddRange(Bags);
        if (nextScope.HasFlag(ChatItemCountScope.Equipment)) containers.AddRange(Equipment);
        foreach (var container in containers)
        {
            var slots = inventory.GetInventoryItems(container);
            var valid = !slots.IsEmpty && slots.Length <= 1000;
            var copied = new Dictionary<uint, long>();
            if (valid)
            {
                for (var index = 0; index < slots.Length; index++)
                {
                    ref readonly var item = ref slots[index];
                    if (item.IsEmpty) continue;
                    if (item.ContainerType != container || item.InventorySlot != index || item.BaseItemId == 0 || item.Quantity <= 0)
                    { valid = false; break; }
                    copied[item.BaseItemId] = checked(copied.GetValueOrDefault(item.BaseItemId) + item.Quantity);
                }
            }
            if (!valid)
            {
                nextComplete = false;
                continue;
            }
            foreach (var (item, quantity) in copied) next[item] = checked(next.GetValueOrDefault(item) + quantity);
        }
        if ((nextScope & (ChatItemCountScope.Saddlebag | ChatItemCountScope.Retainers)) != 0)
        {
            // The IPC does not expose completeness or freshness, including for an empty result.
            nextComplete = false;
            storage.Refresh(character);
            if (storage.Available)
                foreach (var (key, quantity) in storage.RecordedItems)
                {
                    var included = key.Area == StoredItemArea.Saddlebag ? nextScope.HasFlag(ChatItemCountScope.Saddlebag)
                        : nextScope.HasFlag(ChatItemCountScope.Retainers);
                    if (!included) continue;
                    next[key.Item] = checked(next.GetValueOrDefault(key.Item) + quantity);
                }
        }
        else storage.Clear();
        var changed = complete != nextComplete || scope != nextScope ||
            quantities.Count != next.Count || next.Any(p => !quantities.TryGetValue(p.Key, out var count) || count != p.Value);
        quantities = next; complete = nextComplete; scope = nextScope;
        if (changed) display.RequestRefresh();
    }

    private string? Label(uint id)
    {
        var quantity = quantities.GetValueOrDefault(id);
        // Show available quantities without an uncertainty marker. Unknown totals with no known
        // quantity remain undecorated; only a complete read can establish a displayed zero.
        return complete || quantity > 0 ? $"{quantity:N0}" : null;
    }

    private byte[]? Decorate(byte[] bytes)
    {
        if (!active || scope == ChatItemCountScope.None) return null;
        // Most rebuilt chat lines contain colors or player links but no items. Avoid building and
        // re-encoding a managed payload tree for those lines, even while the modifier is held.
        var hasItem = false;
        foreach (var payload in new ReadOnlySeString(bytes))
        {
            if (payload.MacroCode != MacroCode.Link) continue;
            var expressions = payload.GetEnumerator();
            if (expressions.MoveNext() && expressions.Current.TryGetUInt(out var kind) && kind == (uint)LinkMacroPayloadType.Item)
            { hasItem = true; break; }
        }
        if (!hasItem) return null;
        var original = SeString.Parse(bytes);
        if (!original.Encode().AsSpan().SequenceEqual(bytes)) return null;
        var result = new List<Payload>();
        uint pending = 0;
        var insideLink = false;
        var changed = false;
        ushort foreground = 0;
        foreach (var payload in original.Payloads)
        {
            result.Add(payload);
            if (payload is UIForegroundPayload color) foreground = color.ColorKey;
            if (payload.Type is PayloadType.Item or PayloadType.Player or PayloadType.MapLink or PayloadType.Quest or PayloadType.Status or PayloadType.PartyFinder)
            {
                if (insideLink) return null;
                insideLink = true;
                // Event items use a different inventory. Preserve those links without a fabricated zero.
                if (payload is ItemPayload item && item.ItemId is > 0 and < 1_000_000) pending = item.ItemId;
            }
            else if (payload is RawPayload raw && raw.Equals(RawPayload.LinkTerminator))
            {
                if (pending != 0 && Label(pending) is { } label)
                {
                    result.Add(new UIForegroundPayload(3));
                    result.Add(new TextPayload($" ({label})"));
                    result.Add(new UIForegroundPayload(foreground));
                    changed = true;
                }
                pending = 0; insideLink = false;
            }
        }
        if (!changed || insideLink) return null;
        var encoded = new SeString(result).Encode();
        return encoded.Length < NativeChatDisplay.MaximumMessageBytes ? encoded : null;
    }

    private void Clear(bool clearStorage = true)
    {
        quantities = [];
        if (clearStorage) storage.Clear();
        complete = active = false; lastRead = 0;
        display.SetActive(false);
    }

    public void BeginShutdown()
    {
        stopping = true;
        Clear(); display.RefreshTabs();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true; framework.Update -= Update;
        Clear(); display.Dispose(); character = 0; territory = 0;
    }
}

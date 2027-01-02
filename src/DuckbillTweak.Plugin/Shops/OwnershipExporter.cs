using System.Text.Json;
using Dalamud.Game;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace DuckbillTweak.Plugin.Shops;

[Flags]
public enum ExportScope
{
    None = 0,
    Inventory = 1,
    Registrations = 2,
    Appearance = 4,
    Saddlebag = 8,
    Retainers = 16,
    Default = Inventory | Registrations | Appearance,
    All = Default | Saddlebag | Retainers,
}

internal sealed class OwnershipExporter(IDataManager data, IUnlockState unlocks, IGameInventory inventory,
    IClientState client, IPlayerState player, ICondition conditions, IDalamudPluginInterface plugin, IPluginLog log)
{
    private sealed record OwnedItem(uint ItemId, string Name);
    private sealed record ExportFile(string Format, int Version, string Character, DateTimeOffset ExportedAt,
        IReadOnlyDictionary<string, string> Sources, OwnedItem[] Items);
    private sealed record Scan(Item[] Registrations, string Label, string Path, HashSet<uint> Owned,
        Dictionary<string, string> Sources);
    internal enum State { Idle, Ready, Working, Unavailable, Cancelled, Empty, Failed, Saved }
    internal sealed record Result(State State, int Session = 0, int Count = 0, string Path = "",
        ExportScope Incomplete = ExportScope.None);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly NativeOwnership native = new(data, unlocks) { Enabled = true };
    private readonly StoredInventoryBridge storage = new(plugin, log);
    private Result result = new(State.Idle);
    private Item[]? candidates;
    private Scan? scan;
    private int cursor;
    private int session;
    private ExportScope incomplete;
    private ulong lastCharacter;
    private uint lastTerritory;
    private ulong ReadyCharacter => client.IsLoggedIn && player.IsLoaded &&
        !conditions[ConditionFlag.BetweenAreas] && !conditions[ConditionFlag.BetweenAreas51] ? player.ContentId : 0;
    public Result Current => Volatile.Read(ref result);

    public void Start(string path, ExportScope scope, int requestedSession)
    {
        scope &= ExportScope.All;
        if (scan is not null || scope == ExportScope.None) return;
        var character = ReadyCharacter;
        if (character == 0 || character != lastCharacter || client.TerritoryType != lastTerritory ||
            requestedSession != session) return;
        incomplete = ExportScope.None;
        try
        {
            var owned = new HashSet<uint>();
            var sources = new Dictionary<string, string>();
            if (scope.HasFlag(ExportScope.Registrations))
            {
                candidates ??= data.GetExcelSheet<Item>(ClientLanguage.Korean)
                    .Where(item => item.ItemAction.RowId != 0 && !item.Name.IsEmpty).ToArray();
                sources["registrations"] = "confirmedOnly";
            }
            if (scope.HasFlag(ExportScope.Inventory))
            {
                var stock = InventorySnapshot.Read(inventory);
                owned.UnionWith(stock.OwnedItems.Keys);
                var complete = stock.OwnershipComplete && stock.CurrencyComplete;
                sources["inventory"] = complete ? "read" : "partial";
                if (!complete) incomplete |= ExportScope.Inventory;
            }
            if (scope.HasFlag(ExportScope.Appearance))
            {
                try
                {
                    native.Refresh(character, includeFadedResults: false);
                    owned.UnionWith(native.StoredItems);
                    sources["glamourDresser"] = StorageStatus(native.DresserLoaded, native.DresserSource);
                    sources["armoire"] = StorageStatus(native.CabinetLoaded, native.CabinetSource);
                    if (!native.DresserLoaded || !native.CabinetLoaded) incomplete |= ExportScope.Appearance;
                }
                catch (Exception ex)
                {
                    incomplete |= ExportScope.Appearance;
                    sources["glamourDresser"] = sources["armoire"] = "unknown";
                    log.Warning(ex, "Could not read appearance storage for ownership export");
                }
            }
            if ((scope & (ExportScope.Saddlebag | ExportScope.Retainers)) != 0)
            {
                storage.Refresh(character);
                IncludeRecords(ExportScope.Saddlebag, StoredItemArea.Saddlebag, "saddlebags");
                IncludeRecords(ExportScope.Retainers, StoredItemArea.Retainer, "retainers");
                storage.Clear();

                void IncludeRecords(ExportScope flag, StoredItemArea area, string key)
                {
                    if (!scope.HasFlag(flag)) return;
                    var recorded = storage.RecordedItems.Keys.Where(row => row.Area == area).Select(row => row.Item).ToArray();
                    var available = storage.Available && recorded.Length > 0;
                    sources[key] = available ? "cached" : "unknown";
                    if (available) owned.UnionWith(recorded);
                    else incomplete |= flag;
                }
            }
            var world = player.HomeWorld.ValueNullable?.Name.ExtractText();
            if (string.IsNullOrWhiteSpace(world) || string.IsNullOrWhiteSpace(player.CharacterName))
            {
                ClearScan();
                Set(State.Unavailable);
                return;
            }
            var label = $"{player.CharacterName}@{world}";
            scan = new(scope.HasFlag(ExportScope.Registrations) ? candidates! : [], label, path, owned, sources);
            cursor = 0;
            Set(State.Working);
        }
        catch (Exception ex) { Fail(ex); }
    }

    public void Update(bool enabled)
    {
        if (!enabled) { if (Current.State != State.Idle) Reset(); return; }
        var character = ReadyCharacter;
        if (character != lastCharacter || (lastCharacter != 0 && client.TerritoryType != lastTerritory))
        {
            var cancelled = scan is not null;
            Reset();
            lastCharacter = character;
            lastTerritory = client.TerritoryType;
            Set(cancelled ? State.Cancelled : character == 0 ? State.Unavailable : State.Ready);
        }
        if (character == 0)
        {
            if (Current.State == State.Idle) Set(State.Unavailable);
            return;
        }
        if (scan is null) return;
        try
        {
            var rows = scan.Registrations;
            var end = Math.Min(cursor + 96, rows.Length);
            for (; cursor < end; cursor++)
            {
                var item = rows[cursor];
                if (!scan.Owned.Contains(item.RowId) && native.Registration(item) == Core.Shops.Ownership.Owned)
                    scan.Owned.Add(item.RowId);
            }
            if (cursor < rows.Length) return;
            var items = data.GetExcelSheet<Item>(ClientLanguage.Korean);
            var entries = scan.Owned.Order().Where(id => id is > 0 and <= 999999 && items.HasRow(id))
                .Select(id => new OwnedItem(id, items.GetRow(id).Name.ExtractText()))
                .Where(item => item.Name.Length is > 0 and <= 200).ToArray();
            if (entries.Length == 0)
            {
                ClearScan();
                Set(State.Empty);
                return;
            }
            var export = new ExportFile("duckbilltweak-ownership", 1, scan.Label, DateTimeOffset.UtcNow, scan.Sources, entries);
            var path = scan.Path;
            WriteFile(path, export);
            ClearScan();
            Set(State.Saved, entries.Length, path);
        }
        catch (Exception ex) { Fail(ex); }
    }

    public void Reset()
    {
        ClearScan();
        session++;
        incomplete = ExportScope.None;
        lastCharacter = 0;
        lastTerritory = 0;
        Set(State.Idle);
    }

    private static string StorageStatus(bool loaded, string source) => !loaded ? "partialOrUnknown"
        : source == "게임 저장 정보" ? "cached" : "read";

    private static void WriteFile(string path, ExportFile export)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(export, JsonOptions));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    private void ClearScan()
    {
        scan = null;
        native.Clear();
        storage.Clear();
    }

    private void Fail(Exception ex)
    {
        ClearScan();
        Set(State.Failed);
        log.Warning(ex, "Ownership export failed");
    }

    private void Set(State state, int count = 0, string path = "") =>
        Volatile.Write(ref result, new(state, lastCharacter == 0 ? 0 : session, count, path, incomplete));
}

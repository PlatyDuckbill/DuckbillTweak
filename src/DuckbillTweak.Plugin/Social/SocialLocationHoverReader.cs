using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Dalamud;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.Input;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using FFXIVClientStructs.FFXIV.Common.Math;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Data.Files;
using Lumina.Excel.Sheets;

namespace DuckbillTweak.Plugin.Social;

internal sealed record SocialLocationHover(ulong ContentId, ushort Territory, ulong State, string Source,
    bool HasLocationData = true, string DisplayIdentity = "");

/// <summary>Reads existing member rows only. Never requests a list or changes any game UI.</summary>
internal sealed unsafe class SocialLocationHoverReader
{
    private sealed record Source(string Addon, AgentId Agent, InfoProxyId[] Proxies, string[] Layouts, string[] Parents,
        bool DiscoverLists = false);
    private sealed record Layout(SocialLocationLayout Contract, int RowNodes);
    private static readonly Source[] Sources =
    [
        new("FriendList", AgentId.Friendlist, [InfoProxyId.FriendList], ["Social"], ["Social"]),
        new("SocialList", AgentId.Search, [InfoProxyId.PlayerSearch], ["Social"], ["Social"]),
        new("LinkShell", AgentId.Linkshell, [InfoProxyId.LinkshellMember], ["Linkshell"], []),
        new("CrossWorldLinkshell", AgentId.CrossWorldLinkShell, [InfoProxyId.CrossWorldLinkshellMember], ["CrossWorld"], []),
        new("CrossWorldLinkShellMemberList", AgentId.CrossWorldLinkShell, [InfoProxyId.CrossWorldLinkshellMember], ["CrossWorldPopup"], ["CrossWorldLinkshell"]),
        new("FreeCompanyMember", AgentId.FreeCompany, [InfoProxyId.FreeCompanyMember],
            ["FreeCompany", "FreeCompanyMessages", "FreeCompanyApplications"], ["FreeCompany"]),
        new("PartyMemberList", AgentId.PartyMember, [InfoProxyId.PartyMember], ["Party"], ["Social"]),
        new("ContentMemberList", AgentId.ContentMemberList, [InfoProxyId.ContentMember], ["Content"], []),
        // KR has no separate BeginnerChatList.uld. Accept only a verified common row schema at runtime.
        new("BeginnerChatList", AgentId.BeginnerChatList, [InfoProxyId.NoviceNetworkMember, InfoProxyId.NoviceNetworkMentor],
            ["Social", "Linkshell", "Party", "Content"], ["Social"], true),
        // These lists do not expose CommonList territory records; a valid name cell shows Unknown.
        new("CircleBook", AgentId.CircleBook, [], ["Circle"], []),
        new("BlackList", AgentId.Blacklist, [], ["Blacklist"], ["Social"]),
    ];
    private readonly IGameGui gui;
    private readonly Dictionary<string, Layout> layouts = [];
    private readonly IReadOnlyDictionary<uint, string> worlds;
    public bool Available => layouts.ContainsKey("Social");
    public string Diagnostic => $"ULD layouts {layouts.Count}/{SocialLocationLayout.All.Length}; native source ownership; no network requests";
    public string LastRead { get; private set; } = "Idle";

    public SocialLocationHoverReader(IGameGui gui, IDataManager data)
    {
        this.gui = gui;
        worlds = data.GetExcelSheet<World>().Where(w => !w.Name.IsEmpty).ToDictionary(w => w.RowId, w => w.Name.ExtractText());
        foreach (var contract in SocialLocationLayout.All)
        {
            var uld = data.GetFile<UldFile>($"ui/uld/{contract.File}.uld");
            if (!contract.Validate(uld, out var count)) continue;
            var header = contract.Header(uld!, id => data.GetExcelSheet<Addon>().GetRowOrDefault(id)?.Text.ExtractText() ?? "");
            if (!contract.NameHover && header is not ("현재 위치" or "지역/접속")) continue;
            layouts[contract.Key] = new(contract, count);
        }
    }

    public SocialLocationHover? Read(ulong self)
    {
        LastRead = "Idle";
        if (!Available) return Missing("SocialListLayoutChanged");
        if (gui.GameUiHidden) return Missing("GameUiHidden");
        var ui = UIModule.Instance();
        var input = ui == null ? null : ui->GetUIInputData();
        if (input == null || !Copy((nint)(&input->CursorInputs), out CursorInputData cursor) || !cursor.IsGameWindowFocused)
            return Missing("WindowUnfocused");
        var stage = AtkStage.Instance();
        if (stage == null || !Copy((nint)(&stage->AtkCollisionManager), out nint collisionAddress) || collisionAddress == 0 ||
            !Copy(collisionAddress, out AtkCollisionManager collision) || collision.IntersectingAddon == null)
            return Missing("NoCollisionOwner");
        foreach (var source in Sources)
        {
            var addon = gui.GetAddonByName(source.Addon);
            if (addon.IsNull || !Copy(addon.Address, out AtkUnitBase unit) || !unit.IsReady || !unit.IsVisible || unit.RootNode == null) continue;
            if ((nint)collision.IntersectingAddon != addon.Address && !source.Parents.Any(name =>
                { var parent = gui.GetAddonByName(name); return !parent.IsNull && parent.Address == (nint)collision.IntersectingAddon; })) continue;
            if (!Contains(unit.RootNode, cursor)) continue;
            var agents = AgentModule.Instance();
            var expected = agents == null ? null : agents->GetAgentByInternalId(source.Agent);
            if (expected == null || (gui.FindAgentInterface(addon).Address != (nint)expected &&
                !FreeCompanyHostOwns(source, unit, expected)))
                return Missing($"ListAgentMismatch: Source={source.Addon}");
            var matchedList = false;
            var rowTrace = "NoRowAtCursor";
            foreach (var key in source.Layouts)
            {
                if (!layouts.TryGetValue(key, out var layout)) continue;
                foreach (var address in Lists((AtkUnitBase*)addon.Address, unit, layout.Contract, source.DiscoverLists))
                {
                    var list = (AtkComponentList*)address;
                    if (!Copy(address, out AtkComponentList current) || current.OwnerNode == null || !Contains((AtkResNode*)current.OwnerNode, cursor)) continue;
                    matchedList = true;
                    var tree = list->GetComponentType() == ComponentType.TreeList;
                    var renderers = Renderers(list, current, tree);
                    rowTrace = $"Candidates={renderers.Count}; Length={current.ListLength}; First={current.FirstVisibleItemIndex}; Visible={current.NumVisibleItems}";
                    foreach (var rowAddress in renderers)
                    {
                        var row = (AtkComponentListItemRenderer*)rowAddress;
                        if (!Copy(rowAddress, out AtkComponentListItemRenderer renderer) || renderer.OwnerNode == null ||
                            !Contains((AtkResNode*)renderer.OwnerNode, cursor)) continue;
#if DEBUG
                        rowTrace = Describe(row, renderer, layout, cursor);
#endif
                        if (renderer.UldManager.NodeListCount < layout.RowNodes || renderer.UldManager.NodeListCount > layout.RowNodes + 8 ||
                            !Hit(row, layout.Contract, cursor)) continue;
                        var names = Names(row, layout.Contract);
                        if (names.Count == 0) continue;
                        var result = Match(source, names, self, $"{source.Addon}/{key}");
                        if (result is null) continue;
                        if (!Copy(rowAddress, out AtkComponentListItemRenderer after) || after.ListItemIndex != renderer.ListItemIndex ||
                            !names.SetEquals(Names(row, layout.Contract))) return Missing("RendererRecycled");
                        LastRead = layout.Contract.NameHover ? "MemberNameHovered" : "LocationHovered";
                        return result;
                    }
                }
            }
            return Missing($"MemberCellNotHit: Source={source.Addon}; ListHit={matchedList}; {rowTrace}");
        }
        return Missing("OutsideLocationCellOrCovered");
    }

    private static List<nint> Lists(AtkUnitBase* addon, AtkUnitBase unit, SocialLocationLayout layout, bool discover)
    {
        var result = new List<nint>();
        if (!discover)
        {
            var component = addon->GetComponentByNodeId(layout.ListNode);
            if (component != null && component->GetComponentType() is ComponentType.List or ComponentType.TreeList) result.Add((nint)component);
            return result;
        }
        if (unit.UldManager.NodeList == null || unit.UldManager.NodeListCount > 1024) return result;
        for (var i = 0; i < unit.UldManager.NodeListCount; i++)
        {
            if (!Copy((nint)(unit.UldManager.NodeList + i), out nint pointer) || pointer == 0 ||
                !Copy(pointer, out AtkResNode node) || (ushort)node.Type < 1000 || !Visible((AtkResNode*)pointer) ||
                !Copy(pointer, out AtkComponentNode componentNode) || componentNode.Component == null) continue;
            var type = componentNode.Component->GetComponentType();
            if (type is ComponentType.List or ComponentType.TreeList) result.Add((nint)componentNode.Component);
        }
        return result;
    }

    private static List<nint> Renderers(AtkComponentList* list, AtkComponentList current, bool tree)
    {
        var result = new List<nint>();
        if (tree)
        {
            if (!Copy((nint)list, out AtkComponentTreeList snapshot) || snapshot.Items.LongCount is < 0 or > 512) return result;
            for (var i = 0; i < snapshot.Items.LongCount; i++)
            {
                var item = snapshot.Items[i].Value;
                if (item != null && Copy((nint)item, out AtkComponentTreeListItem value) && !value.IsHidden && value.Renderer != null)
                    result.Add((nint)value.Renderer);
            }
        }
        else if (current.ListLength is > 0 and <= 512 && current.FirstVisibleItemIndex >= 0 && current.FirstVisibleItemIndex < current.ListLength)
        {
            var end = Math.Min(current.ListLength, current.FirstVisibleItemIndex + Math.Clamp((int)current.NumVisibleItems, 1, 64) + 2);
            for (var i = current.FirstVisibleItemIndex; i < end; i++)
            {
                var row = list->GetItemRenderer(i);
                if (row != null && Copy((nint)row, out AtkComponentListItemRenderer value) && value.ListItemIndex == i) result.Add((nint)row);
            }
        }
        return result.Distinct().ToList();
    }

    private static bool Hit(AtkComponentListItemRenderer* row, SocialLocationLayout layout, CursorInputData cursor)
    {
        var ids = layout.NameHover ? layout.NameNodes : [layout.HitText];
        var hit = row->GetCollisionNodeById(layout.HitCollision);
        if (hit == null || !Contains((AtkResNode*)hit, cursor)) return false;
        foreach (var id in ids)
        {
            var text = row->GetTextNodeById(id);
            var parent = layout.NameHover ? layout.NameParent : layout.HitParent;
            if (text != null && Copy((nint)text, out AtkTextNode value) && value.Type == NodeType.Text && value.ParentNode != null &&
                Copy((nint)value.ParentNode, out AtkResNode owner) && owner.NodeId == parent && Contains((AtkResNode*)text, cursor)) return true;
        }
        return false;
    }

    private bool FreeCompanyHostOwns(Source source, AtkUnitBase child, AgentInterface* expected)
    {
        // FindAgentInterface follows ParentId, but KR FreeCompanyMember uses HostId instead.
        // Accept only the named host owned by the expected agent and its matching member proxy.
        if (source.Agent != AgentId.FreeCompany || source.Addon != "FreeCompanyMember" ||
            child.ParentId != 0 || child.HostId == 0) return false;
        var main = gui.GetAddonByName("FreeCompany");
        if (main.IsNull || !Copy(main.Address, out AtkUnitBase host) || !host.IsReady || !host.IsVisible ||
            host.Id != child.HostId || expected->AddonId != host.Id || gui.FindAgentInterface(main).Address != (nint)expected ||
            !Copy((nint)expected, out AgentFreeCompany owner) || owner.InfoProxyFreeCompanyMember == null) return false;
        var info = InfoModule.Instance();
        var proxy = info == null ? null : info->GetInfoProxyById(InfoProxyId.FreeCompanyMember);
        return proxy != null && (nint)proxy == (nint)owner.InfoProxyFreeCompanyMember;
    }

#if DEBUG
    private static string Describe(AtkComponentListItemRenderer* row, AtkComponentListItemRenderer value, Layout layout, CursorInputData cursor)
    {
        var text = row->GetTextNodeById(layout.Contract.HitText);
        var collision = row->GetCollisionNodeById(layout.Contract.HitCollision);
        string Node(nint pointer)
        {
            if (pointer == 0 || !Copy(pointer, out AtkResNode node)) return "missing";
            Bounds bounds = default; ((AtkResNode*)pointer)->GetBounds(&bounds);
            return $"id{node.NodeId}/type{node.Type}/flags{(ushort)node.NodeFlags:X}/size{node.Width}x{node.Height}/bounds{bounds.Width}x{bounds.Height}/visible{Visible((AtkResNode*)pointer)}/hit{Contains((AtkResNode*)pointer, cursor)}";
        }
        return $"Index={value.ListItemIndex}; Nodes={value.UldManager.NodeListCount}/{layout.RowNodes}; Text={Node((nint)text)}; Collision={Node((nint)collision)}";
    }
#endif

    private static HashSet<string> Names(AtkComponentListItemRenderer* row, SocialLocationLayout layout)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in layout.NameNodes)
        {
            var node = row->GetTextNodeById(id);
            if (node == null || !Copy((nint)node, out AtkTextNode text) || text.Type != NodeType.Text || text.ParentNode == null ||
                !Copy((nint)text.ParentNode, out AtkResNode parent) || parent.NodeId != layout.NameParent || !Visible((AtkResNode*)node) ||
                text.NodeText.BufUsed is < 2 or > 512 || text.NodeText.BufUsed > text.NodeText.BufSize || text.NodeText.StringPtr.Value == null ||
                !SafeMemory.ReadBytes((nint)text.NodeText.StringPtr.Value, (int)text.NodeText.BufUsed, out var bytes) || bytes is null ||
                bytes.Length != text.NodeText.BufUsed || bytes[^1] != 0) continue;
            var name = Clean(SeString.Parse(bytes[..^1]).TextValue);
            if (name.Length != 0) names.Add(name);
        }
        return names;
    }

    private SocialLocationHover? Match(Source source, HashSet<string> names, ulong self, string label)
    {
        var module = InfoModule.Instance();
        if (module == null) return null;
        SocialLocationHover? found = null;
        var ambiguous = false;
        foreach (var id in source.Proxies)
        {
            // Every ID in this table has verified InfoProxyCommonList inheritance in the pinned KR bindings.
            var pointer = (InfoProxyCommonList*)module->GetInfoProxyById(id);
            if (pointer == null || !Copy((nint)pointer, out InfoProxyCommonList proxy) || proxy.EntryCount is < 1 or > 512 ||
                proxy.CharData == null || !SafeMemory.ReadBytes((nint)proxy.CharData, checked((int)proxy.EntryCount * sizeof(InfoProxyCommonList.CharacterData)), out var bytes) ||
                bytes is null || bytes.Length != proxy.EntryCount * sizeof(InfoProxyCommonList.CharacterData)) continue;
            for (var index = 0; index < proxy.EntryCount; index++)
            {
                var entry = MemoryMarshal.Read<InfoProxyCommonList.CharacterData>(bytes.AsSpan(index * sizeof(InfoProxyCommonList.CharacterData)));
                if (entry.ContentId == 0) continue;
                var nameBytes = entry.Name;
                var end = nameBytes.IndexOf((byte)0);
                if (end <= 0 || !NameMatches(names, Clean(Encoding.UTF8.GetString(nameBytes[..end])), entry.HomeWorld)) continue;
                if (entry.ContentId == self) return null;
                var next = new SocialLocationHover(entry.ContentId, entry.Location, (ulong)entry.State, label);
                if (found is not null && found != next) ambiguous = true;
                found = next;
            }
        }
        if (found is not null && !ambiguous) return found;
        // A known name cell still gets an honest Unknown when this list has no location data or identity is ambiguous.
        return new(0, 0, 0, label, false, string.Join("\n", names.Order(StringComparer.Ordinal)));
    }

    private bool NameMatches(HashSet<string> displayed, string name, ushort world)
    {
        if (displayed.Contains(name)) return true;
        if (!worlds.TryGetValue(world, out var worldName)) return false;
        return displayed.Contains($"{name}@{worldName}") || displayed.Contains($"{name} {worldName}") || displayed.Contains($"{name}@ {worldName}");
    }

    private static string Clean(string text) => string.Concat(text.Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != UnicodeCategory.PrivateUse)).Trim();
    private static bool Contains(AtkResNode* node, CursorInputData cursor)
    {
        if (!Visible(node)) return false;
        Bounds bounds = default; node->GetBounds(&bounds);
        return bounds.Width is > 0 and < 32768 && bounds.Height is > 0 and < 32768 && bounds.ContainsPoint(cursor.PositionX, cursor.PositionY);
    }
    private static bool Visible(AtkResNode* node)
    {
        for (var depth = 0; node != null && depth < 32; depth++)
        {
            if (!Copy((nint)node, out AtkResNode current) || (current.NodeFlags & NodeFlags.Visible) == 0) return false;
            if (current.ParentNode == null) return true;
            node = current.ParentNode;
        }
        return false;
    }
    private static bool Copy<T>(nint address, out T value) where T : unmanaged
    {
        if (!SafeMemory.ReadBytes(address, sizeof(T), out var bytes) || bytes is null || bytes.Length != sizeof(T))
        { value = default; return false; }
        value = MemoryMarshal.Read<T>(bytes); return true;
    }
    private SocialLocationHover? Missing(string reason) { LastRead = reason; return null; }
}

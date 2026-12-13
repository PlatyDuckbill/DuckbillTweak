using System.Runtime.InteropServices;
using Dalamud;
using Dalamud.Plugin.Services;
using DuckbillTweak.Plugin.Native;
using FFXIVClientStructs.FFXIV.Client.System.Input;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using FFXIVClientStructs.Interop;
using FFXIVClientStructs.STD;
using FFXIVClientStructs.STD.ContainerInterface;
using Lumina.Text.Payloads;
using FFXIVClientStructs.FFXIV.Common.Math;

namespace DuckbillTweak.Plugin.Social;

internal sealed record ChatLinkHover(uint ListingId, int Tabs);

/// <summary>Copies existing text/link data with SafeMemory. Never registers events or changes a game node.</summary>
internal sealed unsafe class ChatLinkReader
{
    private readonly IGameGui gui;
    private readonly ChatTextLayout? layout;
    private static readonly string[] Panels = ["ChatLogPanel_0", "ChatLogPanel_1", "ChatLogPanel_2", "ChatLogPanel_3"];
    public bool Available => layout is not null;
    public string Diagnostic { get; }
    public bool ReadFailed { get; private set; }
    public string LastRead { get; private set; } = "Idle";
    public IReadOnlyList<ChatLinkHover> VisibleLinks { get; private set; } = [];

    private static bool ReadUnmanaged<T>(nint address, out T result) where T : unmanaged
    {
        var size = sizeof(T);
        if (!SafeMemory.ReadBytes(address, size, out var bytes) || bytes is null || bytes.Length != size)
        { result = default; return false; }
        result = MemoryMarshal.Read<T>(bytes);
        return true;
    }

    public ChatLinkReader(IGameGui gui, NativeCodeResult<ChatTextLayout> contract)
    {
        this.gui = gui;
        Diagnostic = contract.Reason;
        if (contract.Value is not { } candidate) return;
        layout = candidate;
    }

    public ChatLinkHover? Read(bool collectVisible = false)
    {
        if (collectVisible) VisibleLinks = [];
        ReadFailed = false; LastRead = "Idle";
        if (layout is null) { LastRead = "ContractUnavailable"; return null; }
        if (gui.GameUiHidden) { LastRead = "GameUiHidden"; return null; }
        var ui = UIModule.Instance();
        if (ui is null) { LastRead = "UIModuleUnavailable"; return null; }
        var input = ui->GetUIInputData();
        CursorInputData cursor = default;
        var focused = input is not null && ReadUnmanaged((nint)(&input->CursorInputs), out cursor) && cursor.IsGameWindowFocused;
        if (!focused && !collectVisible) { LastRead = "WindowUnfocused"; return null; }
        var stage = AtkStage.Instance();
        nint topAddon = 0;
        if (focused && stage is not null && ReadUnmanaged((nint)(&stage->AtkCollisionManager), out nint collisionManager) &&
            collisionManager != 0 && ReadUnmanaged(collisionManager, out AtkCollisionManager collision))
            topAddon = (nint)collision.IntersectingAddon;
        else if (!collectVisible && focused) return Failed("ChatCollisionUnreadable");
        var chat = gui.GetAddonByName("ChatLog");
        var chatRoot = chat.IsNull ? 0 : chat.Address;
        var hoveredPartyLink = 0u;
        var hoveredTabs = 0;
        var partyTabs = new Dictionary<uint, int>();
        var visibleLinks = new Dictionary<uint, int>();
        var visiblePanelSeen = false;
        var noLinksSeen = false;
        var linkCount = 0;
        var partyLinkCount = 0;
        var panelCount = 0;
        string? partyLinkBounds = null;
        for (var panelIndex = 0; panelIndex < Panels.Length; panelIndex++)
        {
            var name = Panels[panelIndex];
            var current = gui.GetAddonByName(name);
            if (current.IsNull) continue;
            // Detached panels can be collision owners themselves; the main chat uses ChatLog.
            var hoverPanel = focused && (topAddon == current.Address || chatRoot != 0 && topAddon == chatRoot);
            if (!hoverPanel && !collectVisible) continue;
            if (!ReadUnmanaged(current.Address, out AtkUnitBase addon)) return Failed("ChatPanelUnreadable");
            if (!addon.IsReady || !addon.IsVisible || addon.RootNode is null) continue;
            visiblePanelSeen = true;
            panelCount++;
            var panel = (AddonChatLogPanel*)current.Address;
            if (!ReadUnmanaged((nint)(&panel->LogViewer), out LogViewer viewer) ||
                (nint)viewer.ChatLogPanel != current.Address || viewer.ChatText is null) return Failed("LogViewerMismatch");
            var address = (nint)viewer.ChatText;
            if (!ReadUnmanaged(address, out AtkTextNode text) || text.Type != NodeType.Text) return Failed("ChatTextShape");
            Bounds visibleBounds = default;
            if (collectVisible) addon.RootNode->GetBounds(&visibleBounds);
            var textPointer = (AtkTextNode*)address;
            if (layout is not { } expected || expected.FlagsByte != (int)((byte*)&textPointer->TextFlags - (byte*)textPointer) + 1 ||
                expected.ScreenX != (int)((byte*)&textPointer->ScreenX - (byte*)textPointer) ||
                expected.ScreenY != (int)((byte*)&textPointer->ScreenY - (byte*)textPointer) ||
                expected.OffsetX < (int)((byte*)&textPointer->SelectEnd - (byte*)textPointer) + sizeof(uint) ||
                expected.OffsetY + sizeof(int) > (int)((byte*)&textPointer->NumberFormat - (byte*)textPointer))
                return Failed("ChatTextClientStructsMismatch");
            if (text.LinkData is null) { noLinksSeen = true; continue; }
            if (!float.IsFinite(text.ScreenX) || !float.IsFinite(text.ScreenY) ||
                Math.Abs(text.ScreenX) > short.MaxValue || Math.Abs(text.ScreenY) > short.MaxValue) return Failed("ChatTextPosition");
            // Mirror the KR link hit-test directly, including its signed-short coordinates and clipping offsets.
            var x = (short)(int)text.ScreenX; var y = (short)(int)text.ScreenY;
            if ((text.TextFlags & TextFlags.OverflowHidden) != 0)
            {
                if (!SafeMemory.Read(address + layout.OffsetX, out int dx) || !SafeMemory.Read(address + layout.OffsetY, out int dy))
                    return Failed("ChatTextOffsetsUnreadable");
                x = unchecked((short)(x + dx)); y = unchecked((short)(y + dy));
            }
            if (!ReadUnmanaged((nint)text.LinkData, out StdList<Pointer<LinkData>> links) || links.WithOps.Size > 2048)
                return Failed("LinkListShape");
            var headAddress = (nint)links.WithOps.Head;
            if (links.WithOps.Size == 0) { noLinksSeen = true; continue; }
            if (!ReadUnmanaged(headAddress, out IStdList<Pointer<LinkData>>.Node head)) return Failed("LinkListHeadUnreadable");
            var entryAddress = (nint)head.Next;
            var previous = headAddress;
            var visited = new HashSet<nint>();
            uint selected = 0;
            for (ulong index = 0; index < links.WithOps.Size; index++)
            {
                if (entryAddress == headAddress || !visited.Add(entryAddress) ||
                    !ReadUnmanaged(entryAddress, out IStdList<Pointer<LinkData>>.Node entry) || (nint)entry.Previous != previous)
                    return Failed("LinkListChainMismatch");
                if (!SafeMemory.Read((nint)entry.Value.Value, out LinkData link)) return Failed("LinkUnreadable");
                linkCount++;
                if (link.LinkType == (byte)LinkMacroPayloadType.PartyFinder && link.UIntValue1 != 0)
                {
                    partyLinkCount++;
                    partyTabs.TryGetValue(link.UIntValue1, out var existingTabs);
                    partyTabs[link.UIntValue1] = existingTabs | (1 << panelIndex);
                    if (collectVisible && link.MinX <= link.MaxX && link.MinY <= link.MaxY &&
                        visibleBounds.Width is > 0 and < 32768 && visibleBounds.Height is > 0 and < 32768 &&
                        Intersects(visibleBounds, x + link.MinX, y + link.MinY, x + link.MaxX, y + link.MaxY) &&
                        (visibleLinks.Count < 32 || visibleLinks.ContainsKey(link.UIntValue1)))
                    {
                        visibleLinks.TryGetValue(link.UIntValue1, out var tabs);
                        visibleLinks[link.UIntValue1] = tabs | (1 << panelIndex);
                    }
                    partyLinkBounds ??= $"origin={x},{y}; rect={link.MinX},{link.MinY}..{link.MaxX},{link.MaxY}";
                }
                if (hoverPanel && link.LinkType == (byte)LinkMacroPayloadType.PartyFinder && link.UIntValue1 != 0 &&
                    link.MinX <= link.MaxX && link.MinY <= link.MaxY &&
                    cursor.PositionX >= (long)x + link.MinX && cursor.PositionX <= (long)x + link.MaxX &&
                    cursor.PositionY >= (long)y + link.MinY && cursor.PositionY <= (long)y + link.MaxY)
                {
                    if (selected != 0 && selected != link.UIntValue1) return Failed("OverlappingPartyLinks");
                    selected = link.UIntValue1;
                }
                previous = entryAddress; entryAddress = (nint)entry.Next;
            }
            if (entryAddress != headAddress || previous != (nint)head.Previous) return Failed("LinkListLengthMismatch");
            if (selected != 0)
            {
                if (hoveredPartyLink != 0 && hoveredPartyLink != selected) return Failed("OverlappingPartyLinks");
                hoveredPartyLink = selected;
                hoveredTabs |= 1 << panelIndex;
            }
        }
        if (collectVisible) VisibleLinks = visibleLinks.Select(pair => new ChatLinkHover(pair.Key, pair.Value)).ToArray();
        if (hoveredPartyLink != 0)
        {
            LastRead = "PartyLinkHovered";
            return new(hoveredPartyLink, partyTabs.GetValueOrDefault(hoveredPartyLink, hoveredTabs));
        }
        LastRead = !focused ? "WindowUnfocused" : !visiblePanelSeen ? "OutsideChatPanelOrCovered" :
            noLinksSeen && linkCount == 0 ? "ChatTextNoLinks" :
            partyLinkCount > 0
                ? $"PartyLinkNotHit: panels={panelCount}; links={linkCount}; party={partyLinkCount}; cursor={cursor.PositionX},{cursor.PositionY}; {partyLinkBounds}"
                : $"ChatTextNoPartyLink: panels={panelCount}; links={linkCount}; cursor={cursor.PositionX},{cursor.PositionY}";
        return null;
    }

    private static bool Intersects(Bounds bounds, int left, int top, int right, int bottom) =>
        bounds.ContainsPoint(left, top) || bounds.ContainsPoint(right, top) || bounds.ContainsPoint(left, bottom) ||
        bounds.ContainsPoint(right, bottom) || bounds.ContainsPoint(left + (right - left) / 2, top + (bottom - top) / 2);

    public void Clear() { VisibleLinks = []; ReadFailed = false; LastRead = "Idle"; }

    private ChatLinkHover? Failed(string reason)
    { ReadFailed = true; LastRead = reason; return null; }
}

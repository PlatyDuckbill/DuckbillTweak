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

namespace DuckbillTweak.Plugin.Social;

internal sealed record ChatLinkHover(uint ListingId);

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

    public ChatLinkHover? Read()
    {
        ReadFailed = false; LastRead = "Idle";
        if (layout is null) { LastRead = "ContractUnavailable"; return null; }
        if (gui.GameUiHidden) { LastRead = "GameUiHidden"; return null; }
        var ui = UIModule.Instance();
        if (ui is null) { LastRead = "UIModuleUnavailable"; return null; }
        var input = ui->GetUIInputData();
        if (input is null || !SafeMemory.Read((nint)(&input->CursorInputs), out CursorInputData cursor))
            return Failed("InputUnreadable");
        if (!cursor.IsGameWindowFocused) { LastRead = "WindowUnfocused"; return null; }
        var stage = AtkStage.Instance();
        if (stage is null || !SafeMemory.Read((nint)(&stage->AtkCollisionManager), out nint collisionManager) ||
            collisionManager == 0 || !SafeMemory.Read(collisionManager, out AtkCollisionManager collision))
            return Failed("ChatCollisionUnreadable");
        var topAddon = (nint)collision.IntersectingAddon;
        var chat = gui.GetAddonByName("ChatLog");
        var chatRoot = chat.IsNull ? 0 : chat.Address;
        var hoveredPartyLink = 0u;
        var visiblePanelSeen = false;
        var noLinksSeen = false;
        var linkCount = 0;
        var partyLinkCount = 0;
        var panelCount = 0;
        string? partyLinkBounds = null;
        foreach (var name in Panels)
        {
            var current = gui.GetAddonByName(name);
            if (current.IsNull) continue;
            // Detached panels can be collision owners themselves; the main chat uses ChatLog.
            if (topAddon != current.Address && (chatRoot == 0 || topAddon != chatRoot)) continue;
            if (!SafeMemory.Read(current.Address, out AtkUnitBase addon)) return Failed("ChatPanelUnreadable");
            if (!addon.IsReady || !addon.IsVisible || addon.RootNode is null) continue;
            visiblePanelSeen = true;
            panelCount++;
            var panel = (AddonChatLogPanel*)current.Address;
            if (!SafeMemory.Read((nint)(&panel->LogViewer), out LogViewer viewer) ||
                (nint)viewer.ChatLogPanel != current.Address || viewer.ChatText is null) return Failed("LogViewerMismatch");
            var address = (nint)viewer.ChatText;
            if (!SafeMemory.Read(address, out AtkTextNode text) || text.Type != NodeType.Text) return Failed("ChatTextShape");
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
                    partyLinkBounds ??= $"origin={x},{y}; rect={link.MinX},{link.MinY}..{link.MaxX},{link.MaxY}";
                }
                if (link.LinkType == (byte)LinkMacroPayloadType.PartyFinder && link.UIntValue1 != 0 &&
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
            }
        }
        if (hoveredPartyLink != 0)
        {
            LastRead = "PartyLinkHovered";
            return new(hoveredPartyLink);
        }
        LastRead = !visiblePanelSeen ? "OutsideChatPanelOrCovered" :
            noLinksSeen && linkCount == 0 ? "ChatTextNoLinks" :
            partyLinkCount > 0
                ? $"PartyLinkNotHit: panels={panelCount}; links={linkCount}; party={partyLinkCount}; cursor={cursor.PositionX},{cursor.PositionY}; {partyLinkBounds}"
                : $"ChatTextNoPartyLink: panels={panelCount}; links={linkCount}; cursor={cursor.PositionX},{cursor.PositionY}";
        return null;
    }

    private ChatLinkHover? Failed(string reason)
    { ReadFailed = true; LastRead = reason; return null; }
}

using System.Runtime.InteropServices;
using Dalamud;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.System.Input;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace DuckbillTweak.Plugin.Native;

/// <summary>Temporary display strings using the same KR contract as recruitment destinations.
/// Dalamud chains hooks at this address; the original is called exactly once.
/// </summary>
internal sealed unsafe class NativeChatDisplay : IDisposable
{
    public const int MaximumMessageBytes = 16_384;
    private delegate uint FormatDelegate(RaptureLogModule* module, uint kind, Utf8String* sender,
        Utf8String* message, int* timestamp, void* context, Utf8String* output, int tab);
    private readonly IGameGui gui;
    private readonly IFramework framework;
    private readonly IAddonLifecycle lifecycle;
    private readonly IPluginLog log;
    private readonly Func<byte[], byte[]?> decorate;
    private readonly Hook<FormatDelegate>? format;
    private bool active, disposed;
    private int reloadTabs;
    private static readonly string[] Panels = ["ChatLogPanel_0", "ChatLogPanel_1", "ChatLogPanel_2", "ChatLogPanel_3"];
    private sealed record ScrollPosition(nint Panel, ushort AddonId, nint Text, nint Scrollbar,
        uint FirstLine, uint LastLine, int Position, int PendingPosition, ushort Width, ushort DisplayableLines);
    private readonly ScrollPosition?[] scrollPositions = new ScrollPosition?[4];
    public bool Available => format is not null;
    public bool Failed { get; private set; }
    public string Diagnostic { get; private set; }
    public bool RefreshPending => Volatile.Read(ref reloadTabs) != 0 ||
        Enumerable.Range(0, scrollPositions.Length).Any(tab => Volatile.Read(ref scrollPositions[tab]) is not null);

    public static bool GameFocused
    {
        get
        {
            var ui = UIModule.Instance();
            var input = ui == null ? null : ui->GetUIInputData();
            return input != null && ReadUnmanaged((nint)(&input->CursorInputs), out CursorInputData cursor) && cursor.IsGameWindowFocused;
        }
    }

    public NativeChatDisplay(IGameGui gui, IFramework framework, IAddonLifecycle lifecycle, IGameInteropProvider interop,
        IPluginLog log, NativeCodeResult<ChatLogRefreshLayout> contract, Func<byte[], byte[]?> decorate)
    {
        this.gui = gui; this.framework = framework; this.lifecycle = lifecycle; this.log = log; this.decorate = decorate;
        Diagnostic = contract.Reason;
        if (contract.Value is not { } layout) return;
        RaptureLogModule local = default;
        var module = &local;
        int reloadOffset, tabsOffset;
        fixed (bool* reload = module->ChatTabIsPendingReload)
        fixed (RaptureLogModuleTab* tabs = module->ChatTabs)
        { reloadOffset = (int)((byte*)reload - (byte*)module); tabsOffset = (int)((byte*)tabs - (byte*)module); }
        if (RaptureLogModule.Addresses.FormatLogMessage.Value != layout.FormatMessage ||
            reloadOffset != layout.ReloadOffset || tabsOffset != layout.TabsOffset ||
            sizeof(RaptureLogModuleTab) != layout.TabStride || module->ChatTabIsPendingReload.Length != 4)
        { Diagnostic += "; ClientStructs chat formatter/tab layout mismatch"; return; }
        try
        {
            format = interop.HookFromAddress<FormatDelegate>(layout.FormatMessage, Format);
            lifecycle.RegisterListener(AddonEvent.PostRequestedUpdate, Panels, RestoreScroll);
            lifecycle.RegisterListener(AddonEvent.PreFinalize, Panels, ForgetScroll);
        }
        catch
        {
            lifecycle.UnregisterListener(RestoreScroll); lifecycle.UnregisterListener(ForgetScroll);
            format?.Dispose(); throw;
        }
    }

    public void SetActive(bool wanted)
    {
        wanted &= Available && !Failed && !disposed;
        if (wanted == active) return;
        active = wanted;
        if (wanted) format!.Enable(); else format?.Disable();
        RequestRefresh();
    }

    public void RequestRefresh() => reloadTabs = 0xF;

    private uint Format(RaptureLogModule* module, uint kind, Utf8String* sender, Utf8String* message,
        int* timestamp, void* context, Utf8String* output, int tab)
    {
        Utf8String* copy = null;
        try
        {
            if (active && !Failed && framework.IsInFrameworkUpdateThread && tab is >= 0 and < 4 &&
                module != null && message != null && output != null && RaptureLogModule.Instance() == module &&
                TryReadMessage(message, out var bytes) && bytes.Contains((byte)2) && decorate(bytes) is { } decorated)
                copy = Utf8String.FromSequence(decorated);
        }
        catch (Exception exception)
        {
            Failed = true; Diagnostic += "; item count display formatting failed";
            RequestRefresh();
            log.Error(exception, "Chat item count formatting stopped; original chat is preserved");
        }
        try { return format!.Original(module, kind, sender, copy == null ? message : copy, timestamp, context, output, tab); }
        finally { if (copy != null) copy->Dtor(true); }
    }

    private static bool ReadUnmanaged<T>(nint address, out T value) where T : unmanaged
    {
        // Native bool is one byte, unlike the Windows BOOL used by the marshaling overload.
        if (!SafeMemory.ReadBytes(address, sizeof(T), out var bytes) || bytes is null || bytes.Length != sizeof(T))
        { value = default; return false; }
        value = MemoryMarshal.Read<T>(bytes);
        return true;
    }

    private static bool TryReadMessage(Utf8String* pointer, out byte[] bytes)
    {
        bytes = [];
        if (!ReadUnmanaged((nint)pointer, out Utf8String value) || value.BufUsed is < 1 or > MaximumMessageBytes ||
            value.BufUsed > value.BufSize || value.StringPtr.Value == null ||
            !SafeMemory.ReadBytes((nint)value.StringPtr.Value, (int)value.BufUsed, out var buffer) ||
            buffer is null || buffer.Length != value.BufUsed || buffer[^1] != 0) return false;
        bytes = buffer[..^1];
        return true;
    }

    public void RefreshTabs(bool force = false)
    {
        if (reloadTabs == 0 || !framework.IsInFrameworkUpdateThread) return;
        var module = RaptureLogModule.Instance();
        var root = gui.GetAddonByName("ChatLog");
        if (module == null || root.IsNull || !ReadUnmanaged(root.Address, out AtkUnitBase rootValue) || !rootValue.IsReady) return;
        if (module->UIModule != UIModule.Instance()) return;
        for (var tab = 0; tab < 4; tab++)
        {
            if ((reloadTabs & (1 << tab)) == 0) continue;
            var panel = gui.GetAddonByName(Panels[tab]);
            if (!panel.IsNull)
            {
                if (!ReadUnmanaged(panel.Address, out AtkUnitBase addon) || !addon.IsReady) continue;
                var pointer = (AddonChatLogPanel*)panel.Address;
                if (!ReadUnmanaged((nint)(&pointer->LogViewer), out LogViewer viewer) || (nint)viewer.ChatLogPanel != panel.Address) continue;
                if (!force && addon.IsVisible && (viewer.IsSelectingText || viewer.IsContextMenuShown)) continue;
                if (scrollPositions[tab] is not null) continue;
                if (!viewer.IsScrolledBottom)
                {
                    // Rebuilding a tab resets the native viewer to its newest line. Save only a
                    // validated scrolled-up view, and restore it when the new arrays reach that panel.
                    // If the scrollbar cannot be read, defer this reload instead of moving the user.
                    if (!TryReadScrollbar(viewer, out var bar) || bar.IsBeingDragged ||
                        viewer.FirstLineVisible > viewer.LastLineVisible || viewer.LastLineVisible > viewer.TotalLineCount) continue;
                    scrollPositions[tab] = new(panel.Address, addon.Id, (nint)viewer.ChatText, (nint)viewer.ScrollBarComponent,
                        viewer.FirstLineVisible, viewer.LastLineVisible, bar.ScrollPosition, bar.PendingScrollPosition,
                        viewer.ChatTextWidth, viewer.DisplayableLineCount);
                }
            }
            module->ChatTabIsPendingReload[tab] = true;
            reloadTabs &= ~(1 << tab);
        }
    }

    private static bool TryReadScrollbar(LogViewer viewer, out AtkComponentScrollBar bar)
    {
        bar = default;
        return viewer.ChatText != null && viewer.ScrollBarNode != null && viewer.ScrollBarComponent != null &&
            ReadUnmanaged((nint)viewer.ScrollBarComponent, out bar) && bar.OwnerNode == viewer.ScrollBarNode &&
            ReadUnmanaged((nint)viewer.ScrollBarNode, out AtkComponentNode node) &&
            node.Component == (AtkComponentBase*)viewer.ScrollBarComponent &&
            bar.ScrollMaxPosition >= 0 && bar.ScrollPosition >= 0 && bar.ScrollPosition <= bar.ScrollMaxPosition &&
            bar.PendingScrollPosition >= 0 && bar.PendingScrollPosition <= bar.ScrollMaxPosition;
    }

    private void RestoreScroll(AddonEvent _, AddonArgs args)
    {
        if (disposed || !framework.IsInFrameworkUpdateThread) return;
        var tab = Array.IndexOf(Panels, args.AddonName);
        if (tab < 0 || scrollPositions[tab] is not { } saved) return;
        var module = RaptureLogModule.Instance();
        if (module == null || module->UIModule != UIModule.Instance() || module->ChatTabIsPendingReload[tab]) return;
        scrollPositions[tab] = null;
        try
        {
            // Never apply an old view to a recreated panel, a different text node or a resized view.
            var panel = gui.GetAddonByName(Panels[tab]);
            if (panel.IsNull || panel.Address != saved.Panel || args.Addon.Address != saved.Panel ||
                !ReadUnmanaged(panel.Address, out AtkUnitBase addon) || !addon.IsReady || addon.Id != saved.AddonId) return;
            var pointer = (AddonChatLogPanel*)panel.Address;
            if (!ReadUnmanaged((nint)(&pointer->LogViewer), out LogViewer viewer) || (nint)viewer.ChatLogPanel != saved.Panel ||
                (nint)viewer.ChatText != saved.Text || (nint)viewer.ScrollBarComponent != saved.Scrollbar ||
                viewer.ChatTextWidth != saved.Width || viewer.DisplayableLineCount != saved.DisplayableLines ||
                !TryReadScrollbar(viewer, out var bar) || bar.IsBeingDragged || viewer.IsSelectingText || viewer.IsContextMenuShown) return;
            var last = Math.Min(saved.LastLine, viewer.TotalLineCount);
            pointer->LogViewer.FirstLineVisible = Math.Min(saved.FirstLine, last);
            pointer->LogViewer.LastLineVisible = last;
            pointer->LogViewer.IsScrolledBottom = false;
            // Use the installed ClientStructs member to update the thumb and its content offset;
            // restoring only the visual thumb would leave the next native update at the bottom.
            viewer.ScrollBarComponent->SetScrollPosition(Math.Min(saved.Position, bar.ScrollMaxPosition), true, false);
            viewer.ScrollBarComponent->PendingScrollPosition = Math.Min(saved.PendingPosition, bar.ScrollMaxPosition);
#if DEBUG
            log.Information("Chat item scroll restored: Tab={Tab}; Lines={First}..{Last}; Position={Position}; Pending={Pending}",
                tab, pointer->LogViewer.FirstLineVisible, pointer->LogViewer.LastLineVisible,
                viewer.ScrollBarComponent->ScrollPosition, viewer.ScrollBarComponent->PendingScrollPosition);
#endif
        }
        catch (Exception exception)
        {
            Failed = true; Diagnostic += "; chat scroll restoration failed";
            log.Error(exception, "Chat item display stopped after scroll restoration failed");
        }
    }

    private void ForgetScroll(AddonEvent _, AddonArgs args)
    {
        var tab = Array.IndexOf(Panels, args.AddonName);
        if (tab >= 0) scrollPositions[tab] = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        // The owner drains pending array updates before disposal. Do not enqueue another asynchronous
        // rebuild here: its PostRequestedUpdate would run after the restoration listener was removed.
        SetActive(false);
        disposed = true;
        lifecycle.UnregisterListener(RestoreScroll); lifecycle.UnregisterListener(ForgetScroll);
        Array.Clear(scrollPositions); format?.Dispose();
    }
}

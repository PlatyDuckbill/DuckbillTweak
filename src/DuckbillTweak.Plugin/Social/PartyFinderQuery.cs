using System.Runtime.InteropServices;
using Dalamud;
using Dalamud.Hooking;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using DuckbillTweak.Core.Social;
using DuckbillTweak.Plugin.Native;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Dalamud.Game.Chat;
using Lumina.Excel.Sheets;
using Dalamud.Game.Text;
using Dalamud.Game.Gui.Toast;
using System.Globalization;

namespace DuckbillTweak.Plugin.Social;

internal sealed record PartyFinderDetails(ulong Id, string Leader, string Comment, ushort World, ushort Duty,
    bool Roulette, byte Filled, byte Total, ushort ItemLevel, uint Remaining, byte Objective, byte Conditions,
    byte Loot, bool Beginners, long Tick, bool Available, PartyFinderRoster? Roster = null, uint Category = 0);

internal enum PartyFinderRequestState { Unavailable, Sent, Pending, Busy, Cooldown }

/// <summary>Requests detail data without invoking OpenListing or changing any Agent/UI field.</summary>
internal sealed unsafe class PartyFinderQuery : IDisposable
{
    private delegate byte RequestDelegate(nint proxy, ulong key, uint argument);
    private delegate void ReceiveDelegate(nint agent, nint detail);
    private readonly Hook<RequestDelegate>[] requests;
    private readonly Hook<ReceiveDelegate> receive;
    private readonly PartyFinderQueryLayout layout;
    private readonly int[] nativeIntentOffsets;
    private readonly IPluginLog log;
    private readonly IChatGui chat;
    private readonly IToastGui toast;
    private readonly Dictionary<string, uint> quietErrors = [];
    private const long ErrorCreditLifetimeMs = 2_000;
    private sealed record ErrorCredit(PartyFinderOutstanding Request, long Tick);
    private readonly List<ErrorCredit> errorCredits = [];
    private readonly object gate = new();
    private readonly PartyFinderQueryRouter router = new();
    private const string HandoffKey = "DuckbillTweak.PartyFinderQuery.Outstanding.v1";
    private readonly Queue<AgentLookingForGroup.Detailed> snapshots = new();
    private readonly Queue<PartyFinderDetails> completed = new();
    private readonly Dictionary<ulong, long> recent = [];
    private bool enabled, accepting, disposed, failed, stopping;
    private long activeSince, lastNativeRequest, lastNativeDispatch, lastSent;
    private string lastTrace = "";
    private PartyFinderOutstanding[]? published;
    private string runtimeFailure = "";
    public bool Failed { get { lock (gate) return failed; } }
    public bool TransportPending { get { lock (gate) return router.HasOutstanding || errorCredits.Any(c => Environment.TickCount64 - c.Tick < ErrorCreditLifetimeMs); } }
    private readonly string contractDiagnostic;
    public string Diagnostic { get { lock (gate) return contractDiagnostic + runtimeFailure; } }

    public PartyFinderQuery(IGameInteropProvider interop, NativeCodeResult<PartyFinderQueryLayout> contract, IPluginLog log,
        IChatGui chat, IDataManager data, IToastGui toast)
    {
        this.log = log;
        this.chat = chat;
        this.toast = toast;
        // The detail failure is emitted as row 974 through both formatted chat and ErrorToast.
        // Row 959 is a separate lookup failure. Validate each exact KR text independently.
        (uint Id, string Text)[] expectedErrors =
        [
            (959, "파티 찾기 정보를 불러오지 못했습니다."),
            (974, "파티 모집자 정보를 불러올 수 없습니다."),
        ];
        foreach (var (id, text) in expectedErrors)
        {
            if (data.GetExcelSheet<LogMessage>().TryGetRow(id, out var row) && row.Text.ExtractText() == text)
                quietErrors.Add(NormalizeError(text), id);
        }
        layout = contract.Value ?? throw new InvalidOperationException(contract.Reason);
        nativeIntentOffsets = [layout.OpenPendingOffset, layout.RefreshPendingOffset, layout.IdentityPendingOffset, layout.OwnPendingOffset];
        // ldflda can emit a memory touch even for an address-only field expression.
        // Use real local storage, never a fabricated pointer, for ClientStructs layout checks.
        AgentLookingForGroup localAgent = default;
        var agent = &localAgent;
        log.Information("Party Finder direct query initialization: validating local layout");
        if (AgentLookingForGroup.Addresses.PopulateListingData.Value != layout.ReceiveDetails ||
            sizeof(AgentLookingForGroup.Detailed) != 0x478 ||
            layout.OpenPendingOffset >= sizeof(AgentLookingForGroup) || layout.RefreshPendingOffset >= sizeof(AgentLookingForGroup) ||
            layout.IdentityPendingOffset >= sizeof(AgentLookingForGroup) || layout.OwnPendingOffset >= sizeof(AgentLookingForGroup) ||
            (byte*)&agent->InfoProxyCrossRealm - (byte*)agent != layout.InfoProxyOffset ||
            layout.ReplyStatusOffset >= sizeof(AgentLookingForGroup.Detailed))
            throw new InvalidOperationException("Party Finder request/receiver ClientStructs contract mismatch");
        contractDiagnostic = contract.Reason + $"; QuietLookupErrors={quietErrors.Count}/{expectedErrors.Length}";
        log.Information("Party Finder direct query initialization: local layout verified; creating request hooks");
        requests = new Hook<RequestDelegate>[3];
        try
        {
            requests[0] = interop.HookFromAddress<RequestDelegate>(layout.ListingRequest, (proxy, key, argument) => NativeRequest(0, proxy, key, argument));
            log.Information("Party Finder direct query initialization: listing request hook created");
            requests[1] = interop.HookFromAddress<RequestDelegate>(layout.ContentRequest, (proxy, key, argument) => NativeRequest(1, proxy, key, argument));
            requests[2] = interop.HookFromAddress<RequestDelegate>(layout.AccountRequest, (proxy, key, argument) => NativeRequest(2, proxy, key, argument));
            log.Information("Party Finder direct query initialization: request hooks created; creating detail hook");
            receive = interop.HookFromAddress<ReceiveDelegate>(layout.ReceiveDetails, Receive);
            chat.LogMessage += OnLogMessage;
            chat.CheckMessageHandled += OnChatError;
            toast.ErrorToast += OnErrorToast;
            toast.Toast += OnNormalToast;
        }
        catch
        {
            chat.LogMessage -= OnLogMessage; chat.CheckMessageHandled -= OnChatError;
            toast.ErrorToast -= OnErrorToast;
            toast.Toast -= OnNormalToast;
            foreach (var hook in requests) hook?.Dispose(); receive?.Dispose(); throw;
        }
        log.Information("Party Finder direct query contract: {Reason}; OpenListing is not called", Diagnostic);
        // Only BCL value arrays survive a development reload; no plugin types, pointers or player text.
        if (AppDomain.CurrentDomain.GetData(HandoffKey) is ulong[] saved)
            router.Restore(saved.Chunk(2).Where(pair => pair.Length == 2)
                .Select(pair => new PartyFinderOutstanding(pair[0], unchecked((long)pair[1]))), Environment.TickCount64);
    }

    // Native request bookkeeping does not read or retain a game pointer.
    private byte NativeRequest(int kind, nint proxy, ulong key, uint argument)
    {
        long token = 0;
        lock (gate)
        {
            lastNativeRequest = Environment.TickCount64;
            lastNativeDispatch = lastNativeRequest;
            // A real user request invalidates any unused credit from an earlier background failure.
            errorCredits.Clear();
            try { token = router.TrackNative((PartyFinderQueryKind)kind, key, lastNativeRequest, accepting); }
            catch (Exception exception) { Fail(exception); }
        }
        // Never hold the bookkeeping lock while the native request dispatches callbacks.
        var result = requests[kind].Original(proxy, key, argument);
        if (result == 0) lock (gate) router.CancelNative(token);
        return result;
    }

    public void Update(bool wanted, bool reset)
    {
        lock (gate)
        {
            if (disposed) return;
            wanted &= !stopping;
            var now = Environment.TickCount64;
            if (reset || (accepting && !wanted))
            {
                router.RetirePreview(); snapshots.Clear(); completed.Clear(); recent.Clear();
                lastNativeRequest = now;
            }
            errorCredits.RemoveAll(c => now - c.Tick >= ErrorCreditLifetimeMs);
            var expired = router.Advance(now);
            if (expired != 0 && accepting) completed.Enqueue(Unavailable(expired, now));
            accepting = wanted && !failed;
            if (!accepting) { completed.Clear(); snapshots.Clear(); }
            // Display waiting is bounded; late positive replies retain a separate, bounded ownership record.
            var keep = accepting || router.HasOutstanding || errorCredits.Count != 0;
            if (keep != enabled)
            {
                if (keep)
                {
                    try
                    {
                        receive.Enable();
                        foreach (var hook in requests) hook.Enable();
                        activeSince = Environment.TickCount64;
                        Trace("HooksEnabled");
                    }
                    catch (Exception exception)
                    {
                        foreach (var hook in requests) hook.Disable();
                        receive.Disable(); keep = false; Fail(exception);
                    }
                }
                else
                {
                    foreach (var hook in requests) hook.Disable();
                    receive.Disable(); router.Clear(); recent.Clear();
                    Trace("HooksDisabled");
                }
                enabled = keep;
            }
            PersistOwnership();
        }
    }

    public PartyFinderRequestState TryRequest(ulong id)
    {
        lock (gate)
        {
            var now = Environment.TickCount64;
            if (!enabled || !accepting || failed || id == 0) return Waiting("QueryUnavailable", PartyFinderRequestState.Unavailable);
            if (router.Pending) return Waiting("WaitingReply", router.PreviewId == id ? PartyFinderRequestState.Pending : PartyFinderRequestState.Busy);
            if (router.NativePending != 0) return Waiting("NativeReplyPending");
            if (now - activeSince < 1000) return Waiting("StartupSettling");
            if (now - lastSent < 2000) return Waiting("GlobalRateLimit", PartyFinderRequestState.Cooldown);
            if (recent.TryGetValue(id, out var tick) && now - tick < 10_000) return Waiting("ListingRateLimit", PartyFinderRequestState.Cooldown);
            var agent = AgentLookingForGroup.Instance();
            var proxy = InfoProxyCrossRealm.Instance();
            if (agent is null || proxy is null) return Waiting("AgentOrProxyUnavailable", PartyFinderRequestState.Unavailable);
            var windowActive = agent->IsAgentActive();
            if (!TryReadNativeIntent((nint)agent, out var nativeIntent)) return Waiting("NativeIntentUnreadable", PartyFinderRequestState.Unavailable);
            if (nativeIntent) return Waiting("NativeRequestPending");
            // An idle open window need not wait after each completed UI refresh. Its pending requests and
            // all four intents still take precedence; closed-window lookups keep the original settling delay.
            if (!windowActive && now - lastNativeRequest < 2000) return Waiting("NativeRequestSettling");
            if (!router.Begin(id, now)) return Waiting("OutstandingListingOrCapacity", PartyFinderRequestState.Cooldown);
            lastSent = now; recent[id] = now;
            PersistOwnership();
            foreach (var old in recent.Where(pair => now - pair.Value > 120_000).Select(pair => pair.Key).ToArray()) recent.Remove(old);
            try
            {
                // Bypass our bookkeeping hook: this request belongs to the preview, not the game UI.
                if (requests[0].Original((nint)proxy, id, 0) == 0)
                {
                    router.CancelPreview(id); PersistOwnership(); completed.Enqueue(Unavailable(id, now));
                    Trace("RequestNotSent");
                    return PartyFinderRequestState.Unavailable;
                }
                Trace(windowActive ? "RequestSentNativeWindowActive" : "RequestSentNativeWindowInactive");
                return PartyFinderRequestState.Sent;
            }
            catch (Exception exception)
            {
                // Dispatch may have happened before an exception. Keep its ownership until bounded expiry.
                router.RetirePreview(); PersistOwnership(); Fail(exception); return PartyFinderRequestState.Unavailable;
            }
        }
    }

    public bool TryTake(out PartyFinderDetails? result)
    {
        lock (gate)
        {
            result = completed.Count > 0 ? completed.Dequeue() : null;
            if (result is null && snapshots.Count > 0)
            {
                var detail = snapshots.Dequeue();
                try { result = Copy(detail); }
                catch (Exception exception)
                {
                    log.Warning(exception, "Party Finder preview text could not be decoded; native response routing was already completed");
                    result = Unavailable(detail.ListingId, Environment.TickCount64);
                }
            }
            return result is not null;
        }
    }

    private static PartyFinderDetails Unavailable(ulong id, long now) => new(id, "", "", 0, 0, false, 0, 0, 0, 0, 0, 0, 0, false, now, false);

    private void Receive(nint agent, nint pointer)
    {
        var forward = true;
        lock (gate)
        {
            if (!disposed && enabled)
            {
                try
                {
                    if (agent != (nint)AgentLookingForGroup.Instance() ||
                        !SafeMemory.ReadBytes(pointer, sizeof(AgentLookingForGroup.Detailed), out var bytes) ||
                        bytes.Length != sizeof(AgentLookingForGroup.Detailed))
                        throw new InvalidOperationException("Party Finder detail snapshot unreadable");
                    var detail = MemoryMarshal.Read<AgentLookingForGroup.Detailed>(bytes);
                    var intent = !TryReadNativeIntent(agent, out var nativeIntent) || nativeIntent;
                    var outstanding = router.Snapshot();
                    var route = router.Receive(new(detail.ListingId, detail.LeaderContentId, detail.LeaderAccountId), intent);
                    forward = route.Forward;
                    if (!forward && !route.Ambiguous && !intent && bytes[layout.ReplyStatusOffset] != 1)
                    {
                        var own = detail.ListingId != 0 ? outstanding.FirstOrDefault(p => p.Id == detail.ListingId)
                            : outstanding.Length == 1 ? outstanding[0] : default;
                        if (own.Id != 0 && own.Sent > lastNativeDispatch && errorCredits.All(c => c.Request != own))
                        {
                            if (errorCredits.Count >= 64) errorCredits.RemoveAt(0);
                            errorCredits.Add(new(own, Environment.TickCount64));
                        }
                    }
                    Trace($"Reply: HasId={detail.ListingId != 0}; Preview={route.CapturePreview}; Observed={route.ObserveNative}; Forward={forward}; Status={bytes[layout.ReplyStatusOffset]}; Ambiguous={route.Ambiguous}");
                    if (route.Ambiguous)
                    {
                        router.RetirePreview();
                        Fail(new InvalidOperationException("Anonymous Party Finder reply cannot be correlated; direct queries stopped, native handling takes precedence"));
                    }
                    if (accepting && (route.CapturePreview || route.ObserveNative) && detail.ListingId != 0)
                    {
                        if (bytes[layout.ReplyStatusOffset] == 1)
                        {
                            // Normal detail responses from this session may also supply a passive snapshot.
                            // Original delivery is unchanged; retired sessions cannot populate this queue.
                            if (snapshots.Count >= 64) snapshots.Dequeue();
                            snapshots.Enqueue(detail);
                        }
                        else if (route.CapturePreview) completed.Enqueue(Unavailable(route.PreviewId, Environment.TickCount64));
                    }
                    if (route.PreviewUnavailable && accepting)
                        completed.Enqueue(Unavailable(route.PreviewId, Environment.TickCount64));
                    PersistOwnership();
                }
                catch (Exception exception) { Fail(exception); }
            }
        }
        if (forward) receive.Original(agent, pointer);
    }

    private void OnLogMessage(ILogMessage message)
    {
        if (quietErrors.ContainsValue(message.LogMessageId) && TryMuteLookupError($"Log/Row{message.LogMessageId}"))
            message.PreventOriginal();
    }

    private void OnChatError(IHandleableChatMessage message)
    {
        // Some server error paths print already formatted chat instead of passing through LogMessage.
        if (message.LogKind is XivChatType.ErrorMessage or XivChatType.SystemError or XivChatType.SystemMessage &&
            quietErrors.TryGetValue(NormalizeError(message.OriginalMessage.ExtractText()), out var row) &&
            TryMuteLookupError($"Chat/{(ushort)message.LogKind}/Row{row}")) message.PreventOriginal();
    }

    private void OnErrorToast(ref SeString message, ref bool isHandled)
    {
        if (!isHandled && quietErrors.TryGetValue(NormalizeError(message.TextValue), out var row) &&
            TryMuteLookupError($"ErrorToast/Row{row}")) isHandled = true;
    }

    private void OnNormalToast(ref SeString message, ref ToastOptions options, ref bool isHandled)
    {
        if (!isHandled && quietErrors.TryGetValue(NormalizeError(message.TextValue), out var row) &&
            TryMuteLookupError($"NormalToast/Row{row}")) isHandled = true;
    }

    private static string NormalizeError(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c) &&
        !char.IsControl(c) && char.GetUnicodeCategory(c) != UnicodeCategory.PrivateUse));

    private bool TryMuteLookupError(string source)
    {
        lock (gate)
        {
            Trace($"LookupErrorObserved: Source={source}; NativePending={router.NativePending}; Outstanding={router.HasOutstanding}; Credits={errorCredits.Count}");
            var agent = AgentLookingForGroup.Instance();
            if (disposed || !enabled || router.NativePending != 0 ||
                agent is null || !TryReadNativeIntent((nint)agent, out var nativeIntent) || nativeIntent) return false;
            var now = Environment.TickCount64;
            errorCredits.RemoveAll(c => now - c.Tick >= ErrorCreditLifetimeMs);
            PartyFinderOutstanding own;
            if (!router.TryGetExclusiveOutstanding(out own))
            {
                // A single failed lookup can queue both chat and an error toast. The short-lived credit
                // covers those outputs, and any native request invalidates it before native dispatch.
                if (router.HasOutstanding || errorCredits.Count == 0) return false;
                own = errorCredits[^1].Request;
            }
            if (own.Sent <= lastNativeDispatch) return false;
            Trace("BackgroundLookupErrorSuppressed");
            return true;
        }
    }

    private void PersistOwnership()
    {
        var next = router.Snapshot();
        if (published is not null && next.AsSpan().SequenceEqual(published)) return;
        AppDomain.CurrentDomain.SetData(HandoffKey, next
            .SelectMany(entry => new[] { entry.Id, unchecked((ulong)entry.Sent) }).ToArray());
        published = next;
    }

    private bool TryReadNativeIntent(nint agent, out bool pending)
    {
        pending = false;
        foreach (var offset in nativeIntentOffsets)
        {
            if (!SafeMemory.Read(agent + offset, out byte value)) return false;
            pending |= value != 0;
        }
        return true;
    }

    public void BeginShutdown() { lock (gate) { stopping = true; router.RetirePreview(); Update(false, false); } }

    private static PartyFinderDetails Copy(AgentLookingForGroup.Detailed detail)
    {
        static string String(ReadOnlySpan<byte> bytes)
        {
            var end = bytes.IndexOf((byte)0);
            return SeString.Parse(end >= 0 ? bytes[..end] : bytes).TextValue;
        }
        var slots = new PartyFinderSlotData[detail.Jobs.Length];
        for (var i = 0; i < slots.Length; i++)
            slots[i] = new(detail.Jobs[i], detail.SlotFlags[i], detail.MemberContentIds[i] != 0);
        return new(detail.ListingId, String(detail.Leader), String(detail.Comment), detail.HomeWorld, detail.DutyId,
            detail.Category == AgentLookingForGroup.DutyCategory.Roulette, detail.SlotsFilled, detail.TotalSlots,
            detail.AvgItemLv, detail.TimeLeft, (byte)detail.Objective, (byte)detail.CompletionStatus,
            (byte)detail.LootRule, detail.BeginnerFriendly != 0, Environment.TickCount64, true,
            new(slots, detail.NumberOfParties, true), (uint)detail.Category);
    }

    private void Fail(Exception exception)
    {
        if (!failed) log.Error(exception, "Party Finder direct query stopped; cached preview remains available");
        runtimeFailure = "; Stopped=" + exception.Message;
        failed = true; accepting = false;
        snapshots.Clear(); completed.Clear();
    }

    private PartyFinderRequestState Waiting(string state, PartyFinderRequestState result = PartyFinderRequestState.Busy)
    { Trace(state); return result; }

    private void Trace(string state)
    {
        if (state == lastTrace) return;
        lastTrace = state;
#if DEBUG
        // No listing IDs, names, comments or member identities are logged.
        log.Information("Party Finder direct query state: {State}", state);
#endif
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true; accepting = false;
            foreach (var hook in requests) hook.Disable();
            receive.Disable(); PersistOwnership(); router.Clear(); snapshots.Clear(); completed.Clear(); recent.Clear();
            errorCredits.Clear();
        }
        chat.LogMessage -= OnLogMessage;
        chat.CheckMessageHandled -= OnChatError;
        toast.ErrorToast -= OnErrorToast;
        toast.Toast -= OnNormalToast;
        foreach (var hook in requests) hook.Dispose();
        receive.Dispose();
    }
}

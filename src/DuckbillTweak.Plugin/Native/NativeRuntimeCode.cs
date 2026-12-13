using Dalamud;
using Dalamud.Plugin.Services;

namespace DuckbillTweak.Plugin.Native;

/// <summary>Running-game code reader: public Dalamud ISigScanner for .text matches, SafeMemory for reads.</summary>
internal sealed class NativeRuntimeCode(ISigScanner scanner, bool originalText = false) : INativeCodeReader
{
    public IReadOnlyList<nint> ScanAll(string pattern) => scanner.ScanAllText(pattern).ToArray();

    public bool TryRead(nint address, int length, out byte[] bytes)
    {
        if (!originalText || !scanner.IsCopy) return SafeMemory.ReadBytes(address, length, out bytes);
        // Public hook backends can retain a native entry jump after a plugin reload.
        // Query signatures/relative calls must inspect the same untouched text used by ScanAllText.
        var module = scanner.Module.BaseAddress;
        var offset = address - (module + (nint)scanner.TextSectionOffset);
        if (length <= 0 || length > scanner.TextSectionSize || offset < 0 || offset > scanner.TextSectionSize - length)
        { bytes = []; return false; }
        return SafeMemory.ReadBytes(scanner.SearchBase + (address - module), length, out bytes);
    }

    /// <summary>Resolves every code contract once at load. A failure only disables its own feature.</summary>
    public static (NativeCodeResult<NativePatch[]> Pvp, NativeCodeResult<ExchangeCurrencyLayout> Exchange,
        NativeCodeResult<ChatTextLayout> ChatText, NativeCodeResult<ExchangeItemLayout> ExchangeItem,
        NativeCodeResult<PartyFinderQueryLayout> PartyFinderQuery, NativeCodeResult<ChatLogRefreshLayout> ChatRefresh) Inspect(ISigScanner scanner)
    {
        var reader = new NativeRuntimeCode(scanner);
        return (Guard(() => NativeCode.ResolvePvpBubbles(reader)), Guard(() => NativeCode.ResolveExchangeCurrency(reader)),
            Guard(() => NativeCode.ResolveChatTextLayout(reader)), Guard(() => NativeCode.ResolveExchangeItem(reader)),
            Guard(() =>
            {
                var result = NativeCode.ResolvePartyFinderQuery(new NativeRuntimeCode(scanner, originalText: true));
                return result with { Reason = result.Reason + $"; CodeSource={(scanner.IsCopy ? "Dalamud original .text copy" : "live .text")}" };
            }), Guard(() => NativeCode.ResolveChatLogRefresh(new NativeRuntimeCode(scanner, originalText: true))));
    }

    private static NativeCodeResult<T> Guard<T>(Func<NativeCodeResult<T>> resolve) where T : class
    {
        try { return resolve(); }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException or KeyNotFoundException)
        { return NativeCodeResult<T>.Fail($"scan failed ({ex.GetType().Name})"); }
    }
}

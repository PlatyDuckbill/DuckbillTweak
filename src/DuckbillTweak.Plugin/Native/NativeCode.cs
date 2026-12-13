namespace DuckbillTweak.Plugin.Native;

/// <summary>Reads code from the running game (Dalamud ISigScanner + SafeMemory) or from an executable file (GameDataProbe).</summary>
internal interface INativeCodeReader
{
    /// <summary>Every match of an IDA-style pattern ("?? " wildcards) in .text, as addresses usable with <see cref="TryRead"/>.</summary>
    IReadOnlyList<nint> ScanAll(string pattern);
    bool TryRead(nint address, int length, out byte[] bytes);
}

internal sealed record NativePatch(nint Address, byte[] Original, byte[] Replacement);

/// <summary>Addon field offsets of ShopExchangeCurrency, read from the instructions that use them.</summary>
internal sealed record ExchangeCurrencyLayout(int MapOffset, int CountOffset, int RecordOffset, int TabOffset)
{
    public const int Capacity = 60;
    public const int RecordStride = 0x40;
}

/// <summary>Item exchange compact map and reward ID value block, derived from KR instructions.</summary>
internal sealed record ExchangeItemLayout(int MapOffset, int ItemIdValue);

/// <summary>Read-only text scrolling fields resolved from their KR producer and two independent consumers.</summary>
internal sealed record ChatTextLayout(int OffsetX, int OffsetY, int FlagsByte, int ScreenX, int ScreenY);

internal sealed record ChatLogRefreshLayout(nint FormatMessage, int ReloadOffset, int TabsOffset, int TabStride);

/// <summary>KR Party Finder agent OpenListing member-function entry, validated in .text.</summary>
internal sealed record PartyFinderListingOpener(nint Address, int InfoProxyOffset, int DetailedListingOffset);

internal sealed record PartyFinderQueryLayout(nint ListingRequest, nint ContentRequest, nint AccountRequest,
    nint ReceiveDetails, int OpenPendingOffset, int RefreshPendingOffset, int IdentityPendingOffset,
    int OwnPendingOffset, int InfoProxyOffset, int ReplyStatusOffset);

/// <summary>A per-feature code contract: either the resolved value or the reason it is unavailable.</summary>
internal sealed record NativeCodeResult<T>(T? Value, string Reason) where T : class
{
    public bool Available => Value is not null;
    public static NativeCodeResult<T> Fail(string reason) => new(null, reason);
}

/// <summary>
/// KR instruction signatures for features that touch executable-specific code or addon fields that
/// ClientStructs does not describe. Replaces the former exact game SHA-256 gate (2026-11-10, same approach as
/// DuckbillFisher's per-feature runtime contracts): each feature resolves its own code in the running game and only
/// that feature turns off when a pattern is missing, ambiguous or inconsistent. Patterns were derived from the KR
/// 2026.10.06 analysis and re-verified unique on KR 2026.11.03. Evidence: docs/NATIVE-UI.md.
/// The same resolver runs offline in GameDataProbe native-contract, so the plugin and the probe cannot diverge.
/// </summary>
internal static class NativeCode
{
    // KR 2026.11.25: original display formatter, tab reload consumer and timestamp-setting producer.
    internal const string ChatFormatPattern =
        "40 55 53 56 57 41 54 41 55 41 56 41 57 48 8D 6C 24 ?? 48 81 EC ?? ?? ?? ?? 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 45 ?? 48 83 B9 ?? ?? ?? ?? 00 49 8B F9 4C 8B 7D ?? 49 8B D8 4C 8B 65 ?? 48 8B F1";
    internal const string ChatReloadLoopPattern =
        "49 8D 9E ?? ?? ?? ?? 49 8D BE ?? ?? ?? ?? 80 3B 00 74 0B 48 8B D7 49 8B CE E8 ?? ?? ?? ?? 48 8B D7 49 8B CE E8 ?? ?? ?? ?? C6 03 00 48 81 C7 ?? ?? ?? ?? 48 FF C3 48 83 EE 01 75 D2";
    internal const string ChatReloadSetterPattern =
        "41 8B C0 38 94 08 ?? ?? ?? ?? 74 0F 88 94 08 ?? ?? ?? ?? C6 84 08 ?? ?? ?? ?? 01 C3";

    public static NativeCodeResult<ChatLogRefreshLayout> ResolveChatLogRefresh(INativeCodeReader reader)
    {
        var patterns = new[] { ChatFormatPattern, ChatReloadLoopPattern, ChatReloadSetterPattern };
        var addresses = new nint[3];
        var bytes = new byte[3][];
        for (var i = 0; i < patterns.Length; i++)
        {
            if (Single(reader, patterns[i], $"chat formatter/reload {i}", out addresses[i]) is { } error)
                return NativeCodeResult<ChatLogRefreshLayout>.Fail(error);
            var pattern = Parse(patterns[i]);
            if (!reader.TryRead(addresses[i], pattern.Length, out bytes[i]) || !Match(bytes[i], pattern))
                return NativeCodeResult<ChatLogRefreshLayout>.Fail("chat formatter/reload instructions changed after scan");
        }
        var reload = BitConverter.ToInt32(bytes[1], 3);
        var tabs = BitConverter.ToInt32(bytes[1], 10);
        var stride = BitConverter.ToInt32(bytes[1], 47);
        var rebuild = addresses[1] + 30 + BitConverter.ToInt32(bytes[1], 26);
        var update = addresses[1] + 41 + BitConverter.ToInt32(bytes[1], 37);
        if (rebuild == update || !reader.TryRead(rebuild, 4, out var rebuildEntry) ||
            !rebuildEntry.AsSpan().SequenceEqual(new byte[] { 0x48, 0x89, 0x5C, 0x24 }) ||
            !reader.TryRead(update, 4, out var updateEntry) ||
            !updateEntry.AsSpan().SequenceEqual(new byte[] { 0x48, 0x89, 0x4C, 0x24 }))
            return NativeCodeResult<ChatLogRefreshLayout>.Fail("chat tab rebuild/update target shape mismatch");
        if (reload != BitConverter.ToInt32(bytes[2], 22) ||
            BitConverter.ToInt32(bytes[2], 6) != BitConverter.ToInt32(bytes[2], 15) ||
            BitConverter.ToInt32(bytes[2], 6) != reload + 5 ||
            reload is < 0x100 or > 0x10000 || tabs is < 0x100 or > 0x10000 || stride is < 0x100 or > 0x4000 ||
            tabs + 5 * stride > reload)
            return NativeCodeResult<ChatLogRefreshLayout>.Fail("chat tab reload producer/consumer disagree");
        return new(new(addresses[0], reload, tabs, stride),
            $"formatter unique; reload={reload:X}; tabs={tabs:X}; stride={stride:X}; timestamp setter and reload loop agree");
    }

    // KR 2026.11.25 ShopExchangeItem refresh and primary/secondary row populators.
    internal const string ExchangeItemMapWritePattern =
        "45 84 FF 75 ?? 44 8B 44 24 ?? 8B CE 43 89 8C 86 ?? ?? ?? ?? 41 FF C0 44 89 44 24";
    internal const string ExchangeItemMapReadPattern =
        "4C 8D AE ?? ?? ?? ?? 8B F8 48 8B 69 30 8B 84 BE ?? ?? ?? ?? 48 6B C8 58";
    internal const string ExchangeItemSecondaryMapPattern =
        "48 8B 53 08 8B C8 24 01 48 8B 6A 30 0F B6 D0 8B 8C 8F ?? ?? ?? ?? 03 8F ?? ?? ?? ?? 48 6B D9 58";
    internal const string ExchangeItemIdValuePattern =
        "8B 8C 24 ?? ?? ?? ?? 48 8B BC 24 ?? ?? ?? ?? 81 C1 ?? ?? ?? ?? 48 C1 E1 04 48 03 CF E8 ?? ?? ?? ?? 48 8B 4C 24 ?? 42 89 84 33";

    public static NativeCodeResult<ExchangeItemLayout> ResolveExchangeItem(INativeCodeReader reader)
    {
        var patterns = new[] { ExchangeItemMapWritePattern, ExchangeItemMapReadPattern,
            ExchangeItemSecondaryMapPattern, ExchangeItemIdValuePattern };
        var bytes = new byte[patterns.Length][];
        for (var i = 0; i < patterns.Length; i++)
        {
            if (Single(reader, patterns[i], $"item exchange contract {i}", out var address) is { } error)
                return NativeCodeResult<ExchangeItemLayout>.Fail(error);
            var parsed = Parse(patterns[i]);
            if (!reader.TryRead(address, parsed.Length, out bytes[i]) || !Match(bytes[i], parsed))
                return NativeCodeResult<ExchangeItemLayout>.Fail("item exchange instructions changed after scan");
        }
        var map = BitConverter.ToInt32(bytes[0], 16);
        var idValue = BitConverter.ToInt32(bytes[3], 17);
        if (map != BitConverter.ToInt32(bytes[1], 16) || map != BitConverter.ToInt32(bytes[2], 18))
            return NativeCodeResult<ExchangeItemLayout>.Fail("item map producer/primary/secondary disagree");
        if (map is < 0x100 or > 0xF000 || (map & 3) != 0 || idValue is < 8 or > 4096)
            return NativeCodeResult<ExchangeItemLayout>.Fail("item exchange field/value block outside supported range");
        return new(new(map, idValue), $"map={map:X}; itemIdValue={idValue:X}; producer and both reward rows agree");
    }

    // PvP chat bubble suppression gates (KR 2026.10.06 RVA CD5682/CD568A/CD571E; 2026.11.03 CD53C2/CD53CA/CD545E).
    //   test byte [g],4 / je / cmp byte [g],40h / jae / mov sil,1 (patch 1) / jmp / xor sil,sil / call state (patch 2) / or al,sil
    internal const string PvpGatePattern =
        "F6 05 ?? ?? ?? ?? 04 74 0E 80 3D ?? ?? ?? ?? 40 73 05 40 B6 01 EB 03 40 32 F6 E8 ?? ?? ?? ?? 40 0A C6 48 8D 0D";
    //   switch on content type byte [rax+3] → mov sil,1 (patch 3) / mov rax,[g]
    internal const string PvpContextPattern =
        "0F B6 48 03 83 E9 02 74 14 83 E9 01 74 0F 83 E9 03 74 0A 83 E9 01 74 05 83 F9 02 75 03 40 B6 01 48 8B 05";
    //   Callee of patch 2: bool query (instance → virtual → test al,3). Replacing the call with xor eax,eax returns false.
    internal const string PvpStateCalleePattern =
        "48 83 EC 28 48 8B 0D ?? ?? ?? ?? E8 ?? ?? ?? ?? 48 85 C0 74 17 48 8B 10 48 8B C8 FF 92 ?? ?? ?? ?? A8 03 74 07 B0 01 48 83 C4 28 C3 32 C0 48 83 C4 28 C3";
    private const int PvpGateSet = 18, PvpStateCall = 26, PvpContextSet = 29, PvpMaxSpan = 0x100;

    // ShopExchangeCurrency (KR 2026.10.06 RVA 12C1B59/12C2D5F/12C2BAB/12C26CB; 2026.11.03 12C1909/12C2B0F/12C295B/12C247B).
    //   refresh: mov [rsi+rdi*4+map],eax (compact row map producer)
    internal const string ExchangeMapWritePattern = "8B BC 24 ?? ?? ?? ?? 8B C8 89 84 BE ?? ?? ?? ?? FF C7 89 BC 24";
    //   row render: mov ebp,[rsi+rbx*4+map] / shl rbp,6 / add rbp,rsi (consumer, 0x40 record stride)
    internal const string ExchangeMapReadPattern =
        "0F B6 D0 80 E2 01 8B D8 E8 ?? ?? ?? ?? 8B AC 9E ?? ?? ?? ?? 45 33 C9 48 8B 47 08 45 33 C0 48 C1 E5 06 48 03 EE";
    //   tooltip: add ebp,[rbx+count] / shl rcx,6 / mov eax,[rcx+rbx+record] (record item ID)
    internal const string ExchangeRecordPattern =
        "85 C0 74 06 03 AB ?? ?? ?? ?? 66 44 89 7C 24 ?? 48 63 CD 48 C1 E1 06 8B 84 19 ?? ?? ?? ??";
    //   tab selection: movzx eax,byte [rbx+tab] / ... / mov [rbx+tab],dl
    internal const string ExchangeTabPattern = "0F B6 83 ?? ?? ?? ?? 33 D2 FF C0 41 F7 F1 88 93 ?? ?? ?? ??";

    // KR 2026.11.25: LogViewer writes text offsets; the text hit test and item-tooltip anchor read them.
    // These are read-only field contracts. No event handler, listener, vtable or game instruction is patched.
    internal const string ChatTextOffsetWritePattern = "44 89 A8 ?? ?? ?? ?? 4C 8B 6C 24 ?? 44 89 A0 ?? ?? ?? ?? 4C 8B 64 24";
    internal const string ChatTextHitPattern = "F6 87 ?? ?? ?? ?? 01 F3 0F 2C 77 ?? F3 44 0F 2C 77 ?? 74 0F 66 03 B7 ?? ?? ?? ?? 66 44 03 B7 ?? ?? ?? ??";
    internal const string ChatTextAnchorXPattern = "41 8B 44 24 08 41 03 04 24 99 2B C2 D1 F8 66 03 D8 66 03 99 ?? ?? ?? ??";
    internal const string ChatTextAnchorYPattern = "41 8B 44 24 0C 44 0F B7 C3 41 03 44 24 04 99 2B C2 B2 01 D1 F8 66 03 81 ?? ?? ?? ?? 49 8B 4E 38";

    // AgentLookingForGroup.OpenListing(ulong). Matched the KR client executable and the pinned FCS member contract.
    internal const string PartyFinderOpenListingPattern =
        "48 89 5C 24 ?? 57 48 83 EC ?? 48 8B FA 48 8B D9 E8 ?? ?? ?? ?? 48 8B 8B ?? ?? ?? ?? 48 85 C9 74 ?? 45 33 C0 48 8B D7 E8 ?? ?? ?? ?? 84 C0";
    // Agent detailed-view event reads LastViewedListing.ListingId and sends it to the same InfoProxy request helper.
    internal const string PartyFinderDetailedEventPattern =
        "48 8B 8B ?? ?? ?? ?? 66 89 83 ?? ?? ?? ?? 40 88 BB ?? ?? ?? ?? 48 85 C9 74 ?? 48 8B 93 ?? ?? ?? ?? 48 85 D2 74 ?? 45 33 C0 E8 ?? ?? ?? ??";

    private const string PartyFinderRequestPrefix =
        "48 89 5C 24 ?? 57 48 81 EC ?? ?? ?? ?? 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 84 24 ?? ?? ?? ?? 48 8B 0D ?? ?? ?? ?? 41 8B D8 ";
    private const string PartyFinderRequestBody =
        " E8 ?? ?? ?? ?? 48 85 C0 74 34 45 33 C9 C7 44 24 20 ?? ?? ?? ?? 45 33 C0 48 C7 44 24 28 20 00 00 00 48 8D 54 24 20 48 89 7C 24 40 48 8B C8 89 5C 24 48 C6 44 24 4C ";
    internal static string PartyFinderRequestPattern(int kind) => PartyFinderRequestPrefix +
        (kind == 2 ? "8B FA" : "48 8B FA") + PartyFinderRequestBody + $"{kind:X2} E8 ?? ?? ?? ?? B0 01";
    internal const string PartyFinderReceiverPattern =
        "40 55 53 41 54 41 57 48 8D AC 24 ?? ?? ?? ?? B8 ?? ?? ?? ?? E8 ?? ?? ?? ?? 48 2B E0 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 85 ?? ?? ?? ?? 80 B9 ?? ?? ?? ?? 00 4C 8B FA 48 89 54 24 ?? 48 8B D9 74 ?? C6 81 ?? ?? ?? ?? 00 48 8B 42 20 48 89 81 ?? ?? ?? ?? 48 8B 42 28 48 89 81 ?? ?? ?? ?? 45 33 E4 44 38 A1 ?? ?? ?? ?? 0F 84 ?? ?? ?? ?? 44 88 A1 ?? ?? ?? ?? 4C 39 22 44 0F B6 42 ?? 41 8B D4 0F 95 C0 41 80 F8 01 0F B6 C8 0F 44 D1 84 D2 75 ??";
    internal const string PartyFinderRefreshQueryPattern =
        "40 53 48 83 EC 20 48 8B D9 C6 81 ?? ?? ?? ?? 00 48 8B 89 ?? ?? ?? ?? 48 85 C9 74 ?? 48 8B 93 ?? ?? ?? ?? 48 85 D2 74 ?? 45 33 C0 E8 ?? ?? ?? ?? 88 83 ?? ?? ?? ??";
    internal const string PartyFinderOwnQueryPattern =
        "48 89 5C 24 ?? 57 48 83 EC ?? 48 8B B9 ?? ?? ?? ?? 48 8B D9 C6 81 ?? ?? ?? ?? 00 48 85 FF 74 ?? 48 8B 49 ?? 48 8B 01 FF 90 ?? ?? ?? ?? 48 8B C8 E8 ?? ?? ?? ?? 45 33 C0 48 8B D0 48 8B CF E8 ?? ?? ?? ?? 88 83 ?? ?? ?? ??";
    internal const string PartyFinderOwnReplyPattern =
        "44 38 A3 ?? ?? ?? ?? 74 ?? 48 8B 4B 10 48 8B 01 FF 90 ?? ?? ?? ?? 48 8B C8 E8 ?? ?? ?? ?? 49 39 47 10 75 ?? 44 88 A3 ?? ?? ?? ??";

    public static NativeCodeResult<PartyFinderQueryLayout> ResolvePartyFinderQuery(INativeCodeReader reader)
    {
        var opener = ResolvePartyFinderListingOpener(reader);
        if (opener.Value is not { } open) return NativeCodeResult<PartyFinderQueryLayout>.Fail(opener.Reason);
        var requests = new nint[3];
        nint send = 0;
        uint opcode = 0;
        for (var kind = 0; kind < requests.Length; kind++)
        {
            var pattern = Parse(PartyFinderRequestPattern(kind));
            if (Single(reader, PartyFinderRequestPattern(kind), $"Party Finder request {kind}", out requests[kind]) is { } error)
                return NativeCodeResult<PartyFinderQueryLayout>.Fail(error);
            if (!reader.TryRead(requests[kind], pattern.Length, out var bytes) || !Match(bytes, pattern))
                return NativeCodeResult<PartyFinderQueryLayout>.Fail("request instructions changed after scan");
            var call = pattern.Length - 7;
            var target = requests[kind] + call + 5 + BitConverter.ToInt32(bytes, call + 1);
            var packetOffset = bytes.AsSpan().IndexOf(new byte[] { 0xC7, 0x44, 0x24, 0x20 });
            if (packetOffset < 0) return NativeCodeResult<PartyFinderQueryLayout>.Fail("request opcode assignment missing");
            var packet = BitConverter.ToUInt32(bytes, packetOffset + 4);
            if (kind > 0 && (target != send || packet != opcode))
                return NativeCodeResult<PartyFinderQueryLayout>.Fail("request family send target/opcode mismatch");
            send = target; opcode = packet;
        }
        if (!reader.TryRead(open.Address, 80, out var member) || member[59] != 0xC6 || member[60] != 0x83 || member[65] != 1 ||
            open.Address + 44 + BitConverter.ToInt32(member, 40) != requests[0])
            return NativeCodeResult<PartyFinderQueryLayout>.Fail("OpenListing request/intent write mismatch");
        if (Single(reader, PartyFinderReceiverPattern, "Party Finder detail receiver", out var receiver) is { } receiverError)
            return NativeCodeResult<PartyFinderQueryLayout>.Fail(receiverError);
        if (Single(reader, PartyFinderRefreshQueryPattern, "Party Finder detail refresh", out var refresh) is { } refreshError)
            return NativeCodeResult<PartyFinderQueryLayout>.Fail(refreshError);
        var receiverPattern = Parse(PartyFinderReceiverPattern); var refreshPattern = Parse(PartyFinderRefreshQueryPattern);
        if (!reader.TryRead(receiver, receiverPattern.Length, out var receiveBytes) || !Match(receiveBytes, receiverPattern) ||
            !reader.TryRead(refresh, refreshPattern.Length, out var refreshBytes) || !Match(refreshBytes, refreshPattern))
            return NativeCodeResult<PartyFinderQueryLayout>.Fail("detail receiver/refresh bytes changed after scan");
        var pending = BitConverter.ToInt32(member, 61);
        var refreshPending = BitConverter.ToInt32(refreshBytes, 11);
        if (pending != BitConverter.ToInt32(receiveBytes, 100) || pending != BitConverter.ToInt32(receiveBytes, 113) ||
            refreshPending != BitConverter.ToInt32(refreshBytes, 50) ||
            refresh + 48 + BitConverter.ToInt32(refreshBytes, 44) != requests[0])
            return NativeCodeResult<PartyFinderQueryLayout>.Fail("request/receiver intent fields or refresh target disagree");
        if (pending is < 0x1000 or > 0x8000 || refreshPending is < 0x1000 or > 0x8000 || pending == refreshPending ||
            !reader.TryRead(send, 4, out var sendEntry) || sendEntry[0] is < 0x40 or > 0x4F)
            return NativeCodeResult<PartyFinderQueryLayout>.Fail("query field/send target outside supported shape");
        var statusLoad = receiveBytes.AsSpan().IndexOf(new byte[] { 0x44, 0x0F, 0xB6, 0x42 });
        if (statusLoad < 0) return NativeCodeResult<PartyFinderQueryLayout>.Fail("reply status load missing");
        var identityRead = receiveBytes.AsSpan().IndexOf(new byte[] { 0x80, 0xB9 });
        var identityClear = receiveBytes.AsSpan().IndexOf(new byte[] { 0xC6, 0x81 });
        if (identityRead < 0 || identityClear < 0)
            return NativeCodeResult<PartyFinderQueryLayout>.Fail("identity query intent load/clear missing");
        var identityPending = BitConverter.ToInt32(receiveBytes, identityRead + 2);
        if (identityPending != BitConverter.ToInt32(receiveBytes, identityClear + 2))
            return NativeCodeResult<PartyFinderQueryLayout>.Fail("identity query intent load/clear disagree");
        if (Single(reader, PartyFinderOwnQueryPattern, "Party Finder own query", out var ownQuery) is { } ownQueryError)
            return NativeCodeResult<PartyFinderQueryLayout>.Fail(ownQueryError);
        if (Single(reader, PartyFinderOwnReplyPattern, "Party Finder own query receiver", out var ownReply) is { } ownReplyError)
            return NativeCodeResult<PartyFinderQueryLayout>.Fail(ownReplyError);
        var ownPattern = Parse(PartyFinderOwnQueryPattern); var ownReplyPattern = Parse(PartyFinderOwnReplyPattern);
        if (!reader.TryRead(ownQuery, ownPattern.Length, out var ownBytes) || !Match(ownBytes, ownPattern) ||
            !reader.TryRead(ownReply, ownReplyPattern.Length, out var ownReplyBytes) || !Match(ownReplyBytes, ownReplyPattern) ||
            ownReply <= receiver || ownReply - receiver > 0x2000)
            return NativeCodeResult<PartyFinderQueryLayout>.Fail("own query/receiver shape changed");
        var ownClear = ownBytes.AsSpan().IndexOf(new byte[] { 0xC6, 0x81 });
        var ownPending = BitConverter.ToInt32(ownReplyBytes, 3);
        var ownCall = ownPattern.Length - 11;
        if (ownClear < 0 || ownPending != BitConverter.ToInt32(ownBytes, ownClear + 2) ||
            ownPending != BitConverter.ToInt32(ownBytes, ownBytes.Length - 4) ||
            ownPending != BitConverter.ToInt32(ownReplyBytes, ownReplyBytes.Length - 4) ||
            ownQuery + ownCall + 5 + BitConverter.ToInt32(ownBytes, ownCall + 1) != requests[1] ||
            identityPending is < 0x1000 or > 0x8000 || ownPending is < 0x1000 or > 0x8000 ||
            new[] { pending, refreshPending, identityPending, ownPending }.Distinct().Count() != 4)
            return NativeCodeResult<PartyFinderQueryLayout>.Fail("own/identity query intent or request target disagree");
        return new(new(requests[0], requests[1], requests[2], receiver, pending, refreshPending, identityPending, ownPending, open.InfoProxyOffset,
                receiveBytes[statusLoad + 4]),
            $"three unique request modes; shared opcode={opcode:X}/send; open={pending:X}; refresh={refreshPending:X}; identity={identityPending:X}; own={ownPending:X}; intent fields cross-checked");
    }

    public static NativeCodeResult<PartyFinderListingOpener> ResolvePartyFinderListingOpener(INativeCodeReader reader)
    {
        if (Single(reader, PartyFinderOpenListingPattern, "Party Finder OpenListing", out var address) is { } error)
            return NativeCodeResult<PartyFinderListingOpener>.Fail(error);
        if (Single(reader, PartyFinderDetailedEventPattern, "Party Finder detailed listing event", out var detailEvent) is { } eventError)
            return NativeCodeResult<PartyFinderListingOpener>.Fail(eventError);
        var pattern = Parse(PartyFinderOpenListingPattern);
        if (!reader.TryRead(address, pattern.Length, out var bytes) || !Match(bytes, pattern))
            return NativeCodeResult<PartyFinderListingOpener>.Fail("OpenListing bytes changed after scan");
        if (bytes[39] != 0xE8) return NativeCodeResult<PartyFinderListingOpener>.Fail("OpenListing request call shape mismatch");
        if (!reader.TryRead(detailEvent, Parse(PartyFinderDetailedEventPattern).Length, out var eventBytes) ||
            !Match(eventBytes, Parse(PartyFinderDetailedEventPattern)))
            return NativeCodeResult<PartyFinderListingOpener>.Fail("detailed event bytes changed after scan");
        var openHelper = address + 44 + BitConverter.ToInt32(bytes, 40);
        var eventHelper = detailEvent + 46 + BitConverter.ToInt32(eventBytes, 42);
        var infoProxyOffset = BitConverter.ToInt32(bytes, 24);
        var eventInfoProxyOffset = BitConverter.ToInt32(eventBytes, 3);
        var detailedListingOffset = BitConverter.ToInt32(eventBytes, 29);
        if (openHelper != eventHelper)
            return NativeCodeResult<PartyFinderListingOpener>.Fail($"OpenListing/detail helper mismatch ({openHelper:X}/{eventHelper:X})");
        if (infoProxyOffset != eventInfoProxyOffset || infoProxyOffset is < 0x80 or > 0x4000)
            return NativeCodeResult<PartyFinderListingOpener>.Fail("InfoProxy field displacement mismatch");
        if (detailedListingOffset is < 0x1000 or > 0x8000 || (detailedListingOffset & 7) != 0)
            return NativeCodeResult<PartyFinderListingOpener>.Fail("detailed listing field displacement outside agent range");
        var target = openHelper;
        if (target <= 0 || target == address || !reader.TryRead(target, 4, out var callee) ||
            callee[0] is < 0x40 or > 0x4F || callee[1] is not (0x53 or 0x55 or 0x56 or 0x57 or 0x8B or 0x89 or 0x83))
            return NativeCodeResult<PartyFinderListingOpener>.Fail("OpenListing helper target shape mismatch");
        return new(new(address, infoProxyOffset, detailedListingOffset),
            $"unique .text member; detailed={detailedListingOffset:X}; request helpers agree; x64 entry verified");
    }

    public static NativeCodeResult<ChatTextLayout> ResolveChatTextLayout(INativeCodeReader reader)
    {
        if (Single(reader, ChatTextOffsetWritePattern, "chat text offset writer", out var writer) is { } e1) return NativeCodeResult<ChatTextLayout>.Fail(e1);
        if (Single(reader, ChatTextHitPattern, "chat link hit test", out var hit) is { } e2) return NativeCodeResult<ChatTextLayout>.Fail(e2);
        if (Single(reader, ChatTextAnchorXPattern, "chat link X anchor", out var anchorX) is { } e3) return NativeCodeResult<ChatTextLayout>.Fail(e3);
        if (Single(reader, ChatTextAnchorYPattern, "chat link Y anchor", out var anchorY) is { } e4) return NativeCodeResult<ChatTextLayout>.Fail(e4);
        if (!reader.TryRead(writer, 23, out var w) || !reader.TryRead(hit, 35, out var h) ||
            !reader.TryRead(anchorX, 24, out var ax) || !reader.TryRead(anchorY, 28, out var ay))
            return NativeCodeResult<ChatTextLayout>.Fail("chat text instructions unreadable");
        var x = BitConverter.ToInt32(w, 3); var y = BitConverter.ToInt32(w, 15);
        if (x != BitConverter.ToInt32(h, 23) || y != BitConverter.ToInt32(h, 31) ||
            x != BitConverter.ToInt32(ax, 20) || y != BitConverter.ToInt32(ay, 24))
            return NativeCodeResult<ChatTextLayout>.Fail("chat text writer/hit test/tooltip anchor disagree");
        if (x < 0 || y != x + sizeof(int) || y > 4096 || anchorY <= anchorX || anchorY - anchorX > 256)
            return NativeCodeResult<ChatTextLayout>.Fail("chat text field/anchor shape unsupported");
        return new(new(x, y, BitConverter.ToInt32(h, 2), h[11], h[17]), $"x={x:X}; y={y:X}; ReadOnly=True");
    }

    public static NativeCodeResult<NativePatch[]> ResolvePvpBubbles(INativeCodeReader reader)
    {
        if (Single(reader, PvpGatePattern, "gate", out var gate) is { } gateError) return NativeCodeResult<NativePatch[]>.Fail(gateError);
        if (Single(reader, PvpContextPattern, "context", out var context) is { } contextError) return NativeCodeResult<NativePatch[]>.Fail(contextError);
        var set1 = gate + PvpGateSet; var call = gate + PvpStateCall; var set3 = context + PvpContextSet;
        if (set3 <= call || set3 - set1 > PvpMaxSpan) return NativeCodeResult<NativePatch[]>.Fail("gate and context are not in one function");
        if (!reader.TryRead(call, 5, out var callBytes) || callBytes[0] != 0xE8) return NativeCodeResult<NativePatch[]>.Fail("state call unreadable");
        var callee = call + 5 + BitConverter.ToInt32(callBytes, 1);
        var calleePattern = Parse(PvpStateCalleePattern);
        if (!reader.TryRead(callee, calleePattern.Length, out var calleeBytes) || !Match(calleeBytes, calleePattern))
            return NativeCodeResult<NativePatch[]>.Fail("state call target differs from the inspected query");
        return new([
            new(set1, [0x40, 0xB6, 0x01], [0x40, 0x30, 0xF6]),
            new(call, callBytes, [0x31, 0xC0, 0x90, 0x90, 0x90]),
            new(set3, [0x40, 0xB6, 0x01], [0x90, 0x90, 0x90]),
        ], $"sites={set1:X},{call:X},{set3:X}");
    }

    public static NativeCodeResult<ExchangeCurrencyLayout> ResolveExchangeCurrency(INativeCodeReader reader)
    {
        if (Single(reader, ExchangeMapWritePattern, "map write", out var producer) is { } e1) return NativeCodeResult<ExchangeCurrencyLayout>.Fail(e1);
        if (Single(reader, ExchangeMapReadPattern, "map read", out var renderer) is { } e2) return NativeCodeResult<ExchangeCurrencyLayout>.Fail(e2);
        if (Single(reader, ExchangeRecordPattern, "record", out var tooltip) is { } e3) return NativeCodeResult<ExchangeCurrencyLayout>.Fail(e3);
        if (Single(reader, ExchangeTabPattern, "tab", out var selector) is { } e4) return NativeCodeResult<ExchangeCurrencyLayout>.Fail(e4);
        int? Disp(nint address) => reader.TryRead(address, 4, out var b) ? BitConverter.ToInt32(b, 0) : null;
        var mapWrite = Disp(producer + 12); var mapRead = Disp(renderer + 16);
        var count = Disp(tooltip + 6); var record = Disp(tooltip + 26);
        var tabRead = Disp(selector + 3); var tabWrite = Disp(selector + 16);
        if (mapWrite is not { } map || count is not { } c || record is not { } r || tabRead is not { } tab)
            return NativeCodeResult<ExchangeCurrencyLayout>.Fail("field displacement unreadable");
        if (mapRead != map) return NativeCodeResult<ExchangeCurrencyLayout>.Fail("map producer and consumer disagree");
        if (tabWrite != tab) return NativeCodeResult<ExchangeCurrencyLayout>.Fail("tab read and write disagree");
        var layout = new ExchangeCurrencyLayout(map, c, r, tab);
        // Fields must sit in a plausible addon range and must not overlap one another.
        (int Start, int Length)[] fields = [(map, ExchangeCurrencyLayout.Capacity * 4), (c, 4),
            (r, ExchangeCurrencyLayout.Capacity * ExchangeCurrencyLayout.RecordStride), (tab, 1)];
        if (fields.Any(f => f.Start is < 0x100 or > 0x10000))
            return NativeCodeResult<ExchangeCurrencyLayout>.Fail("field offset outside addon range");
        for (var i = 0; i < fields.Length; i++)
            for (var j = i + 1; j < fields.Length; j++)
                if (fields[i].Start < fields[j].Start + fields[j].Length && fields[j].Start < fields[i].Start + fields[i].Length)
                    return NativeCodeResult<ExchangeCurrencyLayout>.Fail("field offsets overlap");
        return new(layout, $"map={map:X}; count={c:X}; record={r:X}; tab={tab:X}");
    }

    private static string? Single(INativeCodeReader reader, string pattern, string name, out nint address)
    {
        var matches = reader.ScanAll(pattern);
        address = matches.Count == 1 ? matches[0] : 0;
        return matches.Count switch { 1 => null, 0 => $"{name} pattern not found", var n => $"{name} pattern ambiguous ({n})" };
    }

    internal static byte?[] Parse(string pattern) =>
        pattern.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => x == "??" ? (byte?)null : Convert.ToByte(x, 16)).ToArray();

    internal static bool Match(ReadOnlySpan<byte> bytes, byte?[] pattern)
    {
        if (bytes.Length < pattern.Length) return false;
        for (var i = 0; i < pattern.Length; i++)
            if (pattern[i] is { } value && bytes[i] != value) return false;
        return true;
    }
}

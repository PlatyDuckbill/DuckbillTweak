namespace DuckbillTweak.Plugin.Social;

internal enum PartyFinderNotice { Loading, Unavailable, Busy, Cooldown, Ended }

internal static class PartyFinderPreviewMessages
{
    private static readonly string[] Korean =
    [
        "모집 정보를 확인하고 있습니다…",
        "모집 정보를 확인할 수 없습니다.\n잠시 후 다시 확인해 주세요.",
        "다른 모집 조회가 진행 중입니다.\n잠시 후 다시 확인해 주세요.",
        "모집 정보를 다시 확인하려면\n잠시 기다려 주세요.",
        "모집이 종료됐거나\n더 이상 참여할 수 없습니다.",
    ];
    private static readonly string[] English =
    [
        "Retrieving listing details…",
        "Listing details are unavailable.\nPlease try again shortly.",
        "Another recruitment lookup is in progress.\nPlease try again shortly.",
        "Please wait a moment\nbefore checking this listing again.",
        "This listing has ended\nor is no longer available.",
    ];

    public static IReadOnlyList<string> All(bool english) => english ? English : Korean;
    public static string Get(PartyFinderNotice notice, bool english) => All(english)[(int)notice];
}

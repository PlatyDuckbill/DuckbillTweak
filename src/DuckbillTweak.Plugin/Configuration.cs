using Dalamud.Configuration;

namespace DuckbillTweak.Plugin;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 3;
    public string Theme { get; set; } = "smoke";
    public int ThemeBrightness { get; set; } = UI.GameThemePalette.DefaultBrightness;
    public int ThemeDepth { get; set; } = UI.GameThemePalette.DefaultDepth;
    public int ThemeTransparency { get; set; } = UI.GameThemePalette.DefaultTransparency;
    public string UiLanguage { get; set; } = "ko";
    public bool PvpBubbles { get; set; }
    public bool MerchantTools { get; set; }
    public bool OwnershipExport { get; set; }
    public Shops.ExportScope OwnershipExportScope { get; set; } = Shops.ExportScope.Default;
    public bool LootRolls { get; set; }
    public bool PartyFinderPreview { get; set; }
    public bool PartyFinderDestination { get; set; }
    public bool CameraWheelZoom { get; set; }
    public int CameraWheelZoomPercent { get; set; } = 25;
    public bool DutyLocationLookup { get; set; }
    public bool AchievementSearch { get; set; }
    public bool ChatItemCount { get; set; }
    public Chat.ChatItemCountKey ChatItemCountKey { get; set; } = Chat.ChatItemCountKey.Ctrl;
    public Chat.ChatItemCountScope ChatItemCountScope { get; set; } = Chat.ChatItemCountScope.All;
    public int PartyFinderPreviewVersion { get; set; }
    /// <summary>Master switch for the combo/positional FlyText (settings "측후·콤보 표시").</summary>
    public bool PositionalFlyText { get; set; }

    // Per outcome: shown at all, inline game icon (BitmapFontIcon id) and number color (RGB 0xRRGGBB).
    // Native damage is orange 0xE36100. A missed combo takes priority over the positional outcome.
    public bool PositionalHitEnabled { get; set; } = true;
    public bool PositionalHitIconEnabled { get; set; } = true;
    public uint PositionalHitIcon { get; set; } = 99;
    public bool PositionalHitColorEnabled { get; set; } = true;
    public uint PositionalHitColor { get; set; } = 0xFFC828;

    public bool PositionalMissEnabled { get; set; } = true;
    public bool PositionalMissIconEnabled { get; set; } = true;
    public uint PositionalMissIcon { get; set; } = 110;
    public bool PositionalMissColorEnabled { get; set; } = true;
    public uint PositionalMissColor { get; set; } = 0xA070FF;

    /// <summary>Missed-combo display; off by default (non-positional jobs are not yet verified in game).</summary>
    public bool ComboFailFlyText { get; set; }
    public bool ComboFailIconEnabled { get; set; } = true;
    public uint ComboFailIcon { get; set; } = 63;
    public bool ComboFailColorEnabled { get; set; } = true;
    public uint ComboFailColor { get; set; } = 0x8C8C8C;
    /// <summary>Right-click "따라하기" for looping emotes (off by default).</summary>
    public bool EmoteFollow { get; set; }
    public bool EmoteStatusIcons { get; set; }
    public bool FoodReminder { get; set; }
    public int FoodExtremeMinutes { get; set; } = 10;
    public int FoodSavageMinutes { get; set; } = 15;
    public int FoodUltimateMinutes { get; set; } = 20;
    /// <summary>Measured per-emote lead (ms) from executing to our loop restarting; refined after each sync.</summary>
    public Dictionary<uint, int> EmoteLeadMs { get; set; } = [];
    /// <summary>How much earlier than our own screen to start (ms). 0 = in sync on our screen; ~80 = on other players' screens.</summary>
    public int EmoteFollowOffsetMs { get; set; }
    public string LastSeenChangelogVersion { get; set; } = "";
}

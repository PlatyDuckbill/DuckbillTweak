using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using DuckbillTweak.Core.Text;
using DuckbillTweak.Plugin.UI;

namespace DuckbillTweak.Plugin.Social;

internal enum PartyFinderCardKind { Listing, Status }
internal sealed record PartyFinderCard(string Title, uint Icon, string Leader, string Count, string ItemLevel,
    string[] Tags, PartyFinderRosterView? Roster, string Description, PartyFinderCardKind Kind = PartyFinderCardKind.Listing);

internal sealed class PartyFinderPreviewUi(ITextureProvider textures, Configuration config)
{
    private const float SlotHeight = 1.4f, SlotGap = .18f, SlotPadding = .25f;
    private enum TextPart { Title, Tags, Notice, Description, Footer }
    private sealed record PreparedText(string Source, float Width, float Scale, string Text);
    private sealed class TextLayout(PartyFinderCard card, float font, float minimumWidth)
    {
        public PartyFinderCard Card { get; } = card;
        public float Font { get; } = font;
        public float MinimumWidth { get; } = minimumWidth;
        // Only the draw thread mutates this dictionary. Framework only drops the root reference.
        public Dictionary<TextPart, PreparedText> Cache { get; } = [];
    }
    private readonly object layoutGate = new();
    private TextLayout? layoutCache;
    private long layoutGeneration;
    private float statusWidth, statusFont;
    private bool statusEnglish;

    public void Clear(long generation)
    {
        lock (layoutGate) { layoutGeneration = generation; layoutCache = null; }
    }

    public void Draw(PartyFinderCard card, long generation)
    {
        var f = ImGui.GetFontSize();
        var details = card.Leader.Length > 0 && card.ItemLevel.Length > 0
            ? $"{card.Leader} · {card.ItemLevel}" : card.Leader + card.ItemLevel;
        var layout = PrepareMetrics(card, f, generation);
        if (layout is null) return;
        var width = MeasureWidth(card, details, f, layout.MinimumWidth);
        using var theme = new ThemeScope(ThemeScope.IsLight(config.Theme), config.ThemeBrightness, config.ThemeDepth, config.ThemeTransparency);
        var p = GameThemeScope.Current!;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(f * .4f, f * .3f));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(f * .22f, f * .18f));
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, Vector2.Zero);
        ImGui.BeginTooltip();
        try
        {
            // Prepared text owns all soft breaks; ImGui must not wrap it a second time.
            ImGui.PushTextWrapPos(-1);
            try
            {
                if (ImGui.BeginTable("##pf-header", 2, ImGuiTableFlags.SizingFixedFit, new Vector2(width, 0)))
                {
                    try
                    {
                        ImGui.TableSetupColumn("title", ImGuiTableColumnFlags.WidthStretch);
                        ImGui.TableSetupColumn("count", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize(card.Count).X + f * .15f);
                        ImGui.TableNextColumn();
                        if (card.Icon != 0)
                        {
                            DrawIcon(card.Icon, new(f), "—");
                            ImGui.SameLine();
                        }
                        DrawText(layout, TextPart.Title, card.Title, Math.Max(1, ImGui.GetContentRegionAvail().X), 1, p.Accent);
                        ImGui.TableNextColumn();
                        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0,
                            ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize(card.Count).X));
                        ImGui.TextColored(p.Text, card.Count);
                    }
                    finally { ImGui.EndTable(); }
                }
                if (card.Tags.Length > 0) DrawText(layout, TextPart.Tags, string.Join(" · ", card.Tags), width, .9f, p.Muted);
                if (card.Roster is { } roster)
                {
                    for (var row = 0; row < roster.Groups.Length; row++)
                    {
                        var indent = roster.PartyGroups ? f : 0;
                        if (roster.PartyGroups)
                        {
                            var start = ImGui.GetCursorPosX();
                            ImGui.TextColored(p.Muted, $"{(char)('A' + row)}");
                            ImGui.SameLine(start + indent);
                        }
                        DrawSlots(roster.Groups[row], width - indent, p);
                    }
                    if (roster.Notice.Length > 0) DrawText(layout, TextPart.Notice, roster.Notice, width, .9f, p.Muted);
                }
                if (card.Description.Length > 0) DrawText(layout, TextPart.Description, card.Description, width, 1, p.Text);
                if (details.Length > 0)
                {
                    ImGui.PushStyleColor(ImGuiCol.Separator, p.Border with { W = .25f });
                    ImGui.Separator();
                    ImGui.PopStyleColor();
                    if (card.Leader.Length > 0 && card.ItemLevel.Length > 0 && ImGui.CalcTextSize(details).X * .9f > width)
                        details = card.Leader + "\n" + card.ItemLevel;
                    DrawText(layout, TextPart.Footer, details, width, .9f, p.Muted, [card.Leader, card.ItemLevel]);
                }
            }
            finally { ImGui.PopTextWrapPos(); }
        }
        finally { ImGui.EndTooltip(); ImGui.PopStyleVar(3); }
    }

    private static float SlotWidth(PartyFinderSlotView slot, float f, float iconWidth = .95f) =>
        f * Math.Max(SlotHeight, SlotPadding + slot.Icons.Length * iconWidth);

    private static float RosterWidth(PartyFinderRosterView? roster, float f, float iconWidth)
    {
        if (roster is null || roster.Groups.Length == 0) return 0;
        return roster.Groups.Max(group => group.Sum(slot => SlotWidth(slot, f, iconWidth)) +
            f * SlotGap * Math.Max(0, group.Length - 1)) + (roster.PartyGroups ? f : 0);
    }

    private TextLayout? PrepareMetrics(PartyFinderCard card, float f, long generation)
    {
        lock (layoutGate)
        {
            if (generation != layoutGeneration) return null;
            if (layoutCache is { } cached && ReferenceEquals(cached.Card, card) && cached.Font == f) return cached;
        }
        float Measure(string value) => ImGui.CalcTextSize(value, false).X;
        var title = ReadableTextWrap.MinimumWidth(card.Title, Measure) + Measure(card.Count) +
            f * (card.Icon != 0 ? 1.75f : .5f);
        var body = ReadableTextWrap.MinimumWidth(card.Description, Measure);
        var footer = Math.Max(Measure(card.Leader), Measure(card.ItemLevel)) * .9f;
        var tags = ReadableTextWrap.MinimumWidth(string.Join(" · ", card.Tags), Measure) * .9f;
        var notice = ReadableTextWrap.MinimumWidth(card.Roster?.Notice ?? "", Measure) * .9f;
        var minimum = Math.Max(title, Math.Max(body, Math.Max(footer, Math.Max(tags, notice)))) + 2;
        var next = new TextLayout(card, f, minimum);
        lock (layoutGate)
        {
            if (generation != layoutGeneration) return null;
            layoutCache = next;
        }
        return next;
    }

    private float MeasureWidth(PartyFinderCard card, string details, float f, float minimumTextWidth)
    {
        var screenMax = Math.Max(1, ImGui.GetIO().DisplaySize.X - f * 2);
        if (card.Kind == PartyFinderCardKind.Status)
        {
            var english = config.UiLanguage == "en";
            if (statusFont != f || statusEnglish != english)
            {
                statusWidth = PartyFinderPreviewMessages.All(english).SelectMany(message => message.Split('\n'))
                    .Max(line => ImGui.CalcTextSize(line, false).X) + 2;
                statusFont = f; statusEnglish = english;
            }
            return Math.Min(screenMax, Math.Max(f * 10, Math.Max(statusWidth, minimumTextWidth)));
        }
        var roster = RosterWidth(card.Roster, f, .95f);
        if (roster > 0)
        {
            // A small reading allowance is shared between the slots; the row still anchors the width.
            // Long titles/comments wrap and mixed-role slots retain a readable icon size.
            var maxRoster = Math.Min(screenMax, Math.Max(f * 13.5f, RosterWidth(card.Roster, f, .8f)));
            var preferred = Math.Clamp(roster + f * .75f, Math.Min(f * 10, maxRoster), maxRoster);
            return Math.Min(screenMax, Math.Max(preferred, minimumTextWidth));
        }
        var max = Math.Min(f * 16, screenMax);
        var header = ImGui.CalcTextSize(card.Title).X + ImGui.CalcTextSize(card.Count).X +
            f * (card.Icon != 0 ? 2 : .75f);
        var content = Math.Max(ImGui.CalcTextSize(card.Description).X, ImGui.CalcTextSize(details).X * .9f);
        var fallback = Math.Clamp(Math.Max(header, content), Math.Min(f * 10, max), max);
        return Math.Min(screenMax, Math.Max(fallback, minimumTextWidth));
    }

    private static void DrawText(TextLayout layout, TextPart part, string text, float width, float scale, Vector4 color, IReadOnlyList<string>? keepTogether = null)
    {
        if (!layout.Cache.TryGetValue(part, out var cached) || cached.Source != text || cached.Width != width || cached.Scale != scale)
        {
            float Measure(string value) => ImGui.CalcTextSize(value, false).X * scale;
            cached = new(text, width, scale, ReadableTextWrap.Wrap(text, width, Measure, keepTogether));
            layout.Cache[part] = cached;
        }
        if (scale == 1)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, color);
            try { ImGui.TextUnformatted(cached.Text); }
            finally { ImGui.PopStyleColor(); }
            return;
        }
        var size = ImGui.CalcTextSize(cached.Text, false) * scale;
        ImGui.GetWindowDrawList().AddText(ImGui.GetFont(), ImGui.GetFontSize() * scale, ImGui.GetCursorScreenPos(),
            ImGui.GetColorU32(color), cached.Text, 0);
        ImGui.Dummy(new(width, size.Y));
    }

    private static Vector4 SlotBackground(PartyFinderSlotView slot, GameThemePalette p)
    {
        if (slot.Occupied is null) return Vector4.Zero;
        var color = slot.Role switch
        {
            1 => 0x294C7Au,
            4 => 0x285C45u,
            2 or 3 => 0x733B4Du,
            _ => 0u,
        };
        return color != 0 ? GameThemePalette.Hex(color, slot.Occupied == true ? .98f : p.Light ? .8f : .5f)
            : slot.Occupied == true ? p.Inset with { W = .65f } : Vector4.Zero;
    }

    private void DrawSlots(PartyFinderSlotView[] slots, float width, GameThemePalette p)
    {
        var f = ImGui.GetFontSize();
        var gap = f * SlotGap;
        var widths = slots.Select(s => SlotWidth(s, f)).ToArray();
        var intervals = Math.Max(0, slots.Length - 1);
        var slotsWidth = widths.Sum();
        if (intervals > 0)
            gap += Math.Clamp((width - slotsWidth - gap * intervals) / intervals, 0, f * .12f);
        var scale = Math.Min(1, (width - gap * intervals) / Math.Max(1, slotsWidth));
        var h = f * SlotHeight;
        var origin = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        float x = 0;
        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            var w = widths[i] * scale;
            var unrounded = origin + new Vector2(x, 0);
            var at = Vector2.Round(unrounded);
            var joined = slot.Occupied == true;
            var end = Vector2.Round(unrounded + new Vector2(w, h));
            if (joined)
            {
                var background = SlotBackground(slot, p);
                var top = Vector4.Lerp(background, Vector4.One, .055f) with { W = background.W };
                var bottom = Vector4.Lerp(background, Vector4.Zero, .12f) with { W = background.W };
                draw.AddRectFilledMultiColor(at + Vector2.One, end - Vector2.One,
                    ImGui.GetColorU32(top), ImGui.GetColorU32(top), ImGui.GetColorU32(bottom), ImGui.GetColorU32(bottom));
                draw.AddRect(at, end, ImGui.GetColorU32(p.Accent with { W = .9f }), f * .12f, ImDrawFlags.None, Math.Max(1.25f, f * .075f));
                draw.AddLine(at + new Vector2(2, 2), at + new Vector2(w - 2, 2), ImGui.GetColorU32(p.Accent with { W = .2f }));
            }
            else if (slot.Occupied == false)
            {
                var background = SlotBackground(slot, p);
                if (background.W > 0)
                    draw.AddRectFilled(at + Vector2.One, end - Vector2.One, ImGui.GetColorU32(background), f * .12f);
                draw.AddRect(at, end, ImGui.GetColorU32(p.Border with { W = .4f }), f * .12f);
            }
            else draw.AddRect(at, end, ImGui.GetColorU32(p.Muted with { W = .5f }), f * .12f);
            var iconSize = Math.Min(f, (w - f * SlotPadding) / Math.Max(1, slot.Icons.Length));
            var left = at.X + (w - iconSize * slot.Icons.Length) / 2;
            if (slot.Icons.Length == 0)
            {
                var dash = ImGui.CalcTextSize("—");
                draw.AddText(at + (new Vector2(w, h) - dash) / 2, ImGui.GetColorU32(p.Muted), "—");
            }
            for (var icon = 0; icon < slot.Icons.Length; icon++)
            {
                ImGui.SetCursorScreenPos(Vector2.Round(new Vector2(left + iconSize * icon, at.Y + (h - iconSize) / 2)));
                DrawIcon(slot.Icons[icon], new(iconSize), "—");
            }
            x += w + gap;
        }
        ImGui.SetCursorScreenPos(origin);
        ImGui.Dummy(new(width, h));
    }

    private void DrawIcon(uint icon, Vector2 size, string fallback)
    {
        // Shared textures are owned by Dalamud. No synchronous file/sheet access and no disposal here.
        var texture = textures.TryGetFromGameIcon(new GameIconLookup(icon), out var shared) ? shared.GetWrapOrDefault() : null;
        if (texture is not null) ImGui.Image(texture.Handle, size);
        else
        {
            var at = ImGui.GetCursorScreenPos();
            ImGui.Dummy(size);
            ImGui.GetWindowDrawList().AddText(at + (size - ImGui.CalcTextSize(fallback)) / 2, ImGui.GetColorU32(ImGuiCol.TextDisabled), fallback);
        }
    }
}

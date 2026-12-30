using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Interfaces;
using KamiToolKit.Nodes;
using KamiToolKit.Nodes.Simplified;
using KamiToolKit.Enums;
using DuckbillTweak.Plugin.Achievements;
using System.Numerics;
using KamiToolKit.Extensions;

namespace DuckbillTweak.Plugin.Native;

internal sealed record AchievementResult(uint Id, uint Icon, string Name, string Description, string Reward,
    string Score, string Category, bool? Completed, string CompletionLabel, AchievementAppearance Appearance);

internal sealed unsafe class AchievementResultNode : ListItemNode<AchievementResult>, IListItemNode
{
    public static float ItemHeight => 106;
    private readonly SimpleNineGridNode frame = new() { Position = new(2, 4), Size = new(786, 98) };
    private readonly SimpleImageNode iconFrame = new() { Position = new(16, 16), Size = new(48, 48) };
    private readonly IconImageNode icon = new() { Position = new(20, 20), Size = new(40, 40), FitTexture = true };
    private readonly TextNode name = new() { Position = new(76, 14), Size = new(440, 20), FontSize = 14, TextFlags = TextFlags.Ellipsis };
    private readonly TextNode description = new() { Position = new(76, 60), Size = new(440, 32), FontSize = 12,
        LineSpacing = 14, TextFlags = TextFlags.MultiLine | TextFlags.WordWrap | TextFlags.OverflowHidden };
    private readonly TextNode reward = new() { Position = new(540, 38), Size = new(238, 42), FontSize = 12, LineSpacing = 14,
        TextFlags = TextFlags.MultiLine | TextFlags.WordWrap | TextFlags.OverflowHidden };
    private readonly TextNode points = new() { Position = new(540, 14), Size = new(238, 20), FontSize = 14, TextFlags = TextFlags.Ellipsis };
    private readonly TextNode category = new() { Position = new(540, 82), Size = new(238, 16), FontSize = 12, TextFlags = TextFlags.Ellipsis };
    private readonly TextNode completion = new() { Position = new(76, 38), Size = new(440, 16), FontSize = 12, TextFlags = TextFlags.Ellipsis };
    private AchievementAppearance? appearance;

    public AchievementResultNode()
    {
        frame.AttachNode(this, NodePosition.AsFirstChild);
        iconFrame.AttachNode(this); icon.AttachNode(this); name.AttachNode(this); description.AttachNode(this); reward.AttachNode(this);
        points.AttachNode(this); category.AttachNode(this); completion.AttachNode(this);
        EnableHighlight = false;
        RemoveEvent(AtkEventType.MouseOver); RemoveEvent(AtkEventType.MouseOut);
        AddEvent(AtkEventType.MouseOver, () => frame.AddColor = new(.035f, .025f, .01f));
        AddEvent(AtkEventType.MouseOut, () => frame.AddColor = Vector3.Zero);
        RemoveEvent(AtkEventType.MouseDown);
        AddEvent(AtkEventType.MouseUp, (_, _, _, _, data) =>
        {
            if (EnableSelection && data is not null && data->MouseData.ButtonId == 0) OnClick?.Invoke(this);
        });
    }

    protected override void SetNodeData(AchievementResult row)
    {
        icon.IconId = row.Icon; name.String = row.Name;
        description.String = row.Description; reward.String = row.Reward;
        points.String = row.Score;
        category.String = row.Category;
        completion.String = row.CompletionLabel;
        completion.TextColor = row.Completed switch
        {
            true => new(.18f, .36f, .24f, 1),
            false => BodyInk,
            _ => MutedInk,
        };
        // Shade confirmed incomplete entries only. Unknown stays neutral and keeps its explicit label.
        var incomplete = row.Completed == false;
        frame.MultiplyColor = incomplete ? new(.92f, .92f, .90f) : Vector3.One;
        iconFrame.MultiplyColor = incomplete ? new(.88f) : Vector3.One;
        icon.Alpha = incomplete ? .80f : 1;
        if (appearance == row.Appearance) return;
        appearance = row.Appearance;
        // Keep the parchment assets independent of the HUD theme.
        frame.PartsList[0]->LoadTexture(appearance.TexturePath, resolveTheme: false);
        frame.TextureCoordinates = new(appearance.U, appearance.V);
        frame.TextureSize = new(appearance.Width, appearance.Height);
        frame.Offsets = new(appearance.Top, appearance.Bottom, appearance.Left, appearance.Right);
        SetSprite(iconFrame, appearance.IconFrame);
        foreach (var text in new[] { name, description, reward, completion, points, category })
        {
            text.RemoveTextFlags(TextFlags.Emboss);
        }
        name.TextColor = points.TextColor = TitleInk;
        description.TextColor = reward.TextColor = BodyInk;
        category.TextColor = MutedInk;
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        if (frame is null) return;
        frame.Width = Math.Max(1, Width - 4);
        name.Width = Math.Max(1, Width - 354);
        description.Width = name.Width;
        completion.Width = name.Width;
        reward.X = Width - 254;
        points.X = category.X = reward.X;
    }

    // The inherited list highlight uses a HUD texture that becomes an opaque grey slab on parchment.
    public override void Update() { IsHovered = false; IsSelected = false; }

    private static void SetSprite(SimpleImageNode node, AchievementSprite sprite)
    {
        node.LoadTexture(sprite.TexturePath, resolveTheme: false);
        node.TextureCoordinates = new(sprite.U, sprite.V);
        node.TextureSize = new(sprite.Width, sprite.Height);
        node.WrapMode = (WrapMode)sprite.Wrap;
        node.ImageNodeFlags = (sprite.FlipH ? ImageNodeFlags.FlipH : 0) | (sprite.FlipV ? ImageNodeFlags.FlipV : 0);
    }

    // ULD row text defaults to gold and is recolored by the game's renderer. Use readable parchment ink here.
    internal static readonly Vector4 TitleInk = new(.21f, .17f, .14f, 1);
    internal static readonly Vector4 BodyInk = new(.29f, .24f, .19f, 1);
    internal static readonly Vector4 MutedInk = new(.43f, .37f, .30f, 1);
}

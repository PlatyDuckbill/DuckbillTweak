using Lumina.Data.Files;
using Lumina.Data.Parsing.Uld;

namespace DuckbillTweak.Plugin.Achievements;

/// <summary>UI IDs from the installed KR Achievement ULD, not native memory offsets.</summary>
internal static class AchievementLayout
{
    public static readonly uint[] ContentRoots = [6, 21, 46];

    public static bool Validate(UldFile? uld) => uld is not null &&
        uld.WidgetData.Nodes.Any(n => n.NodeId == 1 && n.ParentId == 0 && n.NodeType == 1 && n.W == 970 && n.H == 660) &&
        ContentRoots.All(id => uld.WidgetData.Nodes.Any(n => n.NodeId == id && n.ParentId == 1 && n.NodeType == 1)) &&
        uld.WidgetData.Nodes.Any(n => n.NodeId == 39 && n.ParentId == 21 && n.NodeType == 1037 && n.W == 624 && n.H == 454) &&
        uld.Components.Any(c => c.Id == 1037 && c.Type.ToString() == "TreeList") &&
        uld.WidgetData.Nodes.Any(n => n.NodeId == 121 && n.ParentId == 1 && n.NodeType == 1039) &&
        uld.Components.Any(c => c.Id == 1039 && c.Type.ToString() == "Window");

    public static AchievementAppearance Appearance(UldFile uld)
    {
        var row = uld.Components.Single(component => component.Id == 1016 && component.Type.ToString() == "ListItem");
        if (row.Nodes.Single(node => node.NodeId == 8).Node is not NodeData.TextNode text)
            throw new InvalidDataException("Achievement row text changed");
        if (row.Nodes.Single(node => node.NodeId == 21).Node is not NodeData.NineGridNode frame)
            throw new InvalidDataException("Achievement row frame changed");
        var parts = uld.Parts.Single(parts => parts.Id == frame.PartListId).Parts;
        if (frame.PartId >= parts.Length) throw new InvalidDataException("Achievement frame part missing");
        var part = parts[frame.PartId];
        var texture = uld.AssetData.Single(texture => texture.Id == part.TextureId);
        var path = new string(texture.Path).TrimEnd('\0');
        if (!path.StartsWith("ui/uld/", StringComparison.Ordinal) || part.W == 0 || part.H == 0)
            throw new InvalidDataException("Achievement frame texture changed");
        return new(text.Color, text.EdgeColor, path, part.U, part.V, part.W, part.H,
            frame.TopOffset, frame.BottomOffset, frame.LeftOffset, frame.RightOffset,
            Sprite(uld, row.Nodes.Single(node => node.NodeId == 6).Node));
    }

    private static AchievementSprite Sprite(UldFile uld, object node)
    {
        if (node is not NodeData.ImageNode image) throw new InvalidDataException("Achievement image changed");
        var parts = uld.Parts.Single(parts => parts.Id == image.PartListId).Parts;
        if (image.PartId >= parts.Length) throw new InvalidDataException("Achievement image part missing");
        var part = parts[image.PartId];
        var path = new string(uld.AssetData.Single(texture => texture.Id == part.TextureId).Path).TrimEnd('\0');
        if (!path.StartsWith("ui/uld/", StringComparison.Ordinal) || part.W == 0 || part.H == 0)
            throw new InvalidDataException("Achievement image texture changed");
        return new(path, part.U, part.V, part.W, part.H, image.Wrap, image.FlipH, image.FlipV);
    }
}

internal sealed record AchievementAppearance(uint TextColor, uint EdgeColor, string TexturePath,
    ushort U, ushort V, ushort Width, ushort Height, short Top, short Bottom, short Left, short Right,
    AchievementSprite IconFrame);
internal sealed record AchievementSprite(string TexturePath, ushort U, ushort V, ushort Width, ushort Height,
    byte Wrap, bool FlipH, bool FlipV);

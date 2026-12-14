using Lumina.Data.Files;
using Lumina.Data.Parsing.Uld;

namespace DuckbillTweak.Plugin.Social;

/// <summary>Installed ULD contracts, shared with the offline data inspector. IDs refer to UI nodes only.</summary>
internal sealed record SocialLocationLayout(string Key, string File, uint ListNode, uint ListComponent,
    uint RowComponent, uint[] NameNodes, uint NameParent, uint HitText, uint HitCollision, uint HitParent,
    bool NameHover = false, uint HeaderNode = 0)
{
    public static readonly SocialLocationLayout[] All =
    [
        new("Social", "SocialList", 14, 1013, 1015, [8, 9, 10], 5, 20, 21, 19, HeaderNode: 10),
        new("Linkshell", "LinkShell", 22, 1014, 1013, [5, 6], 2, 22, 23, 21, HeaderNode: 18),
        new("CrossWorld", "CrossWorldLinkshell", 36, 1021, 1020, [5], 4, 5, 6, 4, true),
        new("CrossWorldPopup", "CrossWorldLinkShellMemberList", 15, 1012, 1011, [5], 4, 5, 6, 4, true),
        new("FreeCompany", "FreeCompanyMember", 24, 1015, 1012, [8, 9], 5, 19, 20, 18, HeaderNode: 14),
        new("FreeCompanyMessages", "FreeCompanyMember", 32, 1016, 1013, [5], 2, 5, 6, 2, true),
        new("FreeCompanyApplications", "FreeCompanyMember", 43, 1014, 1011, [7], 5, 7, 8, 5, true),
        new("Party", "PartyMemberList", 12, 1022, 1018, [7, 8], 3, 26, 27, 25, HeaderNode: 8),
        new("Content", "ContentMemberList", 17, 1015, 1017, [6, 7], 4, 6, 8, 4, true),
        new("Circle", "CircleBook", 72, 1028, 1027, [4], 1, 4, 11, 1, true),
        new("Blacklist", "BlackList", 9, 1010, 1011, [3], 2, 3, 8, 2, true),
    ];

    public bool Validate(UldFile? uld, out int rowNodes)
    {
        rowNodes = 0;
        if (uld is null || !uld.WidgetData.Nodes.Any(n => n.NodeId == ListNode && n.NodeType == ListComponent)) return false;
        foreach (var list in uld.Components.Where(c => c.Id == ListComponent))
        {
            if (list.Type.ToString() is not ("List" or "TreeList") || !list.Nodes.Any(n => n.NodeType == RowComponent)) return false;
            foreach (var row in uld.Components.Where(c => c.Id == RowComponent && c.Type.ToString() == "ListItem"))
            {
                if (!NameNodes.All(id => row.Nodes.Any(n => n.NodeId == id && n.NodeType == 3 && n.ParentId == NameParent)) ||
                    !row.Nodes.Any(n => n.NodeId == HitText && n.NodeType == 3 && n.ParentId == HitParent) ||
                    !row.Nodes.Any(n => n.NodeId == HitCollision && n.NodeType == 8) ||
                    !NameHover && !row.Nodes.Any(n => n.NodeId == HitCollision && n.ParentId == HitParent)) return false;
                // Runtime AtkUldManager.NodeList excludes the component's root (ParentId=0).
                // KR observations: Social 38->37, Linkshell 37->36, CWLS 10->9.
                if (row.Nodes.Count(n => n.ParentId == 0 && n.NodeType == 1) != 1) return false;
                rowNodes = row.Nodes.Count(n => n.ParentId != 0);
                return true;
            }
        }
        return false;
    }

    public string Header(UldFile uld, Func<uint, string> text)
    {
        if (HeaderNode == 0) return "Name hover";
        foreach (var node in uld.WidgetData.Nodes.Where(n => n.NodeId == HeaderNode))
            if (node.Node is NodeData.TextNode label) return text(label.TextId);
        return "";
    }
}

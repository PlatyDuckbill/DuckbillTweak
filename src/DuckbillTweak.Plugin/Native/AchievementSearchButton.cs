using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Nodes;

namespace DuckbillTweak.Plugin.Native;

/// <summary>Listen at the actual hit node as well as the native ButtonClick callback.</summary>
internal sealed unsafe class AchievementSearchButton : TextButtonNode
{
    public AchievementSearchButton() => CollisionNode.AddEvent(AtkEventType.MouseUp, (_, _, _, _, data) =>
    {
        if (IsEnabled && data is not null && data->MouseData.ButtonId == 0) OnClick?.Invoke();
    });
}

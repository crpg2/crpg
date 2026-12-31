using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;

namespace Crpg.Module.GUI.Captain;

/// <summary>Button centered on a point of the screen. The markers of the game can't be clicked.</summary>
internal class CaptainMarkerButtonWidget : ButtonWidget
{
    public CaptainMarkerButtonWidget(UIContext context)
        : base(context)
    {
    }

    public Vec2 Position { get; set; }

    protected override void OnLateUpdate(float dt)
    {
        base.OnLateUpdate(dt);
        ScaledPositionXOffset = Position.x - Size.X / 2f;
        ScaledPositionYOffset = Position.y - Size.Y / 2f;
    }
}

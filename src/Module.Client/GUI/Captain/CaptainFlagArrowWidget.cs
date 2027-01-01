using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using MathF = TaleWorlds.Library.MathF;

namespace Crpg.Module.GUI.Captain;

/// <summary>Arrow beside a point of the screen, that points away from it. Its sprite has to point to the left.</summary>
internal class CaptainFlagArrowWidget : Widget
{
    public CaptainFlagArrowWidget(UIContext context)
        : base(context)
    {
    }

    public Vec2 Position { get; set; }

    /// <summary>In degrees, clockwise from the right of the screen.</summary>
    public float Angle { get; set; }

    /// <summary>Between the point and the middle of the arrow.</summary>
    public float Distance { get; set; }

    protected override void OnLateUpdate(float dt)
    {
        base.OnLateUpdate(dt);
        float angle = Angle * MathF.PI / 180f;
        ScaledPositionXOffset = Position.x + MathF.Cos(angle) * Distance * _scaleToUse - Size.X / 2f;
        ScaledPositionYOffset = Position.y + MathF.Sin(angle) * Distance * _scaleToUse - Size.Y / 2f;
        Rotation = Angle + 180f;
    }
}

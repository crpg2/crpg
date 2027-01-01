using Crpg.Module.Helpers;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.View.MissionViews.Order;

namespace Crpg.Module.GUI.Captain;

/// <summary>
/// Makes the flags that show where each soldier will stand readable from above and in the middle of a fight. They are shorter than
/// a soldier and 3 cm thick, and the game never turns them, so they can hardly be seen from the side.
/// </summary>
internal class CaptainOrderTroopPlacer : OrderTroopPlacer
{
    /// <summary>Farther from the camera, flags grow to keep the same size on the screen.</summary>
    private const float GrowthDistance = 20f;
    private const float MaxScale = 3f;
    private const uint OutlineColor = 0xFFFFD24A;

    private List<GameEntity> _flags = new();
    private int _outlinedFlagsCount;

    public CaptainOrderTroopPlacer()
        : base(null)
    {
    }

    public override void AfterStart()
    {
        base.AfterStart();
        _flags = (List<GameEntity>)ReflectionHelper.GetField(this, "_orderPositionEntities")!;
    }

    public override void OnMissionScreenTick(float dt)
    {
        base.OnMissionScreenTick(dt);

        // The game creates flags when it needs more of them, and never removes any.
        for (; _outlinedFlagsCount < _flags.Count; _outlinedFlagsCount += 1)
        {
            _flags[_outlinedFlagsCount].SetContourColor(OutlineColor);
        }

        Camera camera = MissionScreen.CombatCamera;
        Vec3 cameraPosition = camera.Position;
        float cameraBearing = camera.Direction.AsVec2.RotationInRadians;
        foreach (GameEntity flag in _flags)
        {
            if (!flag.IsVisibleIncludeParents())
            {
                continue;
            }

            MatrixFrame frame = MatrixFrame.Identity;
            frame.origin = flag.GetFrame().origin;
            frame.rotation.RotateAboutUp(cameraBearing);
            frame.Scale(Vec3.One * MBMath.ClampFloat(cameraPosition.Distance(frame.origin) / GrowthDistance, 1f, MaxScale));
            flag.SetFrame(ref frame);
            flag.SetPreviousFrameInvalid();
        }
    }
}

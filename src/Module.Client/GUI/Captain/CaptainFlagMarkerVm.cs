using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Multiplayer.ViewModelCollection.FlagMarker.Targets;
using TaleWorlds.MountAndBlade.Objects;
using MathF = TaleWorlds.Library.MathF;

namespace Crpg.Module.GUI.Captain;

/// <summary>Icon of a flag, kept on the screen with an arrow towards the flag when the camera doesn't see it.</summary>
internal class CaptainFlagMarkerVm : MissionFlagMarkerTargetVM
{
    /// <summary>Between the middle of the icon and the edge of the screen, for a screen of 1080 lines. Leaves room for the arrow.</summary>
    private const float EdgeMargin = 110f;

    /// <summary>The game makes the icons of things that are far away half transparent.</summary>
    private const int FadedDistance = 1000;

    private Team? _owner;
    private bool _hasArrow;
    private float _arrowAngle;

    public CaptainFlagMarkerVm(FlagCapturePoint flag)
        : base(flag)
    {
    }

    [DataSourceProperty]
    public bool HasArrow
    {
        get => _hasArrow;
        set => SetField(ref _hasArrow, value, nameof(HasArrow));
    }

    /// <summary>In degrees, clockwise from the right of the screen.</summary>
    [DataSourceProperty]
    public float ArrowAngle
    {
        get => _arrowAngle;
        set => SetField(ref _arrowAngle, value, nameof(ArrowAngle));
    }

    /// <summary>Shows a flag that can be captured.</summary>
    public void ShowFlag(Camera camera, Team? owner)
    {
        SetOwner(owner);
        HasArrow = !UpdatePosition(camera);
        FlagProgress = TargetFlag.GetFlagProgress();
        Distance = 0;
        IsEnabled = true;
    }

    /// <summary>Shows a place where the flag of the round can come up, if the camera sees it.</summary>
    public void ShowPossibleFlag(Camera camera)
    {
        SetOwner(null);
        IsEnabled = UpdatePosition(camera);
        HasArrow = false;
        FlagProgress = 1f;
        Distance = FadedDistance;
    }

    public void Hide()
    {
        HasArrow = false;
        IsEnabled = false;
    }

    private void SetOwner(Team? owner)
    {
        if (owner != _owner)
        {
            _owner = owner;
            OnOwnerChanged(owner);
        }
    }

    /// <returns>False if the flag is out of the screen, or too close to its edge.</returns>
    private bool UpdatePosition(Camera camera)
    {
        Vec3 position = WorldPosition;
        position.z += HeightOffset;
        Vec2 center = new(Screen.RealScreenResolutionWidth / 2f, Screen.RealScreenResolutionHeight / 2f);
        float margin = EdgeMargin * Screen.RealScreenResolutionHeight / 1080f;
        Vec2 limit = new(center.x - margin, center.y - margin);

        Vec3 viewPortPoint = camera.WorldPointToViewPortPoint(ref position);
        Vec2 offset = new((viewPortPoint.x * 2f - 1f) * center.x, (1f - viewPortPoint.y * 2f) * center.y);
        if (viewPortPoint.z > 0f && MathF.Abs(offset.x) <= limit.x && MathF.Abs(offset.y) <= limit.y)
        {
            ScreenPosition = center + offset;
            return true;
        }

        // Not from the point of the screen, which is reversed when the flag is behind the camera and infinite beside it.
        Vec3 cameraPoint = camera.Frame.TransformToLocal(position);
        Vec2 direction = new(cameraPoint.x, -cameraPoint.y);
        if (direction.Normalize() < 0.01f)
        {
            direction = new Vec2(0f, 1f);
        }

        float distance = MathF.Min(
            limit.x / MathF.Max(MathF.Abs(direction.x), 0.001f),
            limit.y / MathF.Max(MathF.Abs(direction.y), 0.001f));
        ScreenPosition = center + direction * distance;
        ArrowAngle = MathF.Atan2(direction.y, direction.x) * 180f / MathF.PI;
        return false;
    }
}

using Crpg.Module.Helpers;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.View.Screens;
using MathF = TaleWorlds.Library.MathF;

namespace Crpg.Module.GUI.Captain;

/// <summary>Places the free camera of the deployment mode of the game.</summary>
internal static class CaptainCamera
{
    private const float DefaultHeight = 45f;

    /// <summary>Close to the lowest angle allowed by the game, which is -78°.</summary>
    private const float DefaultElevation = -65f * MathF.PI / 180f;

    /// <summary>When the camera looks at the horizon, the target can't be in the middle of the screen.</summary>
    private const float MaxDistance = 60f;

    /// <summary>Above the ground, looking down at the target.</summary>
    /// <param name="missionScreen">Screen of the camera.</param>
    /// <param name="target">What is in the middle of the screen.</param>
    /// <param name="direction">What is at the top of the screen.</param>
    public static void LookDownAt(MissionScreen missionScreen, Vec2 target, Vec2 direction)
    {
        LookAt(missionScreen, target, (direction.RotationInRadians, DefaultElevation, DefaultHeight));
    }

    /// <summary>Looks at the target like <see cref="GetView"/> did somewhere else.</summary>
    public static void LookAt(MissionScreen missionScreen, Vec2 target, (float bearing, float elevation, float height) view)
    {
        float distance = view.elevation < 0f ? MathF.Min(view.height / MathF.Tan(-view.elevation), MaxDistance) : MaxDistance;
        Vec2 position = target - Vec2.FromRotation(view.bearing) * distance;

        MatrixFrame frame = missionScreen.CombatCamera.Frame;
        frame.origin = position.ToVec3(GetGroundHeight(missionScreen, target) + view.height);
        missionScreen.CombatCamera.Frame = frame;
        missionScreen.CameraBearing = view.bearing;
        ReflectionHelper.SetProperty(missionScreen, nameof(missionScreen.CameraElevation), view.elevation);
    }

    /// <summary>Where the camera looks, and how high it is, without where it is.</summary>
    public static (float bearing, float elevation, float height) GetView(MissionScreen missionScreen)
    {
        Vec3 position = missionScreen.CombatCamera.Position;
        return (missionScreen.CameraBearing, missionScreen.CameraElevation, position.z - GetGroundHeight(missionScreen, position.AsVec2));
    }

    private static float GetGroundHeight(MissionScreen missionScreen, Vec2 position)
    {
        return missionScreen.Mission.Scene.GetGroundHeightAtPosition(position.ToVec3(1000f));
    }
}

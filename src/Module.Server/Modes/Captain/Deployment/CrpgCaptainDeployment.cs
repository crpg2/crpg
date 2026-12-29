using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>
/// Time before each round when captains place their formations, seen from above. Runs on both sides: the client shows where
/// formations can be placed, the server makes sure of it.
/// </summary>
internal abstract class CrpgCaptainDeployment : MissionNetwork
{
    public bool IsActive { get; private set; }

    /// <summary>Null if the team doesn't have one, or if the client doesn't know it.</summary>
    public abstract CaptainDeploymentZone? GetZone(Team team);

    /// <summary>Moves a position that is outside the zone of the team to its edge.</summary>
    public WorldPosition Clamp(WorldPosition position, Team team)
    {
        CaptainDeploymentZone? zone = GetZone(team);
        return !IsActive || zone == null || zone.Contains(position.AsVec2)
            ? position
            : CaptainFormationLayout.CreateWorldPosition(zone.Clamp(position.AsVec2));
    }

    public override void OnRemoveBehavior()
    {
        SetActive(false);
        base.OnRemoveBehavior();
    }

    protected void SetActive(bool isActive)
    {
        if (IsActive == isActive)
        {
            return;
        }

        IsActive = isActive;
        if (isActive)
        {
            Mission.IsFormationUnitPositionAvailable_AdditionalCondition += IsInsideZone;
        }
        else
        {
            Mission.IsFormationUnitPositionAvailable_AdditionalCondition -= IsInsideZone;
        }
    }

    private bool IsInsideZone(WorldPosition position, Team team)
    {
        return GetZone(team)?.Contains(position.AsVec2) ?? true;
    }
}

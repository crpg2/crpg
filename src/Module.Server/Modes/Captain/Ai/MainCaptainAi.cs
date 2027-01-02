using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Ai;

/// <summary>
/// Keeps the main captain alive while the player doesn't play them. They stay where they are and run from the enemies who get
/// close. If they have to take shelter, they stay in the ranks of a formation and go behind it when enemies get close.
/// </summary>
internal class MainCaptainAi
{
    private const float DecisionInterval = 0.5f;

    /// <summary>They run when an enemy is closer than that, or as far as that when it's still too close.</summary>
    private const float FleeDistance = 25f;
    private const float RunDistance = 30f;

    /// <summary>They choose where to run next before they get there, because they would slow down.</summary>
    private const float NextRunDistance = 8f;

    /// <summary>Between the captain and the last soldiers of the formation.</summary>
    private const float ShelterDistance = 6f;

    /// <summary>They go back to the ranks once all the enemies are further than that.</summary>
    private const float ReturnDistance = 35f;

    /// <summary>How close to each other two places behind the formation are the same one.</summary>
    private const float PlaceRadius = 3f;

    /// <summary>They can't outrun an enemy that close, so they defend themselves.</summary>
    private const float FightBackDistance = 3f;

    /// <summary>Room for a single man between them and the edge of the map, or the water.</summary>
    private const float Margin = 2f;

    private readonly Agent _agent;
    private WorldPosition _destination = WorldPosition.Invalid;
    private float _nextDecisionTime;
    private bool _isBehindShelter;

    public MainCaptainAi(Agent agent)
    {
        _agent = agent;
    }

    /// <summary>Has to be called each time the AI gets the captain.</summary>
    public void Start()
    {
        _destination = _agent.GetWorldPosition();
        _nextDecisionTime = 0f;
        _isBehindShelter = false;
        _agent.HumanAIComponent?.ForceDisablePickUpForAgent();
    }

    /// <param name="shelter">Formation of the captain, to stay with it. Null to stay on their own.</param>
    public void Update(Formation? shelter)
    {
        float time = Mission.Current.CurrentTime;
        if (time < _nextDecisionTime)
        {
            return;
        }

        _nextDecisionTime = time + DecisionInterval;
        Vec2 position = _agent.Position.AsVec2;
        Vec2[] enemies = Mission.Current.Agents
            .Where(a => a.IsHuman && a.IsActive() && a.IsEnemyOf(_agent))
            .Select(a => a.Position.AsVec2)
            .ToArray();
        Vec2? closestEnemy = enemies.Length == 0 ? null : enemies.OrderBy(e => e.DistanceSquared(position)).First();
        float enemyDistance = closestEnemy?.Distance(position) ?? float.MaxValue;
        if (shelter != null)
        {
            _isBehindShelter = enemyDistance < (_isBehindShelter ? ReturnDistance : FleeDistance);
            if (!_isBehindShelter)
            {
                // CrpgCaptainSwimmingServer moves swimmers.
                if (!_agent.IsInWater())
                {
                    _agent.DisableScriptedMovement();
                }

                _destination = _agent.GetWorldPosition();
                return;
            }

            Vec2[] places = CaptainRefuge
                .GetPlacesAround(shelter.CachedAveragePosition, shelter.Direction, shelter.Width, shelter.Depth, ShelterDistance)
                .ToArray();

            // The formation may have moved since the destination was chosen.
            bool isDestinationValid = places.Any(p => p.Distance(_destination.AsVec2) < PlaceRadius);
            GoToSafestPlace(position, enemies, places, canKeepDestination: isDestinationValid);
        }
        else if (enemyDistance < FleeDistance)
        {
            // Staying is an option, for example at the edge of the map.
            var places = CaptainRefuge.GetPlacesAround(position, Vec2.Forward, 0f, 0f, RunDistance).Append(position);
            bool isRunning = position.Distance(_destination.AsVec2) > NextRunDistance;
            GoToSafestPlace(position, enemies, places, canKeepDestination: isRunning);
        }

        float direction = closestEnemy == null ? _agent.LookDirectionAsAngle : (closestEnemy.Value - position).RotationInRadians;
        _agent.SetScriptedPositionAndDirection(
            ref _destination,
            direction,
            addHumanLikeDelay: false,
            enemyDistance < FightBackDistance ? Agent.AIScriptedFrameFlags.None : Agent.AIScriptedFrameFlags.NoAttack);
    }

    private void GoToSafestPlace(Vec2 position, IReadOnlyCollection<Vec2> enemies, IEnumerable<Vec2> places, bool canKeepDestination)
    {
        WorldPosition currentPosition = _agent.GetWorldPosition();
        Vec2? currentDestination = null;
        if (canKeepDestination)
        {
            currentDestination = _destination.AsVec2;
            places = places.Append(currentDestination.Value);
        }

        foreach (Vec2 place in CaptainRefuge.OrderBySafety(position, places, enemies, currentDestination))
        {
            if (place == currentDestination)
            {
                return;
            }

            if (place == position)
            {
                _destination = currentPosition;
                return;
            }

            if (CaptainGround.TryGetPosition(place, currentPosition, out WorldPosition destination, Margin))
            {
                _destination = destination;
                return;
            }
        }
    }
}

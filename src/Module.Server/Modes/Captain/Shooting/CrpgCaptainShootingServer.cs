using Crpg.Module.Common;
using Crpg.Module.Common.BotShooting;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Shooting;

/// <summary>Makes archers shoot from the distance their captain chose for their formation in the commander view.</summary>
internal class CrpgCaptainShootingServer : BotShootingServer
{
    private readonly CrpgConstants _constants;

    /// <summary>By the position of the formation in the order bar. Kept from one round to the next.</summary>
    private readonly Dictionary<MissionPeer, Dictionary<int, int>> _distances = new();
    private readonly Dictionary<Formation, int> _distancesByFormation = new();
    private SpawnComponent _spawnComponent = null!;

    public CrpgCaptainShootingServer(CrpgConstants constants)
        : base(constants)
    {
        _constants = constants;
    }

    protected override bool CanChangeTargets => true;

    public override void AfterStart()
    {
        base.AfterStart();
        _spawnComponent = Mission.GetMissionBehavior<SpawnComponent>();
    }

    public override void OnClearScene()
    {
        base.OnClearScene();
        _distancesByFormation.Clear();
    }

    protected override void AddRemoveMessageHandlers(GameNetwork.NetworkMessageHandlerRegistererContainer registerer)
    {
        base.AddRemoveMessageHandlers(registerer);
        registerer.Register<SetCaptainShootingDistance>(HandleSetCaptainShootingDistance);
    }

    protected override void HandleEarlyPlayerDisconnect(NetworkCommunicator networkPeer)
    {
        base.HandleEarlyPlayerDisconnect(networkPeer);
        MissionPeer? missionPeer = networkPeer.GetComponent<MissionPeer>();
        if (missionPeer != null)
        {
            _distances.Remove(missionPeer);
        }
    }

    protected override void OnUpdate()
    {
        _distancesByFormation.Clear();
        if (_spawnComponent.SpawningBehavior is not CrpgCaptainSpawningBehavior spawningBehavior) // During the warmup.
        {
            return;
        }

        foreach (var captainDistances in _distances)
        {
            foreach (var (number, formation) in spawningBehavior.GetFormations(captainDistances.Key))
            {
                if (captainDistances.Value.TryGetValue(number, out int distance))
                {
                    _distancesByFormation[formation] = distance;
                }
            }
        }
    }

    /// <summary>
    /// Null for archers who charge: they stop where the AI can shoot, which can be farther than the chosen distance, so they would
    /// wait there forever.
    /// </summary>
    protected override int? GetChosenDistance(Agent agent)
    {
        return !IsCharging(agent) && _distancesByFormation.TryGetValue(agent.Formation, out int distance) ? distance : null;
    }

    private bool HandleSetCaptainShootingDistance(NetworkCommunicator networkPeer, SetCaptainShootingDistance message)
    {
        MissionPeer? missionPeer = networkPeer.GetComponent<MissionPeer>();
        if (missionPeer == null)
        {
            return true;
        }

        if (!_distances.TryGetValue(missionPeer, out Dictionary<int, int>? distances))
        {
            distances = new Dictionary<int, int>();
            _distances.Add(missionPeer, distances);
        }

        if (message.Distance == SetCaptainShootingDistance.AutomaticDistance)
        {
            distances.Remove(message.FormationNumber);
        }
        else if (_constants.CaptainShootingDistances.Contains(message.Distance))
        {
            distances[message.FormationNumber] = message.Distance;
        }

        UpdateSoon();
        return true;
    }
}

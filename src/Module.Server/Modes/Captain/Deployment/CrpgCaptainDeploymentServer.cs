using Crpg.Module.Common;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.PlayerServices;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>
/// Makes the preparation of the round last longer, with the armies already there. Until the round starts, bots don't do
/// anything, nobody can be hurt and formations are teleported where their captain orders them to go. Flags, morale and the end
/// of the round already ignore the preparation.
/// </summary>
internal class CrpgCaptainDeploymentServer : CrpgCaptainDeployment
{
    /// <summary>Time left to the other captains once enough of them are ready.</summary>
    private const float EarlyStartDuration = 3f;

    /// <summary>The game client doesn't move the captain during the deployment, but they could be pushed, or cheating.</summary>
    private const float MaxCaptainDrift = 2f;

    /// <summary>How far captains are from the first rank of their formation.</summary>
    private const float CaptainDistance = 3f;

    /// <summary>
    /// How many times a formation is moved to bring its soldiers inside the zone. Once is enough, unless they are arranged
    /// differently in the new place because of obstacles.
    /// </summary>
    private const int MaxMovesInside = 3;

    private readonly CrpgConstants _constants;
    private readonly MultiplayerRoundController _roundController;
    private readonly Dictionary<MissionPeer, DeployingCaptain> _captains = new();
    private readonly Dictionary<PlayerId, Dictionary<int, CaptainFormationLayout>> _lastLayouts = new();
    private readonly List<Agent> _agentsToFreeze = new();
    private readonly HashSet<Formation> _formationsToPlace = new();
    private MultiplayerTimerComponent _timer = null!;
    private CaptainDeploymentZone? _attackersZone;
    private CaptainDeploymentZone? _defendersZone;
    private float _zonesExtension;
    private float _duration;
    private bool _isStartingEarly;

    public CrpgCaptainDeploymentServer(CrpgConstants constants, MultiplayerRoundController roundController)
    {
        _constants = constants;
        _roundController = roundController;
    }

    private int ReadyCount => _captains.Values.Count(c => c.IsReady);
    private int RequiredReadyCount => CaptainReadiness.GetRequiredCount(_captains.Count, _constants.CaptainDeploymentReadyPercentage);

    public override CaptainDeploymentZone? GetZone(Team team)
    {
        return team?.Side switch
        {
            BattleSideEnum.Attacker => _attackersZone,
            BattleSideEnum.Defender => _defendersZone,
            _ => null,
        };
    }

    public override void AfterStart()
    {
        base.AfterStart();
        _timer = Mission.GetMissionBehavior<MultiplayerTimerComponent>();
        CreateZones();
        _roundController.OnRoundStarted += Start;
        _roundController.OnPreparationEnded += End;
        MissionPeer.OnPreTeamChanged += OnPreTeamChanged;
    }

    public override void OnRemoveBehavior()
    {
        _roundController.OnRoundStarted -= Start;
        _roundController.OnPreparationEnded -= End;
        MissionPeer.OnPreTeamChanged -= OnPreTeamChanged;
        base.OnRemoveBehavior();
    }

    public override void OnClearScene()
    {
        base.OnClearScene();
        if (IsActive)
        {
            Stop();
        }
    }

    public override void OnAgentBuild(Agent agent, Banner banner)
    {
        base.OnAgentBuild(agent, banner);
        if (IsActive && agent.IsHuman)
        {
            // Not now, because the spawn isn't over: it still has to make the agent alert.
            _agentsToFreeze.Add(agent);
        }
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        if (!IsActive)
        {
            return;
        }

        foreach (Agent agent in _agentsToFreeze.Where(a => a.IsActive() && a.IsAIControlled))
        {
            agent.SetIsAIPaused(true);
        }

        _agentsToFreeze.Clear();
        PlaceOrderedFormations();
        HoldCaptains();

        // Also when there is no captain, because there is nobody to wait for.
        if (!_isStartingEarly && ReadyCount >= RequiredReadyCount)
        {
            _isStartingEarly = true;
            if (_timer.GetRemainingTime(false) > EarlyStartDuration)
            {
                StartTimer(EarlyStartDuration);
            }
        }
    }

    /// <summary>Sets the captains to wait for. Has to be called at the start of the round, before they spawn.</summary>
    public void SetCaptains(IEnumerable<MissionPeer> captains)
    {
        _captains.Clear();
        foreach (var teamCaptains in captains.GroupBy(c => c.Team).Select(g => g.ToArray()))
        {
            for (int i = 0; i < teamCaptains.Length; i += 1)
            {
                _captains[teamCaptains[i]] = new DeployingCaptain(i, teamCaptains.Length);
            }
        }

        SendReadyCount();
    }

    /// <summary>Places the formations of a captain who just spawned with all their bots, and lets them change it.</summary>
    public void Deploy(MissionPeer missionPeer, IReadOnlyList<(int number, Formation formation)> formations)
    {
        CaptainDeploymentZone? zone = GetZone(missionPeer.Team);
        if (!IsActive || zone == null || !_captains.TryGetValue(missionPeer, out DeployingCaptain? captain))
        {
            return;
        }

        captain.Formations = formations;
        var layouts = CreateDefaultLayouts(captain, zone);
        if (_lastLayouts.TryGetValue(missionPeer.Peer.Id, out var lastLayouts))
        {
            foreach (var (number, _) in formations.Where(f => lastLayouts.ContainsKey(f.number)))
            {
                layouts[number] = lastLayouts[number].ToMap(zone);
            }
        }

        foreach (var (number, formation) in formations)
        {
            layouts[number].ApplyTo(formation);
            Place(formation, captain, zone);
        }

        PlaceCaptain(missionPeer, captain);

        NetworkCommunicator networkPeer = missionPeer.GetNetworkPeer();
        GameNetwork.BeginModuleEventAsServer(networkPeer);
        GameNetwork.WriteMessage(new StartCaptainDeployment { Zone = zone });
        GameNetwork.EndModuleEventAsServer();
        SendLayouts(missionPeer, captain, captain.Layouts.Keys);
    }

    protected override void AddRemoveMessageHandlers(GameNetwork.NetworkMessageHandlerRegistererContainer registerer)
    {
        base.AddRemoveMessageHandlers(registerer);
        registerer.Register<SetCaptainReady>(HandleSetCaptainReady);
    }

    protected override void HandleLateNewClientAfterSynchronized(NetworkCommunicator networkPeer)
    {
        base.HandleLateNewClientAfterSynchronized(networkPeer);
        if (!IsActive || networkPeer.IsServerPeer)
        {
            return;
        }

        GameNetwork.BeginModuleEventAsServer(networkPeer);
        GameNetwork.WriteMessage(CreateTimerMessage());
        GameNetwork.EndModuleEventAsServer();
        GameNetwork.BeginModuleEventAsServer(networkPeer);
        GameNetwork.WriteMessage(CreateReadyCountMessage());
        GameNetwork.EndModuleEventAsServer();
    }

    protected override void HandleEarlyPlayerDisconnect(NetworkCommunicator networkPeer)
    {
        base.HandleEarlyPlayerDisconnect(networkPeer);
        RemoveCaptain(networkPeer);
    }

    /// <summary>The first lines are in front: soldiers, then archers, then riders.</summary>
    private static int GetLine(Formation formation)
    {
        int unitsCount = formation.CountOfUnits;
        return formation.GetCountOfUnitsWithCondition(a => a.HasMount) * 2 > unitsCount ? 2
            : formation.GetCountOfUnitsWithCondition(a => a.HasRangedWeapon()) * 2 > unitsCount ? 1
            : 0;
    }

    private static void Teleport(Agent agent, Vec3 position, Vec2 direction)
    {
        agent.TeleportToPosition(position);
        agent.SetMovementDirection(in direction);
        agent.LookDirection = direction.ToVec3();

        // Without it, clients would see soldiers slide to their new position.
        GameNetwork.BeginBroadcastModuleEvent();
        GameNetwork.WriteMessage(new AgentTeleportToFrame(agent.Index, position, direction));
        GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
    }

    /// <summary>Tells a captain where their formations really are, because it's not always where they ordered them to be.</summary>
    private static void SendLayouts(MissionPeer missionPeer, DeployingCaptain captain, IEnumerable<Formation> formations)
    {
        GameNetwork.BeginModuleEventAsServer(missionPeer.GetNetworkPeer());
        GameNetwork.WriteMessage(new UpdateCaptainFormationLayouts
        {
            Layouts = formations.Select(f => (f.Index, captain.Layouts[f])).ToArray(),
        });
        GameNetwork.EndModuleEventAsServer();
    }

    private List<(Agent agent, WorldPosition position, Vec2 direction)> GetSoldierPlaces(Formation formation)
    {
        List<(Agent agent, WorldPosition position, Vec2 direction)> places = new();

        // With it, the game spreads the soldiers who don't have a place because of obstacles, instead of giving them all the same.
        Mission.IsTeleportingAgents = true;
        formation.ApplyActionOnEachUnit(agent =>
        {
            if (agent.IsAIControlled && agent.GetBaseFormationFrame(out WorldPosition position, out Vec2 direction))
            {
                places.Add((agent, position, direction));
            }
        });
        Mission.IsTeleportingAgents = false;
        return places;
    }

    private void CreateZones()
    {
        Vec2[] GetSpawnPoints(string side)
        {
            return Mission.Scene.FindEntitiesWithTag("spawnpoint")
                // Some maps have other spawn zones, for the players who respawn.
                .Where(p => p.HasTag(side) && (p.Parent == null || p.Parent.HasTag("starting")))
                .Select(p => p.GlobalPosition.AsVec2)
                .ToArray();
        }

        Vec2[] attackerSpawnPoints = GetSpawnPoints("attacker");
        Vec2[] defenderSpawnPoints = GetSpawnPoints("defender");
        if (attackerSpawnPoints.Length == 0 || defenderSpawnPoints.Length == 0)
        {
            Debug.Print("No deployment on this map: it has no spawn points", color: Debug.DebugColor.Red);
            return;
        }

        (_attackersZone, _defendersZone, _zonesExtension) = CaptainDeploymentZone.CreateZones(
            attackerSpawnPoints,
            defenderSpawnPoints,
            _constants.CaptainDeploymentMinTeamsDistance,
            _constants.CaptainDeploymentMinTeamsDistanceRatio);
        Debug.Print($"Deployment zones: attackers {_attackersZone.Width:0}x{_attackersZone.Depth:0}m, "
                    + $"defenders {_defendersZone.Width:0}x{_defendersZone.Depth:0}m, {_zonesExtension:0}m in front of the spawn points");
    }

    private void Start()
    {
        if (CrpgServerConfiguration.CaptainDeploymentDuration == 0 || _attackersZone == null || _defendersZone == null)
        {
            return;
        }

        _isStartingEarly = false;
        IsActive = true;
        Mission.DisableDying = true;
        Mission.AttackerTeam.OnOrderIssued += OnOrderIssued;
        Mission.DefenderTeam.OnOrderIssued += OnOrderIssued;
        StartTimer(CrpgServerConfiguration.CaptainDeploymentDuration);
    }

    private void End()
    {
        if (!IsActive)
        {
            return;
        }

        SaveLayouts();
        Stop();
        foreach (Agent agent in Mission.Agents.Where(a => a.IsHuman && a.IsAIControlled))
        {
            agent.SetIsAIPaused(false);
            agent.ResetEnemyCaches();
        }
    }

    private void Stop()
    {
        IsActive = false;
        Mission.DisableDying = false;
        Mission.AttackerTeam.OnOrderIssued -= OnOrderIssued;
        Mission.DefenderTeam.OnOrderIssued -= OnOrderIssued;
        _captains.Clear();
        _agentsToFreeze.Clear();
        _formationsToPlace.Clear();
    }

    private void StartTimer(float duration)
    {
        _duration = duration;
        _timer.StartTimerAsServer(duration);
        GameNetwork.BeginBroadcastModuleEvent();
        GameNetwork.WriteMessage(CreateTimerMessage());
        GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
    }

    private UpdateCaptainDeploymentTimer CreateTimerMessage()
    {
        return new UpdateCaptainDeploymentTimer { StartTime = (float)_timer.GetCurrentTimerStartTime().ToSeconds, Duration = _duration };
    }

    private void SendReadyCount()
    {
        GameNetwork.BeginBroadcastModuleEvent();
        GameNetwork.WriteMessage(CreateReadyCountMessage());
        GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
    }

    private UpdateCaptainsReady CreateReadyCountMessage()
    {
        return new UpdateCaptainsReady { ReadyCount = ReadyCount, RequiredCount = RequiredReadyCount };
    }

    private bool HandleSetCaptainReady(NetworkCommunicator networkPeer, SetCaptainReady message)
    {
        MissionPeer? missionPeer = networkPeer.GetComponent<MissionPeer>();
        if (IsActive
            && missionPeer != null
            && _captains.TryGetValue(missionPeer, out DeployingCaptain? captain)
            && captain.Formations.Count != 0
            && captain.IsReady != message.IsReady)
        {
            captain.IsReady = message.IsReady;
            SendReadyCount();
        }

        return true;
    }

    private void OnPreTeamChanged(NetworkCommunicator networkPeer, Team currentTeam, Team newTeam)
    {
        RemoveCaptain(networkPeer);
    }

    private void RemoveCaptain(NetworkCommunicator networkPeer)
    {
        MissionPeer? missionPeer = networkPeer.GetComponent<MissionPeer>();
        if (IsActive && missionPeer != null && _captains.Remove(missionPeer))
        {
            SendReadyCount();
        }
    }

    private void OnOrderIssued(OrderType orderType, MBReadOnlyList<Formation> appliedFormations, OrderController orderController, params object[] delegateParams)
    {
        // An order can raise several events, so formations are placed once it's completely applied.
        foreach (Formation formation in appliedFormations)
        {
            _formationsToPlace.Add(formation);
        }
    }

    private void PlaceOrderedFormations()
    {
        if (_formationsToPlace.Count == 0)
        {
            return;
        }

        foreach (var (missionPeer, captain) in _captains.Select(c => (c.Key, c.Value)))
        {
            CaptainDeploymentZone? zone = GetZone(missionPeer.Team);
            Formation[] formations = captain.Formations
                .Select(f => f.formation)
                .Where(f => _formationsToPlace.Contains(f) && f.CountOfUnits != 0)
                .Distinct()
                .ToArray();
            if (zone == null || formations.Length == 0)
            {
                continue;
            }

            // Formations ordered to charge, or to follow someone, will do it when the round starts.
            captain.HasGivenOrders = true;
            formations = formations
                .Where(f => f.GetReadonlyMovementOrderReference().OrderType is OrderType.Move or OrderType.StandYourGround or OrderType.Advance)
                .ToArray();
            foreach (Formation formation in formations)
            {
                PlaceOrdered(formation, captain, zone);
            }

            PlaceCaptain(missionPeer, captain);
            if (formations.Length != 0)
            {
                SendLayouts(missionPeer, captain, formations);
            }
        }

        _formationsToPlace.Clear();
    }

    private void PlaceOrdered(Formation formation, DeployingCaptain captain, CaptainDeploymentZone zone)
    {
        OrderType orderType = formation.GetReadonlyMovementOrderReference().OrderType;
        if (orderType != OrderType.Move)
        {
            // With the order to stop, soldiers would ignore the orders to arrange themselves differently.
            formation.SetMovementOrder(MovementOrder.MovementOrderMove(
                CaptainFormationLayout.CreateWorldPosition(captain.Layouts[formation].Position)));
        }

        if (orderType == OrderType.Advance && formation.FacingOrder.OrderType == OrderType.LookAtDirection)
        {
            // Straight ahead, and not towards the closest enemy formation, because the captain doesn't see it.
            formation.SetFacingOrder(FacingOrder.FacingOrderLookAtDirection(zone.Direction));
        }

        Place(formation, captain, zone);
        if (orderType == OrderType.Advance)
        {
            // It leaves when the round starts.
            formation.SetMovementOrder(MovementOrder.MovementOrderAdvance);
        }
    }

    /// <summary>
    /// Teleports the bots of a formation where its orders tell them to be. The orders keep the first rank inside the zone, but
    /// not the others, which can be closer to the enemy. In that case the whole formation is moved.
    /// </summary>
    private void Place(Formation formation, DeployingCaptain captain, CaptainDeploymentZone zone)
    {
        MovementOrder movementOrder = formation.GetReadonlyMovementOrderReference();
        formation.SetPositioning(
            movementOrder.CreateNewOrderWorldPositionMT(formation, WorldPosition.WorldPositionEnforcedCache.None),
            formation.FacingOrder.GetDirection(formation));
        var places = GetSoldierPlaces(formation);
        for (int i = 0; i < MaxMovesInside && places.Any(p => !zone.Contains(p.position.AsVec2)); i += 1)
        {
            WorldPosition positionInside = CaptainFormationLayout.CreateWorldPosition(
                formation.OrderPosition + zone.GetMoveInside(places.Select(p => p.position.AsVec2).ToArray()));
            formation.SetMovementOrder(MovementOrder.MovementOrderMove(positionInside));
            places = GetSoldierPlaces(formation);
        }

        foreach (var (agent, position, direction) in places)
        {
            // Only for a formation bigger than the zone, or next to obstacles.
            WorldPosition positionInside = zone.Contains(position.AsVec2)
                ? position
                : CaptainFormationLayout.CreateWorldPosition(zone.Clamp(position.AsVec2));
            Teleport(agent, positionInside.GetGroundVec3(), direction);
        }

        captain.Layouts[formation] = CaptainFormationLayout.Of(formation);
    }

    /// <summary>Places a captain in front of the formation they are in.</summary>
    private void PlaceCaptain(MissionPeer missionPeer, DeployingCaptain captain)
    {
        Formation? formation = missionPeer.ControlledFormation;
        CaptainDeploymentZone? zone = GetZone(missionPeer.Team);
        if (formation == null
            || zone == null
            || missionPeer.ControlledAgent == null
            || !captain.Layouts.TryGetValue(formation, out CaptainFormationLayout? layout))
        {
            return;
        }

        captain.Direction = layout.Direction;
        captain.Position = zone.Clamp(layout.Position + layout.Direction * CaptainDistance);
        Teleport(missionPeer.ControlledAgent, CaptainFormationLayout.CreateWorldPosition(captain.Position).GetGroundVec3(), captain.Direction);
    }

    private void HoldCaptains()
    {
        foreach (var (missionPeer, captain) in _captains.Select(c => (c.Key, c.Value)))
        {
            Agent? agent = missionPeer.ControlledAgent;
            if (agent != null && captain.Formations.Count != 0 && agent.Position.AsVec2.Distance(captain.Position) > MaxCaptainDrift)
            {
                Teleport(agent, CaptainFormationLayout.CreateWorldPosition(captain.Position).GetGroundVec3(), captain.Direction);
            }
        }
    }

    private Dictionary<int, CaptainFormationLayout> CreateDefaultLayouts(DeployingCaptain captain, CaptainDeploymentZone zone)
    {
        (float left, float width) = CaptainLane.GetLane(zone.Width, captain.LaneIndex, captain.LanesCount);
        var sizes = captain.Formations.Select(f =>
        {
            Formation formation = f.formation;
            var (formationWidth, formationDepth) = CaptainLane.GetFormationSize(
                formation.CountOfUnits,
                formation.UnitDiameter + formation.Interval,
                formation.UnitDiameter + formation.Distance,
                width);
            return (GetLine(formation), formationWidth, formationDepth);
        }).ToArray();

        // In front of the spawn points, and not of the zone: getting closer to the enemy is the choice of the captain.
        Vec2 laneFront = new(left + width / 2, zone.Depth / 2 - _zonesExtension);
        Vec2[] positions = CaptainLane.Place(sizes, width);
        return captain.Formations
            .Select((f, i) => (f.number, layout: new CaptainFormationLayout
            {
                Position = zone.Clamp(zone.ToMapPosition(laneFront + positions[i])),
                Direction = zone.Direction,
                Width = sizes[i].formationWidth,
                UnitSpacing = f.formation.UnitSpacing,
                Arrangement = f.formation.ArrangementOrder.OrderEnum,
            }))
            .ToDictionary(l => l.number, l => l.layout);
    }

    /// <summary>
    /// Formations start the next round in the same places. Not if the captain never moved them, because their lane depends on
    /// how many captains there are.
    /// </summary>
    private void SaveLayouts()
    {
        foreach (var (missionPeer, captain) in _captains.Select(c => (c.Key, c.Value)))
        {
            CaptainDeploymentZone? zone = GetZone(missionPeer.Team);
            if (zone != null && (captain.HasGivenOrders || _lastLayouts.ContainsKey(missionPeer.Peer.Id)))
            {
                _lastLayouts[missionPeer.Peer.Id] = captain.Formations
                    .Where(f => captain.Layouts.ContainsKey(f.formation))
                    .ToDictionary(f => f.number, f => captain.Layouts[f.formation].ToLocal(zone));
            }
        }
    }
}

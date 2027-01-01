using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.TopDown;

/// <summary>
/// Lets captains see the battle from above during the round, and play the subcaptain of any of their formations. The AI moves
/// the characters they don't play.
/// </summary>
internal class CrpgCaptainTopDownServer : MissionNetwork
{
    private const float UpdateInterval = 0.25f;

    private readonly MultiplayerRoundController _roundController;
    private readonly Dictionary<MissionPeer, CaptainCharacters> _captains = new();
    private SpawnComponent _spawnComponent = null!;
    private float _nextUpdateTime;

    public CrpgCaptainTopDownServer(MultiplayerRoundController roundController)
    {
        _roundController = roundController;
    }

    /// <summary>Null during the warmup.</summary>
    private CrpgCaptainSpawningBehavior? SpawningBehavior => _spawnComponent.SpawningBehavior as CrpgCaptainSpawningBehavior;

    /// <summary>Null until the round of the captain starts, or if they have no soldiers.</summary>
    public CaptainCharacters? GetCharacters(MissionPeer missionPeer)
    {
        return _captains.TryGetValue(missionPeer, out CaptainCharacters? characters) ? characters : null;
    }

    public override void AfterStart()
    {
        base.AfterStart();
        _spawnComponent = Mission.GetMissionBehavior<SpawnComponent>();
        MissionPeer.OnPreTeamChanged += OnPreTeamChanged;
        Mission.AttackerTeam.OnOrderIssued += OnOrderIssued;
        Mission.DefenderTeam.OnOrderIssued += OnOrderIssued;
    }

    public override void OnRemoveBehavior()
    {
        MissionPeer.OnPreTeamChanged -= OnPreTeamChanged;
        base.OnRemoveBehavior();
    }

    public override void OnClearScene()
    {
        base.OnClearScene();
        _captains.Clear();
        _nextUpdateTime = 0f;
    }

    public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
    {
        base.OnAgentRemoved(affectedAgent, affectorAgent, agentState, blow);
        foreach (CaptainCharacters characters in _captains.Values)
        {
            if (affectedAgent == characters.MainCaptain || characters.Subcaptains.ContainsValue(affectedAgent))
            {
                characters.HasChanged = true;
                _nextUpdateTime = 0f; // Someone else has to be elected.
            }
        }
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        if (Mission.CurrentTime < _nextUpdateTime || !_roundController.IsRoundInProgress || SpawningBehavior == null)
        {
            return;
        }

        _nextUpdateTime = Mission.CurrentTime + UpdateInterval;
        foreach (NetworkCommunicator networkPeer in GameNetwork.NetworkPeers)
        {
            MissionPeer? missionPeer = networkPeer.GetComponent<MissionPeer>();
            if (networkPeer.IsSynchronized && missionPeer?.Team != null && missionPeer.ControlledFormation != null)
            {
                Update(missionPeer);
            }
        }
    }

    protected override void AddRemoveMessageHandlers(GameNetwork.NetworkMessageHandlerRegistererContainer registerer)
    {
        base.AddRemoveMessageHandlers(registerer);
        registerer.Register<SetCaptainTopDownView>(HandleSetCaptainTopDownView);
        registerer.Register<PlayCaptainCharacter>(HandlePlayCaptainCharacter);
        registerer.Register<ReportCaptainActivity>(HandleReportCaptainActivity);
    }

    protected override void HandleEarlyPlayerDisconnect(NetworkCommunicator networkPeer)
    {
        base.HandleEarlyPlayerDisconnect(networkPeer);
        RemoveCaptain(networkPeer);
    }

    /// <summary>The healthiest soldier, and among them the one in the middle of the formation.</summary>
    private static Agent? FindSubcaptain(Formation formation, Agent mainCaptain)
    {
        Agent? healthiest = null;
        float healthiestDistance = 0f;
        Vec2 middle = formation.CachedAveragePosition;
        formation.ApplyActionOnEachUnit(agent =>
        {
            if (!agent.IsActive() || !agent.IsAIControlled || agent == mainCaptain)
            {
                return;
            }

            float distance = agent.Position.AsVec2.DistanceSquared(middle);
            if (healthiest == null
                || agent.Health > healthiest.Health
                || (agent.Health == healthiest.Health && distance < healthiestDistance))
            {
                healthiest = agent;
                healthiestDistance = distance;
            }
        });

        return healthiest;
    }

    private static void ElectSubcaptains(CaptainCharacters characters, IEnumerable<Formation> formations)
    {
        foreach (Formation formation in formations)
        {
            if (characters.Subcaptains.TryGetValue(formation, out Agent? subcaptain)
                && subcaptain.IsActive()
                && subcaptain.Formation == formation)
            {
                continue;
            }

            characters.HasChanged |= characters.Subcaptains.Remove(formation);
            Agent? newSubcaptain = FindSubcaptain(formation, characters.MainCaptain);
            if (newSubcaptain != null)
            {
                characters.Subcaptains.Add(formation, newSubcaptain);
                characters.HasChanged = true;
            }
        }
    }

    private static bool HasOtherSoldiers(Formation formation, Agent agent)
    {
        return formation.HasUnitsWithCondition(a => a.IsActive() && a != agent);
    }

    private static Formation? FindClosestFormation(Agent agent, IEnumerable<Formation> formations)
    {
        return formations
            .Where(f => HasOtherSoldiers(f, agent))
            .OrderBy(f => f.CachedAveragePosition.DistanceSquared(agent.Position.AsVec2))
            .FirstOrDefault();
    }

    private static void OpenView(MissionPeer missionPeer, CaptainCharacters characters)
    {
        CaptainAutopilot.Start(missionPeer);
        if (missionPeer.ControlledAgent == characters.MainCaptain)
        {
            characters.MainCaptainAi.Start();
        }

        characters.IsViewOpen = true;
        characters.HasChanged = true;
    }

    private static void CloseView(MissionPeer missionPeer, CaptainCharacters characters)
    {
        CaptainAutopilot.Stop(missionPeer);
        characters.IsViewOpen = false;
        characters.MustChooseCharacter = false;
        characters.IsMainCaptainSheltered &= missionPeer.ControlledAgent != characters.MainCaptain;
        characters.HasChanged = true;
    }

    private Formation[] GetFormations(MissionPeer missionPeer)
    {
        return SpawningBehavior?.GetFormations(missionPeer).Select(f => f.formation).Distinct().ToArray() ?? Array.Empty<Formation>();
    }

    private void Update(MissionPeer missionPeer)
    {
        Formation[] formations = GetFormations(missionPeer);
        if (!_captains.TryGetValue(missionPeer, out CaptainCharacters? characters))
        {
            if (formations.Length == 0 || !missionPeer.IsControlledAgentActive)
            {
                return;
            }

            characters = new CaptainCharacters(missionPeer.ControlledAgent);
            _captains.Add(missionPeer, characters);
        }

        ElectSubcaptains(characters, formations);
        ReplaceDeadCharacter(missionPeer, characters);
        if (missionPeer.IsControlledAgentActive)
        {
            characters.LastPosition = missionPeer.ControlledAgent.Position.AsVec2;
            if (characters.IsViewOpen && !formations.Any(f => HasOtherSoldiers(f, missionPeer.ControlledAgent)))
            {
                CloseView(missionPeer, characters);
            }
        }

        CaptainFollowOrder.Cancel(missionPeer, formations, characters.IsViewOpen);
        UpdateMainCaptain(missionPeer, characters, formations);
        if (characters.HasChanged)
        {
            SendCharacters(missionPeer, characters);
        }
    }

    /// <summary>Shows the battle from above to a captain who died, so that they choose who to play next.</summary>
    private void ReplaceDeadCharacter(MissionPeer missionPeer, CaptainCharacters characters)
    {
        // The game keeps a dead character for 2 seconds, so players see how they died. But the ones who were looking from above
        // can't give orders until they have another one.
        if (missionPeer.IsControlledAgentActive
            || (!characters.IsViewOpen && (missionPeer.ControlledAgent != null || !missionPeer.SpawnTimer.Check(Mission.CurrentTime))))
        {
            return;
        }

        Agent? nextAgent = characters.MainCaptain.IsActive()
            ? characters.MainCaptain
            : characters.Subcaptains.Values
                .OrderBy(a => a.Position.AsVec2.DistanceSquared(characters.LastPosition))
                .FirstOrDefault();
        if (nextAgent == null)
        {
            characters.HasChanged |= characters.IsViewOpen;
            characters.IsViewOpen = false;
            characters.MustChooseCharacter = false;
            return;
        }

        missionPeer.ControlledAgent = null;
        TakeOver(missionPeer, nextAgent);
        OpenView(missionPeer, characters);
        characters.MustChooseCharacter = true;
    }

    private void UpdateMainCaptain(MissionPeer missionPeer, CaptainCharacters characters, IEnumerable<Formation> formations)
    {
        Agent mainCaptain = characters.MainCaptain;
        if (!mainCaptain.IsActive() || (mainCaptain == missionPeer.ControlledAgent && !characters.IsViewOpen))
        {
            return;
        }

        Formation? shelter = characters.IsMainCaptainSheltered ? mainCaptain.Formation : null;
        if (shelter != null && !HasOtherSoldiers(shelter, mainCaptain))
        {
            shelter = FindClosestFormation(mainCaptain, formations);
            if (shelter != null)
            {
                mainCaptain.Formation = shelter;
                if (mainCaptain == missionPeer.ControlledAgent)
                {
                    missionPeer.ControlledFormation = shelter;
                    SpawningBehavior!.SendFormations(missionPeer);
                }
            }
        }

        characters.MainCaptainAi.Update(shelter);
    }

    private void Play(MissionPeer missionPeer, CaptainCharacters characters, Agent agent)
    {
        if (agent == missionPeer.ControlledAgent)
        {
            CloseView(missionPeer, characters);
            return;
        }

        LeaveCharacter(missionPeer, characters);
        TakeOver(missionPeer, agent);
        characters.IsViewOpen = false;
        characters.MustChooseCharacter = false;
        characters.IsMainCaptainSheltered = agent != characters.MainCaptain;
        characters.HasChanged = true;
    }

    /// <summary>Makes a bot of the character of a player, who has to be looking from above: the AI already moves it.</summary>
    private void LeaveCharacter(MissionPeer missionPeer, CaptainCharacters characters)
    {
        Agent agent = missionPeer.ControlledAgent;
        Formation formation = agent.Formation;
        bool isMainCaptain = agent == characters.MainCaptain;
        if (isMainCaptain)
        {
            // Now, because formations only notice that they lose a player if the agent still has one.
            agent.Formation = null;
        }

        agent.MissionPeer = null;
        agent.SetOwningAgentMissionPeer(missionPeer);
        missionPeer.BotsUnderControlAlive += 1;
        if (isMainCaptain)
        {
            agent.Formation = FindClosestFormation(agent, GetFormations(missionPeer)) ?? formation;
            characters.MainCaptainAi.Start();
        }
    }

    private void TakeOver(MissionPeer missionPeer, Agent bot)
    {
        CrpgCaptainSpawningBehavior spawningBehavior = SpawningBehavior!;
        bot.DisableScriptedMovement();
        missionPeer.ControlledFormation = bot.Formation;
        spawningBehavior.SendFormations(missionPeer);
        Mission.ReplaceBotWithPlayer(bot, missionPeer);
        spawningBehavior.TakeCommand(missionPeer);
    }

    private void SendCharacters(MissionPeer missionPeer, CaptainCharacters characters)
    {
        characters.HasChanged = false;
        GameNetwork.BeginModuleEventAsServer(missionPeer.GetNetworkPeer());
        GameNetwork.WriteMessage(new UpdateCaptainCharacters
        {
            IsViewOpen = characters.IsViewOpen,
            MustChooseCharacter = characters.MustChooseCharacter,
            MainCaptainIndex = characters.MainCaptain.IsActive() ? characters.MainCaptain.Index : UpdateCaptainCharacters.NoAgentIndex,
            Subcaptains = SpawningBehavior!.GetFormations(missionPeer)
                .GroupBy(f => f.formation, f => f.number)
                .Where(g => characters.Subcaptains.ContainsKey(g.Key))
                .Select(g => (g.First(), characters.Subcaptains[g.Key].Index))
                .ToArray(),
        });
        GameNetwork.EndModuleEventAsServer();
    }

    private bool HandleSetCaptainTopDownView(NetworkCommunicator networkPeer, SetCaptainTopDownView message)
    {
        MissionPeer? missionPeer = networkPeer.GetComponent<MissionPeer>();
        if (missionPeer == null
            || GetCharacters(missionPeer) is not { } characters
            || characters.IsViewOpen == message.IsOpen
            || !missionPeer.IsControlledAgentActive)
        {
            return true;
        }

        characters.LastActivity = MissionTime.Now;
        if (!message.IsOpen)
        {
            CloseView(missionPeer, characters);
            SendCharacters(missionPeer, characters);
        }
        else if (_roundController.IsRoundInProgress && GetFormations(missionPeer).Any(f => HasOtherSoldiers(f, missionPeer.ControlledAgent)))
        {
            OpenView(missionPeer, characters);
            SendCharacters(missionPeer, characters);
        }

        return true;
    }

    private bool HandlePlayCaptainCharacter(NetworkCommunicator networkPeer, PlayCaptainCharacter message)
    {
        MissionPeer? missionPeer = networkPeer.GetComponent<MissionPeer>();
        Agent? agent = Mission.FindAgentWithIndex(message.AgentIndex);
        if (missionPeer != null
            && GetCharacters(missionPeer) is { IsViewOpen: true } characters
            && missionPeer.IsControlledAgentActive
            && agent != null
            && characters.CanPlay(agent))
        {
            characters.LastActivity = MissionTime.Now;
            Play(missionPeer, characters, agent);
            SendCharacters(missionPeer, characters);
        }

        return true;
    }

    private bool HandleReportCaptainActivity(NetworkCommunicator networkPeer, ReportCaptainActivity message)
    {
        RecordActivity(networkPeer.GetComponent<MissionPeer>());
        return true;
    }

    private void OnOrderIssued(OrderType orderType, MBReadOnlyList<Formation> appliedFormations, OrderController orderController, params object[] delegateParams)
    {
        RecordActivity(orderController.Owner?.MissionPeer);
    }

    private void RecordActivity(MissionPeer? missionPeer)
    {
        if (missionPeer != null && GetCharacters(missionPeer) is { } characters)
        {
            characters.LastActivity = MissionTime.Now;
        }
    }

    private void OnPreTeamChanged(NetworkCommunicator networkPeer, Team currentTeam, Team newTeam)
    {
        RemoveCaptain(networkPeer);
    }

    private void RemoveCaptain(NetworkCommunicator networkPeer)
    {
        MissionPeer? missionPeer = networkPeer.GetComponent<MissionPeer>();
        if (missionPeer != null
            && _captains.Remove(missionPeer, out CaptainCharacters? characters)
            && characters.MainCaptain.IsActive()
            && characters.MainCaptain.IsAIControlled)
        {
            // Without captain, soldiers charge: the main captain goes with them.
            characters.MainCaptain.DisableScriptedMovement();
        }
    }
}

using Crpg.Module.Modes.Captain.Shooting;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.TopDown;

/// <summary>
/// Puts the game of a captain in deployment mode while they see the battle from above, which gives them a free camera and a
/// cursor. The server decides when, because it's the one that moves their character meanwhile.
/// </summary>
internal class CrpgCaptainTopDownClient : MissionNetwork
{
    private CrpgCaptainClient? _captainClient;
    private MultiplayerRoundComponent? _roundComponent;
    private Formation[]? _selectionToRestore;

    public bool IsOpen { get; private set; }

    /// <summary>Whether their character died and they haven't chosen the next one yet.</summary>
    public bool MustChooseCharacter { get; private set; }

    /// <summary>Whether the captain has a character and soldiers, during the round.</summary>
    public bool CanOpen => !IsOpen
        && Subcaptains.Count != 0
        && Agent.Main != null
        && _roundComponent?.CurrentRoundState == MultiplayerRoundState.InProgress;

    /// <summary>Null if they are dead.</summary>
    public Agent? MainCaptain { get; private set; }

    /// <summary>By the position of their formation in the order bar, from 1.</summary>
    public IReadOnlyList<(int formationNumber, Agent agent)> Subcaptains { get; private set; } = Array.Empty<(int formationNumber, Agent agent)>();

    public override void OnBehaviorInitialize()
    {
        base.OnBehaviorInitialize();
        _captainClient = Mission.GetMissionBehavior<CrpgCaptainClient>();
        _roundComponent = Mission.GetMissionBehavior<MultiplayerRoundComponent>();
        MissionPeer.OnTeamChanged += OnTeamChanged;
    }

    public override void OnRemoveBehavior()
    {
        MissionPeer.OnTeamChanged -= OnTeamChanged;
        base.OnRemoveBehavior();
    }

    public override void OnClearScene()
    {
        base.OnClearScene();
        Reset();
    }

    public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
    {
        base.OnAgentRemoved(affectedAgent, affectorAgent, agentState, blow);
        if (IsOpen && affectedAgent == GameNetwork.MyPeer?.ControlledAgent)
        {
            // The game selects all the formations when the captain gets another character.
            _selectionToRestore = Mission.PlayerTeam.PlayerOrderController.SelectedFormations.ToArray();
        }
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        MissionPeer? missionPeer = GameNetwork.MyPeer?.GetComponent<MissionPeer>();
        if (missionPeer != null && Subcaptains.Count != 0)
        {
            CaptainFollowOrder.Cancel(missionPeer, GetFormations(), IsOpen);
        }
    }

    public void Toggle()
    {
        if (!IsOpen && !CanOpen)
        {
            return;
        }

        GameNetwork.BeginModuleEventAsClient();
        GameNetwork.WriteMessage(new SetCaptainTopDownView { IsOpen = !IsOpen });
        GameNetwork.EndModuleEventAsClient();
    }

    public void Play(Agent agent)
    {
        GameNetwork.BeginModuleEventAsClient();
        GameNetwork.WriteMessage(new PlayCaptainCharacter { AgentIndex = agent.Index });
        GameNetwork.EndModuleEventAsClient();
    }

    /// <param name="formationNumber">Position in the order bar, from 1.</param>
    public bool HasArchers(int formationNumber)
    {
        return Mission.PlayerTeam != null
               && _captainClient!.FormationIndexesByNumber.TryGetValue(formationNumber, out int formationIndex)
               && Mission.PlayerTeam.GetFormation((FormationClass)formationIndex).HasUnitsWithCondition(a => a.HasRangedWeapon());
    }

    /// <param name="formationNumber">Position in the order bar, from 1.</param>
    /// <param name="distance">In meters, or <see cref="SetCaptainShootingDistance.AutomaticDistance"/>.</param>
    public void SetShootingDistance(int formationNumber, int distance)
    {
        GameNetwork.BeginModuleEventAsClient();
        GameNetwork.WriteMessage(new SetCaptainShootingDistance { FormationNumber = formationNumber, Distance = distance });
        GameNetwork.EndModuleEventAsClient();
    }

    public void ReportActivity()
    {
        GameNetwork.BeginModuleEventAsClient();
        GameNetwork.WriteMessage(new ReportCaptainActivity());
        GameNetwork.EndModuleEventAsClient();
    }

    protected override void AddRemoveMessageHandlers(GameNetwork.NetworkMessageHandlerRegistererContainer registerer)
    {
        base.AddRemoveMessageHandlers(registerer);
        if (GameNetwork.IsClientOrReplay)
        {
            registerer.Register<UpdateCaptainCharacters>(HandleUpdateCaptainCharacters);
        }
    }

    private void HandleUpdateCaptainCharacters(UpdateCaptainCharacters message)
    {
        // The game crashes when it's put in deployment mode without a team.
        if (Mission.PlayerTeam == null)
        {
            return;
        }

        MustChooseCharacter = message.MustChooseCharacter;
        MainCaptain = Mission.FindAgentWithIndex(message.MainCaptainIndex);
        Subcaptains = message.Subcaptains
            .Select(s => (s.formationNumber, agent: Mission.FindAgentWithIndex(s.agentIndex)))
            .Where(s => s.agent != null)
            .ToArray();

        // The handler of the game for that doesn't do anything.
        Agent? playedAgent = GameNetwork.MyPeer.ControlledAgent;
        if (playedAgent != null && playedAgent.IsActive())
        {
            playedAgent.Controller = message.IsViewOpen ? AgentControllerType.None : AgentControllerType.Player;
            RestoreSelection();
        }

        SetOpen(message.IsViewOpen);
    }

    private IEnumerable<Formation> GetFormations()
    {
        return _captainClient!.FormationIndexesByNumber.Values.Select(i => Mission.PlayerTeam.GetFormation((FormationClass)i));
    }

    private void RestoreSelection()
    {
        if (_selectionToRestore == null)
        {
            return;
        }

        OrderController orderController = Mission.PlayerTeam.PlayerOrderController;
        orderController.ClearSelectedFormations();
        foreach (Formation formation in _selectionToRestore.Where(f => orderController.IsFormationSelectable(f)))
        {
            orderController.SelectFormation(formation);
        }

        _selectionToRestore = null;
    }

    private void SetOpen(bool isOpen)
    {
        if (IsOpen != isOpen)
        {
            IsOpen = isOpen;
            Mission.SetMissionMode(isOpen ? MissionMode.Deployment : MissionMode.Battle, false);
        }
    }

    private void OnTeamChanged(NetworkCommunicator networkPeer, Team previousTeam, Team newTeam)
    {
        if (networkPeer.IsMine)
        {
            Reset();
        }
    }

    private void Reset()
    {
        MustChooseCharacter = false;
        MainCaptain = null;
        Subcaptains = Array.Empty<(int formationNumber, Agent agent)>();
        _selectionToRestore = null;
        SetOpen(false);
    }
}

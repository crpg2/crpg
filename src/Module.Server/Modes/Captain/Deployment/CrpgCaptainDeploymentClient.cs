using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain.Deployment;

/// <summary>
/// Puts the game of a captain in deployment mode, which gives them a free camera and a cursor, and hides the enemy until the
/// round starts. The other players only get the timer.
/// </summary>
internal class CrpgCaptainDeploymentClient : CrpgCaptainDeployment
{
    private readonly HashSet<Agent> _hiddenAgents = new();
    private readonly List<Agent> _agentsToHide = new();
    private CaptainDeploymentZone? _zone;
    private bool _areFormationsPlaced;
    private MultiplayerRoundComponent? _roundComponent;

    public int ReadyCount { get; private set; }
    public int RequiredReadyCount { get; private set; }
    public bool IsReady { get; private set; }
    public float RemainingTime => _roundComponent?.RemainingRoundTime ?? 0f;

    /// <summary>The zone of the player's team while they place their formations.</summary>
    public CaptainDeploymentZone? Zone => IsActive ? _zone : null;

    public override CaptainDeploymentZone? GetZone(Team team) => team == Mission.PlayerTeam ? Zone : null;

    public override void OnBehaviorInitialize()
    {
        base.OnBehaviorInitialize();
        _roundComponent = Mission.GetMissionBehavior<MultiplayerRoundComponent>();
        if (_roundComponent != null)
        {
            _roundComponent.OnPreparationEnded += End;
        }

        MissionPeer.OnTeamChanged += OnTeamChanged;
    }

    public override void OnRemoveBehavior()
    {
        if (_roundComponent != null)
        {
            _roundComponent.OnPreparationEnded -= End;
        }

        MissionPeer.OnTeamChanged -= OnTeamChanged;
        base.OnRemoveBehavior();
    }

    public override void OnClearScene()
    {
        base.OnClearScene();
        _hiddenAgents.Clear();
        _agentsToHide.Clear();
        End();
    }

    public override void OnAgentBuild(Agent agent, Banner banner)
    {
        base.OnAgentBuild(agent, banner);
        if (IsActive)
        {
            _agentsToHide.Add(agent);
        }
    }

    public override void OnAgentDeleted(Agent affectedAgent)
    {
        base.OnAgentDeleted(affectedAgent);
        _hiddenAgents.Remove(affectedAgent);
        _agentsToHide.Remove(affectedAgent);
    }

    public override void OnMissionTick(float dt)
    {
        base.OnMissionTick(dt);
        if (!IsActive || _agentsToHide.Count == 0)
        {
            return;
        }

        foreach (Agent agent in _agentsToHide.Where(a => a.IsActive() && a.IsHuman && a.Team != null && a.Team.IsEnemyOf(Mission.PlayerTeam)))
        {
            SetVisible(agent, false);
            _hiddenAgents.Add(agent);
        }

        _agentsToHide.Clear();
    }

    public void SetReady(bool isReady)
    {
        if (!IsActive || IsReady == isReady)
        {
            return;
        }

        IsReady = isReady;
        GameNetwork.BeginModuleEventAsClient();
        GameNetwork.WriteMessage(new SetCaptainReady { IsReady = isReady });
        GameNetwork.EndModuleEventAsClient();
    }

    protected override void AddRemoveMessageHandlers(GameNetwork.NetworkMessageHandlerRegistererContainer registerer)
    {
        base.AddRemoveMessageHandlers(registerer);
        if (GameNetwork.IsClientOrReplay)
        {
            registerer.Register<StartCaptainDeployment>(HandleStartCaptainDeployment);
            registerer.Register<UpdateCaptainFormationLayouts>(HandleUpdateCaptainFormationLayouts);
            registerer.Register<UpdateCaptainDeploymentTimer>(HandleUpdateCaptainDeploymentTimer);
            registerer.Register<UpdateCaptainsReady>(HandleUpdateCaptainsReady);
        }
    }

    private static void SetVisible(Agent agent, bool isVisible)
    {
        foreach (Agent? visibleAgent in new[] { agent, agent.MountAgent })
        {
            visibleAgent?.SetRenderCheckEnabled(isVisible);
            visibleAgent?.AgentVisuals?.SetVisible(isVisible);
        }
    }

    private void HandleStartCaptainDeployment(StartCaptainDeployment message)
    {
        // The game crashes when it's put in deployment mode without a team.
        if (Mission.PlayerTeam == null)
        {
            return;
        }

        _zone = message.Zone;
        _areFormationsPlaced = false;
        IsReady = false;
        IsActive = true;
        _agentsToHide.AddRange(Mission.Agents);
        Mission.SetMissionMode(MissionMode.Deployment, false);
    }

    private void HandleUpdateCaptainFormationLayouts(UpdateCaptainFormationLayouts message)
    {
        if (!IsActive)
        {
            return;
        }

        foreach (var (formationIndex, layout) in message.Layouts)
        {
            Formation formation = Mission.PlayerTeam.GetFormation((FormationClass)formationIndex);
            if (_areFormationsPlaced)
            {
                // The orders of the captain are already applied on this side.
                layout.Correct(formation);
            }
            else
            {
                layout.ApplyTo(formation);
            }
        }

        _areFormationsPlaced = true;
    }

    private void HandleUpdateCaptainDeploymentTimer(UpdateCaptainDeploymentTimer message)
    {
        Mission.GetMissionBehavior<MultiplayerTimerComponent>().StartTimerAsClient(message.StartTime, message.Duration);
    }

    private void HandleUpdateCaptainsReady(UpdateCaptainsReady message)
    {
        ReadyCount = message.ReadyCount;
        RequiredReadyCount = message.RequiredCount;
    }

    private void OnTeamChanged(NetworkCommunicator networkPeer, Team previousTeam, Team newTeam)
    {
        if (networkPeer.IsMine)
        {
            End();
        }
    }

    private void End()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        foreach (Agent agent in _hiddenAgents.Where(a => a.IsActive()))
        {
            SetVisible(agent, true);
        }

        _hiddenAgents.Clear();
        _agentsToHide.Clear();
        Mission.SetMissionMode(MissionMode.Battle, false);
    }
}

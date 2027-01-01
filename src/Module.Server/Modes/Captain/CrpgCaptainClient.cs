using System.Reflection;
using Crpg.Module.Common;
using Crpg.Module.Helpers;
using Crpg.Module.Modes.Battle;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain;

/// <summary>
/// Runs on both sides, like <see cref="CrpgBattleClient"/>, so that the client and the server agree on the formations
/// and on how they are sent over the network.
/// </summary>
internal class CrpgCaptainClient : CrpgBattleClient
{
    private const int NativeFormationsCount = (int)FormationClass.NumberOfAllFormations;

    /// <summary>
    /// The first 8 formations are the native ones, 8 and 9 are reserved for the general and their bodyguards, and 10
    /// means "no formation" in the game code. That leaves 508 formations per team, in 9 bits over the network: more than
    /// the bots of a team.
    /// </summary>
    private const int MaxFormationIndex = 510;

    private static readonly MethodInfo WidthChangedHandler = GetOrderControllerHandler("Formation_OnWidthChanged");
    private static readonly MethodInfo UnitSpacingChangedHandler = GetOrderControllerHandler("Formation_OnUnitSpacingChanged");

    private readonly CrpgConstants _constants;
    private readonly Dictionary<int, int> _formationIndexesByNumber = new();
    private readonly Dictionary<(VirtualPlayer captain, int formationNumber), TextObject> _botNames = new();
    private CompressionInfo.Integer _nativeFormationCompressionInfo;
    private CompressionInfo.Integer _nativeBotsCountCompressionInfo;

    public CrpgCaptainClient(CrpgConstants constants)
        : base(MultiplayerGameType.Captain)
    {
        _constants = constants;
    }

    public override float FlagManipulationTime => _constants.CaptainFlagSpawnTime;

    /// <summary>Distances, in meters, a captain can choose for the archers of a formation to shoot from.</summary>
    public IReadOnlyList<int> ShootingDistances => _constants.CaptainShootingDistances;

    /// <summary>
    /// On the client, index in the team of the formations of the player, by their position in the order bar, from 1.
    /// </summary>
    public IReadOnlyDictionary<int, int> FormationIndexesByNumber => _formationIndexesByNumber;

    /// <summary>On the client, what keeps the player in spectator, see <see cref="UpdateCaptainUnarmedFormations"/>.</summary>
    public IList<int> UnarmedFormationNumbers { get; private set; } = Array.Empty<int>();

    public override void OnBehaviorInitialize()
    {
        base.OnBehaviorInitialize();
        _nativeFormationCompressionInfo = CompressionMission.FormationClassCompressionInfo;
        _nativeBotsCountCompressionInfo = CompressionMission.AgentOffsetCompressionInfo;
        CompressionMission.FormationClassCompressionInfo = new CompressionInfo.Integer(-1, MaxFormationIndex, true);
        CompressionMission.AgentOffsetCompressionInfo = new CompressionInfo.Integer(0, 16);

        // The game only shows the order menu if this option is set. The number itself is not used, see
        // crpg_controlled_bots_count.
        if (MultiplayerOptions.OptionType.NumberOfBotsPerFormation.GetIntValue() == 0)
        {
            MultiplayerOptions.OptionType.NumberOfBotsPerFormation.SetValue(1);
        }
    }

    public override void OnRemoveBehavior()
    {
        CompressionMission.FormationClassCompressionInfo = _nativeFormationCompressionInfo;
        CompressionMission.AgentOffsetCompressionInfo = _nativeBotsCountCompressionInfo;
        base.OnRemoveBehavior();
    }

    public override void OnAddTeam(Team team)
    {
        base.OnAddTeam(team);
        if (team.Side == BattleSideEnum.None)
        {
            return;
        }

        // Team.GetFormation uses the formation index as a position in this list, so there can't be any gap.
        for (int i = team.FormationsIncludingSpecialAndEmpty.Count; i <= MaxFormationIndex; i += 1)
        {
            Formation formation = new(team, i);
            team.FormationsIncludingSpecialAndEmpty.Add(formation);
            if (i > NativeFormationsCount)
            {
                team.FormationsIncludingEmpty.Add(formation);
            }

            // The order controllers of the team were created with its native formations only. They have to know when
            // the width or the spacing of a formation changes, to forget the ones it had before an order squeezed it.
            foreach (OrderController controller in new[] { team.MasterOrderController, team.PlayerOrderController })
            {
                formation.OnWidthChanged += (Action<Formation>)Delegate.CreateDelegate(typeof(Action<Formation>), controller, WidthChangedHandler);
                formation.OnUnitSpacingChanged += (Action<Formation>)Delegate.CreateDelegate(typeof(Action<Formation>), controller, UnitSpacingChangedHandler);
            }
        }
    }

    protected override void AddRemoveMessageHandlers(GameNetwork.NetworkMessageHandlerRegistererContainer registerer)
    {
        base.AddRemoveMessageHandlers(registerer);
        if (GameNetwork.IsClientOrReplay)
        {
            registerer.Register<SetAgentOwningMissionPeer>(HandleSetAgentOwningMissionPeer);
            registerer.Register<UpdateCaptainBotNames>(HandleUpdateCaptainBotNames);
            registerer.Register<UpdateCaptainFormations>(HandleUpdateCaptainFormations);
            registerer.Register<UpdateCaptainUnarmedFormations>(HandleUpdateCaptainUnarmedFormations);
        }
    }

    private static MethodInfo GetOrderControllerHandler(string name)
    {
        return typeof(OrderController).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
    }

    private void HandleUpdateCaptainFormations(UpdateCaptainFormations message)
    {
        _formationIndexesByNumber.Clear();
        foreach (var (number, formationIndex) in message.Formations)
        {
            _formationIndexesByNumber[number] = formationIndex;
        }

        // When a captain takes over a bot of another formation, the game puts the bot in this one.
        MissionPeer? missionPeer = GameNetwork.MyPeer?.GetComponent<MissionPeer>();
        if (missionPeer?.Team != null && missionPeer.Team.Side != BattleSideEnum.None)
        {
            missionPeer.ControlledFormation = missionPeer.Team.GetFormation((FormationClass)message.ControlledFormationIndex);
        }
    }

    private void HandleUpdateCaptainUnarmedFormations(UpdateCaptainUnarmedFormations message)
    {
        UnarmedFormationNumbers = message.FormationNumbers;
    }

    private void HandleUpdateCaptainBotNames(UpdateCaptainBotNames message)
    {
        MissionPeer? missionPeer = message.Captain?.GetComponent<MissionPeer>();
        if (missionPeer == null)
        {
            return;
        }

        // Players can hide the names of strangers in the options of the game, so what strangers write is hidden too.
        bool isCaptainNameHidden = missionPeer.DisplayedName != missionPeer.Name;
        foreach (var (formationNumber, name, troopType) in message.Names)
        {
            _botNames[(message.Captain!.VirtualPlayer, formationNumber)] = name.Length == 0 || isCaptainNameHidden
                ? CaptainBots.GetTroopName(troopType)
                : new TextObject("{=!}" + name);
        }
    }

    /// <summary>
    /// Bots use the skills of their owner, so their stats have to be computed again once the owner is known. Their name depends
    /// on the owner too.
    /// </summary>
    private void HandleSetAgentOwningMissionPeer(SetAgentOwningMissionPeer message)
    {
        Agent? agent = message.Peer == null ? null : Mission.FindAgentWithIndex(message.AgentIndex);
        if (agent == null)
        {
            return;
        }

        agent.UpdateAgentProperties();
        TextObject? name = GetBotName(agent, message.Peer!);
        if (name != null)
        {
            ReflectionHelper.SetField(agent, "_name", name);
        }
    }

    private TextObject? GetBotName(Agent agent, VirtualPlayer captain)
    {
        int? formationNumber = CaptainBots.GetFormationNumber(agent.Character);
        if (formationNumber == null)
        {
            // The captain's own character, that the AI moves while they play a subcaptain.
            MissionPeer? missionPeer = captain.GetComponent<MissionPeer>();
            return missionPeer == null
                ? null
                : new TextObject("{=!}" + missionPeer.DisplayedName.Replace("{", string.Empty).Replace("}", string.Empty));
        }

        return _botNames.TryGetValue((captain, formationNumber.Value), out TextObject? name) ? name : null;
    }
}

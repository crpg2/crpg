using System.Reflection;
using Crpg.Module.Modes.Battle;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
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
    /// means "no formation" in the game code. That leaves 124 formations per team, in 7 bits over the network.
    /// </summary>
    private const int MaxFormationIndex = 126;

    private static readonly MethodInfo WidthChangedHandler = GetOrderControllerHandler("Formation_OnWidthChanged");
    private static readonly MethodInfo UnitSpacingChangedHandler = GetOrderControllerHandler("Formation_OnUnitSpacingChanged");

    private CompressionInfo.Integer _nativeFormationCompressionInfo;
    private CompressionInfo.Integer _nativeBotsCountCompressionInfo;

    public CrpgCaptainClient()
        : base(MultiplayerGameType.Captain)
    {
    }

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
        }
    }

    private static MethodInfo GetOrderControllerHandler(string name)
    {
        return typeof(OrderController).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
    }

    /// <summary>Bots use the skills of their owner, so their stats have to be computed again once the owner is known.</summary>
    private void HandleSetAgentOwningMissionPeer(SetAgentOwningMissionPeer message)
    {
        if (message.Peer != null)
        {
            Mission.FindAgentWithIndex(message.AgentIndex)?.UpdateAgentProperties();
        }
    }
}

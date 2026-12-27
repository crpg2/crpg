using Crpg.Module.Api.Models.Characters;
using Crpg.Module.Common;
using Crpg.Module.Modes.Battle;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace Crpg.Module.Modes.Captain;

/// <summary>Battle spawning where each player spawns with bots that copy their equipment and skills.</summary>
internal class CrpgCaptainSpawningBehavior : CrpgBattleSpawningBehavior
{
    private const string BotClassDivisionId = "crpg_captain_bot_division_1";

#if DEBUG
    private const int BotsPerSkippedFormation = 3;

    /// <summary>
    /// When the server is launched with <c>/crpg_captain_first_formation 11</c>, the formations below this index are not
    /// given to captains and get a few bots instead. A single player then sees what the ninth captain of a team sees: a
    /// formation added to the 8 native ones, next to the formations of other captains.
    /// </summary>
    private static readonly int FirstFormationIndex = int.Parse(
        Environment.GetCommandLineArgs().SkipWhile(a => a != "/crpg_captain_first_formation").Skip(1).FirstOrDefault() ?? "0");
#else
    private const int FirstFormationIndex = 0;
#endif

    /// <summary>
    /// Armies decided at the start of the round. The character is kept with the bots count because that count was
    /// computed from its equipment.
    /// </summary>
    private readonly Dictionary<MissionPeer, (CrpgCharacter character, int botsCount)> _armies = new();
    private readonly Dictionary<Team, int> _botsCountOfTeamsWithoutCaptain = new();
    private readonly CrpgConstants _constants;
    private readonly CaptainBotStrength _botStrength;

    public CrpgCaptainSpawningBehavior(CrpgConstants constants, MultiplayerRoundController roundController)
        : base(constants, roundController)
    {
        _constants = constants;
        _botStrength = new CaptainBotStrength(constants);
    }

    public override void RequestStartSpawnSession()
    {
        base.RequestStartSpawnSession();
        AllocateBots();
    }

    protected override void SpawnRoundBots()
    {
        foreach (var teamBotsCount in _botsCountOfTeamsWithoutCaptain)
        {
            Team team = teamBotsCount.Key;
            Formation formation = team.GetFormation(FormationClass.Infantry);
            for (int i = 0; i < teamBotsCount.Value; i += 1)
            {
                SpawnTroop(CreateClassTroop(GetRandomBotClassDivisionId()), team, formation: formation);
            }

            formation.SetMovementOrder(MovementOrder.MovementOrderCharge);
        }

#if DEBUG
        foreach (Team team in _armies.Keys.Select(p => p.Team).Distinct())
        {
            foreach (Formation formation in team.FormationsIncludingEmpty.Where(f => f.Index < FirstFormationIndex))
            {
                for (int i = 0; i < BotsPerSkippedFormation; i += 1)
                {
                    SpawnTroop(CreateClassTroop(GetRandomBotClassDivisionId()), team, formation: formation);
                }

                formation.SetMovementOrder(MovementOrder.MovementOrderStop);
            }
        }
#endif
    }

    protected override Formation? GetPlayerFormation(MissionPeer missionPeer)
    {
        if (!_armies.TryGetValue(missionPeer, out var army) || army.botsCount == 0)
        {
            return null;
        }

        Formation? formation = missionPeer.Team.FormationsIncludingEmpty
            .FirstOrDefault(f => f.PlayerOwner == null && f.CountOfUnits == 0 && f.Index >= FirstFormationIndex);
        if (formation == null)
        {
            Debug.Print($"No formation left for captain {missionPeer.Name}");
            return null;
        }

        missionPeer.ControlledFormation = formation;
        formation.BannerCode = missionPeer.Peer.BannerCode;
        Debug.Print($"Captain {missionPeer.Name} leads formation {formation.Index}");
        return formation;
    }

    protected override void OnPeerSpawned(Agent agent)
    {
        base.OnPeerSpawned(agent);

        MissionPeer missionPeer = agent.MissionPeer;
        Formation? formation = missionPeer.ControlledFormation;
        if (formation == null || !_armies.TryGetValue(missionPeer, out var army))
        {
            return;
        }

        agent.Team.AssignPlayerAsSergeantOfFormation(missionPeer, formation.FormationIndex);
        for (int i = 0; i < army.botsCount; i += 1)
        {
            Agent bot = SpawnTroop(CreateCaptainTroop(army.character), agent.Team, formation: formation, owner: missionPeer);
            bot.AddComponent(new CrpgAgentComponent(bot));
        }

        formation.OnFormationDispersed();
        formation.SetMovementOrder(MovementOrder.MovementOrderFollow(agent));

        GameNetwork.BeginBroadcastModuleEvent();
        GameNetwork.WriteMessage(new BotsControlledChange(missionPeer.GetNetworkPeer(), missionPeer.BotsUnderControlAlive, missionPeer.BotsUnderControlTotal));
        GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
    }

    /// <summary>Unlike in other modes, a ranged weapon is enough to spawn as long as it has ammo.</summary>
    protected override bool DoesEquipmentContainWeapon(Equipment equipment)
    {
        return base.DoesEquipmentContainWeapon(equipment) || DoesEquipmentContainLoadedRangedWeapon(equipment);
    }

    private static bool DoesEquipmentContainLoadedRangedWeapon(Equipment equipment)
    {
        var weapons = Enumerable.Range((int)EquipmentIndex.Weapon0, 4)
            .Select(i => equipment[(EquipmentIndex)i].Item?.PrimaryWeapon)
            .Where(w => w != null)
            .ToArray();
        return weapons.Any(w => w!.IsRangedWeapon && weapons.Any(ammo => ammo!.WeaponClass == w.AmmoClass));
    }

    internal static TroopSpec CreateCaptainTroop(CrpgCharacter character)
    {
        BasicCharacterObject botCharacter = MBObjectManager.Instance
            .GetObject<MultiplayerClassDivisions.MPHeroClass>(BotClassDivisionId)
            .HeroCharacter;
        CrpgBattleAgentOrigin origin = new(botCharacter, CrpgCharacterBuilder.CreateCharacterSkills(character.Characteristics));
        CrpgCharacterBuilder.AssignArmorsToTroopOrigin(origin, character.EquippedItems.ToList());
        return new TroopSpec(botCharacter, CrpgCharacterBuilder.CreateBotCharacterEquipment(character.EquippedItems), origin);
    }

    /// <summary>A team without captains counts as a single one whose bots are as strong as the average class bot.</summary>
    private double[] GetBotStrengths(List<(MissionPeer peer, CrpgCharacter character, double botStrength)> captains)
    {
        return captains.Count == 0
            ? new[] { ComputeAverageClassBotStrength() }
            : captains.Select(c => c.botStrength).ToArray();
    }

    private double ComputeAverageClassBotStrength()
    {
        return MultiplayerClassDivisions.GetMPHeroClasses()
            .Where(c => c.StringId.StartsWith(ClassBotDivisionIdPrefix))
            .Average(c => c.HeroCharacter.BattleEquipments.Average(e => _botStrength.Compute(e)));
    }

    private void AllocateBots()
    {
        _armies.Clear();
        _botsCountOfTeamsWithoutCaptain.Clear();

        var attackers = GetCaptains(Mission.AttackerTeam);
        var defenders = GetCaptains(Mission.DefenderTeam);
        if (attackers.Count == 0 && defenders.Count == 0)
        {
            return;
        }

        (int attackerBots, int defenderBots) = CaptainBotAllocator.SplitBetweenTeams(
            CrpgServerConfiguration.ControlledBotsCount,
            GetBotStrengths(attackers),
            GetBotStrengths(defenders));

        AllocateTeamBots(Mission.AttackerTeam, attackers, attackerBots);
        AllocateTeamBots(Mission.DefenderTeam, defenders, defenderBots);
    }

    private void AllocateTeamBots(
        Team team,
        List<(MissionPeer peer, CrpgCharacter character, double botStrength)> captains,
        int teamBots)
    {
        if (captains.Count == 0)
        {
            _botsCountOfTeamsWithoutCaptain[team] = (int)Math.Round(teamBots * _constants.CaptainBotsMultiplierWithoutCaptain);
            return;
        }

        int[] botsCounts = CaptainBotAllocator.SplitWithinTeam(teamBots, captains.Select(c => c.botStrength).ToArray());
        for (int i = 0; i < captains.Count; i += 1)
        {
            _armies[captains[i].peer] = (captains[i].character, botsCounts[i]);
            Debug.Print($"Captain {captains[i].peer.Name} ({team.Side}): {botsCounts[i]} bots, strength of each {captains[i].botStrength:0.00}");
        }
    }

    /// <summary>Gets the players of the team who are able to spawn this round.</summary>
    private List<(MissionPeer peer, CrpgCharacter character, double botStrength)> GetCaptains(Team team)
    {
        List<(MissionPeer peer, CrpgCharacter character, double botStrength)> captains = new();
        foreach (NetworkCommunicator networkPeer in GameNetwork.NetworkPeers)
        {
            var missionPeer = networkPeer.GetComponent<MissionPeer>();
            var character = networkPeer.GetComponent<CrpgPeer>()?.User?.Character;
            if (!networkPeer.IsSynchronized
                || missionPeer?.Team != team
                || character == null
                || !DoesEquipmentContainWeapon(CrpgCharacterBuilder.CreateCharacterEquipment(character.EquippedItems)))
            {
                continue;
            }

            captains.Add((missionPeer, character, _botStrength.Compute(character)));
        }

        return captains;
    }
}

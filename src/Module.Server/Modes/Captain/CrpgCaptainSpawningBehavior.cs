using Crpg.Module.Api.Models.Captains;
using Crpg.Module.Api.Models.Characters;
using Crpg.Module.Api.Models.Items;
using Crpg.Module.Api.Models.Users;
using Crpg.Module.Common;
using Crpg.Module.Modes.Battle;
using Crpg.Module.Modes.Captain.Ai;
using Crpg.Module.Modes.Captain.Deployment;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace Crpg.Module.Modes.Captain;

/// <summary>
/// Battle spawning where each player spawns with the formations of bots they made on the website, or with a single one that
/// copies their equipment and skills if they have none.
/// </summary>
internal class CrpgCaptainSpawningBehavior : CrpgBattleSpawningBehavior
{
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

    private readonly Dictionary<MissionPeer, CaptainArmy> _armies = new();
    private readonly Dictionary<Team, int> _botsCountOfTeamsWithoutCaptain = new();
    private readonly CrpgConstants _constants;
    private readonly MultiplayerRoundController _roundController;
    private readonly CrpgCaptainDeploymentServer _deployment;
    private readonly CaptainBotStrength _botStrength;

    /// <summary>Plan of the team that a lone captain fights this round. Null if there isn't exactly one captain.</summary>
    private CaptainBattlePlan? _plan;
    private CaptainBattlePlanType? _previousPlan;

    public CrpgCaptainSpawningBehavior(CrpgConstants constants, MultiplayerRoundController roundController, CrpgCaptainDeploymentServer deployment)
        : base(constants, roundController)
    {
        _constants = constants;
        _roundController = roundController;
        _deployment = deployment;
        _botStrength = new CaptainBotStrength(constants);
    }

#if DEBUG
    /// <summary>For the self-test: the plan of the next rounds.</summary>
    public CaptainBattlePlanType? ForcedPlan { get; set; }
#endif

    /// <summary>The mount of a captain says nothing about their bots, and would delay all their formations.</summary>
    protected override bool IsCavalryDelayed => false;

    /// <summary>The character of a captain can go without a weapon if their soldiers have one, see <see cref="GetUnfitFormations"/>.</summary>
    protected override bool IsWeaponRequired => false;

    /// <summary>Formations that the captain has to fix before they can play.</summary>
    public static CaptainUnfitFormations GetUnfitFormations(CrpgUser user, CrpgConstants constants)
    {
        int[] GetNumbers(Func<CrpgCaptainFormation, bool> isUnfit)
        {
            return GetTroops(user).Where(isUnfit).Select(t => user.CaptainFormations.Count == 0 ? 0 : t.Number).ToArray();
        }

        return new CaptainUnfitFormations(
            GetNumbers(t => !CaptainBotStrength.HasUsableWeapon(CrpgCharacterBuilder.CreateCharacterEquipment(t.EquippedItems))),
            GetNumbers(t => !CaptainUnfitFormations.HasSpentPoints(t.Characteristics, constants)));
    }

    /// <summary>Formations led by a player this round, by their position in the order bar. Empty until the player spawns.</summary>
    public IReadOnlyList<(int number, Formation formation)> GetFormations(MissionPeer missionPeer)
    {
        return _armies.TryGetValue(missionPeer, out CaptainArmy? army)
            ? army.Formations.Where(f => f.Formation != null).Select(f => (f.Troop.Number, f.Formation!)).ToArray()
            : Array.Empty<(int number, Formation formation)>();
    }

    /// <summary>
    /// Tells a captain which formations are theirs. Has to be sent before they take over a bot, because the game puts the bot
    /// in the controlled formation, which it doesn't send.
    /// </summary>
    public void SendFormations(MissionPeer missionPeer)
    {
        GameNetwork.BeginModuleEventAsServer(missionPeer.GetNetworkPeer());
        GameNetwork.WriteMessage(new UpdateCaptainFormations
        {
            ControlledFormationIndex = missionPeer.ControlledFormation.Index,
            Formations = GetFormations(missionPeer).Select(f => (f.number, f.formation.Index)).ToArray(),
        });
        GameNetwork.EndModuleEventAsServer();
    }

    /// <summary>Tells a player who joins during the round what the bots of each captain are called.</summary>
    public void SendBotNames(NetworkCommunicator networkPeer)
    {
        foreach (NetworkCommunicator captain in GameNetwork.NetworkPeers)
        {
            MissionPeer? missionPeer = captain.GetComponent<MissionPeer>();
            if (missionPeer == null || !_armies.TryGetValue(missionPeer, out CaptainArmy? army))
            {
                continue;
            }

            GameNetwork.BeginModuleEventAsServer(networkPeer);
            GameNetwork.WriteMessage(CreateBotNamesMessage(army));
            GameNetwork.EndModuleEventAsServer();
        }
    }

    /// <summary>
    /// Lets the agent of a captain give orders to all their formations. The game does it for one formation, that becomes the
    /// controlled one, so it's asked again for each of them and ends with the one the captain is in.
    /// </summary>
    public void TakeCommand(MissionPeer missionPeer)
    {
        Formation controlledFormation = missionPeer.ControlledFormation;
        foreach (Formation formation in GetFormations(missionPeer)
                     .Select(f => f.formation)
                     .Where(f => f != controlledFormation)
                     .Append(controlledFormation))
        {
            missionPeer.Team.AssignPlayerAsSergeantOfFormation(missionPeer, formation.FormationIndex);
        }
    }

    public override void Initialize(SpawnComponent spawnComponent)
    {
        base.Initialize(spawnComponent);
        _roundController.OnRoundStarted += OnRoundStarted;
    }

    public override void Clear()
    {
        base.Clear();
        _roundController.OnRoundStarted -= OnRoundStarted;
    }

    public override void OnTick(float dt)
    {
        if (_deployment.IsActive)
        {
            // Players who join during the deployment can still spawn once the round starts, like in the other modes.
            RestartSpawnTimer();
        }

        base.OnTick(dt);
    }

    /// <summary>Called when the round starts, or before that when there is a deployment.</summary>
    public override void RequestStartSpawnSession()
    {
        if (IsSpawningEnabled)
        {
            return;
        }

        base.RequestStartSpawnSession();
        AllocateBots();
        if (_deployment.IsActive)
        {
            _deployment.SetCaptains(_armies.Keys);
        }
    }

    protected override bool IsRoundInProgress()
    {
        return base.IsRoundInProgress() || _deployment.IsActive;
    }

    protected override bool IsPlayerAllowedToSpawn(NetworkCommunicator networkPeer)
    {
        bool hasArmy = _armies.ContainsKey(networkPeer.GetComponent<MissionPeer>());
        if ((_deployment.IsActive && !hasArmy) // Players without bots have nothing to place.
            || !base.IsPlayerAllowedToSpawn(networkPeer))
        {
            return false;
        }

        // Players who joined after the bots were shared out fight alone this round, so they need a weapon themselves.
        CrpgUser user = networkPeer.GetComponent<CrpgPeer>().User!;
        return GetUnfitFormations(user, _constants).IsEmpty
               && (hasArmy || CaptainBotStrength.HasUsableWeapon(CrpgCharacterBuilder.CreateCharacterEquipment(user.Character.EquippedItems)));
    }

    protected override void SpawnRoundBots()
    {
        foreach (var teamBotsCount in _botsCountOfTeamsWithoutCaptain)
        {
            Team team = teamBotsCount.Key;
            if (_plan != null)
            {
                SpawnArmyWithPlan(team, _plan, teamBotsCount.Value);
                continue;
            }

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
        if (!_armies.TryGetValue(missionPeer, out CaptainArmy? army))
        {
            return null;
        }

        CaptainArmyFormation[] formationsWithBots = army.Formations.Where(f => f.BotsCount > 0).ToArray();
        Formation[] freeFormations = missionPeer.Team.FormationsIncludingEmpty
            .Where(f => f.PlayerOwner == null && f.CountOfUnits == 0 && f.Index >= FirstFormationIndex)
            .Take(formationsWithBots.Length)
            .ToArray();
        if (freeFormations.Length < formationsWithBots.Length)
        {
            Debug.Print($"Only {freeFormations.Length} formations left for the {formationsWithBots.Length} of captain {missionPeer.Name}", color: Debug.DebugColor.Red);
            if (freeFormations.Length == 0)
            {
                return null;
            }
        }

        for (int i = 0; i < formationsWithBots.Length; i += 1)
        {
            formationsWithBots[i].Formation = freeFormations[Math.Min(i, freeFormations.Length - 1)];
        }

        missionPeer.ControlledFormation = formationsWithBots.FirstOrDefault()?.Formation;
        Debug.Print($"Captain {missionPeer.Name} leads formations {string.Join(", ", freeFormations.Select(f => f.Index))}");
        return missionPeer.ControlledFormation;
    }

    protected override void OnPeerSpawned(Agent agent)
    {
        base.OnPeerSpawned(agent);

        MissionPeer missionPeer = agent.MissionPeer;
        if (missionPeer.ControlledFormation == null || !_armies.TryGetValue(missionPeer, out CaptainArmy? army))
        {
            return;
        }

        SendFormations(missionPeer);
        TakeCommand(missionPeer);

        GameNetwork.BeginBroadcastModuleEvent();
        GameNetwork.WriteMessage(CreateBotNamesMessage(army));
        GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);

        foreach (CaptainArmyFormation armyFormation in army.Formations.Where(f => f.Formation != null))
        {
            CrpgCaptainFormation troop = armyFormation.Troop;
            for (int i = 0; i < armyFormation.BotsCount; i += 1)
            {
                Agent bot = SpawnTroop(
                    CreateCaptainTroop(troop.Characteristics, troop.EquippedItems, troop.Number),
                    agent.Team,
                    formation: armyFormation.Formation,
                    owner: missionPeer);
                bot.AddComponent(new CrpgAgentComponent(bot));
            }
        }

        foreach (var (_, formation) in GetFormations(missionPeer))
        {
            formation.OnFormationDispersed();
            formation.SetMovementOrder(MovementOrder.MovementOrderStop);
        }

        _deployment.Deploy(missionPeer, GetFormations(missionPeer));

        GameNetwork.BeginBroadcastModuleEvent();
        GameNetwork.WriteMessage(new BotsControlledChange(missionPeer.GetNetworkPeer(), missionPeer.BotsUnderControlAlive, missionPeer.BotsUnderControlTotal));
        GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
    }

    internal static TroopSpec CreateCaptainTroop(CrpgCharacterCharacteristics characteristics, IList<CrpgEquippedItem> equippedItems,
        int formationNumber = 1)
    {
        BasicCharacterObject botCharacter = MBObjectManager.Instance
            .GetObject<MultiplayerClassDivisions.MPHeroClass>(CaptainBots.GetClassDivisionId(formationNumber))
            .HeroCharacter;
        CrpgBattleAgentOrigin origin = new(botCharacter, CrpgCharacterBuilder.CreateCharacterSkills(characteristics));
        CrpgCharacterBuilder.AssignArmorsToTroopOrigin(origin, equippedItems.ToList());
        return new TroopSpec(botCharacter, CrpgCharacterBuilder.CreateBotCharacterEquipment(equippedItems), origin);
    }

    private static IList<CrpgCaptainFormation> GetTroops(CrpgUser user)
    {
        return user.CaptainFormations.Count != 0
            ? user.CaptainFormations
            : new[]
            {
                new CrpgCaptainFormation
                {
                    Number = 1,
                    Share = 100,
                    PresetName = user.Character.Name,
                    Characteristics = user.Character.Characteristics,
                    EquippedItems = user.Character.EquippedItems,
                },
            };
    }

    private static (double cost, double share)[] GetCosts(CaptainArmy army)
    {
        return army.Formations.Select(f => (f.BotCost, (double)f.Troop.Share)).ToArray();
    }

    private UpdateCaptainBotNames CreateBotNamesMessage(CaptainArmy army)
    {
        return new UpdateCaptainBotNames
        {
            Captain = army.Captain.GetNetworkPeer(),
            Names = army.Formations
                .Select(f => (
                    f.Troop.Number,
                    CaptainBots.GetName(f.Troop.PresetName),
                    _botStrength.GetTroopType(f.Troop.Characteristics, f.Troop.EquippedItems)))
                .ToArray(),
        };
    }

    private void OnRoundStarted()
    {
        if (_deployment.IsActive)
        {
            RequestStartSpawnSession();
        }
    }

    private void SpawnArmyWithPlan(Team team, CaptainBattlePlan plan, int botsCount)
    {
        CaptainTeamAi.Start(team, plan);
        foreach (var (role, classDivisionId) in plan.CreateTroops(botsCount))
        {
            SpawnTroop(CreateClassTroop(classDivisionId), team, formation: team.GetFormation(role));
        }

        Debug.Print($"Team without captain ({team.Side}): {botsCount} bots, plan {plan.Type}");
    }

    /// <summary>A team without captains counts as a single one whose bots are the average bot of its army.</summary>
    private double[] GetAverageCosts(List<CaptainArmy> armies)
    {
        return armies.Count == 0
            ? new[] { ComputeAverageCostWithoutCaptain() }
            : armies.Select(a => CaptainBotAllocator.ComputeAverageCost(GetCosts(a))).ToArray();
    }

    private double ComputeAverageCostWithoutCaptain()
    {
        return _plan?.ComputeStrength(_botStrength) ?? ComputeAverageClassBotStrength();
    }

    private double ComputeAverageClassBotStrength()
    {
        return MultiplayerClassDivisions.GetMPHeroClasses()
            .Where(c => c.StringId.StartsWith(ClassBotDivisionIdPrefix))
            .Average(c => c.HeroCharacter.BattleEquipments.Average(e => _botStrength.Compute(e)));
    }

    private CaptainBattlePlan ChoosePlan()
    {
        CaptainBattlePlan plan = CaptainBattlePlan.Choose(_previousPlan, MBRandom.RandomInt);
#if DEBUG
        plan = ForcedPlan == null ? plan : CaptainBattlePlan.Get(ForcedPlan.Value);
#endif
        _previousPlan = plan.Type;
        return plan;
    }

    private void AllocateBots()
    {
        _armies.Clear();
        _botsCountOfTeamsWithoutCaptain.Clear();
        CaptainTeamAi.Stop(Mission.AttackerTeam);
        CaptainTeamAi.Stop(Mission.DefenderTeam);

        var attackers = CreateArmies(Mission.AttackerTeam);
        var defenders = CreateArmies(Mission.DefenderTeam);
        _plan = attackers.Count + defenders.Count == 1 ? ChoosePlan() : null;
        if (attackers.Count == 0 && defenders.Count == 0)
        {
            return;
        }

        double teamBudget = CaptainBotAllocator.ComputeTeamBudget(
            CrpgServerConfiguration.ControlledBotsCount ?? _constants.CaptainBotsCount,
            GetAverageCosts(attackers),
            GetAverageCosts(defenders));

        AllocateTeamBots(Mission.AttackerTeam, attackers, teamBudget);
        AllocateTeamBots(Mission.DefenderTeam, defenders, teamBudget);
    }

    private void AllocateTeamBots(Team team, List<CaptainArmy> armies, double teamBudget)
    {
        if (armies.Count == 0)
        {
            _botsCountOfTeamsWithoutCaptain[team] = (int)Math.Round(teamBudget / ComputeAverageCostWithoutCaptain());
            return;
        }

        int[][] botsCounts = CaptainBotAllocator.SpendTeamBudget(teamBudget, armies.Select(GetCosts).ToArray());
        for (int i = 0; i < armies.Count; i += 1)
        {
            CaptainArmy army = armies[i];
            _armies[army.Captain] = army;
            for (int j = 0; j < army.Formations.Count; j += 1)
            {
                army.Formations[j].BotsCount = botsCounts[i][j];
            }

            Debug.Print($"Captain {army.Captain.Name} ({team.Side}): "
                        + string.Join(", ", army.Formations.Select(f => $"{f.BotsCount} {f.Troop.PresetName} ({f.BotCost:0.00} each)"))
                        + $", {army.Formations.Sum(f => f.BotsCount * f.BotCost):0.0} spent of {teamBudget / armies.Count:0.0}");
        }
    }

    /// <summary>Creates the army of each player of the team who is able to spawn this round.</summary>
    private List<CaptainArmy> CreateArmies(Team team)
    {
        List<CaptainArmy> armies = new();
        foreach (NetworkCommunicator networkPeer in GameNetwork.NetworkPeers)
        {
            var missionPeer = networkPeer.GetComponent<MissionPeer>();
            var user = networkPeer.GetComponent<CrpgPeer>()?.User;
            if (!networkPeer.IsSynchronized
                || missionPeer?.Team != team
                || user?.Character == null
                || !GetUnfitFormations(user, _constants).IsEmpty)
            {
                continue;
            }

            armies.Add(new CaptainArmy(missionPeer, GetTroops(user)
                .Select(t => new CaptainArmyFormation(t, _botStrength.Compute(t.Characteristics, t.EquippedItems)))
                .ToArray()));
        }

        return armies;
    }
}

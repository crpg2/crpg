using System.Collections;
using System.Diagnostics;
using System.Globalization;
using Crpg.Module.Api.Models.ActivityLogs;
using Crpg.Module.Api.Models.Captains;
using Crpg.Module.Api.Models.Characters;
using Crpg.Module.Api.Models.Items;
using Crpg.Module.Api.Models.Users;
using Crpg.Module.Common;
using Crpg.Module.Common.FriendlyFireReport;
using Crpg.Module.Common.TeamSelect;
using Crpg.Module.Helpers;
using Crpg.Module.Modes.Captain;
using Crpg.Module.Modes.Captain.Ai;
using Crpg.Module.Modes.Captain.Deployment;
using Crpg.Module.Modes.Captain.TopDown;
using Crpg.Module.Modes.Warmup;
using Crpg.Module.Rewards;
using NetworkMessages.FromClient;
using Newtonsoft.Json.Linq;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.DedicatedCustomServer;
using TaleWorlds.MountAndBlade.Diamond;
using TaleWorlds.MountAndBlade.ListedServer;
using TaleWorlds.MountAndBlade.Objects;
using TaleWorlds.PlayerServices;
using Debug = TaleWorlds.Library.Debug;

namespace Crpg.Module.SelfTest;

/// <summary>
/// Plays captain mode with fake players when the server is launched with <c>/crpg_captain_test section port results.txt</c>,
/// writes what works to that file, then quits. Sections: orders, weapons, load, cavalry, solo,
/// formations, deployment, topdown, unarmed, network, shooting1 to shooting11, see <see cref="CaptainShootingTest"/>, dtv followed by a round and 1, or 2 without the limits, see <see cref="DtvShootingTest"/>, and simulation, see <see cref="CaptainSimulation"/>. Doesn't need a token, the cRPG API
/// or any client.
/// </summary>
internal static class CaptainSelfTest
{
    private const string LaunchArgument = "/crpg_captain_test";
    private const int WeaponTestBots = 480;
    private const int LoadTestBots = 800;
    private const int DtvTestPlayers = 6;

    private static readonly (string name, string[] weapons)[] Loadouts =
    {
        ("one handed sword", new[] { "crpg_decorated_broadsword_v1_h0" }),
        ("long bow", new[] { "crpg_noble_long_bow_v2_h0", "crpg_arrows_v3_h0" }),
        ("sword and shield", new[] { "crpg_decorated_broadsword_v1_h0", "crpg_adarga_v4_h0" }),
        ("short bow", new[] { "crpg_noble_short_bow_v2_h0", "crpg_arrows_v3_h0" }),
        ("dagger", new[] { "crpg_pugio_v3_h0" }),
        ("yumi", new[] { "crpg_yumi_v1_h0", "crpg_arrows_v3_h0" }),
        ("mace", new[] { "crpg_warhammer_v3_h0" }),
        ("light crossbow", new[] { "crpg_crossbow_k_v4_h0", "crpg_bolt_g_v4_h0" }),
        ("one handed axe", new[] { "crpg_shepherd_axe_v4_h0" }),
        ("heavy crossbow", new[] { "crpg_crossbow_j_v4_h0", "crpg_bolt_g_v4_h0" }),
        ("two handed sword", new[] { "crpg_claymore_v1_h0" }),
        ("handgonne", new[] { "crpg_handgonne_h0", "crpg_cla_musket_ammo_h0" }),
        ("two handed axe", new[] { "crpg_greataxe_v3_h0" }),
        ("wheellock", new[] { "crpg_wheellock_v2_h0", "crpg_cla_musket_ammo_h0" }),
        ("two handed mace", new[] { "crpg_mallet_v2_h0" }),
        ("throwing stone", new[] { "crpg_throwing_stone_v4_h0" }),
        ("polearm", new[] { "crpg_french_voulge_v3_h0" }),
        ("throwing knife", new[] { "crpg_highland_throwing_dagger_v5_h0" }),
        ("pike", new[] { "crpg_pike_v2_h0", "crpg_decorated_broadsword_v1_h0" }),
        ("throwing axe", new[] { "crpg_francesca_v4_h0" }),
        ("spear", new[] { "crpg_fine_steel_leaf_spear_v2_h0" }),
        ("javelin", new[] { "crpg_jereed_v4_h0" }),
        ("katana", new[] { "crpg_black_katana_v4_h0" }),
        ("half sword", new[] { "crpg_zweihander_v2_h0" }),
    };

    private static readonly string[] Arguments = ParseLaunchArguments();
    private static readonly string Section = Arguments.FirstOrDefault()?.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9') ?? string.Empty;
    private static readonly string Scene = Environment.GetEnvironmentVariable("CRPG_TEST_SCENE") ?? Section switch
    {
        "orders" or "deployment" or "topdown" or "network" => "crpg_captain_howlingmeadow",
        "solo" => "crpg_captain_chauxforest",
        "dtv" => "crpg_dtv_nirvana",
        "simulation" => int.Parse(Arguments[1]) % 2 == 0 ? "mp_battle_map_001" : "mp_battle_map_003",
        _ => "mp_battle_map_001",
    };
    private static readonly string GameType = Section == "dtv" ? "cRPGDTV" : "cRPGCaptain";
    private static readonly string? ResultsPath = Arguments.Length == 3 ? Arguments[2] : null;
    private static readonly List<NetworkCommunicator> Captains = new();
    private static readonly CombatRecorder Combat = new();
    private static MultiplayerWarmupComponent _warmupComponent = null!;
    private static IEnumerator<bool>? _test;
    private static bool _finished;
    private static float _tickSum;
    private static float _tickMax;
    private static int _tickCount;
    private static DateTime _lastHeartbeat;

    public static void Tick(float dt)
    {
        if (ResultsPath == null || _finished)
        {
            return;
        }

        _tickSum += dt;
        _tickMax = Math.Max(_tickMax, dt);
        _tickCount += 1;

        // Lets the script that launched the server know that it's not frozen.
        if (File.Exists(ResultsPath) && DateTime.UtcNow - _lastHeartbeat > TimeSpan.FromSeconds(3))
        {
            _lastHeartbeat = DateTime.UtcNow;
            File.SetLastWriteTimeUtc(ResultsPath, _lastHeartbeat);
        }

        FakeNetwork.Tick();

        // The server shuts itself down when it can't log in to the TaleWorlds services.
        ReflectionHelper.SetField(TaleWorlds.MountAndBlade.Module.CurrentModule, "_isShuttingDown", true);
        try
        {
            _test ??= Run().GetEnumerator();
            if (_test.MoveNext())
            {
                return;
            }
        }
        catch (Exception e)
        {
            Report(false, "no exception", e.ToString());
        }

        // The engine crashes when it's asked to quit in the middle of a fight.
        if (Mission.Current != null)
        {
            if (!Mission.Current.MissionEnded)
            {
                Mission.Current.EndMission();
            }

            _test = Enumerable.Repeat(true, 1).GetEnumerator();
            return;
        }

        Write("DONE");
        _finished = true;
        Utilities.QuitGame();
    }

    private static IEnumerable<bool> Run()
    {
        File.WriteAllText(ResultsPath!, string.Empty);
        if (Section != "network")
        {
            FakeNetwork.Install();
        }

        foreach (bool wait in WaitUntil("server ready", 120, () => GameStateManager.Current?.ActiveState is InitialListedGameServerState))
        {
            yield return wait;
        }

        TestCommands();

        var server = DedicatedCustomServerSubModule.Instance.DedicatedCustomGameServer;
        ReflectionHelper.SetProperty(server, "Port", int.Parse(Arguments[1]));
        var lobbyState = GameStateManager.Current.CreateState<LobbyGameStateDedicatedCustomServer>();
        lobbyState.SetStartingParameters(server);
        GameStateManager.Current.PushState(lobbyState);
        yield return true;

        foreach (string command in new[]
                 {
                     $"GameType {GameType}", $"Map {Scene}", "CultureTeam1 vlandia", "CultureTeam2 battania",
                     "MaxNumberOfPlayers 120", "MinNumberOfPlayersForMatchStart 1", "WarmupTimeLimitInSeconds 3600",
                     "RoundPreparationTimeLimit 2", "RoundTimeLimit 600", "RoundTotal 20", "MapTimeLimit 60",
                     "AutoTeamBalanceThreshold 30", "NumberOfBotsTeam1 0", "NumberOfBotsTeam2 0", "NumberOfBotsPerFormation 0",
                     $"crpg_controlled_bots_count {WeaponTestBots}", "crpg_apply_harmony_patches",
                 })
        {
            GameNetwork.HandleConsoleCommand(command);
        }

        int[] maxPackets = Array.Empty<int>();
        if (Section == "network")
        {
            maxPackets = Environment.GetEnvironmentVariable("CRPG_TEST_MAX_PACKETS")!.Split(',').Select(int.Parse).ToArray();
            GameNetwork.HandleConsoleCommand("crpg_captain_deployment_duration 0");
            GameNetwork.HandleConsoleCommand($"crpg_captain_max_packets_per_frame {maxPackets[0]}");
        }

        TaleWorlds.MountAndBlade.Module.CurrentModule.StartMultiplayerGame(GameType, Scene);
        foreach (bool wait in WaitUntil("mission started", 180, () => Mission.Current?.CurrentState == Mission.State.Continuing))
        {
            yield return wait;
        }

        Mission mission = Mission.Current;
        mission.RemoveMissionBehavior(mission.GetMissionBehavior<KickInactiveBehavior>());
        mission.AddMissionBehavior(Combat);
        Report(MultiplayerOptions.OptionType.NumberOfBotsPerFormation.GetIntValue() > 0 || Section == "dtv", "order menu option forced on");
        foreach (bool wait in Wait(2))
        {
            yield return wait;
        }

        if (Section == "simulation")
        {
            // Without any player, the time is stopped.
            SetTeam(AddPlayer(0), mission.SpectatorTeam);
            foreach (bool wait in new CaptainSimulation(mission, Write, ResultsPath + ".order").Run())
            {
                yield return wait;
            }

            yield break;
        }

        if (Section == "network")
        {
            foreach (bool wait in TestNetwork(mission, maxPackets))
            {
                yield return wait;
            }

            yield break;
        }

        for (int i = 0; i < (Section == "dtv" ? DtvTestPlayers : Loadouts.Length); i += 1)
        {
            Captains.Add(AddPlayer(i));
        }

        foreach (bool wait in WaitUntil("fake players loaded", 20, () => Captains.All(c => c.GetComponent<CrpgPeer>()?.User != null)))
        {
            yield return wait;
        }

        for (int i = 0; i < Captains.Count; i += 1)
        {
            Equip(Captains[i], Loadouts[i].weapons);
            SetTeam(Captains[i], i % 4 < 2 && Section != "dtv" ? mission.AttackerTeam : mission.DefenderTeam);
        }

        if (Section == "unarmed")
        {
            foreach (bool wait in TestUnarmedInWarmup(mission))
            {
                yield return wait;
            }
        }

        _warmupComponent = mission.GetMissionBehavior<CrpgWarmupComponent>(); // It leaves the mission when it ends.
        ReflectionHelper.InvokeMethod(_warmupComponent, "EndWarmup", Array.Empty<object>());
        if (Section == "dtv")
        {
            int number = int.Parse(Arguments[0].Substring(Section.Length));
            foreach (bool wait in new DtvShootingTest(mission, Report, Write).Run(number / 10, number % 10 == 1))
            {
                yield return wait;
            }

            yield break;
        }

        foreach (bool wait in TestArmies(mission))
        {
            yield return wait;
        }

        if (Section != "deployment")
        {
            foreach (bool wait in EndDeployment(mission))
            {
                yield return wait;
            }
        }

        IEnumerable<bool> section = Section switch
        {
            "orders" => TestOrders(mission).Concat(TestDeathAndDisconnect(mission)),
            "weapons" => TestWeapons(mission),
            "load" => TestLoad(mission, mounted: false),
            "cavalry" => TestLoad(mission, mounted: true),
            "solo" => TestTeamWithoutCaptain(mission),
            "formations" => TestFormations(mission),
            "deployment" => TestDeployment(mission),
            "topdown" => TestTopDown(mission),
            "unarmed" => TestUnarmed(mission),
            "shooting" => new CaptainShootingTest(mission, Loadouts.Select((l, i) => (l.name, Captains[i])), Report, Write)
                .Run(int.Parse(Arguments[0].Substring(Section.Length))),
            _ => throw new ArgumentException($"Unknown section {Section}"),
        };
        foreach (bool wait in section)
        {
            yield return wait;
        }
    }

    private static void TestCommands()
    {
        GameNetwork.HandleConsoleCommand("crpg_controlled_bots_count 123");
        Report(CrpgServerConfiguration.ControlledBotsCount == 123, "command sets the bots count");
        foreach (string invalidValue in new[] { "abc", "-5" })
        {
            GameNetwork.HandleConsoleCommand($"crpg_controlled_bots_count {invalidValue}");
        }

        Report(CrpgServerConfiguration.ControlledBotsCount == 123, "command rejects bad values");

        foreach (string value in new[] { "123", "abc", "-5" })
        {
            GameNetwork.HandleConsoleCommand($"crpg_captain_deployment_duration {value}");
        }

        Report(CrpgServerConfiguration.CaptainDeploymentDuration == 123, "command sets the deployment duration and rejects bad values");
        GameNetwork.HandleConsoleCommand("crpg_captain_deployment_duration 150");
    }

    private static IEnumerable<bool> TestArmies(Mission mission)
    {
        foreach (bool wait in WaitUntil("captains spawned", 60, () => Captains.All(c => c.ControlledAgent != null)))
        {
            yield return wait;
        }

        var peers = Captains.Select(c => c.GetComponent<MissionPeer>()).ToArray();
        int bots = mission.Agents.Count(a => a.IsHuman && a.IsAIControlled);
        // Each team keeps what isn't enough for one more bot, and may have replaced a few expensive bots by more cheap ones.
        Report(Math.Abs(bots - WeaponTestBots) <= 5, "all bots spawned", $"{bots}/{WeaponTestBots}");
        Report(peers.All(p => p.ControlledFormation != null), "every captain has a formation");
        Report(peers.GroupBy(p => p.Team).All(t => t.Select(p => p.ControlledFormation.Index).Distinct().Count() == t.Count()),
            "no shared formation", string.Join(" ", peers.Select(p => p.ControlledFormation.Index)));
        Report(peers.Any(p => p.ControlledFormation.Index > 10), "formations above 10 are used");
        Report(peers.All(p => GetBots(p).Count == p.BotsUnderControlTotal && GetBots(p).All(b => b.Formation == p.ControlledFormation)),
            "bots are in their captain's formation");
        for (int i = 0; i < peers.Length; i += 1)
        {
            var captainWeapons = GetWeaponClasses(peers[i].ControlledAgent);
            bool sameWeapons = GetBots(peers[i]).All(b => GetWeaponClasses(b).OrderBy(c => c).SequenceEqual(captainWeapons.OrderBy(c => c)));
            Report(sameWeapons && captainWeapons.Count == Loadouts[i].weapons.Length, $"bots carry their weapons: {Loadouts[i].name}",
                $"{GetBots(peers[i]).Count} bots with {string.Join("+", captainWeapons)}");
        }
    }

    private static IEnumerable<bool> TestOrders(Mission mission)
    {
        foreach (MissionPeer peer in new[] { false, true }
                     .Select(above => Captains.Select(c => c.GetComponent<MissionPeer>())
                         .First(p => p.ControlledFormation.Index > 10 == above && p.ControlledAgent != null)))
        {
            Formation formation = peer.ControlledFormation;
            string name = $"formation {formation.Index}";
            var orders = peer.Team.GetOrderControllerOf(peer.ControlledAgent);
            orders.SelectAllFormations();
            Report(orders.SelectedFormations.Count == 1 && orders.SelectedFormations[0] == formation, $"{name} is selected by its captain only");

            Vec2 start = GetAveragePosition(peer);
            Vec2 enemies = mission.GetAverageOf(peer.Team == mission.AttackerTeam ? mission.DefenderTeam : mission.AttackerTeam);
            Vec2 target = start + (enemies - start).Normalized() * 30f;
            Vec3 target3 = target.ToVec3(mission.Scene.GetGroundHeightAtPosition(target.ToVec3(1000f)));
            orders.SetOrderWithPosition(OrderType.Move, new WorldPosition(mission.Scene, UIntPtr.Zero, target3, false));
            foreach (bool wait in Wait(25))
            {
                yield return wait;
            }

            Vec2 arrived = GetAveragePosition(peer);
            Report(arrived.Distance(target) < 10f, $"{name} moves where ordered", $"{arrived.Distance(target):0.0}m from target after walking {start.Distance(arrived):0.0}m");

            orders.SetOrder(OrderType.StandYourGround);
            foreach (bool wait in Wait(3))
            {
                yield return wait;
            }

            Vec2 held = GetAveragePosition(peer);
            foreach (bool wait in Wait(6))
            {
                yield return wait;
            }

            Report(GetAveragePosition(peer).Distance(held) < 2f, $"{name} holds", $"moved {GetAveragePosition(peer).Distance(held):0.0}m");

            orders.SetOrderWithAgent(OrderType.FollowMe, peer.ControlledAgent);
            float before = GetAveragePosition(peer).Distance(peer.ControlledAgent.Position.AsVec2);
            foreach (bool wait in Wait(20))
            {
                yield return wait;
            }

            float after = GetAveragePosition(peer).Distance(peer.ControlledAgent.Position.AsVec2);
            Report(after < 12f && after < before, $"{name} follows its captain", $"from {before:0.0}m to {after:0.0}m");
        }
    }

    private static IEnumerable<bool> TestDeathAndDisconnect(Mission mission)
    {
        NetworkCommunicator dying = Captains.First(c => c.GetComponent<MissionPeer>().ControlledFormation.Index > 10);
        MissionPeer dyingPeer = dying.GetComponent<MissionPeer>();
        Formation formation = dyingPeer.ControlledFormation;
        int botsBefore = GetBots(dyingPeer).Count;
        Agent deadAgent = dying.ControlledAgent;
        mission.KillAgentCheat(deadAgent);
        foreach (bool wait in Wait(8))
        {
            yield return wait;
        }

        Agent? newAgent = dying.ControlledAgent;
        Report(newAgent != null && newAgent != deadAgent && newAgent.IsActive() && newAgent.Formation == formation, "dead captain continues as one of their bots");
        Report(GetBots(dyingPeer).Count == botsBefore - 1 && dyingPeer.BotsUnderControlAlive == botsBefore - 1, "bot count after taking over",
            $"{botsBefore} -> {dyingPeer.BotsUnderControlAlive}");
        Report(newAgent != null && formation.PlayerOwner == newAgent, "still commands the formation");

        // A late player, on a team that already has its bots.
        NetworkCommunicator late = AddPlayer(100);
        foreach (bool wait in WaitUntil("late player loaded", 10, () => late.GetComponent<CrpgPeer>()?.User != null))
        {
            yield return wait;
        }

        Equip(late, Loadouts[0].weapons);
        SetTeam(late, mission.AttackerTeam);
        foreach (bool wait in Wait(2))
        {
            yield return wait;
        }

        Report(GetBots(late.GetComponent<MissionPeer>()).Count == 0, "late player has no bots this round");
        GameNetwork.AddNetworkPeerToDisconnectAsServer(late);

        NetworkCommunicator leaving = Captains[0];
        MissionPeer leavingPeer = leaving.GetComponent<MissionPeer>();
        Formation leftFormation = leavingPeer.ControlledFormation;
        int leftUnits = leftFormation.CountOfUnits;
        GameNetwork.AddNetworkPeerToDisconnectAsServer(leaving);
        foreach (bool wait in Wait(2))
        {
            yield return wait;
        }

        Report(!GameNetwork.NetworkPeers.Contains(leaving), "captain disconnected");
        Report(leftFormation.GetReadonlyMovementOrderReference().OrderType == OrderType.Charge && leftFormation.CountOfUnits >= leftUnits - 2,
            "bots of a captain who left charge", $"{leftFormation.GetReadonlyMovementOrderReference().OrderType}, {leftFormation.CountOfUnits} units");
        Captains.Remove(leaving);
    }

    private static IEnumerable<bool> TestWeapons(Mission mission)
    {
        var round = mission.GetMissionBehavior<MultiplayerRoundController>();

        // Now, because the round can end, and be logged, before the next one is asked for.
        string log = CaptainRoundReport.GetFilePath() + ".jsonl";
        int loggedRounds = File.Exists(log) ? File.ReadLines(log).Count() : 0;
        foreach (Team team in new[] { mission.AttackerTeam, mission.DefenderTeam })
        {
            foreach (Formation formation in team.FormationsIncludingEmpty.Where(f => f.CountOfUnits > 0))
            {
                formation.SetMovementOrder(MovementOrder.MovementOrderCharge);
            }
        }

        Combat.Reset();
        foreach (bool wait in Wait(15))
        {
            yield return wait;
        }

        var wieldedWeapons = mission.Agents.Where(a => a.IsHuman && a.IsAIControlled)
            .GroupBy(a => a.OwningAgentMissionPeer)
            .ToDictionary(g => g.Key, g => string.Join(" ", g
                .GroupBy(a => a.WieldedWeapon.CurrentUsageItem?.WeaponClass.ToString() ?? "nothing")
                .Select(w => $"{w.Count()} {w.Key}")));
        DateTime end = DateTime.UtcNow.AddSeconds(95);
        while (round.IsRoundInProgress && DateTime.UtcNow < end)
        {
            yield return true;
        }

        for (int i = 0; i < Loadouts.Length; i += 1)
        {
            var (name, weapons) = Loadouts[i];
            wieldedWeapons.TryGetValue(Captains[i].GetComponent<MissionPeer>(), out string? wielded);
            // Bots have the weapon in their spawn equipment, so this still works once they are dead or have no owner.
            var stats = Combat.GetStats(weapons);
            bool ranged = MBGetItem(weapons[0]).PrimaryWeapon.IsRangedWeapon;
            Report(stats.hits > 0 && (!ranged || stats.shots > 0), $"bots fight with: {name}",
                $"{stats.shots} shots, {stats.hits} hits, {stats.blocked} blocked, {stats.kills} kills. Wielding {wielded}");
        }

        foreach (bool wait in StartNewRound(mission))
        {
            yield return wait;
        }

        string? loggedRound = File.Exists(log) ? File.ReadLines(log).Skip(loggedRounds).LastOrDefault() : null;
        if (loggedRound == null)
        {
            Report(false, "round is logged with its fights", $"no new line in {log}");
            yield break;
        }

        var armies = JObject.Parse(loggedRound)["Armies"]!;
        Report(armies.Sum(a => (int)a["Shots"]!) > 0
            && armies.Sum(a => (int)a["MissileHits"]!) > 0
            && armies.Sum(a => (float)a["Damage"]!) > 0
            && Math.Abs(armies.Sum(a => (float)a["Damage"]!) - armies.Sum(a => (float)a["DamageTaken"]!)) < armies.Count(),
            "round is logged with its fights",
            $"{armies.Sum(a => (int)a["Shots"]!)} shots, {armies.Sum(a => (float)a["Damage"]!)} damage dealt, {armies.Sum(a => (float)a["DamageTaken"]!)} taken");
    }

    private static IEnumerable<bool> TestLoad(Mission mission, bool mounted)
    {
        string name = mounted ? $"{LoadTestBots} mounted bots" : $"{LoadTestBots} bots";
        GameNetwork.HandleConsoleCommand($"crpg_controlled_bots_count {LoadTestBots}");
        foreach (NetworkCommunicator captain in Captains)
        {
            Equip(captain, new[] { "crpg_fine_steel_leaf_spear_v2_h0", "crpg_adarga_v4_h0" }, mounted ? GetHorseId() : null);
        }

        foreach (bool wait in StartNewRound(mission))
        {
            yield return wait;
        }

        foreach (bool wait in WaitUntil($"{name} spawned", 60, () => Captains.All(c => c.ControlledAgent != null)))
        {
            yield return wait;
        }

        int bots = mission.Agents.Count(a => a.IsHuman && a.IsAIControlled);
        int ridingBots = mission.Agents.Count(a => a.IsHuman && a.IsAIControlled && a.HasMount);
        Report(bots == LoadTestBots && ridingBots == (mounted ? LoadTestBots : 0), $"{name}: all there", $"{bots} bots, {ridingBots} mounted, {mission.AllAgents.Count} agents");
        foreach (Formation formation in mission.Teams.SelectMany(t => t.FormationsIncludingEmpty).Where(f => f.CountOfUnits > 0))
        {
            formation.SetMovementOrder(MovementOrder.MovementOrderCharge);
        }

        _tickSum = _tickMax = _tickCount = 0;
        foreach (bool wait in Wait(40))
        {
            yield return wait;
        }

        Report(_tickCount / _tickSum > 30f, $"{name}: server speed", $"{_tickCount / _tickSum:0} ticks/s on average, slowest tick {_tickMax * 1000f:0}ms");
    }

    /// <summary>
    /// All the bots fight while real connections, see <c>tools/captain/FakeClients.cs</c>, receive it. Measures the server with
    /// each number of packets per frame in turn, then again once half of the captains are eliminated. The section has the number
    /// of players, like <c>network100</c>.
    /// </summary>
    private static IEnumerable<bool> TestNetwork(Mission mission, int[] maxPackets)
    {
        const int turns = 2;
        const float turnDuration = 4f;
        int players = int.Parse(Arguments[0].Substring(Section.Length));
        for (int i = 0; i < players; i += 1)
        {
            NetworkCommunicator captain = AddPlayer(i);
            Captains.Add(captain);
            Write($"PLAYER|{captain.Index}|{captain.SessionKey}");
        }

        foreach (bool wait in WaitUntil("players loaded", 30, () => Captains.All(c => c.GetComponent<CrpgPeer>()?.User != null)))
        {
            yield return wait;
        }

        for (int i = 0; i < Captains.Count; i += 1)
        {
            Equip(Captains[i], Loadouts[i % Loadouts.Length].weapons);
            SetTeam(Captains[i], i % 2 == 0 ? mission.AttackerTeam : mission.DefenderTeam);
        }

        GameNetwork.HandleConsoleCommand($"crpg_controlled_bots_count {LoadTestBots}");
        ReflectionHelper.InvokeMethod(mission.GetMissionBehavior<CrpgWarmupComponent>(), "EndWarmup", Array.Empty<object>());
        foreach (bool wait in EndDeployment(mission))
        {
            yield return wait;
        }

        Vec2 attackers = mission.GetAverageOf(mission.AttackerTeam);
        Vec2 center = (attackers + mission.GetAverageOf(mission.DefenderTeam)) * 0.5f;
        Vec2 side = (attackers - center).Normalized().LeftVec();
        Vec2 camera = center - side * 45f;
        float height = mission.Scene.GetGroundHeightAtPosition(new Vec3(camera, 1000f)) + 25f;
        Write(FormattableString.Invariant($"VIEW|{camera.x}|{camera.y}|{height}|{side.x * 0.9f}|{side.y * 0.9f}|-0.4"));

        // Nobody dies, so that the load stays the same.
        mission.DisableDying = true;
        foreach (Formation formation in mission.Teams.SelectMany(t => t.FormationsIncludingEmpty).Where(f => f.CountOfUnits > 0))
        {
            formation.SetMovementOrder(MovementOrder.MovementOrderCharge);
        }

        foreach (bool wait in Wait(20))
        {
            yield return wait;
        }

        foreach (bool eliminateCaptains in new[] { false, true })
        {
            if (eliminateCaptains)
            {
                mission.DisableDying = false;
                foreach (NetworkCommunicator captain in Captains.Where((_, i) => i % 4 < 2 && Captains[i].ControlledAgent != null))
                {
                    mission.KillAgentCheat(captain.ControlledAgent);
                }

                mission.DisableDying = true;
            }

            foreach (int packets in Enumerable.Repeat(maxPackets, turns).SelectMany(p => p))
            {
                GameNetwork.HandleConsoleCommand($"crpg_captain_max_packets_per_frame {packets}");
                foreach (bool wait in Wait(0.5f))
                {
                    yield return wait;
                }

                _tickSum = _tickMax = _tickCount = 0;
                TimeSpan processorTime = Process.GetCurrentProcess().TotalProcessorTime;
                foreach (bool wait in Wait(turnDuration))
                {
                    yield return wait;
                }

                double processors = (Process.GetCurrentProcess().TotalProcessorTime - processorTime).TotalSeconds / _tickSum;
                int bots = mission.Agents.Count(a => a.IsHuman && a.IsAIControlled);
                string values = FormattableString.Invariant($"{_tickCount / _tickSum:0.0}|{_tickMax * 1000f:0}|{processors:0.0}");
                Write($"WINDOW|{DateTime.UtcNow:HH:mm:ss}|{packets}|{values}|{bots}|{GameNetwork.NetworkPeers.Count(p => p.IsSynchronized)}");
            }
        }
    }

    private static IEnumerable<bool> TestTeamWithoutCaptain(Mission mission)
    {
        GameNetwork.HandleConsoleCommand($"crpg_controlled_bots_count {WeaponTestBots}");
        foreach (NetworkCommunicator captain in Captains)
        {
            Equip(captain, new[] { "crpg_decorated_broadsword_v1_h0" });
            if (captain != Captains[0])
            {
                SetTeam(captain, mission.SpectatorTeam);
            }
        }

        CaptainBattlePlanType[] plans =
        {
            CaptainBattlePlanType.EliteAssault,
            CaptainBattlePlanType.ShieldAssault,
            CaptainBattlePlanType.ShootingLine,
            CaptainBattlePlanType.SplitAttack,
            CaptainBattlePlanType.HighGround,
        };
        var spawning = (CrpgCaptainSpawningBehavior)mission.GetMissionBehavior<SpawnComponent>().SpawningBehavior;
        spawning.ForcedPlan = plans[0];
        foreach (bool wait in StartNewRound(mission))
        {
            yield return wait;
        }

        foreach (bool wait in Wait(5))
        {
            yield return wait;
        }

        int attackers = mission.AttackerTeam.ActiveAgents.Count(a => a.IsHuman && a.IsAIControlled);
        int defenders = mission.DefenderTeam.ActiveAgents.Count(a => a.IsHuman && a.IsAIControlled);
        Report(attackers > 0 && GetBots(Captains[0].GetComponent<MissionPeer>()).Count == attackers, "a single player leads all the bots of their team", $"{attackers}");
        for (int i = 0; i < plans.Length; i += 1)
        {
            int[] groups = mission.DefenderTeam.FormationsIncludingEmpty.Where(f => f.CountOfUnits > 0).Select(f => f.CountOfUnits).ToArray();
            Report(groups.Length == CaptainBattlePlan.Get(plans[i]).Groups.Count, $"{plans[i]}: the army has its groups", $"{string.Join(" ", groups)}, {mission.GetAverageOf(mission.DefenderTeam).Distance(mission.GetAverageOf(mission.AttackerTeam)):0}m from the captain");
            Vec2 start = mission.GetAverageOf(mission.DefenderTeam);
            foreach (bool wait in Wait(30))
            {
                yield return wait;
            }

            Report(
                mission.GetAverageOf(mission.DefenderTeam).Distance(start) > 5f,
                $"{plans[i]}: the army moves",
                $"now {mission.GetAverageOf(mission.DefenderTeam).Distance(mission.GetAverageOf(mission.AttackerTeam)):0}m from the captain");
            foreach (bool wait in TestGoingToFlag(mission, plans[i]))
            {
                yield return wait;
            }

            if (i == plans.Length - 1)
            {
                break;
            }

            spawning.ForcedPlan = plans[i + 1];
            foreach (bool wait in StartNewRound(mission))
            {
                yield return wait;
            }

            foreach (bool wait in Wait(5))
            {
                yield return wait;
            }
        }
    }

    /// <summary>All the groups have to go to the flag, even when the captain stays away from it.</summary>
    private static IEnumerable<bool> TestGoingToFlag(Mission mission, CaptainBattlePlanType plan)
    {
        const float maxDistance = 50f;

        // The flag shows up when a team has a single man left.
        Agent captain = Captains[0].ControlledAgent;
        captain.SetMortalityState(Agent.MortalityState.Invulnerable);
        foreach (Agent agent in mission.AttackerTeam.ActiveAgents.Where(a => a.IsHuman && a.IsAIControlled).ToArray())
        {
            mission.KillAgentCheat(agent);
        }

        // Some groups walk past the flag before they get the order to go there.
        foreach (bool wait in Wait(20))
        {
            yield return wait;
        }

        FlagCapturePoint? flag = null;
        List<(Formation group, float distance)> groups = new();
        DateTime end = DateTime.UtcNow.AddSeconds(40);
        while (DateTime.UtcNow < end && (flag == null || groups.Any(g => g.distance > maxDistance)))
        {
            yield return true;
            flag = mission.MissionObjects.FindAllWithType<FlagCapturePoint>().FirstOrDefault(f => !f.IsDeactivated);
            if (flag != null)
            {
                groups = mission.DefenderTeam.FormationsIncludingEmpty
                    .Where(f => f.CountOfUnits > 0)
                    .Select(f => (f, f.CachedAveragePosition.Distance(flag.Position.AsVec2)))
                    .ToList();
            }
        }

        Report(
            flag != null && groups.Count > 0 && groups.All(g => g.distance < maxDistance),
            $"{plan}: every group goes to the flag",
            flag == null
                ? "no flag"
                : $"{captain.Position.Distance(flag.Position):0}m from the captain, " + string.Join(", ", groups.Select(g =>
                    $"{g.group.AI.ActiveBehavior?.GetType().Name} {g.distance:0}m from it and {g.group.CachedAveragePosition.Distance(captain.Position.AsVec2):0}m from the captain")));
    }

    private static IEnumerable<bool> StartNewRound(Mission mission)
    {
        var round = mission.GetMissionBehavior<MultiplayerRoundController>();
        int roundCount = round.RoundCount;
        foreach (Agent agent in mission.Agents.Where(a => a.IsHuman && a.Team == mission.DefenderTeam).ToArray())
        {
            mission.KillAgentCheat(agent);
        }

        foreach (bool wait in WaitUntil($"round {roundCount + 1} deployment", 60, () => round.RoundCount > roundCount && round.CurrentRoundState == MultiplayerRoundState.Preparation))
        {
            yield return wait;
        }

        foreach (bool wait in EndDeployment(mission))
        {
            yield return wait;
        }
    }

    /// <summary>All the captains have 8 formations of different troops, then one of them dies, then leaves.</summary>
    private static IEnumerable<bool> TestFormations(Mission mission)
    {
        GiveFormations();
        NetworkCommunicator mountedCaptain = Captains[Captains.Count - 1];
        Equip(mountedCaptain, Loadouts[0].weapons, GetHorseId());

        foreach (bool wait in StartNewRound(mission))
        {
            yield return wait;
        }

        foreach (bool wait in Wait(5))
        {
            yield return wait;
        }

        var spawning = (CrpgCaptainSpawningBehavior)mission.GetMissionBehavior<SpawnComponent>().SpawningBehavior;
        var peers = Captains.Select(c => c.GetComponent<MissionPeer>()).ToArray();
        int bots = mission.Agents.Count(a => a.IsHuman && a.IsAIControlled);
        Report(Math.Abs(bots - LoadTestBots) <= 10, "budget is spent on formations", $"{bots}/{LoadTestBots} bots");
        Report(mountedCaptain.ControlledAgent is { HasMount: true } && Captains.All(c => c.ControlledAgent != null), "a captain on a horse spawns with the others",
            $"{Captains.Count(c => c.ControlledAgent != null)}/{Captains.Count} captains");
        foreach (Team team in new[] { mission.AttackerTeam, mission.DefenderTeam })
        {
            int[] indexes = peers.Where(p => p.Team == team).SelectMany(p => spawning.GetFormations(p)).Select(f => f.formation.Index).ToArray();
            Report(indexes.Distinct().Count() == indexes.Length, $"no shared formation in team {team.Side}", $"{indexes.Length} formations up to {indexes.Max()}");
        }

        Report(peers.All(p => spawning.GetFormations(p).All(f => f.formation.PlayerOwner == p.ControlledAgent)), "captains own all their formations");
        Report(peers.All(p => GetBots(p).All(b =>
                spawning.GetFormations(p).Any(f => f.formation == b.Formation
                                                   && ((CrpgBattleAgentOrigin)b.Origin).Skills.Skills.GetPropertyValue(CrpgSkills.Strength) == 10 + f.number))),
            "bots have the build of their formation");
        Report(peers.All(p => spawning.GetFormations(p).All(f => f.formation.GetReadonlyMovementOrderReference().OrderType == OrderType.Move)),
            "formations hold the position of the deployment");

        MissionPeer peer = peers.First(p => spawning.GetFormations(p).Count > 2);
        var formations = spawning.GetFormations(peer);
        var orders = peer.Team.GetOrderControllerOf(peer.ControlledAgent);
        orders.SelectAllFormations();
        Report(orders.SelectedFormations.Count == formations.Count, "captain selects all their formations", $"{orders.SelectedFormations.Count}/{formations.Count}");
        orders.ClearSelectedFormations();
        orders.SelectFormation(formations[1].formation);
        orders.SetOrder(OrderType.Charge);
        Report(formations[1].formation.GetReadonlyMovementOrderReference().OrderType == OrderType.Charge
               && formations[0].formation.GetReadonlyMovementOrderReference().OrderType != OrderType.Charge,
            "captain gives an order to one of their formations");
        orders.SetOrder(OrderType.StandYourGround);

        // A bot that is not in the formation of its captain, for the counts.
        int aliveBefore = peer.BotsUnderControlAlive;
        int deathsBefore = peer.DeathCount;
        mission.KillAgentCheat(GetBots(peer).First(b => b.Formation == formations[1].formation));
        Report(peer.BotsUnderControlAlive == aliveBefore - 1 && peer.DeathCount == deathsBefore + 1, "deaths are counted in all formations",
            $"{aliveBefore} -> {peer.BotsUnderControlAlive} alive, {deathsBefore} -> {peer.DeathCount} deaths");
        Report(peer.ControlledFormation == formations[0].formation, "captain keeps their formation when a bot of another one dies",
            $"{formations[0].formation.Index} -> {peer.ControlledFormation?.Index}");

        // The captain continues in another formation once theirs is dead.
        foreach (Agent bot in GetBots(peer).Where(b => b.Formation == peer.ControlledFormation))
        {
            mission.KillAgentCheat(bot);
        }

        Agent deadAgent = peer.ControlledAgent;
        mission.KillAgentCheat(deadAgent);
        foreach (bool wait in Wait(8))
        {
            yield return wait;
        }

        Agent? newAgent = peer.ControlledAgent;
        string character = newAgent == deadAgent ? "dead captain" : $"new character in formation {newAgent?.Formation?.Index}";
        string soldiersLeft = $"{formations[0].formation.CountOfUnits} soldiers left in formation {formations[0].formation.Index}";
        Report(newAgent != null && newAgent != deadAgent && newAgent.Formation == peer.ControlledFormation && newAgent.Formation != formations[0].formation,
            "dead captain continues in another formation", $"{character}, controlled formation {peer.ControlledFormation?.Index}, {soldiersLeft}");
        Report(newAgent != null && formations.Where(f => f.formation.CountOfUnits > 0).All(f => f.formation.PlayerOwner == newAgent),
            "still commands all the formations");

        GameNetwork.AddNetworkPeerToDisconnectAsServer(Captains.First(c => c.GetComponent<MissionPeer>() == peer));
        foreach (bool wait in Wait(2))
        {
            yield return wait;
        }

        Report(formations.Where(f => f.formation.CountOfUnits > 0)
                .All(f => f.formation.PlayerOwner == null && f.formation.GetReadonlyMovementOrderReference().OrderType == OrderType.Charge),
            "all the formations of a captain who left charge");
    }

    /// <summary>A captain looks from above, plays a subcaptain, dies as them, then dies as their main captain.</summary>
    private static IEnumerable<bool> TestTopDown(Mission mission)
    {
        GiveFormations();
        foreach (bool wait in StartNewRound(mission))
        {
            yield return wait;
        }

        foreach (bool wait in Wait(5))
        {
            yield return wait;
        }

        var spawning = (CrpgCaptainSpawningBehavior)mission.GetMissionBehavior<SpawnComponent>().SpawningBehavior;
        var topDown = mission.GetMissionBehavior<CrpgCaptainTopDownServer>();
        NetworkCommunicator captain = Captains.First(c => spawning.GetFormations(c.GetComponent<MissionPeer>()).Count > 2);
        MissionPeer peer = captain.GetComponent<MissionPeer>();
        Formation[] formations = spawning.GetFormations(peer).Select(f => f.formation).ToArray();
        Agent mainCaptain = peer.ControlledAgent;
        CaptainCharacters characters = topDown.GetCharacters(peer)!;
        void SetView(bool isOpen) => ReflectionHelper.InvokeMethod(topDown, "HandleSetCaptainTopDownView", new object[] { captain, new SetCaptainTopDownView { IsOpen = isOpen } });
        void Play(Agent agent) => ReflectionHelper.InvokeMethod(topDown, "HandlePlayCaptainCharacter", new object[] { captain, new PlayCaptainCharacter { AgentIndex = agent.Index } });

        Report(formations.All(f => characters.Subcaptains.TryGetValue(f, out Agent? s) && s.IsActive() && s.Formation == f && s != mainCaptain),
            "every formation has a subcaptain", $"{characters.Subcaptains.Count}/{formations.Length}");
        Play(characters.Subcaptains[formations[1]]);
        Report(peer.ControlledAgent == mainCaptain, "subcaptains can only be played from above");

        SetView(true);
        Report(characters.IsViewOpen && peer.ControlledAgent == mainCaptain && mainCaptain.IsAIControlled, "the AI moves the captain who looks from above");
        Report(!characters.MustChooseCharacter, "captain who opens the view keeps their character");
        var orders = peer.Team.GetOrderControllerOf(peer.ControlledAgent);
        orders.ClearSelectedFormations();
        orders.SelectFormation(formations[1]);
        orders.SetOrder(OrderType.Charge);
        Report(formations[1].GetReadonlyMovementOrderReference().OrderType == OrderType.Charge
               && formations[0].GetReadonlyMovementOrderReference().OrderType != OrderType.Charge,
            "captain gives orders from above");

        NetworkCommunicator teammate = Captains.First(c => c != captain && c.ControlledAgent is { Team: var t } && t == peer.Team);
        HitTeammate(mission, captain, teammate);
        Report(GetTeamHitTraces(mission, captain, teammate) == (false, false, false), "the team hits of the AI aren't attributed to the captain",
            $"(logged, compensated, can be reported): {GetTeamHitTraces(mission, captain, teammate)}");
        HitTeammate(mission, teammate, captain);
        Report(GetTeamHitTraces(mission, teammate, captain) == (true, true, true), "a team hit on a captain who looks from above leaves traces",
            $"(logged, compensated, can be reported): {GetTeamHitTraces(mission, teammate, captain)}");
        orders.SetOrderWithAgent(OrderType.FollowMe, mainCaptain);
        Vec2 leftPosition = mainCaptain.Position.AsVec2;
        foreach (bool wait in Wait(5))
        {
            yield return wait;
        }

        Report(formations[1].GetReadonlyMovementOrderReference().OrderEnum == MovementOrder.MovementOrderEnum.Stop, "formations don't follow a captain nobody plays");
        Report(mainCaptain.Position.AsVec2.Distance(leftPosition) < 2f, "captain stays where they were left", $"moved {mainCaptain.Position.AsVec2.Distance(leftPosition):0.0}m");

        Agent enemy = mission.Agents.First(a => a.IsHuman && a.IsActive() && a.IsAIControlled && a.IsEnemyOf(mainCaptain));
        Vec2 enemyPosition = leftPosition + (mission.GetAverageOf(enemy.Team) - leftPosition).Normalized() * 10f;
        enemy.TeleportToPosition(CaptainFormationLayout.CreateWorldPosition(enemyPosition).GetGroundVec3());
        // They may have to go through their own soldiers.
        foreach (bool wait in Wait(6))
        {
            yield return wait;
        }

        float distanceToEnemy = mainCaptain.Position.AsVec2.Distance(enemyPosition);
        Report(mainCaptain.IsActive() && distanceToEnemy > 15f, "captain runs from an enemy who gets close",
            $"from 10m to {distanceToEnemy:0.0}m, {mainCaptain.Position.AsVec2.Distance(leftPosition):0.0}m away in 6s");
        mission.KillAgentCheat(enemy);

        int aliveBots = peer.BotsUnderControlAlive;
        Agent subcaptain = characters.Subcaptains[formations[1]];
        Play(subcaptain);
        Report(peer.ControlledAgent == subcaptain && !subcaptain.IsAIControlled && !characters.IsViewOpen, "captain plays a subcaptain");
        Report(mainCaptain.MissionPeer == null && mainCaptain.OwningAgentMissionPeer == peer && mainCaptain.IsAIControlled, "main captain becomes a bot");
        Report(peer.BotsUnderControlAlive == aliveBots, "bot count after playing a subcaptain", $"{aliveBots} -> {peer.BotsUnderControlAlive}");
        Report(formations.Where(f => f.CountOfUnits > 0).All(f => f.PlayerOwner == subcaptain), "subcaptain commands all the formations");
        Formation closest = formations.OrderBy(f => f.CachedAveragePosition.Distance(mainCaptain.Position.AsVec2)).First();
        Report(mainCaptain.Formation == closest, "main captain joins the closest formation");
        foreach (bool wait in Wait(12))
        {
            yield return wait;
        }

        float slotDistance = mainCaptain.Position.AsVec2.Distance(closest.GetCurrentGlobalPositionOfUnit(mainCaptain, false));
        Report(mainCaptain.Formation == closest && slotDistance < 2.5f, "main captain stands in the ranks", $"{slotDistance:0.0}m from their place");

        Agent attacker = mission.Agents.First(a => a.IsHuman && a.IsActive() && a.IsAIControlled && a.IsEnemyOf(mainCaptain));
        Vec2 attackerPosition = closest.CachedAveragePosition + closest.Direction * 15f;
        attacker.TeleportToPosition(CaptainFormationLayout.CreateWorldPosition(attackerPosition).GetGroundVec3());
        foreach (bool wait in Wait(4))
        {
            yield return wait;
        }

        float shelterDistance = closest.CachedAveragePosition.Distance(attackerPosition);
        float captainDistance = mainCaptain.Position.AsVec2.Distance(attackerPosition);
        Report(captainDistance > shelterDistance + closest.Depth / 2f, "main captain goes behind their formation when an enemy comes",
            $"{captainDistance:0.0}m from the enemy, formation {shelterDistance:0.0}m");
        mission.KillAgentCheat(attacker);

        // The engine gets a new AI for them when the view opens.
        orders = peer.Team.GetOrderControllerOf(subcaptain);
        orders.ClearSelectedFormations();
        orders.SelectFormation(formations[1]);
        orders.SetOrder(OrderType.HoldFire);
        orders.SetOrder(OrderType.Dismount);
        (int, int) ordersOfPlayer = (subcaptain.GetFiringOrder(), subcaptain.GetRidingOrder());
        SetView(true);
        Report(subcaptain.GetFiringOrder() == (int)FiringOrder.RangedWeaponUsageOrderEnum.HoldYourFire
               && subcaptain.GetRidingOrder() == (int)RidingOrder.RidingOrderEnum.Dismount,
            "subcaptain follows the firing and riding orders of their formation once the AI moves them",
            $"{ordersOfPlayer} -> {(subcaptain.GetFiringOrder(), subcaptain.GetRidingOrder())}");
        SetView(false);

        Agent oldSubcaptain = characters.Subcaptains[formations[2]];
        mission.KillAgentCheat(oldSubcaptain);
        foreach (bool wait in Wait(1))
        {
            yield return wait;
        }

        Report(characters.Subcaptains.TryGetValue(formations[2], out Agent? newSubcaptain) && newSubcaptain != oldSubcaptain && newSubcaptain.IsActive(),
            "a dead subcaptain is replaced");

        mission.KillAgentCheat(subcaptain);
        foreach (bool wait in Wait(8))
        {
            yield return wait;
        }

        Report(characters.IsViewOpen && peer.ControlledAgent == mainCaptain, "captain who dies as a subcaptain looks from above");
        Report(characters.MustChooseCharacter, "captain who dies has to choose a character");
        mission.KillAgentCheat(mainCaptain);
        foreach (bool wait in Wait(1))
        {
            yield return wait;
        }

        Agent nextAgent = peer.ControlledAgent;
        Report(characters.IsViewOpen && nextAgent != null && nextAgent.IsActive() && characters.Subcaptains.ContainsValue(nextAgent),
            "captain can still give orders from above without their main captain");

        Agent chosenAgent = characters.Subcaptains.Values.First(a => a != nextAgent);
        Play(chosenAgent);
        Report(peer.ControlledAgent == chosenAgent && !characters.IsViewOpen && !characters.MustChooseCharacter, "captain who dies chooses another character");
        SetView(true);
        mission.KillAgentCheat(chosenAgent);
        foreach (bool wait in Wait(1))
        {
            yield return wait;
        }

        nextAgent = peer.ControlledAgent;
        Report(characters.IsViewOpen && characters.MustChooseCharacter, "captain whose character dies while they look from above has to choose another one");
        SetView(false);
        Report(peer.ControlledAgent == nextAgent && !nextAgent!.IsAIControlled && !characters.IsViewOpen, "captain goes back to their character");
        Report(!characters.MustChooseCharacter, "captain doesn't have to choose a character once the view is closed");

        const int inactiveTimeLimit = 8;
        KickInactiveBehavior kickInactive = new(inactiveTimeLimit, _warmupComponent, mission.GetMissionBehavior<CrpgTeamSelectServerComponent>());
        mission.AddMissionBehavior(kickInactive);
        kickInactive.OnBehaviorInitialize();
        void KeepOthersActive()
        {
            foreach (CaptainCharacters other in Captains.Where(c => c != captain).Select(c => topDown.GetCharacters(c.GetComponent<MissionPeer>())).OfType<CaptainCharacters>())
            {
                other.LastActivity = MissionTime.Now;
            }
        }

        void Order()
        {
            var controller = peer.Team.GetOrderControllerOf(peer.ControlledAgent);
            controller.SelectAllFormations();
            controller.SetOrder(OrderType.StandYourGround);
        }

        Team team = peer.Team;
        foreach (var (name, isViewOpen, act) in new (string, bool, Action)[]
                 {
                     ("gives orders without moving", false, Order),
                     ("gives orders from above", true, Order),
                     ("moves the camera from above", true, () => ReflectionHelper.InvokeMethod(topDown, "HandleReportCaptainActivity", new object[] { captain, new ReportCaptainActivity() })),
                 })
        {
            SetView(isViewOpen);
            for (int i = 0; i < inactiveTimeLimit + 4; i += 1)
            {
                KeepOthersActive();
                if (i % 4 == 0)
                {
                    act();
                }

                foreach (bool wait in Wait(1))
                {
                    yield return wait;
                }
            }

            Report(peer.Team == team, $"captain who {name} isn't inactive");
        }

        // They lose a character meanwhile, and the AI moves them.
        float inactiveTime = 0f;
        MissionTime lastActivity = characters.LastActivity;
        mission.KillAgentCheat(peer.ControlledAgent);
        while (peer.Team == team && inactiveTime < 2 * inactiveTimeLimit)
        {
            KeepOthersActive();
            foreach (bool wait in Wait(1))
            {
                yield return wait;
            }

            inactiveTime = (float)(MissionTime.Now - lastActivity).ToSeconds;
        }

        Report(peer.Team == mission.SpectatorTeam && inactiveTime < inactiveTimeLimit + 3, "captain who does nothing from above is inactive", $"after {inactiveTime:0.0}s");
        Report(Captains.Where(c => c != captain).All(c => c.GetComponent<MissionPeer>().Team != mission.SpectatorTeam), "the other captains stay");
    }

    private static IEnumerable<bool> TestUnarmedInWarmup(Mission mission)
    {
        // Like the public servers, which balance teams after each round.
        MultiplayerOptions.OptionType.AutoTeamBalanceThreshold.SetValue(0);
        MissionPeer peer = Captains[0].GetComponent<MissionPeer>();
        foreach (bool wait in WaitUntil("captain spawned in the warmup", 20, () => peer.ControlledAgent != null))
        {
            yield return wait;
        }

        Equip(Captains[0], Array.Empty<string>());
        foreach (bool wait in Wait(3))
        {
            yield return wait;
        }

        Report(peer.Team == mission.SpectatorTeam && !peer.IsControlledAgentActive, "unarmed captain leaves their team during the warmup");
        Equip(Captains[0], Loadouts[0].weapons);
        foreach (bool wait in Wait(3))
        {
            yield return wait;
        }

        Report(peer.Team != mission.SpectatorTeam && peer.IsControlledAgentActive, "captain who got a weapon plays the warmup again");
    }

    /// <summary>
    /// Captains who would lead unarmed soldiers, or soldiers whose points aren't spent, wait in spectator until all their formations are
    /// fixed.
    /// </summary>
    private static IEnumerable<bool> TestUnarmed(Mission mission)
    {
        var round = mission.GetMissionBehavior<MultiplayerRoundController>();
        var teamSelect = mission.GetMissionBehavior<CrpgTeamSelectServerComponent>();
        NetworkCommunicator unarmed = Captains[0];
        NetworkCommunicator withUnarmedFormation = Captains[1];
        NetworkCommunicator withArmedFormations = Captains[2];
        NetworkCommunicator withoutArrows = Captains[3];
        NetworkCommunicator spectator = Captains[4];
        NetworkCommunicator withUnspentPoints = Captains[5];
        NetworkCommunicator withFewUnspentPoints = Captains[6];
        NetworkCommunicator[] benched = { unarmed, withUnarmedFormation, withoutArrows, withUnspentPoints };
        string[] sword = Loadouts[0].weapons;
        string[] bow = Loadouts[1].weapons;

        MissionPeer GetPeer(NetworkCommunicator player) => player.GetComponent<MissionPeer>();
        bool IsPlaying(NetworkCommunicator player) => GetPeer(player).Team != mission.SpectatorTeam && GetPeer(player).IsControlledAgentActive;
        bool IsWatching(NetworkCommunicator player) => GetPeer(player).Team == mission.SpectatorTeam && player.ControlledAgent == null && GetBots(GetPeer(player)).Count == 0;
        void AskForTeam(NetworkCommunicator player) => ReflectionHelper.InvokeMethod(teamSelect, "HandleTeamChange", new object[] { player, new TeamChange(true, -1) });
        void AskToWatch(NetworkCommunicator player) => ReflectionHelper.InvokeMethod(teamSelect, "HandleTeamChange", new object[] { player, new TeamChange(false, mission.SpectatorTeam.TeamIndex) });
        string GetMessage(NetworkCommunicator player)
        {
            var messages = (Dictionary<PlayerId, CaptainUnfitFormations>)ReflectionHelper.GetField(teamSelect, "_benchedPlayers")!;
            return messages.TryGetValue(player.VirtualPlayer.Id, out CaptainUnfitFormations? formations)
                ? string.Join(",", formations.Unarmed.Select(n => n.ToString()).Concat(formations.Unspent.Select(n => $"{n} points")))
                : "none";
        }

        void SetFormations(NetworkCommunicator player, params string[][] weapons)
        {
            CrpgUser user = player.GetComponent<CrpgPeer>().User!;
            user.CaptainFormations = weapons.Select((w, i) => new CrpgCaptainFormation
            {
                Number = i + 1,
                Share = 100 / weapons.Length,
                PresetName = $"Preset {i + 1}",
                Characteristics = user.Character.Characteristics,
                EquippedItems = CreateItems(w),
            }).ToArray();
        }

        void SetUnspentPoints(NetworkCommunicator player, int attributePoints, int skillPoints)
        {
            CrpgCaptainFormation formation = player.GetComponent<CrpgPeer>().User!.CaptainFormations.Last();
            formation.Characteristics = new CrpgCharacterCharacteristics
            {
                Attributes = new CrpgCharacterAttributes { Points = attributePoints, Strength = 3, Agility = 3 },
                Skills = new CrpgCharacterSkills { Points = skillPoints },
            };
        }

        // Kills a team, then changes the equipment when the API would: between the end of the round and the balancing.
        IEnumerable<bool> PlayNextRound(Action changeEquipment)
        {
            int roundCount = round.RoundCount;
            foreach (Agent agent in mission.Agents.Where(a => a.IsHuman && a.Team == mission.DefenderTeam).ToArray())
            {
                mission.KillAgentCheat(agent);
            }

            return WaitUntil($"round {roundCount} ended", 30, () => round.CurrentRoundState == MultiplayerRoundState.Ending)
                .Concat(Do(changeEquipment))
                .Concat(WaitUntil($"round {roundCount + 1} deployment", 30, () => round.RoundCount > roundCount && round.CurrentRoundState == MultiplayerRoundState.Preparation))
                .Concat(EndDeployment(mission))
                .Concat(Wait(2));
        }

        static IEnumerable<bool> Do(Action action)
        {
            action();
            yield return true;
        }

        Equip(unarmed, Array.Empty<string>());
        SetFormations(withUnarmedFormation, sword, Array.Empty<string>());
        Equip(withArmedFormations, Array.Empty<string>());
        SetFormations(withArmedFormations, sword, bow);
        Equip(withoutArrows, bow.Take(1).ToArray());
        SetFormations(withUnspentPoints, sword, sword);
        SetUnspentPoints(withUnspentPoints, attributePoints: 30, skillPoints: 32);
        SetFormations(withFewUnspentPoints, sword, sword);
        SetUnspentPoints(withFewUnspentPoints, attributePoints: 5, skillPoints: 5);
        foreach (bool wait in Wait(3))
        {
            yield return wait;
        }

        Report(benched.Append(withArmedFormations).All(IsPlaying), "captains finish the round they started");

        NetworkCommunicator late = AddPlayer(100);
        NetworkCommunicator lateWithoutUser = AddPlayer(101);
        NetworkCommunicator lateWithArmedFormations = AddPlayer(102);
        NetworkCommunicator lateWithWeapon = AddPlayer(103);
        NetworkCommunicator[] latePlayers = { late, lateWithoutUser, lateWithArmedFormations, lateWithWeapon };
        foreach (bool wait in WaitUntil("late players loaded", 10, () => latePlayers.All(l => l.GetComponent<CrpgPeer>()?.User != null)))
        {
            yield return wait;
        }

        Equip(late, Array.Empty<string>());
        AskForTeam(late);
        Report(IsWatching(late) && GetMessage(late) == "0", "unarmed late player can't join a team", $"message: {GetMessage(late)}");

        Equip(lateWithArmedFormations, Array.Empty<string>());
        SetFormations(lateWithArmedFormations, sword);
        AskForTeam(lateWithArmedFormations);
        Equip(lateWithWeapon, sword);
        AskForTeam(lateWithWeapon);

        CrpgPeer loadingPeer = lateWithoutUser.GetComponent<CrpgPeer>();
        CrpgUser loadedUser = loadingPeer.User!;
        loadedUser.Character.EquippedItems = Array.Empty<CrpgEquippedItem>();
        ReflectionHelper.SetField(loadingPeer, "_user", null!);
        AskForTeam(lateWithoutUser);
        bool hadTeam = GetPeer(lateWithoutUser).Team != mission.SpectatorTeam;
        loadingPeer.User = loadedUser;
        foreach (bool wait in Wait(3))
        {
            yield return wait;
        }

        Report(hadTeam && IsWatching(lateWithoutUser), "unarmed late player leaves their team once their equipment is loaded");
        Report(IsPlaying(lateWithWeapon) && GetBots(GetPeer(lateWithWeapon)).Count == 0, "late player with a weapon fights alone");
        Report(GetPeer(lateWithArmedFormations).Team != mission.SpectatorTeam && lateWithArmedFormations.ControlledAgent == null,
            "late player whose soldiers are the only ones to be armed waits for them in their team");

        foreach (bool wait in PlayNextRound(() => { }))
        {
            yield return wait;
        }

        Report(benched.All(IsWatching), "unarmed captains are in spectator", string.Join(", ", benched.Select(b => $"{GetPeer(b).Team.Side} {GetBots(GetPeer(b)).Count} bots")));
        Report(GetMessage(unarmed) == "0" && GetMessage(withoutArrows) == "0", "message about the character", $"{GetMessage(unarmed)} and {GetMessage(withoutArrows)}");
        Report(GetMessage(withUnarmedFormation) == "2", "message about the unarmed formation", GetMessage(withUnarmedFormation));
        Report(GetMessage(withUnspentPoints) == "2 points", "message about the formation whose points aren't spent", GetMessage(withUnspentPoints));
        Report(IsPlaying(withFewUnspentPoints) && GetBots(GetPeer(withFewUnspentPoints)).Count != 0, "captain with a few points left plays");
        var armedBots = GetBots(GetPeer(withArmedFormations));
        Report(IsPlaying(withArmedFormations) && GetWeaponClasses(withArmedFormations.ControlledAgent).Count == 0, "unarmed captain with armed formations plays");
        Report(armedBots.Count != 0 && armedBots.All(b => GetWeaponClasses(b).Count != 0), "their soldiers are armed", $"{armedBots.Count} bots");
        Report(Captains.Except(benched).All(IsPlaying), "the other captains play");
        Report(IsPlaying(lateWithArmedFormations) && GetBots(GetPeer(lateWithArmedFormations)).Count != 0, "late player plays once they have soldiers");

        benched.ToList().ForEach(AskForTeam);
        Report(benched.All(IsWatching), "unarmed captains can't come back to a team");

        AskToWatch(spectator);
        Equip(spectator, Array.Empty<string>());
        foreach (bool wait in Wait(3))
        {
            yield return wait;
        }

        Report(GetMessage(spectator) == "none", "player who only watches isn't told about their weapons");
        AskForTeam(spectator);
        Report(GetPeer(spectator).Team == mission.SpectatorTeam && GetMessage(spectator) == "0", "until they ask for a team", $"message: {GetMessage(spectator)}");
        AskToWatch(spectator);
        Report(GetMessage(spectator) == "none", "the message is removed if they prefer to watch", GetMessage(spectator));

        foreach (bool wait in PlayNextRound(() =>
                 {
                     Equip(unarmed, sword);
                     SetFormations(withUnarmedFormation, sword, sword);
                     SetFormations(withUnspentPoints, sword, sword);
                     Equip(withoutArrows, bow);
                     Equip(spectator, sword);
                 }))
        {
            yield return wait;
        }

        Report(benched.All(b => IsPlaying(b) && GetBots(GetPeer(b)).Count != 0), "captains who fixed their formations play the next round",
            string.Join(", ", benched.Select(b => $"{GetPeer(b).Team.Side} {GetBots(GetPeer(b)).Count} bots")));
        Report(benched.All(b => GetMessage(b) == "none"), "their message is removed");
        Report(new[] { late, lateWithoutUser }.All(IsWatching), "the others still wait");
        Report(IsWatching(spectator), "player who prefers to watch stays in spectator even with a weapon");
    }

    private static void HitTeammate(Mission mission, NetworkCommunicator attacker, NetworkCommunicator victim)
    {
        Agent agent = victim.ControlledAgent;
        Blow blow = new(attacker.ControlledAgent.Index)
        {
            DamageType = DamageTypes.Blunt,
            BoneIndex = agent.Monster.HeadLookDirectionBoneIndex,
            GlobalPosition = agent.GetEyeGlobalPosition(),
            BaseMagnitude = 5f,
            InflictedDamage = 5,
            SwingDirection = agent.LookDirection,
            Direction = agent.LookDirection,
            DamageCalculated = true,
        };
        blow.WeaponRecord.FillAsMeleeBlow(null, null, -1, -1);
        AttackCollisionData collision = AttackCollisionData.GetAttackCollisionDataForDebugPurpose(false, false, false, true, false, false, false,
            false, false, false, false, false, CombatCollisionResult.StrikeAgent, -1, 0, 2, blow.BoneIndex, BoneBodyPartType.Head,
            attacker.ControlledAgent.Monster.MainHandItemBoneIndex, Agent.UsageDirection.AttackLeft, -1, CombatHitResultFlags.NormalHit, 0.5f, 1f,
            0f, 0f, 0f, 0f, 0f, 0f, Vec3.Up, blow.Direction, blow.GlobalPosition, Vec3.Zero, Vec3.Zero, agent.Velocity, Vec3.Up);
        collision.InflictedDamage = blow.InflictedDamage;
        agent.RegisterBlow(blow, collision);
    }

    private static (bool isLogged, bool isCompensated, bool canBeReported) GetTeamHitTraces(Mission mission, NetworkCommunicator attacker, NetworkCommunicator victim)
    {
        int attackerId = attacker.GetComponent<CrpgPeer>().User!.Id;
        int victimId = victim.GetComponent<CrpgPeer>().User!.Id;
        var logs = (List<CrpgActivityLog>)ReflectionHelper.GetField(mission.GetMissionBehavior<CrpgActivityLogsBehavior>(), "_logsBuffer")!;
        var hits = (Dictionary<int, AgentHitRegistry>)ReflectionHelper.GetField(mission.GetMissionBehavior<CrpgRewardServer>(), "_agentsThatGotTeamHitThisRoundByCrpgUserId")!;
        var reports = (IDictionary)ReflectionHelper.GetField(mission.GetMissionBehavior<FriendlyFireReportServerBehavior>(), "_teamHitHistory")!;
        return (logs.Any(l => l.Type == CrpgActivityLogType.TeamHit && l.UserId == attackerId && l.Metadata["targetUserId"] == victimId.ToString()),
            hits.TryGetValue(victimId, out AgentHitRegistry? registry) && registry.DamageByUserId.ContainsKey(attackerId),
            reports.Contains(attacker));
    }

    /// <summary>Captains place their formations, then start the round, then find them in the same places in the next one.</summary>
    private static IEnumerable<bool> TestDeployment(Mission mission)
    {
        var round = mission.GetMissionBehavior<MultiplayerRoundController>();
        var deployment = mission.GetMissionBehavior<CrpgCaptainDeploymentServer>();
        var spawning = (CrpgCaptainSpawningBehavior)mission.GetMissionBehavior<SpawnComponent>().SpawningBehavior;
        var peers = Captains.Select(c => c.GetComponent<MissionPeer>()).ToArray();
        CaptainDeploymentZone attackersZone = deployment.GetZone(mission.AttackerTeam)!;
        CaptainDeploymentZone defendersZone = deployment.GetZone(mission.DefenderTeam)!;
        bool IsInZone(Agent agent) => deployment.GetZone(agent.Team)!.Contains(agent.Position.AsVec2);

        Report(deployment.IsActive && !round.IsRoundInProgress && round.RemainingRoundTime > 140f, "deployment before the round", $"{round.RemainingRoundTime:0}s left");
        float distance = attackersZone.Corners.Min(a => defendersZone.Corners.Min(d => (d - a).DotProduct(attackersZone.Direction)));
        Report(distance > 119f, "zones are far from each other", $"{distance:0}m, attackers {attackersZone.Width:0}x{attackersZone.Depth:0}m, defenders {defendersZone.Width:0}x{defendersZone.Depth:0}m");
        foreach (bool wait in Wait(1))
        {
            yield return wait;
        }

        Agent[] soldiers = mission.Agents.Where(a => a.IsHuman).ToArray();
        Report(soldiers.All(IsInZone), "everybody starts in their zone", $"{soldiers.Count(IsInZone)}/{soldiers.Length}");
        float GetSpread(MissionPeer peer) => GetBots(peer).Max(b => b.Position.AsVec2.Distance(GetAveragePosition(peer)));
        Report(peers.All(p => GetSpread(p) < 25f), "formations are already in order", $"soldiers up to {peers.Max(GetSpread):0.0}m from the middle of theirs");
        Report(peers.All(p => p.ControlledAgent.Position.AsVec2.Distance(GetAveragePosition(p)) < 25f), "captains are with their formation");

        // The fake players are never moved by a client.
        MissionPeer peer = peers.First(p => p.Team == mission.AttackerTeam);
        MissionPeer chargingPeer = peers.Last(p => p.Team == mission.AttackerTeam);
        Formation formation = peer.ControlledFormation;
        var orders = peer.Team.GetOrderControllerOf(peer.ControlledAgent);
        orders.SelectAllFormations();
        WorldPosition GetPosition(float x, float y) => CaptainFormationLayout.CreateWorldPosition(attackersZone.ToMapPosition(new Vec2(x, y)));
        orders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, GetPosition(-30f, 0f), GetPosition(-10f, 0f));
        foreach (bool wait in Wait(0.5f))
        {
            yield return wait;
        }

        Vec2 ordered = attackersZone.ToMapPosition(new Vec2(-20f, 0f));
        Report(GetAveragePosition(peer).Distance(ordered) < 8f && formation.Width is > 15f and < 25f, "formation is teleported where ordered",
            $"{GetAveragePosition(peer).Distance(ordered):0.0}m from it, {formation.Width:0.0}m wide for 20m");

        // Far behind the enemy.
        orders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, GetPosition(-30f, 250f), GetPosition(-10f, 250f));
        foreach (bool wait in Wait(0.5f))
        {
            yield return wait;
        }

        float front = GetBots(peer).Max(b => attackersZone.ToLocalPosition(b.Position.AsVec2).y);
        Report(GetBots(peer).All(IsInZone) && front > attackersZone.Depth / 2 - 5f, "formation can't leave the zone",
            $"first soldier {attackersZone.Depth / 2 - front:0.0}m from the edge");

        // Along the edges, in a narrow formation that gets deeper once it's there. From right to left, it turns its back to the
        // enemy.
        float edge = attackersZone.Depth / 2;
        float side = attackersZone.Width / 2;
        foreach (var (name, begin, end) in new[]
                 {
                     ("with its back to the enemy", GetPosition(-26f, edge), GetPosition(-30f, edge)),
                     ("at the back of the zone", GetPosition(-30f, -edge), GetPosition(-26f, -edge)),
                     ("on its left", GetPosition(-side, 4f), GetPosition(-side, 0f)),
                     ("on its right", GetPosition(side, 0f), GetPosition(side, 4f)),
                 })
        {
            orders.SetOrder(OrderType.ArrangementLine);
            orders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, begin, end);
            orders.SetOrder(OrderType.ArrangementLoose);
            foreach (bool wait in Wait(0.5f))
            {
                yield return wait;
            }

            var outside = GetBots(peer).Where(b => !IsInZone(b)).ToArray();
            float depth = GetBots(peer).Max(b => b.Position.AsVec2.Distance(peer.ControlledFormation.OrderPosition));
            Report(outside.Length == 0 && depth > 5f, $"soldiers stay in the zone {name}",
                $"{outside.Length}/{GetBots(peer).Count} outside, up to {outside.Select(b => attackersZone.Clamp(b.Position.AsVec2).Distance(b.Position.AsVec2)).DefaultIfEmpty().Max():0.0}m, {depth:0.0}m deep");
        }

        orders.SetOrder(OrderType.ArrangementLine);
        orders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, GetPosition(-10f, 0f), GetPosition(10f, 0f));
        foreach (bool wait in Wait(0.5f))
        {
            yield return wait;
        }

        // The game changes how a column works a moment after its soldiers are in place.
        orders.SetOrder(OrderType.ArrangementColumn);
        foreach (bool wait in Wait(3))
        {
            yield return wait;
        }

        float columnSpread = GetSpread(peer);
        orders.SetOrder(OrderType.HoldFire);
        foreach (bool wait in Wait(0.5f))
        {
            yield return wait;
        }

        Report(columnSpread > 10f && Math.Abs(GetSpread(peer) - columnSpread) < 2f, "column stays a column after another order",
            $"soldiers up to {columnSpread:0.0}m, then {GetSpread(peer):0.0}m from the middle");
        orders.SetOrder(OrderType.FireAtWill);

        int placesCount = 0;
        List<string> piles = new();
        foreach (Team team in new[] { mission.AttackerTeam, mission.DefenderTeam })
        {
            foreach (bool wait in PlaceAlongTheEdges(mission, team, peers.First(p => p.Team == team), piles, () => placesCount += 1))
            {
                yield return wait;
            }
        }

        // Next to obstacles, a few soldiers without a place can still be close to each other by chance.
        Report(placesCount > 200 && piles.Count <= 1, "soldiers aren't on top of each other along the edges", $"{piles.Count} times out of {placesCount}. {string.Join(", ", piles)}");
        orders.SetOrder(OrderType.ArrangementLine);
        orders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, GetPosition(-30f, 10f), GetPosition(-10f, 10f));

        // Layouts are applied to a formation that already has them, on the clients and in the next round.
        float widthChange = 0f;
        for (float width = 3f; width < 40f; width += 0.7f)
        {
            orders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, GetPosition(-width / 2 - 20f, 10f), GetPosition(width / 2 - 20f, 10f));
            CaptainFormationLayout layout = CaptainFormationLayout.Of(formation);
            layout.ApplyTo(formation);
            widthChange = Math.Max(widthChange, Math.Abs(formation.Width - layout.Width));
        }

        Report(widthChange < 0.01f, "layouts don't change the width of formations", $"{widthChange:0.00}m");
        orders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, GetPosition(-30f, 10f), GetPosition(-10f, 10f));

        // At the end of the zone, where the enemy is far from being straight ahead.
        float GetAngle(Vec2 a, Vec2 b) => Math.Abs(a.AngleBetween(b)) * 180f / (float)Math.PI;
        float GetMaxAngle(MissionPeer p) => GetBots(p).Max(b => GetAngle(b.GetMovementDirection(), attackersZone.Direction));
        MissionPeer facingPeer = peers.Where(p => p.Team == mission.AttackerTeam).ElementAt(2);
        var facingOrders = facingPeer.Team.GetOrderControllerOf(facingPeer.ControlledAgent);
        facingOrders.SelectAllFormations();
        float facingX = 15f - side;
        while (new[] { -10f, 10f }.Any(y => GetPosition(facingX, y).GetNavMesh() == UIntPtr.Zero))
        {
            facingX += 2f; // Clients can't order to go where nobody can walk.
        }

        facingOrders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, GetPosition(facingX, -10f), GetPosition(facingX, 10f));
        foreach (bool wait in Wait(0.5f))
        {
            yield return wait;
        }

        float sidewaysAngle = GetMaxAngle(facingPeer);
        facingOrders.SetOrder(OrderType.LookAtEnemy);
        foreach (bool wait in Wait(1))
        {
            yield return wait;
        }

        float GetEnemyAngle() => GetAngle(mission.GetAverageOf(mission.DefenderTeam) - GetAveragePosition(facingPeer), attackersZone.Direction);
        Report(sidewaysAngle > 80f && GetMaxAngle(facingPeer) < 1f && GetAngle(facingPeer.ControlledFormation.Direction, attackersZone.Direction) < 1f,
            "formation faces the camp of the enemy and not its soldiers", $"from {sidewaysAngle:0}° to {GetMaxAngle(facingPeer):0.0}°, enemy at {GetEnemyAngle():0}°");

        // Advancing changes the position of the formation, but not of its soldiers.
        MissionPeer advancingPeer = peers.Where(p => p.Team == mission.AttackerTeam).ElementAt(1);
        var advancingOrders = advancingPeer.Team.GetOrderControllerOf(advancingPeer.ControlledAgent);
        advancingOrders.SelectAllFormations();
        advancingOrders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, GetPosition(20f, 10f), GetPosition(20f, -10f));
        foreach (bool wait in Wait(0.5f))
        {
            yield return wait;
        }

        sidewaysAngle = GetMaxAngle(advancingPeer);
        advancingOrders.SetOrder(OrderType.Advance);
        foreach (bool wait in Wait(1))
        {
            yield return wait;
        }

        Vec2 advancingStart = GetAveragePosition(advancingPeer);
        float advancingWidth = advancingPeer.ControlledFormation.Width;
        Report(sidewaysAngle > 80f && GetMaxAngle(advancingPeer) < 1f && attackersZone.ToLocalPosition(advancingStart).Distance(new Vec2(20f, 0f)) < 5f,
            "advancing formation turns to the camp of the enemy and waits",
            $"from {sidewaysAngle:0}° to {GetMaxAngle(advancingPeer):0.0}°, {attackersZone.ToLocalPosition(advancingStart).Distance(new Vec2(20f, 0f)):0.0}m from its place");
        advancingOrders.SetOrder(OrderType.StandYourGround);
        foreach (bool wait in Wait(0.5f))
        {
            yield return wait;
        }

        Report(GetAveragePosition(advancingPeer).Distance(advancingStart) < 1f, "formation stays where it was placed when it stops advancing",
            $"{GetAveragePosition(advancingPeer).Distance(advancingStart):0.0}m from it");
        advancingOrders.SetOrder(OrderType.Advance);

        var chargingOrders = chargingPeer.Team.GetOrderControllerOf(chargingPeer.ControlledAgent);
        chargingOrders.SelectAllFormations();
        chargingOrders.SetOrder(OrderType.Charge);
        peer.ControlledAgent.TeleportToPosition(GetPosition(0f, 200f).GetGroundVec3());
        foreach (bool wait in Wait(0.5f))
        {
            yield return wait;
        }

        var before = mission.Agents.Where(a => a.IsHuman && a.IsAIControlled).ToDictionary(a => a, a => a.Position.AsVec2);
        foreach (bool wait in Wait(4))
        {
            yield return wait;
        }

        float GetMove(Agent bot) => bot.Position.AsVec2.Distance(before[bot]);
        Agent movedBot = before.Keys.OrderByDescending(GetMove).First();
        Report(GetMove(movedBot) < 0.5f && before.Keys.All(b => b.IsActive()), "bots don't move, even to charge",
            $"up to {GetMove(movedBot):0.00}m, in a formation ordered to {movedBot.Formation.GetReadonlyMovementOrderReference().OrderType}");
        Report(IsInZone(peer.ControlledAgent), "captain who leaves their formation is sent back");

        Agent victim = GetBots(peer)[0];
        mission.KillAgentCheat(victim);
        Report(victim.IsActive(), "nobody dies");

        NetworkCommunicator late = AddPlayer(200);
        foreach (bool wait in WaitUntil("late player loaded", 10, () => late.GetComponent<CrpgPeer>()?.User != null))
        {
            yield return wait;
        }

        Equip(late, Loadouts[0].weapons);
        SetTeam(late, mission.AttackerTeam);
        // The late player has nothing to place, so they don't count.
        int requiredCount = (int)Math.Ceiling(Captains.Count * 0.8m);
        foreach (NetworkCommunicator captain in Captains.Take(requiredCount - 1))
        {
            SetReady(mission, captain);
        }

        foreach (bool wait in Wait(4))
        {
            yield return wait;
        }

        Report(late.ControlledAgent == null, "late player waits for the start");
        Report(deployment.IsActive && round.RemainingRoundTime > 3f, "deployment goes on while a ready captain is missing",
            $"{requiredCount - 1} ready out of {Captains.Count}, {round.RemainingRoundTime:0}s left");
        Vec2 placed = attackersZone.ToLocalPosition(formation.OrderPosition);
        Vec2 chargeStart = GetAveragePosition(chargingPeer);
        Vec2 holdStart = GetAveragePosition(peer);
        DateTime readyTime = DateTime.UtcNow;
        SetReady(mission, Captains[requiredCount - 1]);
        foreach (bool wait in WaitUntil("round started", 60, () => round.IsRoundInProgress))
        {
            yield return wait;
        }

        Report((DateTime.UtcNow - readyTime).TotalSeconds < 5, "round starts once 80% of the captains are ready",
            $"{requiredCount} ready out of {Captains.Count}, after {(DateTime.UtcNow - readyTime).TotalSeconds:0.0}s");
        foreach (bool wait in Wait(4))
        {
            yield return wait;
        }

        Report(GetAveragePosition(chargingPeer).Distance(chargeStart) > 5f, "formation charges once the round starts", $"{GetAveragePosition(chargingPeer).Distance(chargeStart):0.0}m");
        Report(advancingPeer.ControlledFormation.GetReadonlyMovementOrderReference().OrderType == OrderType.Advance
               && attackersZone.ToLocalPosition(GetAveragePosition(advancingPeer)).y > attackersZone.ToLocalPosition(advancingStart).y + 5f,
            "formation advances once the round starts", $"{GetAveragePosition(advancingPeer).Distance(advancingStart):0.0}m");
        Report(GetAngle(facingPeer.ControlledFormation.Direction, attackersZone.Direction) > 10f, "formation faces the enemy soldiers once the round starts",
            $"{GetAngle(facingPeer.ControlledFormation.Direction, attackersZone.Direction):0}°, enemy at {GetEnemyAngle():0}°");
        Report(GetAveragePosition(peer).Distance(holdStart) < 3f, "formation holds its place once the round starts", $"moved {GetAveragePosition(peer).Distance(holdStart):0.0}m");
        Report(late.ControlledAgent != null, "late player spawns once the round starts");
        mission.KillAgentCheat(victim);
        Report(!victim.IsActive(), "soldiers can die again");

        int roundCount = round.RoundCount;
        foreach (Agent agent in mission.Agents.Where(a => a.IsHuman && a.Team == mission.DefenderTeam).ToArray())
        {
            mission.KillAgentCheat(agent);
        }

        foreach (bool wait in WaitUntil("next deployment", 60, () => round.RoundCount > roundCount && deployment.IsActive && peer.ControlledAgent != null))
        {
            yield return wait;
        }

        Report(round.RemainingRoundTime > 140f, "next deployment is as long", $"{round.RemainingRoundTime:0}s left");
        Vec2 placedAgain = deployment.GetZone(peer.Team)!.ToLocalPosition(peer.ControlledFormation.OrderPosition);
        Report(placedAgain.Distance(placed) < 3f, "formation starts where it was placed in the last round", $"{placedAgain.Distance(placed):0.0}m from it");
        Report(GetBots(peer).All(IsInZone), "its soldiers too");
        Report(GetAveragePosition(advancingPeer).Distance(advancingStart) < 3f, "advancing formation starts where it was placed too",
            $"{GetAveragePosition(advancingPeer).Distance(advancingStart):0.0}m from it");
        Report(Math.Abs(advancingPeer.ControlledFormation.Width - advancingWidth) < 0.1f, "and as wide",
            $"{advancingWidth:0.00}m -> {advancingPeer.ControlledFormation.Width:0.00}m");

        foreach (bool wait in EndDeployment(mission))
        {
            yield return wait;
        }

        GameNetwork.HandleConsoleCommand("crpg_captain_deployment_duration 0");
        roundCount = round.RoundCount;
        foreach (Agent agent in mission.Agents.Where(a => a.IsHuman && a.Team == mission.DefenderTeam).ToArray())
        {
            mission.KillAgentCheat(agent);
        }

        bool wasDeploymentActive = false;
        foreach (bool wait in WaitUntil("round without deployment", 60, () =>
                 {
                     wasDeploymentActive |= round.RoundCount > roundCount && deployment.IsActive;
                     return round.RoundCount > roundCount && round.IsRoundInProgress && peers.All(p => p.ControlledAgent != null);
                 }))
        {
            yield return wait;
        }

        Report(!wasDeploymentActive && !mission.DisableDying, "no deployment with a duration of 0");
        peer.ControlledFormation.SetMovementOrder(MovementOrder.MovementOrderCharge);
        Vec2 chargeWithoutDeployment = GetAveragePosition(peer);
        foreach (bool wait in Wait(5))
        {
            yield return wait;
        }

        Report(GetAveragePosition(peer).Distance(chargeWithoutDeployment) > 5f, "bots move right away", $"{GetAveragePosition(peer).Distance(chargeWithoutDeployment):0.0}m");

        // Players only watch, so there is nobody to wait for.
        GameNetwork.HandleConsoleCommand("crpg_captain_deployment_duration 150");
        foreach (NetworkCommunicator captain in Captains.Append(late))
        {
            SetTeam(captain, mission.SpectatorTeam);
        }

        roundCount = round.RoundCount;
        foreach (Agent agent in mission.Agents.Where(a => a.IsHuman).ToArray())
        {
            mission.KillAgentCheat(agent);
        }

        foreach (bool wait in WaitUntil("round without captains", 60, () => round.RoundCount > roundCount))
        {
            yield return wait;
        }

        DateTime emptyRoundTime = DateTime.UtcNow;
        while (!round.IsRoundInProgress && (DateTime.UtcNow - emptyRoundTime).TotalSeconds < 10)
        {
            yield return true;
        }

        Report(round.IsRoundInProgress, "it doesn't wait for anybody", $"after {(DateTime.UtcNow - emptyRoundTime).TotalSeconds:0.0}s");
    }

    /// <summary>
    /// Places a narrow formation all along the edges of the zone, turned so that it has to be moved inside, and counts how many
    /// times half of its soldiers are on top of another one.
    /// </summary>
    private static IEnumerable<bool> PlaceAlongTheEdges(Mission mission, Team team, MissionPeer peer, List<string> piles, Action onPlaced)
    {
        const float step = 2.5f;
        const float width = 4f;
        CaptainDeploymentZone zone = mission.GetMissionBehavior<CrpgCaptainDeploymentServer>().GetZone(team)!;
        var orders = team.GetOrderControllerOf(peer.ControlledAgent);
        orders.SelectAllFormations();
        float x = zone.Width / 2;
        float y = zone.Depth / 2;
        foreach (var (edge, begin, end) in new[]
                 {
                     ("front", new Vec2(-x + width, y), new Vec2(-x, y)),
                     ("rear", new Vec2(-x, -y), new Vec2(-x + width, -y)),
                     ("left", new Vec2(-x, -y + width), new Vec2(-x, -y)),
                     ("right", new Vec2(x, -y), new Vec2(x, -y + width)),
                 })
        {
            Vec2 move = edge is "front" or "rear" ? new Vec2(step, 0f) : new Vec2(0f, step);
            for (int i = 0; zone.Contains(zone.ToMapPosition(begin + move * i)) && zone.Contains(zone.ToMapPosition(end + move * i)); i += 1)
            {
                WorldPosition beginPosition = CaptainFormationLayout.CreateWorldPosition(zone.ToMapPosition(begin + move * i));
                if (beginPosition.GetNavMesh() == UIntPtr.Zero)
                {
                    continue; // Clients can't start an order where nobody can walk.
                }

                orders.SetOrder(OrderType.ArrangementLine);
                orders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, beginPosition, CaptainFormationLayout.CreateWorldPosition(zone.ToMapPosition(end + move * i)));
                orders.SetOrder(OrderType.ArrangementLoose);
                yield return true;
                yield return true;
                onPlaced();
                var bots = GetBots(peer);
                int piledCount = bots.Count(b => bots.Any(o => o != b && o.Position.AsVec2.Distance(b.Position.AsVec2) < 0.2f));
                if (piledCount > bots.Count / 2)
                {
                    piles.Add($"{team.Side} {edge} {i}: {piledCount}/{bots.Count}");
                }
            }
        }
    }

    private static void SetReady(Mission mission, NetworkCommunicator captain)
    {
        ReflectionHelper.InvokeMethod(mission.GetMissionBehavior<CrpgCaptainDeploymentServer>(), "HandleSetCaptainReady",
            new object[] { captain, new SetCaptainReady { IsReady = true } });
    }

    /// <summary>All the captains are ready as soon as they spawn, so the round starts.</summary>
    private static IEnumerable<bool> EndDeployment(Mission mission)
    {
        var round = mission.GetMissionBehavior<MultiplayerRoundController>();
        return WaitUntil("round started", 60, () =>
        {
            Captains.ForEach(c => SetReady(mission, c));
            return round.IsRoundInProgress;
        });
    }

    /// <summary>All the captains have 8 formations of different troops from the next round.</summary>
    private static void GiveFormations()
    {
        GameNetwork.HandleConsoleCommand($"crpg_controlled_bots_count {LoadTestBots}");
        for (int i = 0; i < Captains.Count; i += 1)
        {
            CrpgUser user = Captains[i].GetComponent<CrpgPeer>().User!;
            user.CaptainFormations = Enumerable.Range(1, 8).Select(number => new CrpgCaptainFormation
            {
                Number = number,
                Share = number == 1 ? 30 : 10,
                PresetName = Loadouts[(i + number) % Loadouts.Length].name,
                Characteristics = new CrpgCharacterCharacteristics
                {
                    // So that the bots of each formation can be told apart.
                    Attributes = new CrpgCharacterAttributes { Strength = 10 + number, Agility = 12 },
                    Skills = user.Character.Characteristics.Skills,
                    WeaponProficiencies = user.Character.Characteristics.WeaponProficiencies,
                },
                EquippedItems = CreateItems(Loadouts[(i + number) % Loadouts.Length].weapons),
            }).ToArray();
        }
    }

    private static NetworkCommunicator AddPlayer(int i)
    {
        PlayerId id = new((byte)PlayerIdProvidedTypes.Steam, 0, 76561190000000000UL + (ulong)i);
        // Any height accepted by CrpgUserManagerServer.
        BodyProperties body = new(new DynamicBodyProperties(30f, 0.5f, 0.5f), new StaticBodyProperties(0, 0, 0, 0, 0, 0, 0, 30UL << 19));
        PlayerData data = new();
        data.FillWith(id, id, body, false, string.Empty, 0, string.Empty, $"FakeCaptain{i}", i, string.Empty, Array.Empty<string>(), null, 0, string.Empty, 0, Array.Empty<PlayerStatsBase>(), false, false);
        PlayerConnectionInfo connection = new(id) { Name = $"FakeCaptain{i}" };
        connection.AddParameter("PlayerData", data);
        connection.AddParameter("UsedCosmetics", new Dictionary<int, List<int>>());
        var peer = (NetworkCommunicator)GameNetwork.AddNewPlayerOnServer(connection, false, false, false);
        peer.VirtualPlayer.BodyProperties = body;
        GameNetwork.ClientFinishedLoading(peer);
        return peer;
    }

    private static void SetTeam(NetworkCommunicator peer, Team team)
    {
        Mission.Current.GetMissionBehavior<CrpgTeamSelectServerComponent>().ChangeTeamServer(peer, team);
    }

    private static void Equip(NetworkCommunicator peer, string[] weapons, string? horse = null)
    {
        List<CrpgEquippedItem> items = CreateItems(weapons);
        if (horse != null)
        {
            items.Add(CreateItem(CrpgItemSlot.Mount, horse));
        }

        peer.GetComponent<CrpgPeer>().User!.Character.EquippedItems = items;
    }

    private static List<CrpgEquippedItem> CreateItems(string[] weapons)
    {
        return weapons
            .Select((w, i) => CreateItem(Equipment.IsItemFitsToSlot(EquipmentIndex.Weapon0, MBGetItem(w)) ? CrpgItemSlot.Weapon0 + i : CrpgItemSlot.WeaponExtra, w))
            .ToList();
    }

    private static CrpgEquippedItem CreateItem(CrpgItemSlot slot, string itemId)
    {
        return new CrpgEquippedItem { Slot = slot, UserItem = new CrpgUserItem { Id = 1, ItemId = itemId } };
    }

    private static IEnumerable<ItemObject> MBObjectManagerItems() => TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>();

    private static string GetHorseId() => MBObjectManagerItems().First(i => i.StringId.StartsWith("crpg_") && i.HorseComponent is { IsRideable: true }).StringId;

    private static ItemObject MBGetItem(string id) => TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObject<ItemObject>(id);

    private static List<Agent> GetBots(MissionPeer peer) => Mission.Current.Agents.Where(a => a.OwningAgentMissionPeer == peer && a.IsActive()).ToList();

    private static List<WeaponClass> GetWeaponClasses(Agent agent)
    {
        return Enumerable.Range(0, 5)
            .Select(i => agent.SpawnEquipment[(EquipmentIndex)i].Item?.PrimaryWeapon.WeaponClass ?? WeaponClass.Undefined)
            .Where(c => c != WeaponClass.Undefined)
            .ToList();
    }

    private static Vec2 GetAveragePosition(MissionPeer peer) => Average(GetBots(peer));

    private static Vec2 GetAverageOf(this Mission mission, Team team) => Average(mission.Agents.Where(a => a.IsHuman && a.Team == team).ToList());

    private static Vec2 Average(List<Agent> agents)
    {
        Vec2 sum = Vec2.Zero;
        foreach (Agent agent in agents)
        {
            sum += agent.Position.AsVec2;
        }

        return sum * (1f / Math.Max(agents.Count, 1));
    }

    private static IEnumerable<bool> Wait(float seconds)
    {
        // Not the mission time because it's stopped while the server is empty.
        DateTime end = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < end)
        {
            yield return true;
        }
    }

    private static IEnumerable<bool> WaitUntil(string name, float timeout, Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(timeout);
        while (!condition())
        {
            if (DateTime.UtcNow > end)
            {
                throw new TimeoutException($"{name}: not after {timeout}s");
            }

            yield return true;
        }

        Report(true, name);
    }

    private static void Report(bool success, string name, string details = "") => Write($"{(success ? "PASS" : "FAIL")} {name}{(details.Length == 0 ? "" : ": " + details)}");

    private static void Write(string line)
    {
        Debug.Print($"[captain test] {line}", color: Debug.DebugColor.Green);
        File.AppendAllText(ResultsPath!, string.Format(CultureInfo.InvariantCulture, "{0}\n", line));
    }

    private static string[] ParseLaunchArguments()
    {
        return Environment.GetCommandLineArgs().SkipWhile(a => a != LaunchArgument).Skip(1).Take(3).ToArray();
    }

    private class CombatRecorder : MissionLogic
    {
        private readonly Dictionary<string, (int shots, int hits, int blocked, int kills)> _statsByWeapon = new();

        public void Reset() => _statsByWeapon.Clear();

        public (int shots, int hits, int blocked, int kills) GetStats(string[] weapons)
        {
            return _statsByWeapon.TryGetValue(GetKey(weapons), out var stats) ? stats : default;
        }

        public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
        {
            Record(shooterAgent, shots: 1);
        }

        public override void OnScoreHit(Agent affectedAgent, Agent affectorAgent, WeaponComponentData attackerWeapon, bool isBlocked, bool isSiegeEngineHit, in Blow blow, in AttackCollisionData collisionData, float damagedHp, float hitDistance, float shotDifficulty)
        {
            if (attackerWeapon != null)
            {
                Record(affectorAgent, hits: isBlocked ? 0 : 1, blocked: isBlocked ? 1 : 0, usage: attackerWeapon);
            }
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            Record(affectorAgent, kills: 1);
        }

        private static string GetKey(IEnumerable<string> weapons) => string.Join("+", weapons.OrderBy(w => w));

        /// <summary>Only counts what is done with the first weapon of the loadout, not with a sidearm or a fist.</summary>
        private void Record(Agent? agent, int shots = 0, int hits = 0, int blocked = 0, int kills = 0, WeaponComponentData? usage = null)
        {
            if (agent == null || !agent.IsHuman || !agent.IsAIControlled)
            {
                return;
            }

            string[] weapons = Enumerable.Range(0, 5)
                .Select(i => agent.SpawnEquipment[(EquipmentIndex)i].Item?.StringId.Replace("captain_", "crpg_"))
                .OfType<string>()
                .ToArray();
            string key = GetKey(weapons);
            string? tested = Loadouts.Select(l => l.weapons).FirstOrDefault(w => GetKey(w) == key)?[0];
            if (tested == null || (usage != null && MBGetItem(tested).WeaponComponent.Weapons.All(w => w.WeaponClass != usage.WeaponClass && w.AmmoClass != usage.WeaponClass)))
            {
                return;
            }

            _statsByWeapon.TryGetValue(key, out var stats);
            _statsByWeapon[key] = (stats.shots + shots, stats.hits + hits, stats.blocked + blocked, stats.kills + kills);
        }
    }
}

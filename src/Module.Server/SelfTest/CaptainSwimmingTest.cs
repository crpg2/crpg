using System.Globalization;
using Crpg.Module.Helpers;
using Crpg.Module.Modes.Captain.Ai;
using Crpg.Module.Modes.Captain.Deployment;
using Crpg.Module.Modes.Captain.TopDown;
using NetworkMessages.FromClient;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace Crpg.Module.SelfTest;

/// <summary>
/// Gives orders to formations with deep water between them and where they have to go, and checks that they carry them out.
/// Needs a map with water deep enough to swim, and a river for the last enemies. The pools of Howling Meadow are enough for the rest.
/// </summary>
internal class CaptainSwimmingTest
{
    /// <summary>The game makes agents swim from about 1.3 m.</summary>
    private const float SwimDepth = 1.4f;
    private const float StandDepth = 1.1f;
    private const float DryDepth = 0.5f;
    private const float MinSwimDistance = 3f;
    private const float FormationWidth = 12f;

    /// <summary>How far from their place soldiers can be: the formation closes the gaps of those who are still coming.</summary>
    private const float PlaceTolerance = 3f;
    private const float LogInterval = 5f;

    /// <summary>In a row, in seconds. Crossing 25 m takes about 30 s.</summary>
    private const float MaxSwimTime = 60f;
    private const int MaxFormationLines = 3;
    private const int MinSwimmers = 10;
    private const float MinAwayDistance = 130f;
    private const int Survivors = 3;

    /// <summary>From the middle of the water to the formations, on both sides.</summary>
    private static readonly float[] SideDistances = { 32f, 20f, 14f };

    private readonly Mission _mission;
    private readonly MissionPeer[] _captains;
    private readonly Action<bool, string, string> _report;
    private readonly Action<string> _write;
    private readonly HitRecorder _hits = new();
    private readonly Dictionary<Agent, float> _swimTimes = new();
    private readonly HashSet<Agent> _swimmersSeen = new();
    private readonly Random _random = new(1);
    private Vec2 _middle;
    private Vec2 _direction;
    private float _halfWidth;
    private float _sideDistance;
    private bool _isMounted;
    private float _maxSwimTime;
    private MissionPeer[] _attackers = Array.Empty<MissionPeer>();
    private MissionPeer[] _defenders = Array.Empty<MissionPeer>();

    public CaptainSwimmingTest(Mission mission, IEnumerable<MissionPeer> captains, Action<bool, string, string> report, Action<string> write)
    {
        _mission = mission;
        _captains = captains.ToArray();
        _report = report;
        _write = write;
    }

    /// <param name="variant">
    /// 1: move across, 2: charge enemies who wait on the other side, 3: both teams charge each other, 4: other orders in the middle
    /// of the water, 5: follow the captain across, 6: stop in the middle of the water, 7: move across with the main captains in the
    /// ranks, 8: the last enemies meet in the water, 9: like 3 with 800 bots who can't die, 10: like 1 with horses,
    /// 11: the orders sent by the client of a player, in all arrangements, to draw a line on the other side then to charge back,
    /// 12: like 1 to the edge of the water, with the first rank where it can barely stand.
    /// 100 more: without the swimming of cRPG.
    /// </param>
    public IEnumerable<bool> Run(int variant)
    {
        int number = variant % 100;
        _mission.DisableDying = number is not 3 and not 8;
        _mission.AddMissionBehavior(_hits);
        if (variant > 100)
        {
            _mission.RemoveMissionBehavior(_mission.GetMissionBehavior<CrpgCaptainSwimmingServer>());
        }

        FindCrossing();
        int maxFormations = MaxFormationLines * GetFormationsPerLine();
        _attackers = _captains.Where(c => c.Team == _mission.AttackerTeam).Take(maxFormations).ToArray();
        _defenders = _captains.Where(c => c.Team == _mission.DefenderTeam).Take(maxFormations).ToArray();
        PlaceAway(_captains.Except(_attackers).Except(number is 2 or 3 or 8 or 9 ? _defenders : Array.Empty<MissionPeer>()).ToArray());
        PlaceTeam(_attackers, -_sideDistance, _direction);
        _isMounted = _attackers[0].ControlledAgent.HasMount;
        IEnumerable<bool> steps = number switch
        {
            1 or 10 => TestMove(),
            2 => TestCharge(),
            3 => TestBattle(),
            4 => TestNewOrders(),
            5 => TestFollow(),
            6 => TestStop(),
            7 => TestMainCaptains(),
            8 => TestLastSurvivors(),
            9 => TestLoad(),
            11 => TestOrdersOfPlayers(),
            12 => TestEdge(),
            _ => throw new ArgumentException($"Unknown variant {variant}"),
        };
        foreach (bool wait in steps)
        {
            yield return wait;
        }
    }

    private static Formation GetFormation(MissionPeer captain) => captain.ControlledFormation;

    private static IEnumerable<Agent> GetBots(MissionPeer captain)
    {
        return Mission.Current.Agents.Where(a => a.IsHuman && a.IsActive() && a.IsAIControlled && a.Formation == GetFormation(captain));
    }

    private static void Teleport(Agent agent, Vec2 position, Vec2 direction)
    {
        agent.TeleportToPosition(CaptainFormationLayout.CreateWorldPosition(position).GetGroundVec3());
        agent.SetMovementDirection(in direction);
        agent.LookDirection = direction.ToVec3();
    }

    private static string Format(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private IEnumerable<bool> TestMove()
    {
        OrderMove(_attackers, _sideDistance);
        foreach (bool wait in Watch(90f, () => _attackers.All(HasArrived)))
        {
            yield return wait;
        }

        foreach (MissionPeer captain in _attackers)
        {
            ReportArrival(captain, "goes to its place on the other side");
        }

        ReportSwimmers();
    }

    private IEnumerable<bool> TestCharge()
    {
        PlaceTeam(_defenders, _sideDistance, -_direction);
        foreach (Agent agent in _defenders.SelectMany(GetBots))
        {
            agent.SetIsAIPaused(true);
        }

        foreach (MissionPeer captain in _attackers)
        {
            GetFormation(captain).SetMovementOrder(MovementOrder.MovementOrderCharge);
        }

        // Archers use their ammo first.
        foreach (bool wait in Watch(130f, () => false))
        {
            yield return wait;
        }

        ReportCharge(side: 1);
        ReportSwimmers();
    }

    private IEnumerable<bool> TestBattle()
    {
        PlaceTeam(_defenders, _sideDistance, -_direction);
        OrderCharge();
        int start = CountAlive(_attackers) + CountAlive(_defenders);
        foreach (bool wait in Watch(240f, () => CountAlive(_attackers) == 0 || CountAlive(_defenders) == 0))
        {
            yield return wait;
        }

        int attackers = CountAlive(_attackers);
        int defenders = CountAlive(_defenders);
        _report(Math.Min(attackers, defenders) == 0, "a team wins when both charge", $"{attackers} attackers and {defenders} defenders left out of {start}");
        ReportSwimmers();
    }

    private void ReportCharge(int side)
    {
        foreach (MissionPeer captain in _attackers)
        {
            Agent[] bots = GetBots(captain).ToArray();
            int fighting = bots.Count(a => _hits.LastHits.ContainsKey(a));
            MovementOrder.MovementOrderEnum order = GetFormation(captain).GetReadonlyMovementOrderReference().OrderEnum;
            bool isRanged = captain.ControlledAgent.SpawnEquipment[EquipmentIndex.Weapon0].Item.PrimaryWeapon.IsRangedWeapon;
            int across = bots.Count(b => GetSide(b) * side > 0f);
            _report(
                order == MovementOrder.MovementOrderEnum.Charge && fighting >= bots.Length * 0.8f && (isRanged || across == bots.Length),
                $"formation {GetFormation(captain).Index} keeps charging on the other side",
                Format($"{fighting}/{bots.Length} bots hit an enemy, {across} went across, {bots.Count(b => b.IsInWater())} in the water, order {order}{(isRanged ? ", ranged" : string.Empty)}"));
        }
    }

    private static int CountAlive(IEnumerable<MissionPeer> captains) => captains.Sum(c => GetBots(c).Count());

    private void OrderCharge()
    {
        foreach (MissionPeer captain in _attackers.Concat(_defenders))
        {
            GetFormation(captain).SetMovementOrder(MovementOrder.MovementOrderCharge);
        }
    }

    private IEnumerable<bool> TestMainCaptains()
    {
        var topDown = _mission.GetMissionBehavior<CrpgCaptainTopDownServer>();
        List<Agent> mainCaptains = new();
        foreach (MissionPeer captain in _attackers)
        {
            NetworkCommunicator player = captain.GetNetworkPeer();
            CaptainCharacters characters = topDown.GetCharacters(captain)!;
            ReflectionHelper.InvokeMethod(topDown, "HandleSetCaptainTopDownView", new object[] { player, new SetCaptainTopDownView { IsOpen = true } });
            Agent subcaptain = characters.Subcaptains[GetFormation(captain)];
            ReflectionHelper.InvokeMethod(topDown, "HandlePlayCaptainCharacter", new object[] { player, new PlayCaptainCharacter { AgentIndex = subcaptain.Index } });
            mainCaptains.Add(characters.MainCaptain);
        }

        _report(mainCaptains.All(c => c.IsAIControlled && c.Formation != null), "main captains are in the ranks", string.Empty);
        foreach (bool wait in TestMove())
        {
            yield return wait;
        }

        int arrived = mainCaptains.Count(c => !c.IsInWater() && GetDistanceToPlace(c) < PlaceTolerance);
        _report(arrived == mainCaptains.Count, "main captains go across with their formation", $"{arrived}/{mainCaptains.Count}");
    }

    private IEnumerable<bool> TestLastSurvivors()
    {
        // Nobody is on land. The next ones and the players wait in the water, out of reach.
        const int attempts = 3;
        Agent[][] teams = new[] { _attackers, _defenders }
            .Select(captains => captains.SelectMany(GetBots)
                .Where(b => !b.SpawnEquipment[EquipmentIndex.Weapon0].Item.PrimaryWeapon.IsRangedWeapon)
                .Take(attempts * Survivors).ToArray())
            .ToArray();
        int waiting = 0;
        foreach (Agent agent in _mission.Agents.Where(a => a.IsHuman).ToArray())
        {
            if (agent.IsAIControlled && !teams.Any(t => t.Contains(agent)))
            {
                agent.FadeOut(true, true);
                continue;
            }

            if (agent.IsAIControlled)
            {
                agent.SetIsAIPaused(true);
            }

            Teleport(agent, _middle + _direction.RightVec() * (_halfWidth - waiting), _direction);
            waiting += 1;
        }

        for (int attempt = 1; attempt <= attempts; attempt += 1)
        {
            Agent[][] survivors = teams.Select(t => t.Skip((attempt - 1) * Survivors).Take(Survivors).ToArray()).ToArray();
            for (int i = 0; i < 2 * Survivors; i += 1)
            {
                int side = i < Survivors ? -1 : 1;
                Agent bot = survivors[i / Survivors][i % Survivors];
                bot.SetIsAIPaused(false);
                bot.Formation.SetMovementOrder(MovementOrder.MovementOrderCharge);
                Teleport(bot, _middle + _direction * (side * (MinSwimDistance / 2f)) + _direction.RightVec() * ((i % Survivors) * 3f - _halfWidth), _direction * -side);
            }

            bool HasWinner() => survivors.Any(s => s.All(a => !a.IsActive()));
            foreach (bool wait in Watch(120f, HasWinner))
            {
                yield return wait;
            }

            _report(HasWinner(), $"the last enemies fight, {attempt}", string.Join(" against ", survivors.Select(s => $"{s.Count(a => a.IsActive())} ({s.Count(a => a.IsActive() && a.IsInWater())} swimming)")));
            foreach (Agent agent in survivors.SelectMany(s => s).Where(a => a.IsActive()))
            {
                agent.FadeOut(true, true);
            }
        }
    }

    private IEnumerable<bool> TestLoad()
    {
        PlaceTeam(_defenders, _sideDistance, -_direction);
        OrderCharge();
        foreach (bool wait in Watch(20f, () => false))
        {
            yield return wait;
        }

        foreach (MissionPeer captain in _attackers.Concat(_defenders))
        {
            GetFormation(captain).SetMovementOrder(MovementOrder.MovementOrderStop);
        }

        _write("stop");
        foreach (bool wait in Watch(10f, () => false))
        {
            yield return wait;
        }

        OrderCharge();
        foreach (bool wait in Watch(50f, () => false))
        {
            yield return wait;
        }

        ReportSwimmers();
    }

    private IEnumerable<bool> TestOrdersOfPlayers()
    {
        OrderType[] arrangements =
        {
            OrderType.ArrangementLine, OrderType.ArrangementCloseOrder, OrderType.ArrangementLoose, OrderType.ArrangementCircular,
            OrderType.ArrangementSchiltron, OrderType.ArrangementVee, OrderType.ArrangementColumn, OrderType.ArrangementScatter,
        };
        for (int i = 0; i < _attackers.Length; i += 1)
        {
            Vec2 place = GetPlace(i, _attackers.Length, _sideDistance);
            Vec2 halfLine = _direction.RightVec() * (FormationWidth / 2f - 1f);
            Send(_attackers[i], "SelectFormation", new SelectFormation(GetFormation(_attackers[i]).Index));
            Send(_attackers[i], "ApplyOrder", new ApplyOrder(arrangements[i % arrangements.Length]));
            Send(_attackers[i], "ApplyOrderWithTwoPositions", new ApplyOrderWithTwoPositions(
                OrderType.MoveToLineSegment,
                CaptainFormationLayout.CreateWorldPosition(place - halfLine).GetGroundVec3(),
                CaptainFormationLayout.CreateWorldPosition(place + halfLine).GetGroundVec3()));
        }

        foreach (bool wait in Watch(90f, () => _attackers.All(HasArrived)))
        {
            yield return wait;
        }

        foreach (MissionPeer captain in _attackers)
        {
            ReportArrival(captain, $"goes to the line drawn on the other side, {GetFormation(captain).ArrangementOrder.OrderEnum}");
        }

        PlaceTeam(_defenders, -_sideDistance, _direction);
        foreach (MissionPeer captain in _attackers)
        {
            Send(captain, "ApplyOrder", new ApplyOrder(OrderType.Charge));
        }

        foreach (bool wait in Watch(130f, () => false))
        {
            yield return wait;
        }

        ReportCharge(side: -1);
        ReportSwimmers();
    }

    private IEnumerable<bool> TestEdge()
    {
        for (int i = 0; i < _attackers.Length; i += 1)
        {
            // A bit less deep for each formation.
            float depth = StandDepth - 0.02f * (i + 1);
            Vec2 middle = GetPlace(i % GetFormationsPerLine(), GetFormationsPerLine(), 0f);
            float side = Enumerable.Range(0, 400).Select(y => y * 0.1f).First(y => GetDepth(middle + _direction * y) < depth);
            new CaptainFormationLayout
            {
                Position = middle + _direction * side,
                Direction = -_direction,
                Width = FormationWidth - 2f,
                UnitSpacing = 1,
                Arrangement = ArrangementOrder.ArrangementOrderEnum.Line,
            }.ApplyTo(GetFormation(_attackers[i]));
        }

        foreach (bool wait in Watch(90f, () => _attackers.All(HasArrived)))
        {
            yield return wait;
        }

        foreach (MissionPeer captain in _attackers)
        {
            ReportArrival(captain, "goes to the edge of the water");
        }

        ReportSwimmers();
    }

    /// <summary>What the server does when it receives this message from the client of the captain.</summary>
    private void Send(MissionPeer captain, string name, GameNetworkMessage message)
    {
        var network = _mission.GetMissionBehavior<MissionNetworkComponent>();
        ReflectionHelper.InvokeMethod(network, $"HandleClientEvent{name}", new object[] { captain.GetNetworkPeer(), message });
    }

    private IEnumerable<bool> TestNewOrders()
    {
        OrderMove(_attackers, _sideDistance);
        foreach (bool wait in Watch(30f, () => CountSwimmers() > MinSwimmers))
        {
            yield return wait;
        }

        // Back for half of them, and a place further on the other side for the others.
        _report(CountSwimmers() > MinSwimmers, "formations are swimming", $"{CountSwimmers()} bots");
        OrderMove(_attackers.Where((_, i) => i % 2 == 0).ToArray(), -_sideDistance);
        OrderMove(_attackers.Where((_, i) => i % 2 == 1).ToArray(), _sideDistance + 8f);
        foreach (bool wait in Watch(90f, () => _attackers.All(HasArrived)))
        {
            yield return wait;
        }

        foreach (MissionPeer captain in _attackers)
        {
            ReportArrival(captain, "goes to its new place");
        }

        ReportSwimmers();
    }

    private IEnumerable<bool> TestFollow()
    {
        MissionPeer[] captains = _attackers;
        for (int i = 0; i < captains.Length; i += 1)
        {
            Teleport(captains[i].ControlledAgent, GetPlace(i, captains.Length, _sideDistance), _direction);
            GetFormation(captains[i]).SetMovementOrder(MovementOrder.MovementOrderFollow(captains[i].ControlledAgent));
        }

        foreach (bool wait in Watch(75f, () => false))
        {
            yield return wait;
        }

        foreach (MissionPeer captain in captains)
        {
            Agent[] bots = GetBots(captain).ToArray();
            float distance = bots.Average(b => b.Position.AsVec2.Distance(captain.ControlledAgent.Position.AsVec2));
            _report(
                bots.All(b => GetSide(b) > 0f && !b.IsInWater()) && distance < 15f,
                $"formation {GetFormation(captain).Index} follows its captain to the other side",
                Format($"{bots.Count(b => GetSide(b) > 0f)}/{bots.Length} bots across, {distance:0.0} m from the captain on average"));
        }

        ReportSwimmers();
    }

    private IEnumerable<bool> TestStop()
    {
        OrderMove(_attackers, _sideDistance);
        foreach (bool wait in Watch(30f, () => CountSwimmers() > MinSwimmers))
        {
            yield return wait;
        }

        _report(CountSwimmers() > MinSwimmers, "formations are swimming", $"{CountSwimmers()} bots");
        foreach (MissionPeer captain in _attackers)
        {
            GetFormation(captain).SetMovementOrder(MovementOrder.MovementOrderStop);
        }

        foreach (bool wait in Watch(30f, () => false))
        {
            yield return wait;
        }

        _report(CountSwimmers() == 0, "swimmers ordered to stop go to the closest bank", $"{CountSwimmers()} bots in the water");
        OrderMove(_attackers, _sideDistance);
        foreach (bool wait in Watch(90f, () => _attackers.All(HasArrived)))
        {
            yield return wait;
        }

        foreach (MissionPeer captain in _attackers)
        {
            ReportArrival(captain, "goes across after a stop");
        }

        ReportSwimmers();
    }

    private void ReportArrival(MissionPeer captain, string what)
    {
        Formation formation = GetFormation(captain);
        Agent[] bots = GetBots(captain).ToArray();
        float[] distances = bots.Select(GetDistanceToPlace).ToArray();
        MovementOrder.MovementOrderEnum order = formation.GetReadonlyMovementOrderReference().OrderEnum;
        int scripted = bots.Count(b => !IsPlaceInDeepWater(b) && b.GetScriptedFlags().HasAnyFlag(Agent.AIScriptedFrameFlags.GoToPosition));
        _report(
            HasArrived(captain) && order == MovementOrder.MovementOrderEnum.Move && scripted == 0,
            $"formation {formation.Index} {what}",
            Format($"{distances.Count(d => d < PlaceTolerance)}/{bots.Length} bots in their place, {distances.Average():0.0} m from it on average, {distances.Max():0.0} at most, {bots.Count(b => b.IsInWater())} in the water, {bots.Count(IsPlaceInDeepWater)} places in deep water, {scripted} still scripted, order {order}"));
    }

    /// <summary>Without bots who really swam, the other checks prove nothing.</summary>
    private void ReportSwimmers()
    {
        _report(_isMounted ? _swimmersSeen.Count == 0 : _swimmersSeen.Count > MinSwimmers, _isMounted ? "horses walk under water" : "bots had to swim", $"{_swimmersSeen.Count} bots swam");
        _report(_maxSwimTime < MaxSwimTime, "nobody is stuck in the water", $"{_maxSwimTime.ToString("0", CultureInfo.InvariantCulture)} s in a row at most");
    }

    private bool HasArrived(MissionPeer captain) => GetBots(captain).All(b => IsInPlace(b) && (!b.IsInWater() || IsPlaceInDeepWater(b)));

    private bool IsInPlace(Agent bot) => GetDistanceToPlace(bot) < PlaceTolerance;

    /// <summary>Formations next to the water can have places in it. Their soldiers swim there, like they were ordered to.</summary>
    private bool IsPlaceInDeepWater(Agent bot) => GetDepth(bot.Formation.GetOrderPositionOfUnit(bot).AsVec2) > StandDepth;

    private float GetDistanceToPlace(Agent bot)
    {
        return bot.Formation.GetOrderPositionOfUnit(bot).AsVec2.Distance(bot.Position.AsVec2);
    }

    /// <summary>Negative on the side of the attackers.</summary>
    private float GetSide(Agent agent) => Vec2.DotProduct(agent.Position.AsVec2 - _middle, _direction);

    private int CountSwimmers() => _mission.Agents.Count(a => a.IsHuman && a.IsActive() && a.IsAIControlled && a.IsInWater());

    private IEnumerable<bool> Watch(float duration, Func<bool> isDone)
    {
        float start = _mission.CurrentTime;
        float nextLog = start;
        float last = start;
        float nextCheck = start;
        while (_mission.CurrentTime < start + duration)
        {
            yield return true;
            float now = _mission.CurrentTime;
            if (now < nextCheck)
            {
                continue;
            }

            nextCheck = now + 0.5f;
            Agent[] bots = _mission.Agents.Where(a => a.IsHuman && a.IsActive() && a.IsAIControlled).ToArray();
            foreach (Agent bot in bots)
            {
                bool isHolding = bot.Formation.GetReadonlyMovementOrderReference().MovementState == MovementOrder.MovementStateEnum.Hold;
                if (!bot.IsInWater() || (isHolding && IsInPlace(bot) && IsPlaceInDeepWater(bot)))
                {
                    _swimTimes.Remove(bot);
                    continue;
                }

                _swimmersSeen.Add(bot);
                _swimTimes[bot] = (_swimTimes.TryGetValue(bot, out float time) ? time : 0f) + now - last;
                _maxSwimTime = Math.Max(_maxSwimTime, bot.IsPaused ? 0f : _swimTimes[bot]);
            }

            last = now;
            if (now >= nextLog)
            {
                nextLog = now + LogInterval;
                Agent[] attackers = bots.Where(b => b.Team == _mission.AttackerTeam).ToArray();
                Agent[] defenders = bots.Where(b => b.Team == _mission.DefenderTeam).ToArray();
                int hitting = _hits.LastHits.Count(h => h.Key.IsActive() && h.Value > now - LogInterval);
                _write(Format($"  {now - start:0} s: attackers {attackers.Length}, {attackers.Count(b => b.IsInWater())} swimming, {attackers.Count(b => GetSide(b) > 0f)} across; defenders {defenders.Length}, {defenders.Count(b => b.IsInWater())} swimming, {defenders.Count(b => GetSide(b) < 0f)} across; {hitting} hit somebody"));
            }

            if (isDone())
            {
                yield break;
            }
        }
    }

    private void OrderMove(MissionPeer[] captains, float side)
    {
        MissionPeer[] attackers = _attackers;
        foreach (MissionPeer captain in captains)
        {
            Vec2 place = GetPlace(Array.IndexOf(attackers, captain), attackers.Length, side);
            GetFormation(captain).SetMovementOrder(MovementOrder.MovementOrderMove(CaptainFormationLayout.CreateWorldPosition(place)));
        }
    }

    private int GetFormationsPerLine() => Math.Max(1, (int)(2f * _halfWidth / FormationWidth));

    /// <summary>In as many lines as needed for the width of the water.</summary>
    private Vec2 GetPlace(int index, int count, float side)
    {
        int perLine = GetFormationsPerLine();
        float x = (index % perLine - (Math.Min(perLine, count) - 1) / 2f) * FormationWidth;
        float y = side + Math.Sign(side) * (index / perLine) * 8f;
        return _middle + _direction * y + _direction.RightVec() * x;
    }

    private void PlaceTeam(MissionPeer[] captains, float side, Vec2 direction)
    {
        for (int i = 0; i < captains.Length; i += 1)
        {
            Formation formation = GetFormation(captains[i]);
            Vec2 place = GetPlace(i, captains.Length, side);
            new CaptainFormationLayout
            {
                Position = place,
                Direction = direction,
                Width = FormationWidth - 2f,
                UnitSpacing = 1,
                Arrangement = ArrangementOrder.ArrangementOrderEnum.Line,
            }.ApplyTo(formation);
            List<(Agent agent, Vec2 position)> places = new();
            _mission.IsTeleportingAgents = true;
            formation.ApplyActionOnEachUnit(a =>
            {
                if (a.IsAIControlled && a.GetBaseFormationFrame(out WorldPosition position, out Vec2 _))
                {
                    places.Add((a, position.AsVec2));
                }
            });
            _mission.IsTeleportingAgents = false;
            places.ForEach(p => Teleport(p.agent, p.position, direction));
            Teleport(captains[i].ControlledAgent, place - direction * 4f, direction);
        }
    }

    /// <summary>Far from the crossing and from each other, and they don't do anything.</summary>
    private void PlaceAway(MissionPeer[] captains)
    {
        _mission.Scene.GetBoundingBox(out Vec3 min, out Vec3 max);
        List<Vec2> places = new();
        for (int attempt = 0; attempt < 30000 && places.Count < 1000; attempt += 1)
        {
            Vec2 position = new(MBMath.Lerp(min.x, max.x, (float)_random.NextDouble()), MBMath.Lerp(min.y, max.y, (float)_random.NextDouble()));
            if (position.Distance(_middle) > MinAwayDistance && IsDry(position))
            {
                places.Add(position);
            }
        }

        foreach (Agent agent in _mission.Agents.Where(a => a.IsHuman && captains.Any(c => GetFormation(c) == a.Formation)).ToArray())
        {
            if (agent.IsAIControlled)
            {
                agent.SetIsAIPaused(true);
            }

            Teleport(agent, places[_random.Next(places.Count)], _direction);
        }
    }

    private bool IsDry(Vec2 position)
    {
        WorldPosition worldPosition = CaptainFormationLayout.CreateWorldPosition(position);
        return _mission.IsPositionInsideBoundaries(position) && GetDepth(position) < DryDepth && worldPosition.GetNavMesh() != UIntPtr.Zero;
    }

    private float GetDepth(Vec2 position) => _mission.Scene.GetWaterLevel() - _mission.Scene.GetGroundHeightAtPosition(position.ToVec3(1000f));

    /// <summary>The widest place of the map with deep water all along, and ground on both sides.</summary>
    private void FindCrossing()
    {
        _mission.Scene.GetBoundingBox(out Vec3 min, out Vec3 max);
        List<Vec2> deepPositions = new();
        for (float x = min.x; x < max.x; x += 1.5f)
        {
            for (float y = min.y; y < max.y; y += 1.5f)
            {
                Vec2 position = new(x, y);
                if (_mission.IsPositionInsideBoundaries(position) && GetDepth(position) > SwimDepth
                    && CaptainFormationLayout.CreateWorldPosition(position).GetNavMesh() != UIntPtr.Zero)
                {
                    deepPositions.Add(position);
                }
            }
        }

        _write($"{deepPositions.Count} places to swim");
        foreach (float halfWidth in new[] { 72f, 48f, 36f, 24f, 12f, 6f, 3f, 0f })
        {
            foreach (float sideDistance in SideDistances)
            {
                for (int attempt = 0; attempt < Math.Min(deepPositions.Count * 16, 5000); attempt += 1)
                {
                    Vec2 middle = deepPositions[_random.Next(deepPositions.Count)];
                    Vec2 direction = Vec2.FromRotation((float)(_random.NextDouble() * Math.PI * 2));
                    if (!IsCrossing(middle, direction, halfWidth, sideDistance))
                    {
                        continue;
                    }

                    (_middle, _direction, _halfWidth, _sideDistance) = (middle, direction, halfWidth, sideDistance);
                    float depth = Enumerable.Range(-20, 41).Max(y => GetDepth(middle + direction * y));
                    int length = Enumerable.Range(-30, 61).Count(y => GetDepth(middle + direction * y) > 1.3f);
                    _write(Format($"crossing at ({middle.x:0}, {middle.y:0}), {2f * halfWidth:0} m wide, {length} m to swim, {depth:0.0} m deep, formations at {sideDistance:0} m"));
                    return;
                }
            }
        }

        throw new InvalidOperationException("No deep water to cross on this map");
    }

    private bool IsCrossing(Vec2 middle, Vec2 direction, float halfWidth, float sideDistance)
    {
        for (float x = -halfWidth; x <= halfWidth; x += 3f)
        {
            Vec2 center = middle + direction.RightVec() * x;
            if (!IsDry(center - direction * sideDistance) || !IsDry(center + direction * sideDistance)
                || GetDepth(center - direction * (MinSwimDistance / 2f)) < SwimDepth || GetDepth(center + direction * (MinSwimDistance / 2f)) < SwimDepth)
            {
                return false;
            }
        }

        return true;
    }

    private class HitRecorder : MissionLogic
    {
        /// <summary>When each bot last hit an enemy.</summary>
        public Dictionary<Agent, float> LastHits { get; } = new();

        public override void OnMeleeHit(Agent attacker, Agent victim, bool isCanceled, AttackCollisionData collisionData) => AddHit(attacker, victim);

        public override void OnMissileHit(Agent attacker, Agent victim, bool isCanceled, AttackCollisionData collisionData) => AddHit(attacker, victim);

        private void AddHit(Agent? attacker, Agent? victim)
        {
            if (attacker != null && victim != null && attacker.IsEnemyOf(victim))
            {
                LastHits[attacker] = Mission.CurrentTime;
            }
        }
    }
}

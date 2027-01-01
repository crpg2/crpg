using System.Globalization;
using Crpg.Module.Common;
using Crpg.Module.Common.BotShooting;
using Crpg.Module.Helpers;
using Crpg.Module.Modes.Captain;
using Crpg.Module.Modes.Captain.Deployment;
using Crpg.Module.Modes.Captain.Shooting;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.SelfTest;

/// <summary>
/// Measures from how far bots shoot. Nobody can die and the defenders don't do anything. The archers of the attackers hold their
/// position while the defenders are brought closer, or charge them.
/// </summary>
internal class CaptainShootingTest
{
    private const float StepDuration = 5f;
    private const float ChargeDuration = 75f;
    private const float AdvanceDuration = 110f;
    private const float ChargeStartDistance = 130f;
    private const float AdvanceStartDistance = 230f;
    private const float FormationWidth = 14f;
    private const float FieldHalfWidth = 50f;

    /// <summary>How far shots can be from what is expected: bots are updated 4 times per second, and need time to release.</summary>
    private const float Tolerance = 8f;
    private static readonly float[] Distances = { 450f, 400f, 350f, 300f, 250f, 200f, 150f, 120f, 90f, 60f, 40f, 25f, 15f };

    private readonly Mission _mission;
    private readonly (string name, NetworkCommunicator captain)[] _archers;
    private readonly Action<bool, string, string> _report;
    private readonly Action<string> _write;
    private readonly ShotRecorder _shots = new();
    private readonly Random _random = new(1);
    private Vec2 _origin;
    private Vec2 _direction;
    private float _length;

    public CaptainShootingTest(
        Mission mission,
        IEnumerable<(string name, NetworkCommunicator captain)> captains,
        Action<bool, string, string> report,
        Action<string> write)
    {
        _mission = mission;
        _archers = captains
            .Where(c => c.captain.GetComponent<MissionPeer>().Team == mission.AttackerTeam && c.captain.ControlledAgent.SpawnEquipment[EquipmentIndex.Weapon0].Item.PrimaryWeapon.IsRangedWeapon)
            .ToArray();
        _report = report;
        _write = write;
    }

    /// <param name="variant">1: auto, 2 to 4: the captain chose 100, 300 or 500 m, 5: auto with half the ammo, 6 and 7: charge with half and with all of it, 8 and 9: like 5 and 6, but without the rule about low ammo, 10 and 11: advance with 100 m chosen and on auto, 12: advance without any of the changes.</param>
    public IEnumerable<bool> Run(int variant)
    {
        int distance = variant switch { 2 or 10 => 100, 3 => 300, 4 => 500, _ => SetCaptainShootingDistance.AutomaticDistance };
        float ammoShare = variant is 5 or 6 or 8 or 9 ? 0.5f : 1f;
        bool isAdvancing = variant is 10 or 11 or 12;
        bool isCharging = variant is 6 or 7 or 9 || isAdvancing;
        float startDistance = isAdvancing ? AdvanceStartDistance : ChargeStartDistance;
        _mission.DisableDying = true;
        _mission.AddMissionBehavior(_shots);
        FindField(isCharging ? new[] { startDistance + 20f } : new[] { 480f, 430f, 380f, 330f, 280f }, isDry: isCharging);
        _write($"field of {_length:0} m, variant {variant}: range {distance}, {ammoShare:0%} ammo{(isAdvancing ? ", advancing" : isCharging ? ", charging" : string.Empty)}");

        BotShootingServer shooting = _mission.GetMissionBehavior<CrpgCaptainShootingServer>();
        if (variant is 8 or 9)
        {
            ((CrpgConstants)ReflectionHelper.GetField(shooting, "_constants")!).BotLowAmmoShare = 0f;
        }

        var spawningBehavior = (CrpgCaptainSpawningBehavior)_mission.GetMissionBehavior<SpawnComponent>().SpawningBehavior;
        foreach (var (_, captain) in _archers)
        {
            int number = spawningBehavior.GetFormations(captain.GetComponent<MissionPeer>())[0].number;
            ReflectionHelper.InvokeMethod(shooting, "HandleSetCaptainShootingDistance",
                new object[] { captain, new SetCaptainShootingDistance { FormationNumber = number, Distance = distance } });
        }

        if (variant == 12)
        {
            _mission.RemoveMissionBehavior(shooting);
        }

        PlaceOthers();
        for (int i = 0; i < _archers.Length; i += 1)
        {
            PlaceFormation(GetFormation(i), _origin + _direction.RightVec() * ((i - (_archers.Length - 1) / 2f) * FormationWidth), _direction, FormationWidth - 2f);
        }

        float[] steps = isCharging ? new[] { startDistance } : Distances.Where(d => d < _length).ToArray();
        var maxDistances = new float[_archers.Length];
        var results = _archers.Select(_ => new List<string>()).ToArray();
        var closest = Enumerable.Repeat(float.MaxValue, _archers.Length).ToArray();
        foreach (float step in steps)
        {
            PlaceDefenders(step);
            if (isAdvancing)
            {
                // The order goes by the position of the formations, not of their soldiers.
                Formation[] defenders = _mission.DefenderTeam.FormationsIncludingEmpty.Where(f => f.CountOfUnits != 0).ToArray();
                for (int i = 0; i < defenders.Length; i += 1)
                {
                    float side = ((i + 0.5f) / defenders.Length - 0.5f) * 2f * FieldHalfWidth;
                    PlaceFormation(defenders[i], _origin + _direction * step + _direction.RightVec() * side, -_direction, 2f * FieldHalfWidth / defenders.Length - 1f);
                }
            }

            _shots.Clear();
            if (isCharging)
            {
                foreach (int i in Enumerable.Range(0, _archers.Length))
                {
                    GetFormation(i).SetMovementOrder(isAdvancing ? MovementOrder.MovementOrderAdvance : MovementOrder.MovementOrderCharge);
                }
            }

            DateTime start = DateTime.UtcNow;
            DateTime nextRefill = start;
            while ((DateTime.UtcNow - start).TotalSeconds < (isAdvancing ? AdvanceDuration : isCharging ? ChargeDuration : StepDuration))
            {
                if (DateTime.UtcNow >= nextRefill)
                {
                    nextRefill = DateTime.UtcNow.AddSeconds(0.5);
                    for (int i = 0; i < _archers.Length; i += 1)
                    {
                        GetFormation(i).ApplyActionOnEachUnit(a => SetAmmo(a, ammoShare));
                        closest[i] = Math.Min(closest[i], GetDistanceToDefenders(GetFormation(i)));
                        maxDistances[i] = shooting.GetMaxDistance(GetFormation(i)) ?? 0f;
                    }
                }

                yield return true;
            }

            for (int i = 0; i < _archers.Length; i += 1)
            {
                var shots = _shots.Get(GetFormation(i));
                results[i].Add(isCharging
                    ? $"{shots.count} shots from {shots.min:0} to {shots.max:0} m, {shots.hits} hits, came to {closest[i]:0} m{(isAdvancing ? DescribeAdvance(GetFormation(i)) : string.Empty)}"
                    : $"{step:0}m:{shots.count}/{shots.hits}");
                _shots.AddToTotal(GetFormation(i), shots);
            }
        }

        for (int i = 0; i < _archers.Length; i += 1)
        {
            var (count, _, _, max) = _shots.GetTotal(GetFormation(i));
            WeaponComponentData weapon = GetFormation(i).GetFirstUnit().GetRangedWeapon()!.Value.weapon;
            string details = string.Format(
                CultureInfo.InvariantCulture,
                "reach {0:0} m, max distance {1:0} m, farthest shot {2:0} m. {3}",
                MissileReach.Get(weapon), maxDistances[i], max, string.Join(" ", results[i]));
            _report(count > 0 && max <= maxDistances[i] + Tolerance, _archers[i].name, details);
        }
    }

    private static void Teleport(Agent agent, Vec2 position, Vec2 direction)
    {
        agent.TeleportToPosition(CaptainFormationLayout.CreateWorldPosition(position).GetGroundVec3());
        agent.SetMovementDirection(in direction);
        agent.LookDirection = direction.ToVec3();
    }

    private static void SetAmmo(Agent agent, float share)
    {
        for (EquipmentIndex i = EquipmentIndex.Weapon0; i <= EquipmentIndex.Weapon3; i += 1)
        {
            MissionWeapon weapon = agent.Equipment[i];
            short amount = (short)(weapon.IsEmpty ? 0 : weapon.ModifiedMaxAmount * share);
            if (!weapon.IsEmpty && weapon.IsAnyConsumable() && weapon.Amount != amount && amount > 0)
            {
                agent.SetWeaponAmountInSlot(i, amount, false);
            }
        }
    }

    private Formation GetFormation(int i) => _archers[i].captain.GetComponent<MissionPeer>().ControlledFormation;

    /// <summary>The flattest line of the map, as long as possible.</summary>
    private void FindField(float[] lengths, bool isDry)
    {
        _mission.Scene.GetBoundingBox(out Vec3 min, out Vec3 max);
        float bestScore = float.MaxValue;
        foreach (float length in lengths)
        {
            for (int attempt = 0; attempt < 4000; attempt += 1)
            {
                Vec2 origin = new(MBMath.Lerp(min.x, max.x, (float)_random.NextDouble()), MBMath.Lerp(min.y, max.y, (float)_random.NextDouble()));
                Vec2 direction = Vec2.FromRotation((float)(_random.NextDouble() * Math.PI * 2));
                float score = GetRoughness(origin, direction, length, isDry);
                if (score < bestScore)
                {
                    (bestScore, _origin, _direction, _length) = (score, origin, direction, length);
                }
            }

            if (bestScore < float.MaxValue)
            {
                _write($"roughness {bestScore:0.0} m");
                return;
            }
        }

        throw new InvalidOperationException("No room on this map");
    }

    private float GetRoughness(Vec2 origin, Vec2 direction, float length, bool isDry)
    {
        float worst = 0f;
        float start = GetHeight(origin);
        float end = GetHeight(origin + direction * length);
        foreach (float side in new[] { -FieldHalfWidth, 0f, FieldHalfWidth })
        {
            for (float x = -20f; x <= length; x += 20f)
            {
                Vec2 position = origin + direction * x + direction.RightVec() * side;
                if (!_mission.IsPositionInsideBoundaries(position) || (isDry && IsInWater(position)))
                {
                    return float.MaxValue;
                }

                worst = Math.Max(worst, Math.Abs(GetHeight(position) - MBMath.Lerp(start, end, Math.Max(x, 0f) / length)));
            }
        }

        return worst;
    }

    private bool IsInWater(Vec2 position) => _mission.Scene.GetWaterLevelAtPosition(position, true, true) > GetHeight(position);

    private float GetHeight(Vec2 position) => _mission.Scene.GetGroundHeightAtPosition(position.ToVec3(1000f));

    private void PlaceOthers()
    {
        var archers = Enumerable.Range(0, _archers.Length).Select(GetFormation).ToArray();
        foreach (Agent agent in _mission.Agents.Where(a => a.IsHuman).ToArray())
        {
            if (agent.Team == _mission.AttackerTeam && agent.IsAIControlled && archers.Contains(agent.Formation))
            {
                continue;
            }

            if (agent.IsAIControlled)
            {
                agent.SetIsAIPaused(true);
            }

            Teleport(agent, _origin - _direction * 15f + _direction.RightVec() * ((float)_random.NextDouble() - 0.5f) * FieldHalfWidth, _direction);
        }
    }

    private void PlaceFormation(Formation formation, Vec2 middle, Vec2 direction, float width)
    {
        new CaptainFormationLayout
        {
            Position = middle,
            Direction = direction,
            Width = width,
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
    }

    /// <summary>In two ranks as wide as all the archers, with the first one at a distance from them.</summary>
    private void PlaceDefenders(float distance)
    {
        Agent[] defenders = _mission.Agents.Where(a => a.IsHuman && a.Team == _mission.DefenderTeam).ToArray();
        int perRank = (defenders.Length + 1) / 2;
        for (int i = 0; i < defenders.Length; i += 1)
        {
            float side = ((float)(i % perRank) / perRank - 0.5f) * 2f * FieldHalfWidth;
            Teleport(defenders[i], _origin + _direction * (distance + i / perRank) + _direction.RightVec() * side, -_direction);
        }
    }

    /// <summary>On average for the bots. Their captain doesn't move.</summary>
    private float GetDistanceToDefenders(Formation formation)
    {
        return _mission.Agents
            .Where(a => a.IsHuman && a.IsAIControlled && a.Formation == formation)
            .Average(b => _mission.DefenderTeam.ActiveAgents.Min(a => a.Position.AsVec2.Distance(b.Position.AsVec2)));
    }

    /// <summary>Where a formation was ordered to stop, and whether it's still on its way.</summary>
    private string DescribeAdvance(Formation formation)
    {
        Agent[] bots = _mission.Agents.Where(a => a.IsHuman && a.IsAIControlled && a.Formation == formation).ToArray();
        float stopDistance = _mission.DefenderTeam.ActiveAgents.Min(a => a.Position.AsVec2.Distance(formation.OrderPosition));
        return string.Format(
            CultureInfo.InvariantCulture,
            ", has to stop {0:0} m from them, {1:0} m away from there, moving at {2:0.0} m/s",
            stopDistance,
            formation.CurrentPosition.Distance(formation.OrderPosition),
            bots.Average(a => a.Velocity.AsVec2.Length));
    }

    private class ShotRecorder : MissionLogic
    {
        private readonly Dictionary<Formation, (int count, int hits, float min, float max)> _shots = new();
        private readonly Dictionary<Formation, (int count, int hits, float min, float max)> _totals = new();

        public void Clear() => _shots.Clear();

        public (int count, int hits, float min, float max) Get(Formation formation) =>
            _shots.TryGetValue(formation, out var shots) ? shots : (0, 0, float.MaxValue, 0f);

        public (int count, int hits, float min, float max) GetTotal(Formation formation) => _totals.TryGetValue(formation, out var total) ? total : default;

        public void AddToTotal(Formation formation, (int count, int hits, float min, float max) shots)
        {
            var total = GetTotal(formation);
            _totals[formation] = (total.count + shots.count, total.hits + shots.hits, Math.Min(total.min, shots.min), Math.Max(total.max, shots.max));
        }

        public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
        {
            if (shooterAgent.IsAIControlled && shooterAgent.Team == Mission.AttackerTeam && shooterAgent.Formation != null)
            {
                float distance = Mission.DefenderTeam.ActiveAgents.Min(a => a.Position.AsVec2.Distance(shooterAgent.Position.AsVec2));
                var (count, hits, min, max) = Get(shooterAgent.Formation);
                _shots[shooterAgent.Formation] = (count + 1, hits, Math.Min(min, distance), Math.Max(max, distance));
            }
        }

        public override void OnMissileHit(Agent attacker, Agent victim, bool isCanceled, AttackCollisionData collisionData)
        {
            if (attacker?.Formation != null && attacker.Team == Mission.AttackerTeam && victim?.Team == Mission.DefenderTeam)
            {
                var (count, hits, min, max) = Get(attacker.Formation);
                _shots[attacker.Formation] = (count, hits + 1, min, max);
            }
        }
    }
}

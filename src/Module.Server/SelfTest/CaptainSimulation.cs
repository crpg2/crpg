using System.Globalization;
using Crpg.Module.Api.Models.Characters;
using Crpg.Module.Api.Models.Items;
using Crpg.Module.Common;
using Crpg.Module.Modes.Captain;
using Crpg.Module.Modes.Captain.Ai;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace Crpg.Module.SelfTest;

/// <summary>
/// Makes armies charge each other on flat ground. The script that launched the server (<c>tools/captain/fleet.py</c>)
/// chooses each battle by writing one line to the order file: <c>id|distance|attackers|defenders|tactic</c>.
/// An army is a list of troops separated by <c>;</c>,
/// each of them <c>count:item+item+...</c>. An attribute, a skill or a proficiency of a troop can be set next to its
/// items, like <c>PowerStrike=0</c>. The tactic is <c>charge</c>, or
/// <c>hold</c> to let ranged troops shoot from where they are until the enemy is close. With <c>,support</c>
/// after it, they also charge once their allies are fighting. With <c>,record</c>
/// after it, the battle is also written to a <c>.replay</c> file. The result is a <c>RESULT</c> line
/// with the same id. The army <c>count:plan=ShootingLine</c> has the troops of a <see cref="CaptainBattlePlan"/>. It
/// follows the plan if it's defending and the tactic has <c>,plan</c>, otherwise it charges. With <c>,stand</c>, attackers
/// stay where they are. With <c>,even</c>, the men are shared like in captain mode. With <c>,quick</c>, the battle ends sooner.
/// </summary>
internal class CaptainSimulation
{
    private const float FrontWidth = 48f;

    private const float BattleTimeout = 240f;
    private const float MaxHoldTime = 75f;
    private const string PlanPrefix = ":plan=";

    /// <summary>How long ranged troops keep shooting after their allies have reached the enemy.</summary>
    private const float SupportDelay = 3f;
    private const float ChargeDistance = 12f;

    /// <summary>Don't wait for the last survivors to be found once a side has less than that share of its men.</summary>
    private const float DefeatedShare = 0.03f;

    /// <summary>With <c>quick</c>, when only the winner and the size of the victory matter.</summary>
    private const float QuickDefeatedShare = 0.12f;

    /// <summary>
    /// Ground without obstacles, inside the map: agents die outside and in deep water. The first size has room for armies
    /// that start 250 m apart and go around each other, the second one for armies that start 80 m apart and charge.
    /// </summary>
    private static readonly GroundSize[] GroundSizes =
    {
        new(HalfLength: 150, HalfWidth: 60, LengthStep: 15, WidthStep: 15, MaxWaterDepth: 0f, Attempts: 60000),
        new(HalfLength: 60, HalfWidth: 30, LengthStep: 12, WidthStep: 10, MaxWaterDepth: 0.5f, Attempts: 4000),
    };

    private readonly Mission _mission;
    private readonly Action<string> _write;
    private readonly string _orderPath;
    private readonly SpawningBehavior _spawning = new();
    private readonly MissileRecorder _missiles = new();
    private readonly ReplayRecorder _replay = new();
    private readonly TroopRecorder _troops = new();
    private FormationClass _formationClass;

    public CaptainSimulation(Mission mission, Action<string> write, string orderPath)
    {
        _mission = mission;
        _write = write;
        _orderPath = orderPath;
    }

    public IEnumerable<bool> Run()
    {
        // The bot that captain mode adds to teams without players during the warmup.
        MultiplayerOptions.OptionType.NumberOfBotsTeam1.SetValue(0);
        MultiplayerOptions.OptionType.NumberOfBotsTeam2.SetValue(0);

        // Enough for the fights, and allows to run twice as many servers.
        GameNetwork.HandleConsoleCommand("set_server_tickrate 30");
        _mission.AddMissionBehavior(_missiles);
        _mission.AddMissionBehavior(_replay);
        _mission.AddMissionBehavior(_troops);
        _mission.GetMissionBehavior<SpawnComponent>().SetNewSpawningBehavior(_spawning);

        var (size, center, direction, heightRange) = FindFlatGround();
        _write(string.Format(
            CultureInfo.InvariantCulture,
            "GROUND {0} {1}x{2}m height range {3:0.0}m",
            _mission.SceneName, size.HalfLength * 2, size.HalfWidth * 2, heightRange));
        string lastId = string.Empty;
        while (true)
        {
            string[] order;
            while ((order = ReadOrder()).Length != 5 || order[0] == lastId)
            {
                yield return true;
            }

            lastId = order[0];
            string[] tactics = order[4].Split(',');
            GameNetwork.HandleConsoleCommand(tactics.Contains("tick60") ? "set_server_tickrate 60" : "set_server_tickrate 30");
            _formationClass = tactics.Contains("cavalry") ? FormationClass.Cavalry : FormationClass.Infantry;
            _mission.ResetMission();
            CaptainTeamAi.Stop(_mission.DefenderTeam);
            _missiles.Reset();
            _troops.Reset();
            float halfDistance = float.Parse(order[1], CultureInfo.InvariantCulture) / 2;
            if (halfDistance > size.HalfLength)
            {
                throw new InvalidOperationException($"No flat ground on {_mission.SceneName} for armies {order[1]}m apart");
            }

            if (tactics.Contains("even"))
            {
                MakeEven(order);
            }

            var attackers = SpawnArmy(order[2], _mission.AttackerTeam, center, direction, halfDistance, false);
            var defenders = SpawnArmy(order[3], _mission.DefenderTeam, center, -direction, halfDistance, tactics.Contains("plan"));
            float attackersMaxHealth = attackers.Sum(a => a.HealthLimit);
            float defendersMaxHealth = defenders.Sum(a => a.HealthLimit);

            _write($"START|{lastId}");
            float start = _mission.CurrentTime;
            int ticks = 0;
            if (tactics.Contains("record"))
            {
                _replay.Start(attackers.Concat(defenders).ToList(), center, direction);
            }

            var holding = tactics.Contains("hold")
                ? attackers.Concat(defenders).Where(HasAmmo).Select(a => a.Formation).Distinct().ToList()
                : new List<Formation>();
            foreach (Formation formation in holding)
            {
                formation.SetMovementOrder(MovementOrder.MovementOrderStop);
                formation.SetFacingOrder(FacingOrder.FacingOrderLookAtEnemy);
            }

            if (tactics.Contains("stand"))
            {
                foreach (Formation formation in attackers.Select(a => a.Formation).Distinct())
                {
                    formation.SetMovementOrder(MovementOrder.MovementOrderStop);
                    formation.SetFacingOrder(FacingOrder.FacingOrderLookAtEnemy);
                }
            }

            float heldTime = 0f;
            float defeatedShare = tactics.Contains("quick") ? QuickDefeatedShare : DefeatedShare;
            while (attackers.Count(a => a.IsActive()) > attackers.Count * defeatedShare
                && defenders.Count(a => a.IsActive()) > defenders.Count * defeatedShare
                && _mission.CurrentTime - start < BattleTimeout)
            {
                ticks += 1;
                if (holding.Count != 0 && ticks % 10 == 0)
                {
                    heldTime = _mission.CurrentTime - start;
                    foreach (Formation formation in holding.Where(f => heldTime > MaxHoldTime || ShouldCharge(f) || (tactics.Contains("support") && _troops.IsTeamFighting(f.Team, SupportDelay))).ToArray())
                    {
                        formation.SetMovementOrder(MovementOrder.MovementOrderCharge);
                        _troops.OnCharge(formation);
                        holding.Remove(formation);
                    }
                }

                yield return true;
            }

            float duration = _mission.CurrentTime - start;
            _replay.Save(_orderPath + ".replay");
            _write(string.Format(
                CultureInfo.InvariantCulture,
                "RESULT|{0}|{1}|{2}|{3:0.0000}|{4:0.0000}|{5:0.0}|{6:0.0}|{7:0.0}|{8}|{9}|{10}",
                lastId,
                attackers.Count(a => a.IsActive()), defenders.Count(a => a.IsActive()),
                attackers.Where(a => a.IsActive()).Sum(a => a.Health) / attackersMaxHealth,
                defenders.Where(a => a.IsActive()).Sum(a => a.Health) / defendersMaxHealth,
                duration, ticks / duration, heldTime, _missiles.Describe(_mission.AttackerTeam), _missiles.Describe(_mission.DefenderTeam), _troops.Describe()));
        }
    }

    /// <summary>Shares the men of both armies like captain mode does between a lone captain, attacking, and a plan.</summary>
    private void MakeEven(string[] order)
    {
        string[] captain = order[2].Split(':');
        string[] plan = order[3].Split(new[] { PlanPrefix }, StringSplitOptions.None);
        CaptainBotStrength botStrength = new(CrpgSubModule.LoadCrpgConstants());
        CrpgCharacter character = CreateCharacter(captain[1].Split('+'));
        double captainCost = botStrength.Compute(character.Characteristics, character.EquippedItems);
        double planCost = GetPlan(plan[1]).ComputeStrength(botStrength);
        double budget = CaptainBotAllocator.ComputeTeamBudget(
            int.Parse(captain[0]) + int.Parse(plan[0]),
            new[] { captainCost },
            new[] { planCost });
        order[2] = $"{(int)Math.Round(budget / captainCost)}:{captain[1]}";
        order[3] = $"{(int)Math.Round(budget / planCost)}{PlanPrefix}{plan[1]}";
    }

    private static CaptainBattlePlan GetPlan(string name)
    {
        return CaptainBattlePlan.Get((CaptainBattlePlanType)Enum.Parse(typeof(CaptainBattlePlanType), name));
    }

    private static bool HasAmmo(Agent agent) => agent.IsActive() && agent.HasRangedWeapon(checkHasAmmo: true);

    /// <summary>When the enemy is upon the formation, or most of its men have nothing left to shoot.</summary>
    private bool ShouldCharge(Formation formation)
    {
        var men = _mission.Agents.Where(a => a.IsHuman && a.IsActive() && a.Formation == formation).ToArray();
        if (men.Count(HasAmmo) <= men.Length * 0.3f)
        {
            return true;
        }

        var enemies = _mission.Agents.Where(a => a.IsHuman && a.IsActive() && a.Team.IsEnemyOf(formation.Team)).ToArray();
        int threatened = men.Count(m => enemies.Any(e => e.Position.DistanceSquared(m.Position) < ChargeDistance * ChargeDistance));
        return threatened > men.Length * 0.15f;
    }

    /// <summary>Troops stand side by side, each in its own formation, like the bots of several captains.</summary>
    private List<Agent> SpawnArmy(string description, Team team, Vec2 center, Vec2 backward, float halfDistance, bool followPlan)
    {
        if (description.Contains(PlanPrefix))
        {
            return SpawnPlanArmy(description, team, center, backward, halfDistance, followPlan);
        }

        string[] troops = description.Split(';');
        float width = FrontWidth / troops.Length;
        List<Agent> army = new();
        for (int t = 0; t < troops.Length; t += 1)
        {
            string[] troop = troops[t].Split(':');
            CrpgCharacter character = CreateCharacter(troop[1].Split('+'));
            bool isMounted = character.EquippedItems.Any(i => i.Slot == CrpgItemSlot.Mount);

            // Horses block each other when they stand too close.
            float spacing = isMounted ? 4f : 1.5f;
            float rowDepth = isMounted ? 6f : 2f;
            int rowSize = Math.Max((int)(width / spacing), 1);
            Formation formation = team.GetFormation(_formationClass + t);
            for (int i = 0; i < int.Parse(troop[0]); i += 1)
            {
                Agent agent = _spawning.Spawn(CrpgCaptainSpawningBehavior.CreateCaptainTroop(character.Characteristics, character.EquippedItems), team, formation);
                float side = t * width + (i % rowSize + 0.5f) * spacing - FrontWidth / 2;
                agent.TeleportToPosition(GetGround(center + backward * (halfDistance + i / rowSize * rowDepth) + backward.LeftVec() * side));
                army.Add(agent);
                _troops.Add(agent, team.Side == BattleSideEnum.Attacker ? $"A{t}" : $"D{t}");
            }

            formation.SetMovementOrder(MovementOrder.MovementOrderCharge);
        }

        return army;
    }

    private List<Agent> SpawnPlanArmy(string description, Team team, Vec2 center, Vec2 backward, float halfDistance, bool followPlan)
    {
        string[] countAndPlan = description.Split(new[] { PlanPrefix }, StringSplitOptions.None);
        CaptainBattlePlan plan = GetPlan(countAndPlan[1]);
        if (followPlan)
        {
            CaptainTeamAi.Start(team, plan);
        }

        // Mixed, like at the spawns of a map.
        List<Agent> army = new();
        const float spacing = 2.5f;
        const int rowSize = (int)(FrontWidth / spacing);
        foreach (var (role, classDivisionId) in plan.CreateTroops(int.Parse(countAndPlan[0])).OrderBy(_ => MBRandom.RandomFloat))
        {
            Formation formation = followPlan ? team.GetFormation(role) : team.GetFormation(FormationClass.Infantry);
            Agent agent = _spawning.Spawn(_spawning.CreateTroop(classDivisionId), team, formation);
            float side = (army.Count % rowSize + 0.5f) * spacing - FrontWidth / 2;
            agent.TeleportToPosition(GetGround(center + backward * (halfDistance + army.Count / rowSize * 4f) + backward.LeftVec() * side));
            army.Add(agent);
            _troops.Add(agent, (team.Side == BattleSideEnum.Attacker ? "A" : "D") + (int)role);
        }

        if (!followPlan)
        {
            team.GetFormation(FormationClass.Infantry).SetMovementOrder(MovementOrder.MovementOrderCharge);
        }

        return army;
    }

    /// <summary>A typical level 30 character for its equipment, with enough strength for every crossbow.</summary>
    private static CrpgCharacter CreateCharacter(string[] itemsAndSettings)
    {
        string[] itemIds = itemsAndSettings.Where(i => !i.Contains('=')).ToArray();
        List<CrpgEquippedItem> items = new();
        CrpgItemSlot weaponSlot = CrpgItemSlot.Weapon0;
        foreach (string itemId in itemIds)
        {
            ItemObject item = MBObjectManager.Instance.GetObject<ItemObject>(itemId) ?? throw new ArgumentException($"Unknown item {itemId}");
            CrpgItemSlot slot = item.ItemType switch
            {
                ItemObject.ItemTypeEnum.HeadArmor => CrpgItemSlot.Head,
                ItemObject.ItemTypeEnum.Cape => CrpgItemSlot.Shoulder,
                ItemObject.ItemTypeEnum.BodyArmor => CrpgItemSlot.Body,
                ItemObject.ItemTypeEnum.HandArmor => CrpgItemSlot.Hand,
                ItemObject.ItemTypeEnum.LegArmor => CrpgItemSlot.Leg,
                ItemObject.ItemTypeEnum.Horse => CrpgItemSlot.Mount,
                ItemObject.ItemTypeEnum.HorseHarness => CrpgItemSlot.MountHarness,
                _ => weaponSlot++,
            };
            items.Add(new CrpgEquippedItem { Slot = slot, UserItem = new CrpgUserItem { Id = 1, ItemId = itemId } });
        }

        CrpgCharacterCharacteristics characteristics = CreateCharacteristics(itemIds);
        foreach (string[] setting in itemsAndSettings.Where(i => i.Contains('=')).Select(i => i.Split('=')))
        {
            object[] parts = { characteristics.Attributes, characteristics.Skills, characteristics.WeaponProficiencies };
            object part = parts.FirstOrDefault(p => p.GetType().GetProperty(setting[0]) != null)
                ?? throw new ArgumentException($"Unknown characteristic {setting[0]}");
            part.GetType().GetProperty(setting[0])!.SetValue(part, int.Parse(setting[1]));
        }

        return new CrpgCharacter { Level = 30, Characteristics = characteristics, EquippedItems = items };
    }

    /// <summary>Level 30 builds that players use, with 6 skill points converted to attributes.</summary>
    private static CrpgCharacterCharacteristics CreateCharacteristics(string[] itemIds)
    {
        var types = itemIds.Select(i => MBObjectManager.Instance.GetObject<ItemObject>(i).ItemType).ToHashSet();
        if (types.Contains(ItemObject.ItemTypeEnum.Thrown))
        {
            return new CrpgCharacterCharacteristics
            {
                Attributes = new CrpgCharacterAttributes { Strength = 24, Agility = 15 },
                Skills = new CrpgCharacterSkills { IronFlesh = 4, PowerStrike = 8, PowerThrow = 4, Athletics = 5, WeaponMaster = 5 },
                WeaponProficiencies = new CrpgCharacterWeaponProficiencies { Throwing = 125, Polearm = 81 },
            };
        }

        CrpgCharacterSkills skills = new() { IronFlesh = 7, PowerStrike = 7, Athletics = 6, WeaponMaster = 6 };
        CrpgCharacterWeaponProficiencies proficiencies;
        if (types.Contains(ItemObject.ItemTypeEnum.Bow))
        {
            skills.IronFlesh = 0;
            skills.PowerDraw = 7;
            proficiencies = new CrpgCharacterWeaponProficiencies { Bow = 154, OneHanded = 50 };
        }
        else if (types.Contains(ItemObject.ItemTypeEnum.Crossbow))
        {
            proficiencies = new CrpgCharacterWeaponProficiencies { Crossbow = 124, TwoHanded = 110 };
        }
        else if (types.Contains(ItemObject.ItemTypeEnum.Polearm))
        {
            proficiencies = types.Contains(ItemObject.ItemTypeEnum.OneHandedWeapon)
                ? new CrpgCharacterWeaponProficiencies { Polearm = 154, OneHanded = 50 }
                : new CrpgCharacterWeaponProficiencies { Polearm = 165 };
        }
        else
        {
            proficiencies = types.Contains(ItemObject.ItemTypeEnum.TwoHandedWeapon)
                ? new CrpgCharacterWeaponProficiencies { TwoHanded = 165 }
                : new CrpgCharacterWeaponProficiencies { OneHanded = 165 };
        }

        if (types.Contains(ItemObject.ItemTypeEnum.Horse))
        {
            skills.Athletics = 0;
            skills.Riding = 6;
        }
        else if (types.Contains(ItemObject.ItemTypeEnum.Shield))
        {
            skills.IronFlesh = 4;
            skills.Shield = 3;
        }

        return new CrpgCharacterCharacteristics
        {
            Attributes = new CrpgCharacterAttributes { Strength = 21, Agility = 18 },
            Skills = skills,
            WeaponProficiencies = proficiencies,
        };
    }

    private string[] ReadOrder()
    {
        try
        {
            return File.Exists(_orderPath) ? File.ReadAllText(_orderPath).Trim().Split('|') : Array.Empty<string>();
        }
        catch (IOException)
        {
            return Array.Empty<string>(); // Being written.
        }
    }

    private (GroundSize size, Vec2 center, Vec2 direction, float heightRange) FindFlatGround()
    {
        foreach (GroundSize size in GroundSizes)
        {
            var (center, direction, heightRange) = FindFlatGround(size);
            if (heightRange < float.MaxValue)
            {
                return (size, center, direction, heightRange);
            }
        }

        throw new InvalidOperationException($"No flat ground on {_mission.SceneName}");
    }

    private (Vec2 center, Vec2 direction, float heightRange) FindFlatGround(GroundSize size)
    {
        Vec2[] spawnPoints = _mission.Scene.FindEntitiesWithTag("spawnpoint").Select(e => e.GlobalPosition.AsVec2).ToArray();
        (Vec2, Vec2, float heightRange) best = (Vec2.Zero, Vec2.Forward, float.MaxValue);
        Random random = new(1);
        for (int i = 0; i < size.Attempts; i += 1)
        {
            Vec2 center = spawnPoints[random.Next(spawnPoints.Length)] + new Vec2(random.Next(-200, 200), random.Next(-200, 200));
            Vec2 direction = Vec2.FromRotation((float)(random.NextDouble() * Math.PI));
            float min = float.MaxValue;
            float max = float.MinValue;
            for (int x = -size.HalfLength; x <= size.HalfLength && max - min < best.heightRange; x += size.LengthStep)
            {
                for (int y = -size.HalfWidth; y <= size.HalfWidth; y += size.WidthStep)
                {
                    Vec2 place = center + direction * x + direction.LeftVec() * y;
                    Vec3 ground = GetGround(place);
                    bool isWalkable = _mission.IsPositionInsideBoundaries(place)
                        && ground.z > _mission.Scene.GetWaterLevel() - size.MaxWaterDepth
                        && new WorldPosition(_mission.Scene, UIntPtr.Zero, ground, false).GetNavMesh() != UIntPtr.Zero;
                    min = Math.Min(min, ground.z);
                    max = isWalkable ? Math.Max(max, ground.z) : float.MaxValue;
                    if (!isWalkable)
                    {
                        break;
                    }
                }
            }

            if (max - min < best.heightRange)
            {
                best = (center, direction, max - min);
            }
        }

        return best;
    }

    private Vec3 GetGround(Vec2 position) => position.ToVec3(_mission.Scene.GetGroundHeightAtPosition(position.ToVec3(1000f)));

    private record GroundSize(int HalfLength, int HalfWidth, int LengthStep, int WidthStep, float MaxWaterDepth, int Attempts);

    /// <summary>What each troop did: <c>name,count,alive,damage dealt,damage taken,missile damage,first melee hit,charge time</c>.</summary>
    private class TroopRecorder : MissionLogic
    {
        private readonly Dictionary<Agent, Troop> _troopByAgent = new();
        private readonly Dictionary<string, Troop> _troops = new();
        private float _start;

        public void Reset()
        {
            _troopByAgent.Clear();
            _troops.Clear();
            _start = Mission.CurrentTime;
        }

        public void Add(Agent agent, string name)
        {
            if (!_troops.TryGetValue(name, out Troop? troop))
            {
                _troops[name] = troop = new Troop { Name = name, Formation = agent.Formation };
            }

            _troopByAgent[agent] = troop;
            troop.Agents.Add(agent);
        }

        public void OnCharge(Formation formation)
        {
            Troop? troop = _troops.Values.FirstOrDefault(t => t.Formation == formation);
            if (troop != null)
            {
                troop.ChargeTime = Mission.CurrentTime - _start;
            }
        }

        public bool IsTeamFighting(Team team, float since)
        {
            return _troops.Values.Any(t => t.Formation.Team == team && t.FirstMeleeHit > 0f && Mission.CurrentTime - _start - t.FirstMeleeHit > since);
        }

        public string Describe()
        {
            return string.Join(";", _troops.Values.Select(t => string.Format(
                CultureInfo.InvariantCulture,
                "{0},{1},{2},{3:0},{4:0},{5:0},{6:0.0},{7:0.0}",
                t.Name, t.Agents.Count, t.Agents.Count(a => a.IsActive()), t.Damage, t.DamageTaken, t.MissileDamage, t.FirstMeleeHit, t.ChargeTime)));
        }

        public override void OnScoreHit(Agent affectedAgent, Agent affectorAgent, WeaponComponentData attackerWeapon, bool isBlocked, bool isSiegeEngineHit, in Blow blow, in AttackCollisionData collisionData, float damagedHp, float hitDistance, float shotDifficulty)
        {
            if (affectorAgent == null
                || !_troopByAgent.TryGetValue(affectorAgent, out Troop? troop)
                || !_troopByAgent.TryGetValue(affectedAgent, out Troop? affectedTroop)
                || affectorAgent.Team == affectedAgent.Team)
            {
                return;
            }

            troop.Damage += damagedHp;
            affectedTroop.DamageTaken += damagedHp;
            if (blow.IsMissile)
            {
                troop.MissileDamage += damagedHp;
                return;
            }

            float time = Mission.CurrentTime - _start;
            troop.FirstMeleeHit = troop.FirstMeleeHit > 0f ? troop.FirstMeleeHit : time;
            affectedTroop.FirstMeleeHit = affectedTroop.FirstMeleeHit > 0f ? affectedTroop.FirstMeleeHit : time;
        }

        private class Troop
        {
            public string Name { get; set; } = string.Empty;
            public Formation Formation { get; set; } = null!;
            public List<Agent> Agents { get; } = new();
            public float Damage { get; set; }
            public float DamageTaken { get; set; }
            public float MissileDamage { get; set; }
            public float FirstMeleeHit { get; set; }
            public float ChargeTime { get; set; }
        }
    }

    /// <summary>What ranged weapons do in a battle.</summary>
    private class MissileRecorder : MissionLogic
    {
        private readonly Dictionary<BattleSideEnum, (int shots, int hits, float damage, float totalDamage)> _statsBySide = new();

        public void Reset() => _statsBySide.Clear();

        public string Describe(Team team)
        {
            var (shots, hits, damage, totalDamage) = Get(team);
            return string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:0},{3:0}", shots, hits, damage, totalDamage);
        }

        public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
        {
            Add(shooterAgent, shots: 1);
        }

        public override void OnScoreHit(Agent affectedAgent, Agent affectorAgent, WeaponComponentData attackerWeapon, bool isBlocked, bool isSiegeEngineHit, in Blow blow, in AttackCollisionData collisionData, float damagedHp, float hitDistance, float shotDifficulty)
        {
            bool isMissileHit = blow.IsMissile && !isBlocked;
            Add(affectorAgent, hits: isMissileHit ? 1 : 0, damage: isMissileHit ? damagedHp : 0f, totalDamage: damagedHp);
        }

        private (int shots, int hits, float damage, float totalDamage) Get(Team team)
        {
            return _statsBySide.TryGetValue(team.Side, out var stats) ? stats : default;
        }

        private void Add(Agent? agent, int shots = 0, int hits = 0, float damage = 0f, float totalDamage = 0f)
        {
            if (agent?.Team != null)
            {
                var stats = Get(agent.Team);
                _statsBySide[agent.Team.Side] = (stats.shots + shots, stats.hits + hits, stats.damage + damage, stats.totalDamage + totalDamage);
            }
        }
    }

    /// <summary>
    /// Writes where everyone is five times per second (<c>F|time|index,x,y,health,mounted,couching,weapon,
    /// facing,look direction;...</c>) and each
    /// hit (<c>H|time|attacker|victim|damage|weapon usage|mounted</c>).
    /// </summary>
    private class ReplayRecorder : MissionLogic
    {
        private const float FrameDuration = 0.2f;
        private readonly List<string> _lines = new();
        private Dictionary<Agent, int> _indexes = new();
        private Vec2 _center;
        private Vec2 _direction;
        private float _start;
        private float _nextFrame;

        public void Start(List<Agent> agents, Vec2 center, Vec2 direction)
        {
            _lines.Clear();
            _indexes = agents.Select((a, i) => (a, i)).ToDictionary(p => p.a, p => p.i);
            _center = center;
            _direction = direction;
            _start = Mission.CurrentTime;
            _nextFrame = 0f;
            _lines.Add($"A|{agents.Count(a => a.Team == Mission.AttackerTeam)}|{agents.Count}");
        }

        public void Save(string path)
        {
            if (_lines.Count != 0)
            {
                File.WriteAllLines(path, _lines);
            }

            _lines.Clear();
            _indexes.Clear();
        }

        public override void OnMissionTick(float dt)
        {
            float time = Mission.CurrentTime - _start;
            if (_indexes.Count == 0 || time < _nextFrame)
            {
                return;
            }

            _nextFrame = time + FrameDuration;
            _lines.Add(string.Format(CultureInfo.InvariantCulture, "F|{0:0.00}|", time) + string.Join(";", _indexes.Where(p => p.Key.IsActive()).Select(p =>
            {
                Vec2 position = p.Key.Position.AsVec2 - _center;
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0},{1:0.0},{2:0.0},{3:0},{4},{5},{6},{7:0.00},{8:0.00}",
                    p.Value,
                    Vec2.DotProduct(position, _direction),
                    Vec2.DotProduct(position, _direction.LeftVec()),
                    p.Key.Health,
                    p.Key.HasMount ? 1 : 0,
                    p.Key.IsDoingPassiveAttack ? 1 : 0,
                    p.Key.WieldedWeapon.IsEmpty ? "none" : p.Key.WieldedWeapon.Item.StringId,
                    (p.Key.MountAgent ?? p.Key).Frame.rotation.f.AsVec2.RotationInRadians,
                    p.Key.LookDirection.AsVec2.RotationInRadians);
            })));
        }

        public override void OnScoreHit(Agent affectedAgent, Agent affectorAgent, WeaponComponentData attackerWeapon, bool isBlocked, bool isSiegeEngineHit, in Blow blow, in AttackCollisionData collisionData, float damagedHp, float hitDistance, float shotDifficulty)
        {
            if (affectorAgent != null && _indexes.TryGetValue(affectorAgent, out int attacker))
            {
                bool isHorseHit = affectedAgent.IsMount;
                Agent? victimAgent = isHorseHit ? affectedAgent.RiderAgent : affectedAgent;
                int victim = victimAgent != null && _indexes.TryGetValue(victimAgent, out int index) ? index : -1;
                string usage = collisionData.IsHorseCharge ? "horse_charge" : attackerWeapon?.ItemUsage ?? "none";
                _lines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "H|{0:0.00}|{1}|{2}|{3:0}|{4}|{5}|{6}|{7}",
                    Mission.CurrentTime - _start, attacker, victim, damagedHp, usage, affectorAgent.HasMount ? 1 : 0, isHorseHit ? 1 : 0, isBlocked ? 1 : 0));
            }
        }
    }

    private class SpawningBehavior : CrpgSpawningBehaviorBase
    {
        public SpawningBehavior()
            : base(new CrpgConstants())
        {
        }

        public TroopSpec CreateTroop(string classDivisionId) => CreateClassTroop(classDivisionId);

        public Agent Spawn(TroopSpec troop, Team team, Formation formation) => SpawnTroop(troop, team, formation: formation);

        public override void OnTick(float dt)
        {
        }

        protected override bool IsRoundInProgress() => true;
    }
}

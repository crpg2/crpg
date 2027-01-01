using System.Globalization;
using System.Text;
using Crpg.Module.Api.Models.Captains;
using Crpg.Module.Api.Models.Characters;
using Crpg.Module.Api.Models.Items;
using Crpg.Module.Api.Models.Users;
using Crpg.Module.Common;
using Newtonsoft.Json;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ModuleManager;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Modes.Captain;

/// <summary>
/// Writes the forces, the losses and the margin of victory of each round to
/// <c>Modules/cRPGLogs/captain_[instance]_[date].log</c>, to see if the bots are shared fairly. The <c>.jsonl</c> file next
/// to it has one JSON object per round with everything needed to compute how strong each equipment is. They are next to the
/// module and not inside it, because its folder is replaced when a new version is deployed. A captain has one army for each
/// of their formations, and one for their own character.
/// </summary>
internal class CaptainRoundReport
{
    private const float SampleInterval = 1f;
    private const int SamplesPerTimelinePoint = 10;

    private readonly List<Army> _armies = new();
    private readonly Dictionary<Agent, Army> _armyByAgent = new();
    private readonly CaptainBotStrength _botStrength;
    private readonly CrpgConstants _constants;
    private float _nextSampleTime;
    private int _sampleCount;
    private bool _failed;

    public CaptainRoundReport(CaptainBotStrength botStrength, CrpgConstants constants)
    {
        _botStrength = botStrength;
        _constants = constants;
    }

    private int BotsCount => CrpgServerConfiguration.ControlledBotsCount ?? _constants.CaptainBotsCount;

    public void Reset()
    {
        _armies.Clear();
        _armyByAgent.Clear();
        _nextSampleTime = 0f;
        _sampleCount = 0;
        _failed = false;
    }

    public void OnTick(float time) => Guard(() => Sample(time));

    public void OnAgentBuild(Agent agent) => Guard(() => AddAgent(agent));

    public void OnShot(Agent shooterAgent) => Guard(() => AddShot(shooterAgent));

    public void OnHit(Agent affectedAgent, Agent affectorAgent, float damage, bool isMissile, bool isBlocked) =>
        Guard(() => AddHit(affectedAgent, affectorAgent, damage, isMissile, isBlocked));

    public void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState) =>
        Guard(() => AddRemovedAgent(affectedAgent, affectorAgent, agentState));

    public void Write(Mission mission, MultiplayerRoundController roundController) =>
        Guard(() => WriteFiles(mission, roundController));

    /// <summary>Today's file of this server, without its extension.</summary>
    public static string GetFilePath()
    {
        string directory = Path.GetFullPath(Path.Combine(ModuleHelper.GetModuleFullPath("cRPG"), "..", "cRPGLogs"));
        return Path.Combine(directory, $"captain_{CrpgServerConfiguration.Instance}_{DateTime.Now:yyyy-MM-dd}");
    }

    /// <summary>
    /// The report only observes the round: an error in it must not stop a spawn, a hit or the end of the round. It stops
    /// until the next round instead, so that a round is never written with a part of its data.
    /// </summary>
    private void Guard(Action record)
    {
        if (_failed)
        {
            return;
        }

        try
        {
            record();
        }
        catch (Exception e)
        {
            _failed = true;
            Debug.Print($"Captain report stopped for this round: {e}", color: Debug.DebugColor.Red);
        }
    }

    private void Sample(float time)
    {
        if (time < _nextSampleTime || _armyByAgent.Count == 0)
        {
            return;
        }

        _nextSampleTime = time + SampleInterval;
        foreach (var agentArmy in _armyByAgent)
        {
            if (agentArmy.Key.IsActive())
            {
                agentArmy.Value.SecondsAlive += SampleInterval;
                agentArmy.Value.SecondsMounted += agentArmy.Key.HasMount ? SampleInterval : 0f;
            }
        }

        if (_sampleCount % SamplesPerTimelinePoint == 0)
        {
            _armies.ForEach(a => a.AliveTimeline.Add(a.Count - a.Dead));
        }

        _sampleCount += 1;
    }

    private void AddAgent(Agent agent)
    {
        if (!agent.IsHuman || agent.Team == null || agent.Team.Side == BattleSideEnum.None)
        {
            return;
        }

        MissionPeer? captain = agent.MissionPeer ?? agent.OwningAgentMissionPeer;
        CrpgUser? user = captain?.GetComponent<CrpgPeer>()?.User;
        CrpgCaptainFormation? troop = user == null ? null : CaptainBots.GetFormation(user, agent.Character);
        Army? army = _armies.Find(a => a.Team == agent.Team && a.Captain == captain && a.FormationNumber == troop?.Number);
        if (army == null)
        {
            army = new Army(agent.Team, captain, user, troop);
            if (user != null)
            {
                // Now, because the equipment can be changed during the round.
                army.Character = user.Character;
                army.Characteristics = troop?.Characteristics ?? user.Character.Characteristics;
                IList<CrpgEquippedItem> items = troop?.EquippedItems ?? user.Character.EquippedItems;
                army.BotStrength = _botStrength.Compute(army.Characteristics, items);
                army.FightingStyle = _botStrength
                    .GetWeapons(CrpgCharacterBuilder.CreateCharacterEquipment(items), army.Characteristics)
                    .style.ToString();
                army.Items = items.ToDictionary(i => i.Slot.ToString(), i => i.UserItem.ItemId);
            }

            _armies.Add(army);
        }

        _armyByAgent[agent] = army;
        army.Count += 1;
        army.MaxHealth += agent.HealthLimit;
        int gearValue = ComputeItemsValue(agent.SpawnEquipment);
        army.GearValue += gearValue;
        army.Strength += army.User == null ? _botStrength.Compute(agent.SpawnEquipment) : army.BotStrength;
        army.HeadArmor += agent.SpawnEquipment.GetHeadArmorSum();
        army.BodyArmor += agent.SpawnEquipment.GetHumanBodyArmorSum();
        string weapons = DescribeWeapons(agent.SpawnEquipment);
        army.HorsesCount += agent.SpawnEquipment[EquipmentIndex.Horse].Item != null ? 1 : 0;
        army.CountByWeapons[weapons] = army.CountByWeapons.TryGetValue(weapons, out int count) ? count + 1 : 1;
    }

    private void AddShot(Agent shooterAgent)
    {
        if (_armyByAgent.TryGetValue(shooterAgent, out Army? army))
        {
            army.Shots += 1;
        }
    }

    private void AddHit(Agent affectedAgent, Agent affectorAgent, float damage, bool isMissile, bool isBlocked)
    {
        Agent? victim = affectedAgent.IsMount ? affectedAgent.RiderAgent : affectedAgent;
        if (affectorAgent == null
            || victim == null
            || !_armyByAgent.TryGetValue(affectorAgent, out Army? army)
            || !_armyByAgent.TryGetValue(victim, out Army? affectedArmy))
        {
            return;
        }

        if (army.Team == affectedArmy.Team)
        {
            army.TeamDamage += damage;
            return;
        }

        army.MissileHits += isMissile && !isBlocked ? 1 : 0;
        if (affectedAgent.IsMount)
        {
            army.DamageToHorses += damage;
            return;
        }

        army.Damage += damage;
        army.MissileDamage += isMissile ? damage : 0f;
        army.CaptainDamage += affectorAgent.MissionPeer != null ? damage : 0f;
        affectedArmy.DamageTaken += damage;
    }

    private void AddRemovedAgent(Agent affectedAgent, Agent affectorAgent, AgentState agentState)
    {
        if (agentState is not (AgentState.Killed or AgentState.Unconscious)
            || !_armyByAgent.TryGetValue(affectedAgent, out Army? affectedArmy))
        {
            return;
        }

        affectedArmy.Dead += 1;
        if (affectorAgent != null && _armyByAgent.TryGetValue(affectorAgent, out Army? army) && army.Team != affectedArmy.Team)
        {
            army.Kills += 1;
            army.CaptainKills += affectorAgent.MissionPeer != null ? 1 : 0;
        }
    }

    private void WriteFiles(Mission mission, MultiplayerRoundController roundController)
    {
        foreach (var agentArmy in _armyByAgent)
        {
            if (agentArmy.Key.IsActive())
            {
                agentArmy.Value.Health += agentArmy.Key.Health;
            }
        }

        float duration = MultiplayerOptions.OptionType.RoundTimeLimit.GetIntValue() - roundController.LastRoundEndRemainingTime;
        StringBuilder report = new();
        AppendLine(report, $"=== {DateTime.Now:yyyy-MM-dd HH:mm:ss} | {mission.SceneName} | round {roundController.RoundCount} | {BotsCount} bots to share, formula {CaptainBotStrength.Version}");
        Forces attackers = AppendTeam(report, "ATTACKERS", mission.AttackerTeam);
        Forces defenders = AppendTeam(report, "DEFENDERS", mission.DefenderTeam);
        AppendResult(report, attackers, defenders, roundController, duration);
        report.AppendLine();

        string path = GetFilePath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllText(path + ".log", report.ToString());
        File.AppendAllText(path + ".jsonl", JsonConvert.SerializeObject(CreateData(mission, roundController, duration)) + Environment.NewLine);
    }

    private static int ComputeItemsValue(Equipment equipment)
    {
        int value = 0;
        for (EquipmentIndex i = EquipmentIndex.WeaponItemBeginSlot; i < EquipmentIndex.NumEquipmentSetSlots; i += 1)
        {
            value += equipment[i].Item?.Value ?? 0;
        }

        return value;
    }

    private static string DescribeWeapons(Equipment equipment)
    {
        List<string> weapons = new();
        if (equipment[EquipmentIndex.Horse].Item != null)
        {
            weapons.Add("Horse");
        }

        for (EquipmentIndex i = EquipmentIndex.WeaponItemBeginSlot; i < EquipmentIndex.NumAllWeaponSlots; i += 1)
        {
            ItemObject? item = equipment[i].Item;
            if (item != null
                && item.ItemType is not (ItemObject.ItemTypeEnum.Arrows or ItemObject.ItemTypeEnum.Bolts or ItemObject.ItemTypeEnum.Bullets or ItemObject.ItemTypeEnum.Banner))
            {
                weapons.Add(item.ItemType.ToString().Replace("Weapon", string.Empty));
            }
        }

        return weapons.Count == 0 ? "Unarmed" : string.Join("+", weapons);
    }

    private static void AppendResult(StringBuilder report, Forces attackers, Forces defenders, MultiplayerRoundController roundController, float duration)
    {
        string reason = roundController.RoundEndReason switch
        {
            RoundEndReason.SideDepleted => "the other team is dead",
            RoundEndReason.RoundTimeEnded => "time ran out",
            _ => "flag",
        };
        if (roundController.RoundWinner is not (BattleSideEnum.Attacker or BattleSideEnum.Defender))
        {
            AppendLine(report, $"RESULT: draw after {duration:0}s ({reason})");
            return;
        }

        bool attackersWon = roundController.RoundWinner == BattleSideEnum.Attacker;
        Forces winner = attackersWon ? attackers : defenders;
        Forces loser = attackersWon ? defenders : attackers;
        AppendLine(report, $"RESULT: {(attackersWon ? "ATTACKERS" : "DEFENDERS")} won after {duration:0}s ({reason})");
        AppendLine(report, $"MARGIN: {winner.HealthShare - loser.HealthShare:P0} (health left: winner {winner.HealthShare:P0}, loser {loser.HealthShare:P0}). Alive: {winner.Alive}/{winner.Count} against {loser.Alive}/{loser.Count}");
    }

    private static void AppendLine(StringBuilder report, FormattableString line) => report.AppendLine(line.ToString(CultureInfo.InvariantCulture));

    private object CreateData(Mission mission, MultiplayerRoundController roundController, float duration)
    {
        return new
        {
            Version = typeof(CaptainRoundReport).Assembly.GetName().Version?.ToString(),
            Time = DateTime.UtcNow,
            Instance = CrpgServerConfiguration.Instance,
            Map = mission.SceneName,
            Round = roundController.RoundCount,
            Duration = Math.Round(duration, 1),
            Winner = roundController.RoundWinner.ToString(),
            EndReason = roundController.RoundEndReason.ToString(),
            Bots = BotsCount,
            Formula = CaptainBotStrength.Version,
            Armies = _armies.Select(a => new
            {
                Side = a.Team.Side.ToString(),
                UserId = a.User?.Id,
                CharacterId = a.Character?.Id,

                // Null for the captain's character and its copies, whose build is the one of the character.
                Formation = a.FormationNumber,
                a.PresetName,
                a.Share,
                a.Character?.Level,
                a.Character?.Generation,
                Class = a.Character?.Class.ToString(),
                a.Characteristics?.Attributes,
                a.Characteristics?.Skills,
                a.Characteristics?.WeaponProficiencies,
                a.Items,
                a.FightingStyle,
                a.CountByWeapons,
                a.Count,
                StrengthOfEach = Math.Round(a.Strength / a.Count, 3),
                GearValueOfEach = a.GearValue / a.Count,
                HeadArmor = Math.Round(a.HeadArmor / a.Count, 1),
                BodyArmor = Math.Round(a.BodyArmor / a.Count, 1),
                a.Dead,
                a.AliveTimeline,
                MaxHealth = Math.Round(a.MaxHealth),
                HealthLeft = Math.Round(a.Health),
                a.Kills,
                a.CaptainKills,
                Damage = Math.Round(a.Damage),
                CaptainDamage = Math.Round(a.CaptainDamage),
                DamageTaken = Math.Round(a.DamageTaken),
                DamageToHorses = Math.Round(a.DamageToHorses),
                TeamDamage = Math.Round(a.TeamDamage),
                a.Shots,
                a.MissileHits,
                MissileDamage = Math.Round(a.MissileDamage),
                a.HorsesCount,
                SecondsAlive = Math.Round(a.SecondsAlive),
                SecondsMounted = Math.Round(a.SecondsMounted),
            }),
        };
    }

    private Forces AppendTeam(StringBuilder report, string name, Team team)
    {
        List<Army> armies = _armies.Where(a => a.Team == team).OrderByDescending(a => a.Count).ToList();
        Forces forces = new(
            armies.Sum(a => a.Count),
            armies.Sum(a => a.Count - a.Dead),
            armies.Sum(a => a.Health) / Math.Max(armies.Sum(a => a.MaxHealth), 1f));
        long gearValue = armies.Sum(a => a.GearValue);
        AppendLine(report, $"{name}: {forces.Count} men, {armies.Sum(a => a.MaxHealth):0} health, gear {gearValue:N0} gold, strength {armies.Sum(a => a.Strength):N1}");
        foreach (Army army in armies)
        {
            string captain = army.Captain == null
                ? "No captain"
                : army.FormationNumber != null
                    ? $"{army.Captain.Name}, formation {army.FormationNumber} ({army.PresetName}, {army.Share}%)"
                    : $"{army.Captain.Name} (level {army.Character?.Level ?? 0})";
            string weapons = string.Join(", ", army.CountByWeapons.OrderByDescending(w => w.Value).Select(w => $"{w.Value} {w.Key}"));
            AppendLine(report, $"  {captain}: {army.Count} men | average gear {army.GearValue / army.Count:N0} gold, {army.HeadArmor / army.Count:0} head armor, {army.BodyArmor / army.Count:0} body armor | {weapons}");
            AppendLine(report, $"    {army.Kills} kills, {army.Dead} dead, {army.Damage:0} damage dealt");
        }

        return forces;
    }

    private readonly record struct Forces(int Count, int Alive, float HealthShare);

    private class Army
    {
        public Team Team { get; }
        public MissionPeer? Captain { get; }
        public CrpgUser? User { get; }
        public int? FormationNumber { get; }
        public string? PresetName { get; }
        public int? Share { get; }
        public CrpgCharacter? Character { get; set; }
        public CrpgCharacterCharacteristics? Characteristics { get; set; }
        public string? FightingStyle { get; set; }
        public Dictionary<string, string>? Items { get; set; }
        public Dictionary<string, int> CountByWeapons { get; } = new();

        /// <summary>How many are alive every 10 seconds.</summary>
        public List<int> AliveTimeline { get; } = new();
        public int Count { get; set; }
        public int Dead { get; set; }
        public int Kills { get; set; }
        public float Damage { get; set; }
        public float MaxHealth { get; set; }
        public float Health { get; set; }
        public long GearValue { get; set; }
        public double Strength { get; set; }
        public double BotStrength { get; set; }
        public float HeadArmor { get; set; }
        public float BodyArmor { get; set; }
        public int CaptainKills { get; set; }
        public float CaptainDamage { get; set; }
        public float DamageTaken { get; set; }
        public float DamageToHorses { get; set; }
        public float TeamDamage { get; set; }
        public int Shots { get; set; }
        public int MissileHits { get; set; }
        public float MissileDamage { get; set; }
        public int HorsesCount { get; set; }
        public float SecondsAlive { get; set; }
        public float SecondsMounted { get; set; }

        public Army(Team team, MissionPeer? captain, CrpgUser? user, CrpgCaptainFormation? troop)
        {
            Team = team;
            Captain = captain;
            User = user;
            FormationNumber = troop?.Number;
            PresetName = troop?.PresetName;
            Share = troop?.Share;
        }
    }
}

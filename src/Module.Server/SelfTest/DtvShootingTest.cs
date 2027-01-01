using System.Globalization;
using Crpg.Module.Common.BotShooting;
using Crpg.Module.Helpers;
using Crpg.Module.Modes.Dtv;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.SelfTest;

/// <summary>
/// Plays a round of DTV against players who don't do anything and can't be hurt, and compares the distance of each shot with the
/// reach of the weapon.
/// </summary>
internal class DtvShootingTest
{
    private const float WaveDuration = 50f;
    private const int MaxWaves = 3;

    /// <summary>Bots are updated 4 times per second, and need time to release.</summary>
    private const float Tolerance = 5f;

    private readonly Mission _mission;
    private readonly Action<bool, string, string> _report;
    private readonly Action<string> _write;
    private readonly ShotRecorder _shots = new();

    public DtvShootingTest(Mission mission, Action<bool, string, string> report, Action<string> write)
    {
        _mission = mission;
        _report = report;
        _write = write;
    }

    /// <param name="round">From 1.</param>
    /// <param name="isLimited">False to play without <see cref="BotShootingServer"/>, to compare.</param>
    public IEnumerable<bool> Run(int round, bool isLimited)
    {
        _mission.AddMissionBehavior(_shots);
        if (!isLimited)
        {
            _mission.RemoveMissionBehavior(_mission.GetMissionBehavior<BotShootingServer>());
        }

        CrpgDtvServer server = _mission.GetMissionBehavior<CrpgDtvServer>();
        foreach (bool wait in WaitFor("viscount spawned", 60f, () => _mission.DefenderTeam != null && _mission.DefenderTeam.ActiveAgents.Any(a => a.IsAIControlled)))
        {
            yield return wait;
        }

        ReflectionHelper.SetField(server, "_currentRound", round - 2);
        ReflectionHelper.InvokeMethod(server, "StartNextRound", Array.Empty<object>());
        for (int wave = 1; wave <= MaxWaves; wave += 1)
        {
            foreach (bool wait in WaitFor($"round {round}, wave {wave} spawned", 40f, () => GetAttackers().Length != 0))
            {
                ProtectDefenders();
                yield return wait;
            }

            DateTime end = DateTime.UtcNow.AddSeconds(WaveDuration);
            while (DateTime.UtcNow < end)
            {
                ProtectDefenders();
                yield return true;
            }

            Agent[] silent = GetAttackers().Where(a => a.GetRangedWeapon() != null && !_shots.Shooters.Contains(a)).ToArray();
            _write(string.Format(
                CultureInfo.InvariantCulture,
                "wave {0}: {1} bots, {2} of the {3} with a ranged weapon never used it, {4}",
                wave, GetAttackers().Length, silent.Length, GetAttackers().Count(a => a.GetRangedWeapon() != null),
                string.Join(" ", silent.Select(Describe))));
            var throwers = GetAttackers()
                .Select(a => (agent: a, weapon: Enumerable.Range(0, 4).Select(i => a.SpawnEquipment[(EquipmentIndex)i].Item).FirstOrDefault(i => i?.WeaponComponent.Weapons.Any(w => w.IsRangedWeapon) == true)))
                .Where(a => a.weapon != null)
                .GroupBy(a => a.weapon!.StringId);
            foreach (var group in throwers)
            {
                _write($"used {group.Key} {group.Count(a => _shots.Shooters.Contains(a.agent))}/{group.Count()}");
            }

            foreach (Agent agent in GetAttackers())
            {
                _mission.KillAgentCheat(agent);
            }

            yield return true;
        }

        foreach (var (name, shots) in _shots.ByWeapon.OrderBy(s => s.Key))
        {
            int beyond = shots.Distances.Count(d => d > shots.Reach + Tolerance);
            _report(beyond == 0 || !isLimited, name, string.Format(
                CultureInfo.InvariantCulture,
                "reach {0:0} m, {1} shots from {2:0} to {3:0} m, {4} beyond reach, {5} hits",
                shots.Reach, shots.Distances.Count, shots.Distances.Min(), shots.Distances.Max(), beyond, shots.Hits));
        }
    }

    private static float GetDistance(Agent agent)
    {
        return Mission.Current.DefenderTeam.ActiveAgents.Select(a => a.Position.AsVec2.Distance(agent.Position.AsVec2)).DefaultIfEmpty(0f).Min();
    }

    private static string Describe(Agent agent)
    {
        var weapons = Enumerable.Range(0, 4)
            .Select(i => agent.Equipment[i])
            .Where(w => !w.IsEmpty)
            .Select(w => $"{w.Item.StringId}x{w.Amount}{(w.GetRangedUsageIndex() >= 0 ? "(ranged)" : string.Empty)}");
        BotArcherComponent? archer = agent.GetComponent<BotArcherComponent>();
        return string.Format(
            CultureInfo.InvariantCulture,
            "[{0} at {1:0} m, holds {2}, has {3}, in range {4}, closing {5}, shoot frequency {6:0.00}]",
            agent.Character.StringId, GetDistance(agent), agent.WieldedWeapon.Item?.StringId, string.Join("+", weapons),
            archer?.IsEnemyInRange, archer?.ClosingDistance, agent.GetAgentDrivenPropertyValue(DrivenProperty.AiShootFreq));
    }

    private Agent[] GetAttackers() => _mission.AttackerTeam.ActiveAgents.Where(a => a.IsHuman && a.IsAIControlled).ToArray();

    private void ProtectDefenders()
    {
        foreach (Agent agent in _mission.DefenderTeam.ActiveAgents)
        {
            if (agent.CurrentMortalityState != Agent.MortalityState.Invulnerable)
            {
                agent.SetMortalityState(Agent.MortalityState.Invulnerable);
            }
        }
    }

    private IEnumerable<bool> WaitFor(string name, float timeout, Func<bool> condition)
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

        _report(true, name, string.Empty);
    }

    private class WeaponShots
    {
        public float Reach { get; set; }
        public List<float> Distances { get; } = new();
        public int Hits { get; set; }
    }

    private class ShotRecorder : MissionLogic
    {
        public Dictionary<string, WeaponShots> ByWeapon { get; } = new();
        public HashSet<Agent> Shooters { get; } = new();

        public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
        {
            MissionWeapon weapon = shooterAgent.Equipment[weaponIndex];
            if (!shooterAgent.IsAIControlled || shooterAgent.Team != Mission.AttackerTeam || weapon.IsEmpty || weapon.GetRangedUsageIndex() < 0)
            {
                return;
            }

            Shooters.Add(shooterAgent);
            WeaponShots shots = GetShots(shooterAgent, weapon);
            Agent? target = shooterAgent.GetTargetAgent();
            shots.Distances.Add(target?.Position.AsVec2.Distance(shooterAgent.Position.AsVec2) ?? GetDistance(shooterAgent));
        }

        public override void OnMissileHit(Agent attacker, Agent victim, bool isCanceled, AttackCollisionData collisionData)
        {
            if (attacker != null && attacker.IsAIControlled && victim?.Team == Mission.DefenderTeam && attacker.GetRangedWeapon() is var (slot, _))
            {
                GetShots(attacker, attacker.Equipment[slot]).Hits += 1;
            }
        }

        private WeaponShots GetShots(Agent agent, MissionWeapon weapon)
        {
            string key = $"{agent.Character.StringId} {weapon.Item.StringId}";
            if (!ByWeapon.TryGetValue(key, out WeaponShots? shots))
            {
                shots = new WeaponShots { Reach = MissileReach.Get(weapon.GetWeaponComponentDataForUsage(weapon.GetRangedUsageIndex())) };
                ByWeapon.Add(key, shots);
            }

            return shots;
        }
    }
}

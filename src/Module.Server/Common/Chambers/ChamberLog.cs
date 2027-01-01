using System.Text;
using TaleWorlds.Library;
using TaleWorlds.ModuleManager;
using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Common.Chambers;

/// <summary>
/// Writes the chamber attempts to <c>Modules/cRPGLogs/chambers_[instance]_[date].tsv</c>. The file is next to the module
/// and not inside it, because its folder is replaced when a new version is deployed.
/// </summary>
internal class ChamberLog
{
    private const float FlushInterval = 10f;

    private static readonly string Header = string.Join("\t", "time", "result", "attacker", "defender",
        "attacker_weapon", "defender_weapon", "attacker_direction", "defender_direction", "released", "ping_ms",
        "server_lead_ms", "lead_ms", "reaction_ms", "facing_deg", "window_start_ms", "window_end_ms");

    private readonly StringBuilder _lines = new();
    private float _nextFlushTime;

    public void Add(ChamberAttempt attempt)
    {
        _lines.AppendLine(FormattableString.Invariant(
            $"{DateTime.UtcNow:O}\t{attempt.Result}\t{GetName(attempt.Attacker)}\t{GetName(attempt.Defender)}\t{GetWeapon(attempt.Attacker)}\t{GetWeapon(attempt.Defender)}\t{attempt.AttackerDirection}\t{attempt.DefenderDirection}\t{attempt.Released}\t{attempt.Ping:0}\t{attempt.ServerLead:0}\t{attempt.Lead:0}\t{attempt.ReactionTime:0}\t{attempt.FacingAngle:0}\t{ChamberConstants.WindowStart.Value:0}\t{ChamberConstants.WindowEnd.Value:0}"));
    }

    public void OnTick(float time)
    {
        if (time >= _nextFlushTime)
        {
            _nextFlushTime = time + FlushInterval;
            Flush();
        }
    }

    public void Flush()
    {
        if (_lines.Length == 0)
        {
            return;
        }

        try
        {
            string directory = Path.GetFullPath(Path.Combine(ModuleHelper.GetModuleFullPath("cRPG"), "..", "cRPGLogs"));
            string path = Path.Combine(directory, $"chambers_{CrpgServerConfiguration.Instance}_{DateTime.Now:yyyy-MM-dd}.tsv");
            Directory.CreateDirectory(directory);
            if (!File.Exists(path))
            {
                File.WriteAllText(path, Header + Environment.NewLine);
            }

            File.AppendAllText(path, _lines.ToString());
        }
        catch (Exception e)
        {
            Debug.Print($"Could not write the chamber log: {e}", color: Debug.DebugColor.Red);
        }

        _lines.Clear();
    }

    private static string GetName(Agent agent)
    {
        int? userId = agent.MissionPeer?.GetComponent<CrpgPeer>()?.User?.Id;
        return userId?.ToString() ?? "bot";
    }

    private static string GetWeapon(Agent agent)
    {
        MissionWeapon weapon = agent.WieldedWeapon;
        return weapon.IsEmpty ? "none" : weapon.Item.StringId;
    }
}

using TaleWorlds.MountAndBlade;

namespace Crpg.Module.Common.Chambers;

/// <summary>The last melee attack an agent started.</summary>
internal class MeleeAttack
{
    /// <summary>The progress of a readied attack only goes back when the same attack starts again.</summary>
    private const float RestartProgressDrop = 0.2f;

    private Agent.ActionCodeType _actionType = Agent.ActionCodeType.Other;
    private float _readyProgress;

    public Agent.UsageDirection Direction { get; private set; } = Agent.UsageDirection.None;
    public float ReadyTime { get; private set; } = float.MinValue;
    public float ReleaseTime { get; private set; } = float.MinValue;
    public bool IsReadied => _actionType == Agent.ActionCodeType.ReadyMelee;
    public bool IsReleased => _actionType == Agent.ActionCodeType.ReleaseMelee;

    /// <param name="agent">The agent the attack belongs to.</param>
    /// <param name="time">The mission time of the tick where the current action of the agent was set.</param>
    public void Update(Agent agent, float time)
    {
        Agent.ActionCodeType actionType = agent.GetCurrentActionType(1);
        if (actionType == Agent.ActionCodeType.ReadyMelee)
        {
            Agent.UsageDirection direction = agent.GetCurrentActionDirection(1);
            float progress = agent.GetCurrentActionProgress(1);
            if (!IsReadied || direction != Direction || progress < _readyProgress - RestartProgressDrop)
            {
                Direction = direction;
                ReadyTime = time;
            }

            _readyProgress = progress;
        }
        else if (actionType == Agent.ActionCodeType.ReleaseMelee && !IsReleased)
        {
            ReleaseTime = time;
        }

        _actionType = actionType;
    }
}

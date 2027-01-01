using System;
using System.Collections.Generic;

namespace CapAlarm;

public enum AlertLevel
{
    None = 0,
    NearCap = 1,
    Full = 2,
}

/// <summary>Decides when an alarm is due. Has no game dependencies.</summary>
public sealed class AlertTracker
{
    private sealed class State
    {
        public AlertLevel Level;
        public DateTime LastAlert;
    }

    private readonly Dictionary<uint, State> states = new();

    public static AlertLevel LevelFor(int count, int warnAt, int cap) =>
        count >= cap ? AlertLevel.Full
        : count >= warnAt ? AlertLevel.NearCap
        : AlertLevel.None;

    /// <summary>Returns the alarm to raise now, or None if nothing new happened.</summary>
    public AlertLevel Update(uint itemId, int count, int warnAt, int cap, TimeSpan repeat, DateTime now)
    {
        var level = LevelFor(count, warnAt, cap);
        if (level == AlertLevel.None)
        {
            // Dropped below the warning point, so the next climb alarms again.
            states.Remove(itemId);
            return AlertLevel.None;
        }

        if (!states.TryGetValue(itemId, out var state))
        {
            state = new State();
            states[itemId] = state;
        }

        var climbed = level > state.Level;
        var repeatDue = repeat > TimeSpan.Zero && now - state.LastAlert >= repeat;
        state.Level = level;

        if (!climbed && !repeatDue)
            return AlertLevel.None;

        state.LastAlert = now;
        return level;
    }

    public void Forget(uint itemId) => states.Remove(itemId);

    public void Clear() => states.Clear();
}

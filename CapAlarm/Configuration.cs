using System;
using System.Collections.Generic;
using Dalamud.Configuration;

namespace CapAlarm;

[Serializable]
public class WatchedItem
{
    public uint ItemId { get; set; }
    public int Cap { get; set; }
    public int WarnAt { get; set; }
}

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public bool Enabled { get; set; } = true;
    public bool ShowTracker { get; set; }
    public bool HideTrackerInDuty { get; set; } = true;
    public bool ShowTotals { get; set; } = true;
    public int CrystalWarnAt { get; set; } = 9500;
    public HashSet<uint> MutedCrystals { get; set; } = new();
    public List<WatchedItem> CustomItems { get; set; } = new();

    public bool PlaySound { get; set; } = true;
    public int SoundEffect { get; set; } = 6;
    public bool ShowToast { get; set; } = true;
    public bool ShowChat { get; set; } = true;
    public bool FlashTaskbar { get; set; } = true;

    /// <summary>Minutes between reminders while still near the cap. 0 is off.</summary>
    public int RepeatMinutes { get; set; }

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}

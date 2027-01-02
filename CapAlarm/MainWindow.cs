using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace CapAlarm;

public sealed class MainWindow : Window
{
    private readonly Plugin plugin;
    private readonly Dictionary<uint, int> pendingEdits = new();
    private string search = string.Empty;
    private List<(uint Id, string Name, int Stack)> results = new();

    public MainWindow(Plugin plugin) : base("Cap Alarm###CapAlarmMain")
    {
        this.plugin = plugin;
        Size = new Vector2(520, 600);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    private Configuration Config => plugin.Config;

    public override void OnClose() => pendingEdits.Clear();

    public override void Draw()
    {
        Toggle("Alarm on", Config.Enabled, v => Config.Enabled = v);

        var showTracker = plugin.TrackerOpen;
        if (ImGui.Checkbox("Show the tracker window", ref showTracker))
            plugin.TrackerOpen = showTracker;
        Toggle("Hide the tracker window in duties", Config.HideTrackerInDuty, v => Config.HideTrackerInDuty = v);

        ImGui.TextUnformatted("Show totals including retainers for:");
        Toggle("Shards", Config.ShowShardTotals, v => Config.ShowShardTotals = v);
        ImGui.SameLine();
        Toggle("Crystals", Config.ShowCrystalTotals, v => Config.ShowCrystalTotals = v);
        ImGui.SameLine();
        Toggle("Clusters", Config.ShowClusterTotals, v => Config.ShowClusterTotals = v);

        if (ImGui.CollapsingHeader("Shards, crystals and clusters", ImGuiTreeNodeFlags.DefaultOpen))
            DrawCrystals();
        if (ImGui.CollapsingHeader("Other items", ImGuiTreeNodeFlags.DefaultOpen))
            DrawCustomItems();
        if (ImGui.CollapsingHeader("Alarm settings", ImGuiTreeNodeFlags.DefaultOpen))
            DrawAlarmSettings();
    }

    private void DrawCrystals()
    {
        Number("Warn me at (out of 9,999)", Config.CrystalWarnAt, 1, Plugin.CrystalCap, v => Config.CrystalWarnAt = v);
        ImGui.TextDisabled("Untick any you don't want an alarm for.");

        var totals = Enumerable.Range(0, 3).Where(Config.ShowsTotal).ToList();
        if (totals.Count > 0)
        {
            ImGui.TextWrapped(plugin.RetainersCounted == 0
                ? "Total is you plus your retainers. No retainers found yet: open each one once at a summoning bell."
                : $"Total is you plus {plugin.RetainersCounted} retainer(s), as last seen at a summoning bell. "
                  + "If one is missing, open it once.");
        }

        if (!ImGui.BeginTable(
                "crystals" + string.Concat(totals), // Each layout keeps its own column widths.
                4 + totals.Count,
                ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.SizingStretchProp))
            return;

        ImGui.TableSetupColumn("Element");
        for (var tier = 0; tier < 3; tier++)
        {
            ImGui.TableSetupColumn(Crystals.Tiers[tier]);
            if (Config.ShowsTotal(tier))
                ImGui.TableSetupColumn($"Total##{tier}");
        }

        ImGui.TableHeadersRow();

        foreach (var (name, offset) in Crystals.Elements)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(name);

            for (var tier = 0; tier < 3; tier++)
            {
                var id = Crystals.ItemId(tier, offset);
                ImGui.TableNextColumn();

                var watched = !Config.MutedCrystals.Contains(id);
                if (ImGui.Checkbox($"##watch{id}", ref watched))
                {
                    if (watched)
                        Config.MutedCrystals.Remove(id);
                    else
                        Config.MutedCrystals.Add(id);
                    plugin.Forget(id);
                    Config.Save();
                }

                ImGui.SameLine();
                CountText.Draw(plugin.Counts, id, Config.CrystalWarnAt, Plugin.CrystalCap);

                if (Config.ShowsTotal(tier))
                {
                    ImGui.TableNextColumn();
                    CountText.DrawTotal(plugin.Totals, id);
                }
            }
        }

        ImGui.EndTable();
    }

    private void DrawCustomItems()
    {
        WatchedItem? toRemove = null;
        foreach (var item in Config.CustomItems)
        {
            ImGui.PushID((int)item.ItemId);
            ImGui.TextUnformatted(Plugin.ItemName(item.ItemId));
            ImGui.SameLine();
            CountText.Draw(plugin.Counts, item.ItemId, item.WarnAt, item.Cap);
            ImGui.SameLine();
            if (ImGui.SmallButton("Remove"))
                toRemove = item;
            Number("Warn at", item.WarnAt, 1, item.Cap, v => item.WarnAt = v);
            Number("Cap", item.Cap, 1, 999_999_999, v =>
            {
                item.Cap = v;
                item.WarnAt = Math.Min(item.WarnAt, v);
            });
            ImGui.Separator();
            ImGui.PopID();
        }

        if (toRemove != null)
        {
            Config.CustomItems.Remove(toRemove);
            plugin.Forget(toRemove.ItemId);
            Config.Save();
        }

        ImGui.SetNextItemWidth(260);
        if (ImGui.InputTextWithHint("##search", "Add an item: type its name", ref search, 64))
            results = search.Trim().Length >= 3 ? Plugin.SearchItems(search.Trim()) : new();

        foreach (var result in results)
        {
            if (!ImGui.Selectable($"{result.Name}##{result.Id}"))
                continue;

            if (Config.CustomItems.All(i => i.ItemId != result.Id))
            {
                var cap = Math.Max(1, result.Stack);
                Config.CustomItems.Add(new WatchedItem
                {
                    ItemId = result.Id,
                    Cap = cap,
                    WarnAt = Math.Max(1, (int)(cap * 0.95)),
                });
                Config.Save();
            }

            search = string.Empty;
            results = new();
            break;
        }
    }

    private void DrawAlarmSettings()
    {
        Toggle("Play a sound", Config.PlaySound, v => Config.PlaySound = v);
        Number("Sound (1-16, same as <se.1> to <se.16>)", Config.SoundEffect, 1, 16, v => Config.SoundEffect = v);
        Toggle("Flash the taskbar icon when I'm tabbed out", Config.FlashTaskbar, v => Config.FlashTaskbar = v);
        Toggle("Show an on-screen message", Config.ShowToast, v => Config.ShowToast = v);
        Toggle("Show a chat message (only you see it)", Config.ShowChat, v => Config.ShowChat = v);
        Number("Remind me every X minutes (0 = off)", Config.RepeatMinutes, 0, 120, v => Config.RepeatMinutes = v);
        if (ImGui.Button("Test alarm"))
            plugin.TestAlarm();
        ImGui.SameLine();
        if (ImGui.Button("Test in 5 seconds (tab out now)"))
            plugin.TestAlarm(5);
    }

    private void Toggle(string label, bool value, Action<bool> set)
    {
        if (!ImGui.Checkbox(label, ref value))
            return;
        set(value);
        Config.Save();
    }

    private void Number(string label, int value, int min, int max, Action<int> set)
    {
        // Hold edits until typing is finished, so a half-typed number can't set off the alarm.
        var id = ImGui.GetID(label);
        if (pendingEdits.TryGetValue(id, out var pending))
            value = pending;

        ImGui.SetNextItemWidth(120);
        if (ImGui.InputInt(label, ref value))
            pendingEdits[id] = value;

        if (ImGui.IsItemActive() || !pendingEdits.Remove(id, out var final))
            return;
        set(Math.Clamp(final, min, max));
        Config.Save();
    }
}

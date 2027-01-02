using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace CapAlarm;

/// <summary>Small window that stays on screen and shows the count of everything being watched.</summary>
public sealed class TrackerWindow : Window
{
    // The part after ### is the window's identity, so its place and size survive title changes.
    private const string Id = "###CapAlarmTracker";

    private readonly Plugin plugin;

    public TrackerWindow(Plugin plugin) : base("Cap Alarm" + Id)
    {
        this.plugin = plugin;
        Size = new Vector2(420, 230);
        SizeCondition = ImGuiCond.FirstUseEver;

        // It stays up during play, so Escape shouldn't close it.
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        IsOpen = plugin.Config.ShowTracker;

        // In the title bar, so it takes no room and still works while collapsed.
        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.Cog,
            IconOffset = new Vector2(2, 1),
            Click = _ => plugin.ToggleWindow(),
            ShowTooltip = () => ImGui.SetTooltip("Cap Alarm settings"),
        });
    }

    private Configuration Config => plugin.Config;

    // Only skips drawing, so the window comes back by itself when the duty ends.
    public override bool DrawConditions() =>
        Plugin.ClientState.IsLoggedIn && !(Config.HideTrackerInDuty && Plugin.InDuty);

    public override void OnOpen() => Remember(true);

    public override void OnClose() => Remember(false);

    public override void PreDraw()
    {
        // The title is all that shows while collapsed, so it carries the summary.
        var near = CountNearCap();
        WindowName = (near > 0 ? $"Cap Alarm: {near} near cap" : "Cap Alarm") + Id;

        // The total columns need room, so a window saved at the old narrow size grows to fit them.
        var tiers = TrackedTiers();
        var totals = tiers.Count(Config.ShowsTotal);
        var width = totals > 0 ? Math.Max(140, 80 + (50 * tiers.Count) + (65 * totals)) : 140;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(width, 60),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
        var hasCrystals = Crystals.All.Any(IsTracked);
        var hasItems = Config.CustomItems.Count > 0;

        if (!hasCrystals && !hasItems)
        {
            ImGui.TextWrapped("Nothing tracked. Type /capalarm to choose items.");
            return;
        }

        if (hasCrystals && ImGui.CollapsingHeader("Crystals", ImGuiTreeNodeFlags.DefaultOpen))
            DrawCrystals();
        if (hasItems && ImGui.CollapsingHeader("Other items", ImGuiTreeNodeFlags.DefaultOpen))
            DrawItems();
    }

    private void DrawCrystals()
    {
        // Leave out any row or column that has nothing tracked in it.
        var tiers = TrackedTiers();
        var totals = tiers.Where(Config.ShowsTotal).ToList();
        var columns = 1 + tiers.Count + totals.Count;
        var tableId = $"crystals{string.Concat(tiers)}-{string.Concat(totals)}";
        if (!ImGui.BeginTable(tableId, columns, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
            return;

        ImGui.TableSetupColumn("##element");
        foreach (var tier in tiers)
        {
            ImGui.TableSetupColumn(Crystals.Tiers[tier]);
            if (Config.ShowsTotal(tier))
                ImGui.TableSetupColumn($"Total##{tier}");
        }

        ImGui.TableHeadersRow();

        foreach (var (name, offset) in Crystals.Elements)
        {
            if (!tiers.Any(t => IsTracked(Crystals.ItemId(t, offset))))
                continue;

            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(name);

            foreach (var tier in tiers)
            {
                ImGui.TableNextColumn();
                var id = Crystals.ItemId(tier, offset);
                if (IsTracked(id))
                    CountText.Draw(plugin.Counts, id, Config.CrystalWarnAt, Plugin.CrystalCap);

                if (!Config.ShowsTotal(tier))
                    continue;
                ImGui.TableNextColumn();
                if (IsTracked(id))
                    CountText.DrawTotal(plugin.Totals, id);
            }
        }

        ImGui.EndTable();
    }

    private void DrawItems()
    {
        if (!ImGui.BeginTable("items", 2, ImGuiTableFlags.RowBg))
            return;

        ImGui.TableSetupColumn("Item", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("Count", ImGuiTableColumnFlags.WidthFixed);

        foreach (var item in Config.CustomItems)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(Plugin.ItemName(item.ItemId));
            ImGui.TableNextColumn();
            CountText.Draw(plugin.Counts, item.ItemId, item.WarnAt, item.Cap);
            ImGui.SameLine(0, 0);
            ImGui.TextDisabled($" / {item.Cap:N0}");
        }

        ImGui.EndTable();
    }

    private List<int> TrackedTiers() =>
        Enumerable.Range(0, Crystals.Tiers.Length)
            .Where(t => Crystals.Elements.Any(e => IsTracked(Crystals.ItemId(t, e.Offset))))
            .ToList();

    private bool IsTracked(uint crystalId) => !Config.MutedCrystals.Contains(crystalId);

    private int CountNearCap() =>
        Crystals.All.Count(id => IsTracked(id) && IsNear(id, Config.CrystalWarnAt, Plugin.CrystalCap))
        + Config.CustomItems.Count(item => IsNear(item.ItemId, item.WarnAt, item.Cap));

    private bool IsNear(uint itemId, int warnAt, int cap) =>
        plugin.Counts.TryGetValue(itemId, out var count)
        && AlertTracker.LevelFor(count, warnAt, cap) != AlertLevel.None;

    private void Remember(bool open)
    {
        if (Config.ShowTracker == open)
            return;
        Config.ShowTracker = open;
        Config.Save();
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel.Sheets;

namespace CapAlarm;

public sealed unsafe class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IToastGui ToastGui { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private const string Command = "/capalarm";
    public const int CrystalCap = 9999;

    // Item IDs: shards 2-7, crystals 8-13, clusters 14-19.
    // Each group runs fire, ice, wind, earth, lightning, water.
    public const uint FirstCrystalId = 2;
    public const uint LastCrystalId = 19;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    public Configuration Config { get; }

    /// <summary>Latest counts by item ID. Empty while logged out.</summary>
    public Dictionary<uint, int> Counts { get; } = new();

    /// <summary>Shards, crystals and clusters on the character plus all retainers. Never sets off the alarm.</summary>
    public Dictionary<uint, int> Totals { get; } = new();

    /// <summary>How many retainers the totals include.</summary>
    public int RetainersCounted { get; private set; }

    private readonly WindowSystem windowSystem = new("CapAlarm");
    private readonly MainWindow window;
    private readonly TrackerWindow trackerWindow;
    private readonly AlertTracker tracker = new();
    private DateTime nextCheck = DateTime.MinValue;

    public Plugin()
    {
        Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        window = new MainWindow(this);
        windowSystem.AddWindow(window);
        trackerWindow = new TrackerWindow(this);
        windowSystem.AddWindow(trackerWindow);

        CommandManager.AddHandler(Command, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Cap Alarm. Use \"/capalarm tracker\" to show or hide the tracker window.",
        });

        PluginInterface.UiBuilder.Draw += windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleWindow;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleWindow;
        Framework.Update += OnUpdate;
        ClientState.Logout += OnLogout;
    }

    public void Dispose()
    {
        ClientState.Logout -= OnLogout;
        Framework.Update -= OnUpdate;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleWindow;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleWindow;
        PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        CommandManager.RemoveHandler(Command);
        windowSystem.RemoveAllWindows();
    }

    public static bool InDuty =>
        Condition[ConditionFlag.BoundByDuty]
        || Condition[ConditionFlag.BoundByDuty56]
        || Condition[ConditionFlag.BoundByDuty95];

    public static bool IsCrystal(uint itemId) => itemId is >= FirstCrystalId and <= LastCrystalId;

    public static string ItemName(uint itemId) =>
        DataManager.GetExcelSheet<Item>().TryGetRow(itemId, out var row) ? row.Name.ExtractText() : $"Item {itemId}";

    public void Forget(uint itemId) => tracker.Forget(itemId);

    public void TestAlarm(int delaySeconds = 0) =>
        Framework.RunOnTick(
            () => Raise(new List<string> { "Test alarm: Fire Shard 9,500 / 9,999" }, false),
            TimeSpan.FromSeconds(delaySeconds));

    public bool TrackerOpen
    {
        get => trackerWindow.IsOpen;
        set => trackerWindow.IsOpen = value;
    }

    private void OnCommand(string command, string arguments)
    {
        if (arguments.Trim().Equals("tracker", StringComparison.OrdinalIgnoreCase))
            trackerWindow.Toggle();
        else
            ToggleWindow();
    }

    public void ToggleWindow() => window.Toggle();

    private void OnLogout(int type, int code)
    {
        tracker.Clear();
        Counts.Clear();
        Totals.Clear();
        RetainersCounted = 0;
    }

    private void OnUpdate(IFramework framework)
    {
        var now = DateTime.UtcNow;
        if (now < nextCheck)
            return;
        nextCheck = now + CheckInterval;

        if (!ClientState.IsLoggedIn || !ReadCounts())
            return;

        if (!Config.Enabled)
        {
            tracker.Clear();
            return;
        }

        var repeat = TimeSpan.FromMinutes(Config.RepeatMinutes);
        var messages = new List<string>();
        var anyFull = false;

        void Check(uint itemId, int warnAt, int cap)
        {
            var count = Counts.GetValueOrDefault(itemId);
            var level = tracker.Update(itemId, count, warnAt, cap, repeat, now);
            if (level == AlertLevel.None)
                return;

            anyFull |= level == AlertLevel.Full;
            var state = level == AlertLevel.Full ? "is full" : "is almost full";
            messages.Add($"{ItemName(itemId)} {state}: {count:N0} / {cap:N0}");
        }

        for (var id = FirstCrystalId; id <= LastCrystalId; id++)
        {
            if (!Config.MutedCrystals.Contains(id))
                Check(id, Config.CrystalWarnAt, CrystalCap);
        }

        foreach (var item in Config.CustomItems)
            Check(item.ItemId, item.WarnAt, item.Cap);

        if (messages.Count > 0)
            Raise(messages, anyFull);
    }

    /// <summary>Reads the counts from the game. Returns false if the inventory isn't loaded yet.</summary>
    private bool ReadCounts()
    {
        var manager = InventoryManager.Instance();
        if (manager == null)
            return false;

        var container = manager->GetInventoryContainer(InventoryType.Crystals);
        if (container == null || !container->IsLoaded)
            return false;

        Counts.Clear();
        for (var i = 0; i < container->Size; i++)
        {
            var slot = container->GetInventorySlot(i);
            if (slot != null && IsCrystal(slot->ItemId))
                Counts[slot->ItemId] = (int)slot->Quantity;
        }

        ReadTotals(manager);

        foreach (var item in Config.CustomItems)
        {
            Counts[item.ItemId] = manager->GetInventoryItemCount(item.ItemId)
                                  + manager->GetInventoryItemCount(item.ItemId, true);
        }

        return true;
    }

    /// <summary>
    /// Adds up the crystals on the character and its retainers. The game remembers what each retainer held
    /// when last opened (its own item search uses the same record), so this works away from a bell.
    /// </summary>
    private void ReadTotals(InventoryManager* manager)
    {
        Totals.Clear();
        RetainersCounted = 0;
        foreach (var id in Crystals.All)
            Totals[id] = Counts.GetValueOrDefault(id);

        // The record lags behind while a retainer is open, so read that one directly.
        ulong openRetainer = 0;
        var retainers = RetainerManager.Instance();
        var live = manager->GetInventoryContainer(InventoryType.RetainerCrystals);
        if (Condition[ConditionFlag.OccupiedSummoningBell] && retainers != null && live != null && live->IsLoaded)
            openRetainer = retainers->LastSelectedRetainerId;

        if (openRetainer != 0)
        {
            RetainersCounted++;
            for (var i = 0; i < live->Size; i++)
            {
                var slot = live->GetInventorySlot(i);
                if (slot != null && IsCrystal(slot->ItemId))
                    Totals[slot->ItemId] += (int)slot->Quantity;
            }
        }

        var finder = ItemFinderModule.Instance();
        if (finder == null)
            return;

        foreach (var (retainerId, inventory) in finder->RetainerInventories)
        {
            if (retainerId == openRetainer || inventory.Value == null)
                continue;

            RetainersCounted++;
            var quantities = inventory.Value->CrystalQuantities;
            for (var i = 0; i < quantities.Length; i++)
                Totals[FirstCrystalId + (uint)i] += quantities[i];
        }
    }

    private void Raise(List<string> messages, bool full)
    {
        if (Config.ShowChat)
        {
            foreach (var message in messages)
                ChatGui.Print(message, "Cap Alarm");
        }

        if (Config.ShowToast)
        {
            var text = messages.Count == 1 ? messages[0] : $"{messages.Count} items are at or near their cap";
            if (full)
                ToastGui.ShowError(text);
            else
                ToastGui.ShowNormal(text);
        }

        // Does nothing while the game is the active window.
        if (Config.FlashTaskbar)
            Util.FlashWindow();

        if (Config.PlaySound)
            UIGlobals.PlayChatSoundEffect((uint)Math.Clamp(Config.SoundEffect, 1, 16));
    }

    /// <summary>Finds items whose name contains the text, for the "add item" search.</summary>
    public static List<(uint Id, string Name, int Stack)> SearchItems(string text) =>
        DataManager.GetExcelSheet<Item>()
            .Where(row => row.RowId > 0 && !IsCrystal(row.RowId))
            .Select(row => (Id: row.RowId, Name: row.Name.ExtractText(), Stack: (int)row.StackSize))
            .Where(item => item.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(item => item.Name.Length)
            .Take(15)
            .ToList();
}

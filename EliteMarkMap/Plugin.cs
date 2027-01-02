using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;
using MapType = FFXIVClientStructs.FFXIV.Client.UI.Agent.MapType;

namespace EliteMarkMap;

/// <summary>Opens the game's map, with the spawn spots marked, when the cursor moves onto a weekly elite mark bill.</summary>
public sealed unsafe class Plugin : IDalamudPlugin
{
    private const string MapWindow = "AreaMap";
    private const uint SpotIcon = 60561; // the red map flag
    private const byte EliteBill = 2;    // MobHuntOrderType.Type: 1 is daily, 2 is weekly elite

    [PluginService] private static IFramework Framework { get; set; } = null!;
    [PluginService] private static IGameGui GameGui { get; set; } = null!;
    [PluginService] private static IDataManager DataManager { get; set; } = null!;
    [PluginService] private static IClientState ClientState { get; set; } = null!;
    [PluginService] private static ICondition Condition { get; set; } = null!;
    [PluginService] private static IChatGui Chat { get; set; } = null!;
    [PluginService] private static IPluginLog Log { get; set; } = null!;

    private sealed record Mark(byte Bill, int Kills, uint NameId, string Name, uint MapId, uint TerritoryId, string Zone);

    private readonly Dictionary<uint, byte> eliteBills; // key item id -> the game's index for that bill
    private uint hoveredItem;
    private Vector2 cursorOnMap = new(float.NaN); // where the cursor was when the map was last open

    private Mark? shown; // the mark whose spots belong on its zone's map

    public Plugin()
    {
        eliteBills = DataManager.GetExcelSheet<MobHuntOrderType>()
            .Where(bill => bill.Type == EliteBill)
            .ToDictionary(bill => bill.EventItem.RowId, bill => (byte)bill.RowId);
        Framework.Update += OnUpdate;
    }

    public void Dispose()
    {
        Framework.Update -= OnUpdate;
        Framework.RunOnFrameworkThread(ClearSpots);
    }

    private void OnUpdate(IFramework framework)
    {
        // The game's data is not reliable on a loading screen.
        if (Condition[ConditionFlag.BetweenAreas] || Condition[ConditionFlag.BetweenAreas51])
            return;

        var window = (AtkUnitBase*)GameGui.GetAddonByName(MapWindow).Address;
        var mapVisible = window != null && window->IsVisible;
        var input = UIInputData.Instance();
        var cursor = new Vector2(input->CursorInputs.PositionX, input->CursorInputs.PositionY);
        if (mapVisible)
            cursorOnMap = cursor;

        var item = (uint)GameGui.HoveredItem;
        if (item != hoveredItem)
        {
            hoveredItem = item;
            // Closing a map that covered the bill puts the cursor back on it. That must not open the map again.
            var mapJustClosed = !mapVisible && cursor == cursorOnMap;
            if (!mapJustClosed && eliteBills.TryGetValue(item, out var bill) && ReadMark(bill) is { } mark)
                OpenMap(mark);
        }

        UpdateSpots(mapVisible);
    }

    private static Mark? ReadMark(byte bill)
    {
        var hunt = MobHunt.Instance();
        if (hunt == null || !hunt->IsMarkBillObtained(bill))
            return null;

        var order = (uint)hunt->GetObtainedHuntOrderRowId(bill);
        if (!DataManager.GetSubrowExcelSheet<MobHuntOrder>().TryGetSubrow(order, 0, out var row)
            || row.Target.ValueNullable is not { } target
            || target.Map.ValueNullable is not { } map
            || map.TerritoryType.RowId == 0)
        {
            Log.Warning("No mark found for bill {Bill}, order {Order}.", bill, order);
            return null;
        }

        return new Mark(
            bill,
            hunt->GetKillCount(bill, 0),
            target.Name.RowId,
            target.Name.Value.Singular.ExtractText(),
            map.RowId,
            map.TerritoryType.RowId,
            map.PlaceName.Value.Name.ExtractText());
    }

    private void OpenMap(Mark mark)
    {
        var agent = AgentMap.Instance();
        if (agent == null)
            return;

        if (SpawnPoints.For(mark.NameId).Count == 0)
            Chat.Print($"{mark.Name} is in {mark.Zone}, but Elite Mark Map has no spawn spots for it yet.", "Elite Mark Map");

        ClearSpots();
        agent->OpenMap(mark.MapId, mark.TerritoryId, mark.Name, MapType.Centered);
        shown = mark;
    }

    /// <summary>
    /// Keeps the spots on the zone's map until the mark is dead, also after a teleport or when the map is reopened.
    /// The game drops them whenever it redraws a map.
    /// </summary>
    private void UpdateSpots(bool mapVisible)
    {
        if (shown == null)
            return;

        if (!ClientState.IsLoggedIn || IsDone(shown))
        {
            ClearSpots();
            return;
        }

        var agent = AgentMap.Instance();
        if (mapVisible && agent->SelectedMapId == shown.MapId && !HasSpots(agent))
            PlaceSpots(agent, shown);
    }

    // The game keeps the old kill count after a bill is finished, so compare it with the count at the time of the hover.
    private static bool IsDone(Mark mark)
    {
        var hunt = MobHunt.Instance();
        return !hunt->IsMarkBillObtained(mark.Bill) || hunt->GetKillCount(mark.Bill, 0) > mark.Kills;
    }

    private static bool HasSpots(AgentMap* agent)
    {
        for (var i = 0; i < agent->MapMarkerCount; i++)
        {
            if (agent->MapMarkers[i].MapMarker.IconId == SpotIcon)
                return true;
        }

        return false;
    }

    private void PlaceSpots(AgentMap* agent, Mark mark)
    {
        var before = agent->MapMarkerCount;
        agent->ResetMapMarkers(); // also makes the game redraw the markers
        var own = agent->MapMarkerCount;

        // The game holds a limited number of markers, and its own come first.
        var spots = SpawnPoints.For(mark.NameId);
        var placed = spots.Count(spot => agent->AddMapMarker(SpawnPoints.ToWorld(spot, agent->SelectedMapSizeFactorFloat), SpotIcon));
        Log.Information(
            "{Mark}: placed {Placed} of {Total} spots on map {Map}. Game markers: {Before} before, {Own} after reset.",
            mark.Name, placed, spots.Count, mark.MapId, before, own);

        if (placed == 0)
            shown = null;
    }

    private void ClearSpots()
    {
        if (shown == null)
            return;

        shown = null;
        var agent = AgentMap.Instance();
        if (agent != null && HasSpots(agent))
            agent->ResetMapMarkers();
    }
}

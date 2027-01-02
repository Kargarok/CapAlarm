using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace CapAlarm;

/// <summary>Draws a count, coloured by how close it is to its cap.</summary>
public static class CountText
{
    private static readonly Vector4 Orange = new(1f, 0.7f, 0.2f, 1f);
    private static readonly Vector4 Red = new(1f, 0.35f, 0.35f, 1f);

    public static void Draw(IReadOnlyDictionary<uint, int> counts, uint itemId, int warnAt, int cap)
    {
        if (!counts.TryGetValue(itemId, out var count))
        {
            ImGui.TextDisabled("-");
            return;
        }

        switch (AlertTracker.LevelFor(count, warnAt, cap))
        {
            case AlertLevel.Full:
                ImGui.TextColored(Red, $"{count:N0}");
                break;
            case AlertLevel.NearCap:
                ImGui.TextColored(Orange, $"{count:N0}");
                break;
            default:
                ImGui.TextUnformatted($"{count:N0}");
                break;
        }
    }

    /// <summary>Draws a total. It has no cap, so it is never coloured.</summary>
    public static void DrawTotal(IReadOnlyDictionary<uint, int> totals, uint itemId)
    {
        if (totals.TryGetValue(itemId, out var total))
            ImGui.TextUnformatted($"{total:N0}");
        else
            ImGui.TextDisabled("-");
    }
}

using System.Collections.Generic;
using System.Linq;

namespace CapAlarm;

/// <summary>How the 18 shards, crystals and clusters are laid out.</summary>
public static class Crystals
{
    // Element name and its offset within each group of six item IDs.
    public static readonly (string Name, uint Offset)[] Elements =
    {
        ("Fire", 0), ("Water", 5), ("Wind", 2), ("Earth", 3), ("Ice", 1), ("Lightning", 4),
    };

    public static readonly string[] Tiers = { "Shard", "Crystal", "Cluster" };

    public static readonly IReadOnlyList<uint> All =
        Enumerable.Range((int)Plugin.FirstCrystalId, (int)(Plugin.LastCrystalId - Plugin.FirstCrystalId + 1))
            .Select(id => (uint)id)
            .ToList();

    /// <summary>Tier is 0 for shards, 1 for crystals, 2 for clusters.</summary>
    public static uint ItemId(int tier, uint offset) => Plugin.FirstCrystalId + ((uint)tier * 6) + offset;
}

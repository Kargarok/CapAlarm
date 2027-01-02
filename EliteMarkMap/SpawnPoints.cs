using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace EliteMarkMap;

/// <summary>
/// The spots where each weekly elite mark can spawn. SpawnPoints.json lists them by the mark's BNpcName id, as the
/// coordinates the game shows on its map. The coordinates come from Hunt Helper (see HuntHelper-LICENSE.txt), which
/// lists them per zone. From Heavensward on, a zone has two marks with their own spots; which spot belongs to which
/// mark was matched against the FFXIV Console Games Wiki. Six spots that could not be settled (two in Yak T'el and
/// four in Living Memory) are listed for both marks.
/// </summary>
public static class SpawnPoints
{
    // A map is 2048 pixels wide and covers 41 coordinates at a size factor of 100.
    private const float PixelsPerCoordinate = 2048f / 41f;
    private const float MapCenter = 1024f;

    private static readonly Dictionary<uint, float[][]> ByMark = Load();

    public static IReadOnlyList<float[]> For(uint nameId) =>
        ByMark.TryGetValue(nameId, out var spots) ? spots : [];

    /// <summary>Turns map coordinates into a world position, for a map whose size factor is given as 1.0 for 100.</summary>
    public static Vector3 ToWorld(float[] spot, float sizeFactor) =>
        new(ToWorld(spot[0], sizeFactor), 0, ToWorld(spot[1], sizeFactor));

    private static float ToWorld(float coordinate, float sizeFactor) =>
        ((coordinate - 1) * PixelsPerCoordinate) - (MapCenter / sizeFactor);

    private static Dictionary<uint, float[][]> Load()
    {
        using var file = typeof(SpawnPoints).Assembly.GetManifestResourceStream("SpawnPoints.json")!;
        return JsonSerializer.Deserialize<Dictionary<uint, float[][]>>(file)!;
    }
}

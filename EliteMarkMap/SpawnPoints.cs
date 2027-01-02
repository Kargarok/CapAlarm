using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace EliteMarkMap;

/// <summary>
/// The spots where B ranks can spawn in each zone. SpawnPoints.json lists them by territory id, as the
/// coordinates the game shows on its map. They come from Hunt Helper (see HuntHelper-LICENSE.txt).
/// </summary>
public static class SpawnPoints
{
    // A map is 2048 pixels wide and covers 41 coordinates at a size factor of 100.
    private const float PixelsPerCoordinate = 2048f / 41f;
    private const float MapCenter = 1024f;

    private static readonly Dictionary<uint, float[][]> ByTerritory = Load();

    public static IReadOnlyList<float[]> For(uint territoryId) =>
        ByTerritory.TryGetValue(territoryId, out var spots) ? spots : [];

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

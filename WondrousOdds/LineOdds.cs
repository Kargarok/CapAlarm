using System.Linq;
using System.Numerics;

namespace WondrousOdds;

/// <summary>
/// Exact odds of three lines on the 4x4 board. Bit 0 is the top left square, bit 15 the bottom right.
/// Each new sticker lands on a random empty square, so every way to fill up to nine is equally likely.
/// </summary>
public static class LineOdds
{
    public const int FullBoard = 9;

    private static readonly int[] Lines =
    {
        0x000F, 0x00F0, 0x0F00, 0xF000, // rows
        0x1111, 0x2222, 0x4444, 0x8888, // columns
        0x8421, 0x1248,                 // diagonals
    };

    private static readonly int[] FullBoards = Enumerable.Range(0, 1 << 16)
        .Where(board => BitOperations.PopCount((uint)board) == FullBoard)
        .ToArray();

    /// <summary>
    /// Chance after a reroll. It moves every sticker to random squares, so the final board is as random
    /// as one started from empty, however many stickers there are.
    /// </summary>
    public static double AfterReroll { get; } = ThreeLines(0)!.Value;

    /// <summary>Chance from 0 to 1, or null if the board has more than nine stickers.</summary>
    public static double? ThreeLines(int stickers)
    {
        var total = 0;
        var wins = 0;
        foreach (var board in FullBoards)
        {
            if ((board & stickers) != stickers)
                continue;
            total++;
            if (Lines.Count(line => (board & line) == line) >= 3)
                wins++;
        }

        return total == 0 ? null : (double)wins / total;
    }
}

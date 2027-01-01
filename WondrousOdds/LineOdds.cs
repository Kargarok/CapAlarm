using System.Linq;
using System.Numerics;

namespace WondrousOdds;

/// <summary>
/// Exact odds of 1, 2 and 3 lines on the 4x4 board. Bit 0 is the top left square, bit 15 the bottom right.
/// Each new sticker lands on a random empty square, so every way to fill up to nine is equally likely.
/// </summary>
public static class LineOdds
{
    public const int FullBoard = 9;

    /// <summary>The most lines nine stickers can make.</summary>
    public const int MaxLines = 3;

    private static readonly int[] Lines =
    {
        0x000F, 0x00F0, 0x0F00, 0xF000, // rows
        0x1111, 0x2222, 0x4444, 0x8888, // columns
        0x8421, 0x1248,                 // diagonals
    };

    private static readonly (int Board, int LineCount)[] FullBoards = Enumerable.Range(0, 1 << 16)
        .Where(board => BitOperations.PopCount((uint)board) == FullBoard)
        .Select(board => (board, Lines.Count(line => (board & line) == line)))
        .ToArray();

    /// <summary>
    /// Average chances after a shuffle. It moves every sticker to random squares, so the final board is as
    /// random as one started from empty, however many stickers there are.
    /// </summary>
    public static double[] AfterShuffle { get; } = For(0)!;

    /// <summary>
    /// Chances from 0 to 1 of at least 1, 2 and 3 lines, or null if the board has more than nine stickers.
    /// </summary>
    public static double[]? For(int stickers)
    {
        var total = 0;
        var wins = new int[MaxLines];
        foreach (var (board, lineCount) in FullBoards)
        {
            if ((board & stickers) != stickers)
                continue;
            total++;
            for (var i = 0; i < lineCount; i++)
                wins[i]++;
        }

        return total == 0 ? null : wins.Select(count => (double)count / total).ToArray();
    }
}

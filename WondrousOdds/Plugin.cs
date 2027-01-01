using System;
using System.Numerics;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Text;

namespace WondrousOdds;

/// <summary>Adds the chances of 1, 2 and 3 lines, now and after a shuffle, under the help text in the Wondrous Tails book.</summary>
public sealed unsafe class Plugin : IDalamudPlugin
{
    private const string BookWindow = "WeeklyBingo";

    // The dark box at the bottom left: "Complete a task to receive a seal..."
    private const uint HelpTextNodeId = 34;

    // Text colors as 0xAARRGGBB, for a chance above or below the shuffle average.
    private const uint Better = 0xFF7FE07F;
    private const uint Worse = 0xFFFFA83C;

    [PluginService] private static IAddonLifecycle AddonLifecycle { get; set; } = null!;
    [PluginService] private static IFramework Framework { get; set; } = null!;
    [PluginService] private static IGameGui GameGui { get; set; } = null!;
    [PluginService] private static IPluginLog Log { get; set; } = null!;

    private byte[] gameText = [];   // the help text as the game wrote it
    private byte[] shownText = [];  // the help text after the odds were added
    private int shownStickers = -1;
    private bool warned;

    public Plugin() => AddonLifecycle.RegisterListener(AddonEvent.PostUpdate, BookWindow, OnBookUpdate);

    public void Dispose()
    {
        AddonLifecycle.UnregisterListener(OnBookUpdate);
        Framework.RunOnFrameworkThread(RestoreText);
    }

    // Runs only while the book is open.
    private void OnBookUpdate(AddonEvent type, AddonArgs args)
    {
        var node = FindHelpText((AtkUnitBase*)args.Addon.Address);
        if (node == null)
        {
            if (!warned)
                Log.Warning("The help text in the Wondrous Tails book was not found, so the odds can't be shown.");
            warned = true;
            return;
        }

        var stickers = ReadStickers();
        var current = node->NodeText.AsSpan();
        var untouched = shownText.Length > 0 && current.SequenceEqual(shownText);
        if (untouched && stickers == shownStickers)
            return;

        // The game rewrites this text when the book opens or its state changes.
        if (!untouched)
            gameText = current.ToArray();

        // SetText needs the trailing zero.
        node->SetText([.. gameText, .. Describe(stickers), 0]);
        shownText = node->NodeText.AsSpan().ToArray();
        shownStickers = stickers;
    }

    private void RestoreText()
    {
        var node = FindHelpText((AtkUnitBase*)GameGui.GetAddonByName(BookWindow).Address);
        if (node != null && shownText.Length > 0 && node->NodeText.AsSpan().SequenceEqual(shownText))
            node->SetText([.. gameText, 0]);
    }

    private static AtkTextNode* FindHelpText(AtkUnitBase* book) =>
        book == null ? null : book->GetTextNodeById(HelpTextNodeId);

    /// <summary>Reads which squares have a sticker, or -1 if the squares don't match the game's own count.</summary>
    private static int ReadStickers()
    {
        var player = PlayerState.Instance();
        if (player == null)
            return -1;

        var stickers = 0;
        for (var i = 0; i < 16; i++)
        {
            if (player->IsWeeklyBingoStickerPlaced(i))
                stickers |= 1 << i;
        }

        return BitOperations.PopCount((uint)stickers) == player->WeeklyBingoNumPlacedStickers ? stickers : -1;
    }

    /// <summary>The added lines, in the game's text format.</summary>
    private static byte[] Describe(int stickers)
    {
        var text = new SeStringBuilder().AppendNewLine();
        if (stickers < 0 || LineOdds.For(stickers) is not { } chances)
            return text.Append("Line Chances: couldn't read the book").ToArray();

        text.Append("Line Chances:");
        for (var i = 0; i < chances.Length; i++)
        {
            var average = LineOdds.AfterShuffle[i];
            text.Append("  ");
            if (chances[i] == average)
                text.Append(Percent(chances[i]));
            else
                text.PushColorBgra(chances[i] > average ? Better : Worse).Append(Percent(chances[i])).PopColor();
        }

        text.AppendNewLine().Append("Shuffle Average:");
        foreach (var average in LineOdds.AfterShuffle)
            text.Append("  ").Append(Percent(average));
        return text.ToArray();
    }

    private static string Percent(double chance) => $"{chance * 100:F2}%";
}

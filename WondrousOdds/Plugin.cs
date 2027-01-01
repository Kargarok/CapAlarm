using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace WondrousOdds;

/// <summary>Adds the chance of three lines, now and after a reroll, under the help text in the Wondrous Tails book.</summary>
public sealed unsafe class Plugin : IDalamudPlugin
{
    private const string BookWindow = "WeeklyBingo";

    // The dark box at the bottom left: "Complete a task to receive a seal..."
    private const uint HelpTextNodeId = 34;

    // The game's own line break code.
    private static readonly byte[] LineBreak = { 0x02, 0x10, 0x01, 0x03 };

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
        node->SetText([.. gameText, .. LineBreak, .. EncodeLines(Describe(stickers)), 0]);
        shownText = node->NodeText.AsSpan().ToArray();
        shownStickers = stickers;
    }

    private void RestoreText()
    {
        var node = FindHelpText((AtkUnitBase*)GameGui.GetAddonByName(BookWindow).Address);
        if (node != null && shownText.Length > 0 && node->NodeText.AsSpan().SequenceEqual(shownText))
            node->SetText([.. gameText, 0]);
    }

    private static byte[] EncodeLines(string text)
    {
        var bytes = new List<byte>();
        foreach (var line in text.Split('\n'))
        {
            if (bytes.Count > 0)
                bytes.AddRange(LineBreak);
            bytes.AddRange(Encoding.UTF8.GetBytes(line));
        }

        return bytes.ToArray();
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

    private static string Describe(int stickers)
    {
        if (stickers < 0 || LineOdds.ThreeLines(stickers) is not { } chance)
            return "Chance of 3 lines: couldn't read the book";

        // The game only allows a reroll with 3 to 7 seals.
        var canReroll = BitOperations.PopCount((uint)stickers) is >= 3 and <= 7;
        return $"Chance of 3 lines: {Percent(chance)}\n"
               + $"Chance if you reroll: {Percent(LineOdds.AfterReroll)}{(canReroll ? "" : " (needs 3-7 seals)")}";
    }

    private static string Percent(double chance) => $"{chance * 100:0.##}%";
}

using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// The player state touched by the small TNormNpc interaction slice below.
/// The server's full TPlayObject/TBaseObject hierarchy is deliberately not modeled here.
/// </summary>
public interface INpcInteractionPlayer
{
    int ScriptGotoCount { get; set; }
    string CurrentScriptLabel { get; set; }
    string GoBackScriptLabel { get; set; }
    string RandomString { get; set; }
    string InputData { get; set; }
    string SelectedNpcItemName { get; set; }
    void GotoLabel(string label, bool externalJump);
}

/// <summary>
/// Migrated NPC selection and click behavior from M2Engine/ObjNpc.pas.
/// This is an interaction behavior slice, not a replacement for TNormNpc or its
/// merchant, guild, script execution, map, and object-lifecycle responsibilities.
/// </summary>
public sealed class NpcInteractionState
{
    public const string MainLabel = "@main";
    public const string BackLabel = "@back";
    public const string HeroMapLabel = "@HeroMap";

    private readonly List<string> _noUserSelectLabels = new();

    public IReadOnlyList<string> NoUserSelectLabels => _noUserSelectLabels.AsReadOnly();

    /// <summary>
    /// Adds a blocked label unless it begins with an already blocked label, using the
    /// source unit's case-insensitive CompareLStr prefix comparison.
    /// </summary>
    public void AddSelectLabel(string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        foreach (string existing in _noUserSelectLabels)
        {
            if (ComparePrefix(label, existing, existing.Length))
                return;
        }

        _noUserSelectLabels.Add(label);
    }

    /// <summary>Deletes only the first blocked label whose prefix matches the input.</summary>
    public void DeleteSelectLabel(string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        for (int i = 0; i < _noUserSelectLabels.Count; i++)
        {
            string existing = _noUserSelectLabels[i];
            if (!ComparePrefix(label, existing, existing.Length))
                continue;

            _noUserSelectLabels.RemoveAt(i);
            break;
        }
    }

    /// <summary>
    /// Checks a selection against blocked prefixes. The source only logs rejected
    /// selections for the function and mission NPC instances, represented here by
    /// <paramref name="isFunctionOrMissionNpc"/>.
    /// </summary>
    public bool AllowSelect(string label, bool isFunctionOrMissionNpc = false, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        foreach (string blocked in _noUserSelectLabels)
        {
            if (!ComparePrefix(label, blocked, blocked.Length))
                continue;

            if (isFunctionOrMissionNpc)
                log?.Invoke($"不可点字段:{blocked}");
            return false;
        }

        return true;
    }

    /// <summary>Resets the per-player script-selection state and enters @main.</summary>
    public void Click(INpcInteractionPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);
        player.ScriptGotoCount = 0;
        player.GoBackScriptLabel = string.Empty;
        player.CurrentScriptLabel = string.Empty;
        player.RandomString = string.Empty;
        player.InputData = string.Empty;
        player.SelectedNpcItemName = string.Empty;
        player.GotoLabel(MainLabel, externalJump: false);
    }

    /// <summary>
    /// Applies the label bookkeeping performed when a player chooses a script item.
    /// Script execution itself belongs to the host's GotoLabel implementation.
    /// </summary>
    public void UserSelect(INpcInteractionPlayer player, string data)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(data);
        player.ScriptGotoCount = 0;

        if (data.Length == 0 || data[0] != '@')
            return;

        SplitAtCarriageReturn(data, out string label, out _);
        if (label == HeroMapLabel)
        {
            player.GotoLabel(label, externalJump: false);
            return;
        }

        // Delphi's label inequality is case-sensitive; only the @back comparison
        // uses SameText (case-insensitive).
        if (player.CurrentScriptLabel == label)
            return;

        if (!label.Equals(BackLabel, StringComparison.OrdinalIgnoreCase))
        {
            player.GoBackScriptLabel = player.CurrentScriptLabel;
            player.CurrentScriptLabel = label;
        }
        else if (player.CurrentScriptLabel.Length != 0)
        {
            player.CurrentScriptLabel = string.Empty;
        }
        else
        {
            player.GoBackScriptLabel = string.Empty;
        }
    }

    private static bool ComparePrefix(string source, string target, int count)
    {
        // HUtil32.CompareLStr returns false for zero-length and undersized operands.
        if (count <= 0 || source.Length < count || target.Length < count) return false;
        for (int i = 0; i < count; i++)
        {
            // HUtil32.CompareLStr applies Delphi 10.3 UpCase(Char), whose legacy
            // Unicode overload folds ASCII letters only. .NET OrdinalIgnoreCase
            // would incorrectly fold pairs such as É/é.
            static char UpCase(char value) => value is >= 'a' and <= 'z'
                ? (char)(value - ('a' - 'A'))
                : value;
            if (UpCase(source[i]) != UpCase(target[i])) return false;
        }
        return true;
    }

    private static void SplitAtCarriageReturn(string source, out string label, out string remainder)
    {
        int divider = source.IndexOf('\r');
        if (divider < 0)
        {
            label = source;
            remainder = string.Empty;
            return;
        }

        label = source[..divider];
        remainder = source[(divider + 1)..];
    }
}

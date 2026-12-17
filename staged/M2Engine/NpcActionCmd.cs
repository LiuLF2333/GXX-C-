// First-pass C# port of the independently portable NPC action primitives from
// M2Engine/NpcActionCmd.pas.  The Delphi unit contains ~700 handlers and is
// tightly coupled to M2Engine globals and domain objects; this file keeps the
// script semantics while making those services explicit for later integration.
// Unported handlers are listed in the final XML comment.  No behavior is faked.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

public enum NpcVariableType
{
    None,
    Integer,
    String
}

public enum NpcVariableAttribute
{
    None,
    Fixed,
    Dynamic,
    Constant
}

public readonly record struct NpcVariableInfo(NpcVariableType Type, NpcVariableAttribute Attribute);

/// <summary>
/// Managed representation of the fields consumed by the ported handlers.
/// The complete Delphi TQuestActionInfo also carries parsed script arrays,
/// parameters 5..10, and more VarInfo slots; those are added as needed during
/// handler-by-handler integration rather than guessed here.
/// </summary>
public sealed class QuestActionInfo
{
    public int CommandCode { get; init; }
    public string Command { get; init; } = string.Empty;
    public string CommandLine { get; init; } = string.Empty;
    public string Param1 { get; set; } = string.Empty;
    public int Number1 { get; set; }
    public string Param2 { get; set; } = string.Empty;
    public int Number2 { get; set; }
    public string Param3 { get; set; } = string.Empty;
    public int Number3 { get; set; }
    public string RawParam1 { get; init; } = string.Empty;
    public string RawParam2 { get; init; } = string.Empty;
    public string RawParam3 { get; init; } = string.Empty;
    public string RawParam4 { get; init; } = string.Empty;
    public string RawParam5 { get; init; } = string.Empty;
    public string RawParam6 { get; init; } = string.Empty;
    public string RawParam7 { get; init; } = string.Empty;
    public string RawParam8 { get; init; } = string.Empty;
    public string RawParam9 { get; init; } = string.Empty;
    public string RawParam10 { get; init; } = string.Empty;
    public string SubParam1 { get; init; } = string.Empty;
    public string SubParam2 { get; init; } = string.Empty;
    public NpcVariableInfo Variable1 { get; init; }
    public bool CompleteFormat1 { get; init; }
}

public enum NpcObjectRace
{
    Other,
    Player,
    Hero
}

public interface INpcActionObject
{
    NpcObjectRace Race { get; }
    void SetQuestFlagStatus(int index, int value);
}

public interface INpcActionPlayer : INpcActionObject
{
    int ScriptGotoCount { get; set; }
    string MapName { get; }
    int CurrentX { get; }
    int CurrentY { get; }
    bool TimeRecall { get; set; }
    string MoveMap { get; set; }
    int MoveX { get; set; }
    int MoveY { get; set; }
    uint TimeRecallTick { get; set; }
    IList<string> ScriptParams { get; }
    IList<string> ReturnParams { get; }
}

public interface INpcActionNpc
{
    string Name { get; }
    string MapName { get; }
    int X { get; }
    int Y { get; }
    bool GotoLabel(INpcActionPlayer player, string label, bool externalJump);
    bool MapExists(string mapName);
    void GetVariable(INpcActionPlayer player, string expression, out string text, out int number, out bool breakParsing);
    bool SetVariable(INpcActionPlayer player, string expression, string text, int number);
    void ScriptActionError(INpcActionPlayer player, QuestActionInfo action);
    void SendMerchantDialogClose(INpcActionObject target, nint npcHandle);
}

public interface INpcActionRuntime
{
    int ScriptGotoLimit { get; }
    uint TickCount { get; }
    void Log(string message);
}

public sealed class NpcActionState
{
    public string[] TextParams { get; } = new string[10];
    public int[] NumericParams { get; } = new int[10];
    public bool SendNpcSay { get; set; }
    public bool Break { get; set; }
}

/// <summary>
/// Core NPC action handlers ported directly from NpcActionCmd.pas.  The host
/// supplies existing game objects and variable/script services through the
/// interfaces above; state mutation remains in this layer where semantics are
/// independent from the Delphi engine implementation.
/// </summary>
public sealed class NpcActionCmd
{
    private readonly INpcActionRuntime _runtime;

    public NpcActionCmd(INpcActionRuntime runtime) => _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));

    public bool JumpToLabel(INpcActionNpc npc, INpcActionPlayer player, string label, int customMaxCount = 0)
    {
        ArgumentNullException.ThrowIfNull(npc);
        ArgumentNullException.ThrowIfNull(player);
        player.ScriptGotoCount = unchecked(player.ScriptGotoCount + 1);
        int limit = customMaxCount == 0 ? _runtime.ScriptGotoLimit : customMaxCount;
        if (player.ScriptGotoCount > limit)
            return false;
        npc.GotoLabel(player, label, externalJump: false);
        return true;
    }

    public void SetQuestFlag(INpcActionObject target, QuestActionInfo action)
    {
        if (action.Number1 >= 0 && action.Number2 >= 0 && target.Race is NpcObjectRace.Player or NpcObjectRace.Hero)
            target.SetQuestFlagStatus(action.Number1, action.Number2);
    }

    public void ResetQuestFlags(INpcActionObject target, QuestActionInfo action)
    {
        if (target.Race is not (NpcObjectRace.Player or NpcObjectRace.Hero))
            return;
        // Delphi's for 0 to Count-1 executes zero times for nonpositive Count.
        for (int i = 0; i < action.Number2; i++)
            target.SetQuestFlagStatus(unchecked(action.Number1 + i), 0);
    }

    public static void Break(NpcActionState state) => state.Break = true;

    public static void Close(INpcActionNpc npc, INpcActionObject target, nint npcHandle) =>
        npc.SendMerchantDialogClose(target, npcHandle);

    public void SetTimeRecall(INpcActionPlayer player, int minutes)
    {
        player.TimeRecall = true;
        player.MoveMap = player.MapName;
        player.MoveX = player.CurrentX;
        player.MoveY = player.CurrentY;
        player.TimeRecallTick = unchecked(_runtime.TickCount + (uint)unchecked(minutes * 60 * 1000));
    }

    public void CaptureParam(NpcActionState state, int oneBasedIndex, QuestActionInfo action, INpcActionNpc npc)
    {
        if (oneBasedIndex is < 1 or > 9)
            throw new ArgumentOutOfRangeException(nameof(oneBasedIndex));
        int i = oneBasedIndex - 1;
        state.TextParams[i] = action.Param1;
        state.NumericParams[i] = action.Number1;

        if (oneBasedIndex == 1 && !action.CompleteFormat1 &&
            action.Variable1.Attribute == NpcVariableAttribute.Fixed && npc.MapExists(action.RawParam1))
        {
            state.TextParams[i] = action.RawParam1;
            state.NumericParams[i] = ParseIntOrZero(action.Param1);
        }
    }

    public void MoveVariable(INpcActionNpc npc, INpcActionPlayer player, QuestActionInfo action)
    {
        if (npc.SetVariable(player, action.RawParam1, action.Param2, action.Number2))
            return;
        if (action.Variable1.Attribute > NpcVariableAttribute.None)
        {
            npc.GetVariable(player, action.RawParam1, out string resolved, out _, out _);
            if (npc.SetVariable(player, resolved, action.Param2, action.Number2))
                return;
        }
        npc.ScriptActionError(player, action);
    }

    public void IncrementVariable(INpcActionNpc npc, INpcActionPlayer player, QuestActionInfo action)
    {
        npc.GetVariable(player, action.RawParam2, out string rhsText, out int rhsNumber, out _);
        bool isList = IsListVariable(action.RawParam1);
        string resultText = isList ? action.Param1 + "," + rhsText : action.Param1 + rhsText;
        int resultNumber = unchecked(action.Number1 + rhsNumber);
        if (npc.SetVariable(player, action.RawParam1, resultText, resultNumber))
            return;
        if (action.Variable1.Attribute > NpcVariableAttribute.None)
        {
            npc.GetVariable(player, action.RawParam1, out string resolved, out _, out _);
            if (npc.SetVariable(player, resolved, action.Param1 + rhsText, resultNumber))
                return;
        }
        npc.ScriptActionError(player, action);
    }

    public void DecrementVariable(INpcActionNpc npc, INpcActionPlayer player, QuestActionInfo action)
    {
        npc.GetVariable(player, action.RawParam2, out string rhsText, out int rhsNumber, out _);
        npc.GetVariable(player, action.RawParam3, out _, out int thirdNumber, out _);
        int leftNumber = action.Number1;

        if (IsListVariable(action.RawParam1))
        {
            string[] values = action.Param1.Split(',');
            string joined = string.Join(',', values.Where(v => !string.Equals(v, rhsText, StringComparison.Ordinal)));
            if (!npc.SetVariable(player, action.RawParam1, joined, ParseIntOrZero(joined)))
                npc.ScriptActionError(player, action);
            return;
        }

        if (rhsNumber > 0 && thirdNumber > 0)
        {
            if (thirdNumber >= rhsNumber)
            {
                // Delphi Delete is 1-based with an inclusive end index.
                int start = rhsNumber - 1;
                int length = Math.Min(action.Param1.Length - Math.Min(start, action.Param1.Length), thirdNumber - rhsNumber + 1);
                string value = start >= action.Param1.Length ? action.Param1 : action.Param1.Remove(start, length);
                if (!npc.SetVariable(player, action.RawParam1, value, leftNumber))
                    npc.ScriptActionError(player, action);
            }
            return;
        }

        if (action.Variable1.Type == NpcVariableType.Integer && rhsNumber != 0)
        {
            SetDecrementNumericWithFallback(npc, player, action, unchecked(leftNumber - rhsNumber));
            return;
        }
        if (action.Variable1.Attribute == NpcVariableAttribute.Dynamic)
        {
            SetDecrementNumericWithFallback(npc, player, action, unchecked(leftNumber - rhsNumber));
            return;
        }
        if (rhsText.Length > 0)
        {
            string value = action.Param1.Replace(rhsText, string.Empty, StringComparison.Ordinal);
            if (!npc.SetVariable(player, action.RawParam1, value, leftNumber))
                npc.ScriptActionError(player, action);
        }
    }

    public void DivideVariable(INpcActionNpc npc, INpcActionPlayer player, QuestActionInfo action)
    {
        int value = 0;
        if (action.RawParam3.Length > 0)
        {
            if (action.Number3 != 0)
                value = action.Number2 / action.Number3;
        }
        else if (action.Number2 != 0)
        {
            value = action.Number1 / action.Number2;
        }
        SetNumericWithFallback(npc, player, action, value);
    }

    public void MultiplyVariable(INpcActionNpc npc, INpcActionPlayer player, QuestActionInfo action)
    {
        int value = action.RawParam3.Length > 0
            ? unchecked(action.Number2 * action.Number3)
            : unchecked(action.Number1 * action.Number2);
        SetNumericWithFallback(npc, player, action, value);
    }

    public void CalculatePercent(INpcActionNpc npc, INpcActionPlayer player, QuestActionInfo action)
    {
        int value = action.Number3 == 0
            ? 0
            : unchecked((int)Math.Round((double)action.Number2 / action.Number3 * 100.0, MidpointRounding.ToEven));
        if (npc.SetVariable(player, action.RawParam1, value.ToString(CultureInfo.InvariantCulture), value))
            return;
        if (action.Variable1.Attribute > NpcVariableAttribute.None)
        {
            npc.GetVariable(player, action.RawParam1, out string resolved, out _, out _);
            if (npc.SetVariable(player, resolved, value.ToString(CultureInfo.InvariantCulture), value))
                return;
        }
        npc.ScriptActionError(player, action);
    }

    public bool Goto(INpcActionNpc npc, INpcActionPlayer player, QuestActionInfo action)
    {
        string input = action.Param1;
        int open = input.IndexOf('(');
        string label = input;
        if (open >= 0)
        {
            label = input[..open];
            int close = input.IndexOf(')', open + 1);
            // Delphi ActionOfGoto trims the complete parenthesized payload once
            // before splitting the input and return argument sections. Trimming
            // each comma-delimited value changes spaces adjacent to commas.
            string args = TrimDelphiWhitespace(close < 0 ? input[(open + 1)..] : input[(open + 1)..close]);
            int pipe = args.IndexOf('|');
            string inputArgs = pipe < 0 ? args : args[..pipe];
            string returnArgs = pipe < 0 ? string.Empty : args[(pipe + 1)..];
            CopyDelimited(inputArgs, player.ScriptParams);
            CopyDelimited(returnArgs, player.ReturnParams);
        }

        if (JumpToLabel(npc, player, label))
            return true;
        _runtime.Log($"[脚本死循环] NPC:{npc.Name} 位置:{npc.MapName}({npc.X}:{npc.Y}) 命令:GOTO {action.Param1}");
        return false;
    }

    public static void AddListEntry(
        string rootDirectory,
        string relativeFile,
        string value,
        Action<string> log,
        Encoding? defaultEncoding = null)
    {
        UpdateList(rootDirectory, relativeFile, value, remove: false, log, defaultEncoding);
    }

    public static void RemoveListEntry(
        string rootDirectory,
        string relativeFile,
        string value,
        Action<string> log,
        Encoding? defaultEncoding = null)
    {
        UpdateList(rootDirectory, relativeFile, value, remove: true, log, defaultEncoding);
    }

    private void SetNumericWithFallback(INpcActionNpc npc, INpcActionPlayer player, QuestActionInfo action, int value)
    {
        string text = value.ToString(CultureInfo.InvariantCulture);
        if (npc.SetVariable(player, action.RawParam1, text, value))
            return;
        npc.GetVariable(player, action.RawParam1, out string resolved, out _, out _);
        if (!npc.SetVariable(player, resolved, text, value))
            npc.ScriptActionError(player, action);
    }

    // ActionOfDec passes the original left-hand text on its first SetVarValue
    // call.  Only the resolved-variable retry receives the calculated number
    // as text; this distinction matters for hosts that parse the first write.
    private void SetDecrementNumericWithFallback(INpcActionNpc npc, INpcActionPlayer player, QuestActionInfo action, int value)
    {
        if (npc.SetVariable(player, action.RawParam1, action.Param1, value))
            return;
        npc.GetVariable(player, action.RawParam1, out string resolved, out _, out _);
        string text = value.ToString(CultureInfo.InvariantCulture);
        if (!npc.SetVariable(player, resolved, text, value))
            npc.ScriptActionError(player, action);
    }

    private static bool IsListVariable(string value) =>
        value.Length > 2 && char.ToUpperInvariant(value[0]) == 'L' && value[1] == '$';

    private static int ParseIntOrZero(string value)
    {
        // SysUtils.StrToIntDef accepts ASCII-trimmed decimal text and an
        // optional sign before a hexadecimal `$` literal. Keep the parser
        // invariant and return the Delphi default on malformed/overflow input.
        value = TrimDelphiWhitespace(value);
        if (value.Length == 0)
            return 0;

        int sign = 1;
        int offset = 0;
        if (value[0] is '+' or '-')
        {
            if (value[0] == '-') sign = -1;
            offset = 1;
        }

        try
        {
            if (offset < value.Length && value[offset] == '$')
            {
                if (offset + 1 >= value.Length ||
                    !int.TryParse(value[(offset + 1)..], NumberStyles.AllowHexSpecifier,
                        CultureInfo.InvariantCulture, out int hex))
                    return 0;
                return checked(sign * hex);
            }

            return checked(int.Parse(value[offset..], NumberStyles.Integer, CultureInfo.InvariantCulture) * sign);
        }
        catch (FormatException) { return 0; }
        catch (OverflowException) { return 0; }
    }

    private static void CopyDelimited(string source, IList<string> destination)
    {
        // GetValidStr3 skips a run of leading delimiters, returns the next
        // token, and leaves an all-delimiter remainder intact as a token.  It
        // therefore differs from Split(RemoveEmptyEntries) for inputs such as
        // "a,," (the second slot receives ",").
        int slot = 0;
        while (source.Length > 0 && slot < destination.Count)
        {
            string value = source;
            int start = 0;
            while (start < source.Length && source[start] == ',')
                start++;

            if (start < source.Length)
            {
                int separator = source.IndexOf(',', start);
                if (separator >= 0)
                {
                    value = source.Substring(start, separator - start);
                    source = source[(separator + 1)..];
                }
                else
                {
                    value = source[start..];
                    source = string.Empty;
                }
            }
            else
            {
                // With only delimiters GetValidStr3 leaves Dest unchanged and
                // returns an empty remainder.
                value = source;
                source = string.Empty;
            }

            destination[slot++] = value;
        }
    }

    private static string TrimDelphiWhitespace(string value)
    {
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= ' ') start++;
        while (end >= start && value[end] <= ' ') end--;
        return start == 0 && end == value.Length - 1
            ? value
            : value.Substring(start, end - start + 1);
    }

    private static void UpdateList(
        string rootDirectory,
        string relativeFile,
        string value,
        bool remove,
        Action<string> log,
        Encoding? defaultEncoding)
    {
        string path = Path.Combine(rootDirectory, relativeFile);
        var lines = new List<string>();
        Encoding fallbackEncoding = defaultEncoding ?? GetDefaultAnsiEncoding();
        Encoding? listEncoding = null;
        if (File.Exists(path))
        {
            try
            {
                listEncoding = LoadDelphiStringList(path, lines, fallbackEncoding);
            }
            catch (Exception)
            {
                lines.Clear();
                listEncoding = null;
                log("读取失败 => " + path);
            }
        }
        else if (remove)
        {
            log("文件不存在 => " + path);
        }

        int index = lines.FindIndex(line => string.Equals(value, TrimDelphiWhitespace(line), StringComparison.OrdinalIgnoreCase));
        if (remove)
        {
            if (index < 0)
                return;
            lines.RemoveAt(index);
        }
        else
        {
            if (index >= 0)
                return;
            lines.Add(value);
        }

        try
        {
            if (!remove)
            {
                string? directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);
            }
            SaveDelphiStringList(path, lines, listEncoding ?? fallbackEncoding);
        }
        catch (Exception) { log("保存失败 => " + path); }
    }

    private static Encoding LoadDelphiStringList(string path, List<string> lines, Encoding defaultEncoding)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        long remaining = stream.Length - stream.Position;
        if (remaining < 0 || remaining > int.MaxValue)
            throw new IOException("The remaining stream length is outside Delphi's supported Integer range.");

        byte[] buffer = new byte[(int)remaining];
        _ = stream.Read(buffer, 0, buffer.Length);

        Encoding selected = SelectDelphiListEncoding(
            buffer,
            defaultEncoding,
            out int preambleLength,
            out bool detectedNoBomUtf8);
        SetDelphiStringListText(lines, selected.GetString(buffer, preambleLength, buffer.Length - preambleLength));

        // StringListHelper selects TEncoding.NoBomUTF8, then TStrings.SetEncoding
        // clones it through TUTF8Encoding.Clone. The cloned standard UTF-8
        // encoding has its BOM flag set, so SaveToFile writes a BOM after a
        // changed list is saved.
        return detectedNoBomUtf8 ? Encoding.UTF8 : selected;
    }

    private static Encoding SelectDelphiListEncoding(
        ReadOnlySpan<byte> buffer,
        Encoding defaultEncoding,
        out int preambleLength,
        out bool detectedNoBomUtf8)
    {
        preambleLength = 0;
        detectedNoBomUtf8 = false;

        if (StartsWith(buffer, Utf8Preamble))
        {
            preambleLength = Utf8Preamble.Length;
            return Encoding.UTF8;
        }
        if (StartsWith(buffer, Utf16LePreamble))
        {
            preambleLength = Utf16LePreamble.Length;
            return Encoding.Unicode;
        }
        if (StartsWith(buffer, Utf16BePreamble))
        {
            preambleLength = Utf16BePreamble.Length;
            return Encoding.BigEndianUnicode;
        }
        if (IsDelphiUtf8(buffer))
        {
            detectedNoBomUtf8 = true;
            return Utf8NoBom;
        }

        // TEncoding.GetBufferEncoding returns zero here even if a supplied
        // custom default encoding has a preamble.
        return defaultEncoding;
    }

    // Mirrors EncodingHelper.IsBufferUTF8, including its acceptance of
    // syntactically valid overlong and legacy 5/6-byte UTF-8 forms.
    private static bool IsDelphiUtf8(ReadOnlySpan<byte> buffer)
    {
        if (buffer.IsEmpty) return false;

        int index = 0;
        while (index < buffer.Length && buffer[index] <= 0x7F) index++;
        if (index == buffer.Length) return false;

        while (index < buffer.Length)
        {
            byte lead = buffer[index];
            int length = lead switch
            {
                <= 0x7F => 1,
                >= 0xC0 and <= 0xDF => 2,
                >= 0xE0 and <= 0xEF => 3,
                >= 0xF0 and <= 0xF7 => 4,
                >= 0xF8 and <= 0xFB => 5,
                >= 0xFC and <= 0xFD => 6,
                _ => 0
            };
            if (length == 0 || index + length > buffer.Length) return false;
            for (int continuation = 1; continuation < length; continuation++)
            {
                if (buffer[index + continuation] is < 0x80 or > 0xBF)
                    return false;
            }
            index += length;
        }

        return true;
    }

    private static bool StartsWith(ReadOnlySpan<byte> buffer, ReadOnlySpan<byte> prefix) =>
        buffer.Length >= prefix.Length && buffer[..prefix.Length].SequenceEqual(prefix);

    // TStrings.SetTextStr splits CRLF, LF, and CR as line breaks when
    // LineBreak is the Windows default sLineBreak. A trailing terminator
    // does not create an extra entry.
    private static void SetDelphiStringListText(List<string> lines, string text)
    {
        lines.Clear();
        int start = 0;
        for (int index = 0; index < text.Length; index++)
        {
            char value = text[index];
            if (value is not ('\r' or '\n')) continue;

            lines.Add(text[start..index]);
            if (value == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                index++;
            start = index + 1;
        }
        if (start < text.Length)
            lines.Add(text[start..]);
    }

    private static void SaveDelphiStringList(string path, IReadOnlyList<string> lines, Encoding encoding)
    {
        // TStrings defaults: soWriteBOM and soTrailingLineBreak, with the
        // Windows target's sLineBreak (#13#10).
        string text = lines.Count == 0 ? string.Empty : string.Join("\r\n", lines) + "\r\n";
        byte[] body = encoding.GetBytes(text);
        byte[] preamble = encoding.GetPreamble();
        if (preamble.Length == 0)
        {
            File.WriteAllBytes(path, body);
            return;
        }

        byte[] output = new byte[preamble.Length + body.Length];
        preamble.CopyTo(output, 0);
        body.CopyTo(output, preamble.Length);
        File.WriteAllBytes(path, output);
    }

    private static Encoding GetDefaultAnsiEncoding()
    {
        if (!OperatingSystem.IsWindows())
            return Encoding.Default;

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        try
        {
            return Encoding.GetEncoding(
                0,
                EncoderFallback.ReplacementFallback,
                DecoderFallback.ReplacementFallback);
        }
        catch (ArgumentException)
        {
            return Encoding.Default;
        }
    }

    private static readonly byte[] Utf8Preamble = [0xEF, 0xBB, 0xBF];
    private static readonly byte[] Utf16LePreamble = [0xFF, 0xFE];
    private static readonly byte[] Utf16BePreamble = [0xFE, 0xFF];
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: false);
}

/// <remarks>
/// Scope and integration gaps: the Delphi unit registers roughly 700 actions
/// and references ObjBase/ObjPlayer/ObjHero/ObjNpc, inventory and storage
/// records, maps, guild/marriage, combat, events, SQLite, SMS, client messages,
/// and many process globals. This first pass ports shared script primitives
/// (quest flags, bounded GOTO, parameter capture, MOV/INC/DEC/DIV/MUL/PERCENT,
/// time recall, dialog close, BREAK, and list-file editing). It does not claim
/// to port the remaining item/shop, skill, combat, marriage, party, map/monster,
/// UI, database, messaging, text utility, and newer feature actions. Those must
/// be migrated against the actual C# domain model and validated with existing
/// script fixtures before the dispatcher can replace the Delphi implementation.
/// Numeric command ID registration is deliberately deferred to the shared
/// M2Definition/HandleNpcCmds migration so this unit does not duplicate IDs.
/// </remarks>

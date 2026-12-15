using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// C# migration of the dependency-free quest-condition rules from
/// M2Engine/NpcConditionCmd.pas. Rules that require live map, guild, or inventory
/// engines are represented by the host model instead of success-returning stubs.
/// </summary>
public static class NpcConditionCmd
{
    private static readonly ConcurrentDictionary<string, string[]> TextFileCache =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Delphi TStringList.LoadFromFile used the active ANSI code page for these legacy
    /// files. .NET's default encoding differs, so the host should set this to the server's
    /// legacy code page (typically Windows-936 for a Simplified-Chinese installation).
    /// </summary>
    public static Encoding TextFileEncoding { get; set; } = CreateDefaultTextFileEncoding();
    public static string EnvironmentDirectory { get; set; } = string.Empty;
    public static Action<string>? LogMessage { get; set; }

    public static void CloseTextFileObjects() => TextFileCache.Clear();

    public static bool ConditionOfCheck(
        TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject, TQuestConditionInfo info)
    {
        if (baseObject is null || baseObject.Race is not (ObjectRace.Player or ObjectRace.Hero) ||
            info.Param1 < 0 || info.Param2 < 0)
            return false;

        if (info.Param2 != 0)
            info.Param2 = 1; // The Delphi implementation normalizes every nonzero target to one.

        var expression = info.StringParam1 ?? string.Empty;
        if (!expression.Contains(',') && !expression.Contains('-'))
            return baseObject.GetQuestFlagStatus(info.Param1) == info.Param2;

        if (!TryParseFlagExpression(expression, out var indexes))
        {
            npc?.ScriptConditionError(playObject, info);
            return false;
        }
        if (indexes.Count == 0)
        {
            npc?.ScriptConditionError(playObject, info);
            return false;
        }

        foreach (var index in indexes)
            if (baseObject.GetQuestFlagStatus(index) != info.Param2)
                return false;
        return true;
    }

    private static bool TryParseFlagExpression(string expression, out List<int> indexes)
    {
        indexes = new List<int>();
        // ExtractStrings skips empty tokens and treats spaces as ignorable delimiter chars.
        foreach (var rawToken in expression.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var token = rawToken.Replace(" ", string.Empty, StringComparison.Ordinal);
            if (token.Length == 0)
                continue; // ExtractStrings ignores runs of delimiter spaces.

            var dash = token.IndexOf('-');
            if (dash >= 0)
            {
                if (!int.TryParse(token[..dash], NumberStyles.Integer, CultureInfo.InvariantCulture, out var first) ||
                    !int.TryParse(token[(dash + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var last))
                    return false;
                // A malformed script must not make the server spend billions of
                // iterations expanding an accidental full-int range. Delphi's
                // temporary list starts with capacity 100; retain that practical
                // guard while still accepting ordinary ranges.
                var distance = first <= last
                    ? (long)last - first + 1
                    : (long)first - last + 1;
                if (distance > 1_000_000) return false;
                var step = first <= last ? 1 : -1;
                for (var value = first; ; value = checked(value + step))
                {
                    indexes.Add(value);
                    if (value == last)
                        break;
                }
            }
            else if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                indexes.Add(value);
            }
            else
            {
                return false;
            }
        }
        return true;
    }

    public static bool ConditionOfRandom(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => info.Param1 < 0
            ? false
            : info.Param1 == 0
                // Delphi Random(0) produces an unrestricted integer, rather than
                // making the condition unconditionally true.
                ? Random.Shared.Next() == 0
                : Random.Shared.Next(info.Param1) == 0;

    public static bool ConditionOfRandomEx(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => info.Param2 == 0
            ? 0 < info.Param1
            : info.Param2 > 0 && Random.Shared.Next(info.Param2) < info.Param1;

    public static bool ConditionOfGender(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => baseObject is not null &&
        (string.Equals(info.StringParam1, "MAN", StringComparison.OrdinalIgnoreCase)
            ? baseObject.Gender == 0
            : baseObject.Gender == 1);

    public static bool ConditionOfDateTime(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info, int gameTime)
    {
        var desired = info.StringParam1?.ToUpperInvariant() switch
        {
            "SUNRAISE" => 0,
            "DAY" => 1,
            "SUNSET" => 2,
            "NIGHT" => 3,
            _ => -1
        };
        return desired >= 0 && gameTime == desired;
    }

    public static bool ConditionOfCheckLevel(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => baseObject is not null && baseObject.Level >= info.Param1;

    public static bool ConditionOfCheckJob(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => baseObject is not null && JobMatches(info.StringParam1, baseObject.Job);

    public static bool ConditionOfCheckHeroJob(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => playObject?.MyHero is { } hero && JobMatches(info.StringParam1, hero.Job);

    private static bool JobMatches(string? value, int job)
    {
        if (value is null) return false;
        // Delphi CompareLStr compares the first three characters, case-insensitively.
        if (value.StartsWith("WAR", StringComparison.OrdinalIgnoreCase) || value == "战士") return job == 0;
        if (value.StartsWith("WIZ", StringComparison.OrdinalIgnoreCase) || value == "法师") return job == 1;
        if (value.StartsWith("TAO", StringComparison.OrdinalIgnoreCase) || value == "道士") return job == 2;
        return false;
    }

    public static bool ConditionOfCheckSlaveCount(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => baseObject is not null && baseObject.SlaveCount >= info.Param1;

    public static bool ConditionOfCheckItem(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info)
    {
        if (baseObject is null) return false;
        if (info.Param2 <= 0) info.Param2 = 1;
        var counts = baseObject.QuestCheckItem(info.StringParam1 ?? string.Empty,
            info.Param3 == 0, info.Param4 > 0);
        return counts.Count >= info.Param2;
    }

    public static bool ConditionOfCheckGold(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => baseObject is not null && baseObject.Gold >= info.Param1;

    public static bool ConditionOfCheckDurability(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info)
    {
        if (baseObject is null) return false;
        var counts = baseObject.QuestCheckItem(info.StringParam1 ?? string.Empty, false, false);
        return Math.Round(counts.Durability / 1000.0, MidpointRounding.ToEven) >= info.Param2;
    }

    public static bool ConditionOfCheckDurabilityAverage(TNormNpc? npc, QuestConditionObject? baseObject,
        QuestConditionPlayer? playObject, TQuestConditionInfo info)
    {
        if (baseObject is null) return false;
        var counts = baseObject.QuestCheckItem(info.StringParam1 ?? string.Empty, false, false);
        return counts.Count > 0 && Math.Round(counts.Parameter / (double)counts.Count / 1000.0,
            MidpointRounding.ToEven) >= info.Param2;
    }

    public static bool ConditionOfDayOfWeek(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info, DateTime? now = null)
    {
        var value = info.StringParam1 ?? string.Empty;
        var expected = value.StartsWith("SUN", StringComparison.OrdinalIgnoreCase) ? DayOfWeek.Sunday :
            value.StartsWith("MON", StringComparison.OrdinalIgnoreCase) ? DayOfWeek.Monday :
            value.StartsWith("TUE", StringComparison.OrdinalIgnoreCase) ? DayOfWeek.Tuesday :
            value.StartsWith("WED", StringComparison.OrdinalIgnoreCase) ? DayOfWeek.Wednesday :
            value.StartsWith("THU", StringComparison.OrdinalIgnoreCase) ? DayOfWeek.Thursday :
            value.StartsWith("FRI", StringComparison.OrdinalIgnoreCase) ? DayOfWeek.Friday :
            value.StartsWith("SAT", StringComparison.OrdinalIgnoreCase) ? DayOfWeek.Saturday : (DayOfWeek?)null;
        return expected.HasValue && (now ?? DateTime.Now).DayOfWeek == expected.Value;
    }

    public static bool ConditionOfHour(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info, DateTime? now = null) => WithinTimeRange(info, (now ?? DateTime.Now).Hour);

    public static bool ConditionOfMinute(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info, DateTime? now = null) => WithinTimeRange(info, (now ?? DateTime.Now).Minute);

    private static bool WithinTimeRange(TQuestConditionInfo info, int value)
    {
        if (info.Param1 != 0 && info.Param2 == 0) info.Param2 = info.Param1;
        return value >= info.Param1 && value <= info.Param2;
    }

    public static bool ConditionOfCheckLuckPoint(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info)
    {
        var expression = info.StringParam1 ?? string.Empty;
        var target = info.Param2;
        if (expression.Length == 0 || target < 0)
        {
            npc?.ScriptConditionError(playObject, info);
            return false;
        }
        if (baseObject is null) return false;
        var luck = baseObject.Luck;
        return expression[0] switch
        {
            '=' => luck == target,
            '>' => luck > target,
            '<' => luck < target,
            _ => luck >= target
        };
    }

    public static bool ConditionOfCheckNameList(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info)
    {
        if (baseObject is null || npc is null) return false;
        var path = info.Param2 == 0
            ? npc.ScriptPath + (info.StringParam1 ?? string.Empty)
            : info.StringParam1 ?? string.Empty;
        return CheckStringList(baseObject.CharacterName, path, info.Param2 != 0, false);
    }

    public static bool ConditionOfCheckAccountList(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => playObject is not null && npc is not null &&
        CheckStringList(playObject.UserId, npc.ScriptPath + (info.StringParam1 ?? string.Empty), false, false);

    public static bool ConditionOfCheckIpList(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => playObject is not null && npc is not null &&
        CheckStringList(playObject.IpAddress, npc.ScriptPath + (info.StringParam1 ?? string.Empty), false, false);

    public static bool ConditionOfEqual(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info)
    {
        if (playObject is null || npc is null) return false;
        var second = npc.GetVarValue(playObject, info.RawParam2 ?? string.Empty,
            info.StringParam2 ?? string.Empty, info.Param2);
        info.StringParam2 = second.Text;
        info.Param2 = second.Number;
        return string.Equals(info.StringParam1, info.StringParam2, StringComparison.OrdinalIgnoreCase) &&
               info.Param1 == info.Param2;
    }

    public static bool ConditionOfLarge(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => info.Param1 > info.Param2;

    public static bool ConditionOfSmall(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => info.Param1 < info.Param2;

    public static bool ConditionOfIsSysop(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => playObject?.Permission >= 4;

    public static bool ConditionOfIsAdmin(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => playObject?.Permission >= 6;

    public static bool CheckStringList(string value, string fileName, bool absolutePath, bool caseSensitive)
    {
        if (!TryResolveListPath(fileName, absolutePath, out fileName)) return false;
        if (!File.Exists(fileName)) { LogMessage?.Invoke("file not found => " + fileName); return false; }
        try
        {
            var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            return ReadLines(fileName).Any(line => string.Equals(line.Trim(), value, comparison));
        }
        catch (Exception exception) when (IsListFileFailure(exception))
        { LogMessage?.Invoke("loading fail.... => " + fileName); return false; }
    }

    public static bool CheckStringListEx(string value1, string value2, string fileName,
        bool absolutePath, bool caseSensitive)
    {
        if (!TryResolveListPath(fileName, absolutePath, out fileName)) return false;
        if (!File.Exists(fileName)) { LogMessage?.Invoke("file not found => " + fileName); return false; }
        try
        {
            var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            foreach (var line in ReadLines(fileName))
            {
                if (MatchesTextListPair(line, value1, value2, comparison)) return true;
            }
        }
        catch (Exception exception) when (IsListFileFailure(exception))
        { LogMessage?.Invoke("loading fail.... => " + fileName); return false; }
        return false;
    }

    public static bool CheckCacheStringList(string value, string fileName, bool absolutePath, bool caseSensitive)
    {
        if (!TryResolveListPath(fileName, absolutePath, out fileName)) return false;
        if (!TryGetCachedLines(fileName, out var lines))
        {
            LogMessage?.Invoke("file not found => " + fileName);
            return false;
        }
        var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        return lines.Any(line => string.Equals(line.Trim(), value, comparison));
    }

    public static bool CheckCacheStringListEx(string value1, string value2, string fileName,
        bool absolutePath, bool caseSensitive)
    {
        if (!TryResolveListPath(fileName, absolutePath, out fileName)) return false;
        if (!TryGetCachedLines(fileName, out var lines))
        {
            LogMessage?.Invoke("file not found => " + fileName);
            return false;
        }
        var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        foreach (var line in lines)
        {
            if (MatchesTextListPair(line, value1, value2, comparison)) return true;
        }
        return false;
    }

    private static bool MatchesTextListPair(string line, string value1, string value2,
        StringComparison comparison)
    {
        var fields = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length == 0 || !string.Equals(fields[0], value1, comparison)) return false;

        // Delphi's Ex helpers contain a duplicated first-field emptiness check. As a
        // result, a single-field line is treated as an empty second field when value2 is empty.
        return fields.Length == 1
            ? value2.Length == 0
            : string.Equals(fields[1], value2, comparison);
    }

    public static bool CheckAnsiContainsTextList(string value, string fileName)
    {
        // Delphi prefixes the environment directory unconditionally for this helper.
        if (!TryResolveEnvironmentListPath(fileName, out fileName)) return false;
        if (!File.Exists(fileName))
        {
            LogMessage?.Invoke("file not found => " + fileName);
            return false;
        }
        try
        {
            return ReadLines(fileName).Any(line => line.Trim().ToLowerInvariant().Contains(value.ToLowerInvariant(), StringComparison.Ordinal));
        }
        catch (Exception exception) when (IsListFileFailure(exception))
        { LogMessage?.Invoke("loading fail.... => " + fileName); return false; }
    }

    private static string[] ReadLines(string fileName) => File.ReadAllLines(fileName, TextFileEncoding);

    private static Encoding CreateDefaultTextFileEncoding()
    {
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        if (codePage <= 0 || codePage == Encoding.UTF8.CodePage)
            return Encoding.Default;

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private static string ResolveListPath(string fileName, bool absolutePath)
    {
        if (absolutePath) return fileName;
        var environmentDirectory = EnvironmentDirectory;
        return Path.GetFullPath(environmentDirectory + fileName);
    }

    private static bool TryResolveListPath(string fileName, bool absolutePath, out string resolvedPath)
    {
        try
        {
            resolvedPath = ResolveListPath(fileName, absolutePath);
            return true;
        }
        catch (Exception exception) when (IsListFileFailure(exception))
        {
            resolvedPath = fileName;
            LogMessage?.Invoke("file not found => " + fileName);
            return false;
        }
    }

    private static bool TryResolveEnvironmentListPath(string fileName, out string resolvedPath)
    {
        try
        {
            resolvedPath = Path.GetFullPath(EnvironmentDirectory + fileName);
            return true;
        }
        catch (Exception exception) when (IsListFileFailure(exception))
        {
            resolvedPath = fileName;
            LogMessage?.Invoke("file not found => " + fileName);
            return false;
        }
    }

    private static bool IsListFileFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private static bool TryGetCachedLines(string fileName, out string[] lines)
    {
        if (TextFileCache.TryGetValue(fileName, out lines!)) return true;
        try
        {
            if (!File.Exists(fileName)) using (File.Create(fileName)) { }
            var loaded = ReadLines(fileName);
            lines = TextFileCache.GetOrAdd(fileName, loaded);
            return true;
        }
        catch (Exception exception) when (IsListFileFailure(exception))
        {
            lines = Array.Empty<string>();
            return false;
        }
    }
}

public enum ObjectRace { Other, Player, Hero }

/// <summary>Minimal host model required by the condition rules ported above.</summary>
public class QuestConditionObject
{
    public ObjectRace Race { get; set; }
    public int Gender { get; set; }
    public int Job { get; set; }
    public int Level { get; set; }
    public int SlaveCount { get; set; }
    public long Gold { get; set; }
    public int Luck { get; set; }
    public string CharacterName { get; set; } = string.Empty;
    public Dictionary<int, int> QuestFlags { get; } = new();
    public Func<string, bool, bool, QuestItemTotals>? ItemChecker { get; set; }
    public virtual int GetQuestFlagStatus(int index) => QuestFlags.TryGetValue(index, out var status) ? status : 0;
    public virtual QuestItemTotals QuestCheckItem(string name, bool includeStorage, bool includeBind) =>
        ItemChecker?.Invoke(name, includeStorage, includeBind) ?? default;
}

public sealed class QuestConditionHero : QuestConditionObject;

public partial class QuestConditionPlayer : QuestConditionObject
{
    public QuestConditionHero? MyHero { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public int Permission { get; set; }
}

public sealed class TNormNpc
{
    public string ScriptPath { get; set; } = string.Empty;
    public Action<QuestConditionPlayer?, TQuestConditionInfo>? ConditionErrorHandler { get; set; }
    public Func<QuestConditionPlayer, string, string, int, (string Text, int Number)>? VariableResolver { get; set; }
    public void ScriptConditionError(QuestConditionPlayer? player, TQuestConditionInfo info) => ConditionErrorHandler?.Invoke(player, info);
    public (string Text, int Number) GetVarValue(QuestConditionPlayer player, string raw, string text, int number) =>
        VariableResolver?.Invoke(player, raw, text, number) ?? (text, number);
}

public sealed class TQuestConditionInfo
{
    public int Param1 { get; set; }
    public int Param2 { get; set; }
    public int Param3 { get; set; }
    public int Param4 { get; set; }
    public string? StringParam1 { get; set; }
    public string? StringParam2 { get; set; }
    public string? RawParam2 { get; set; }
}

public readonly record struct QuestItemTotals(int Count, int Parameter, int Durability);

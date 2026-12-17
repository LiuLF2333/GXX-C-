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
        new(StringComparer.Ordinal);
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    /// <summary>
    /// Fallback encoding for list files that are neither BOM-marked nor syntactically
    /// valid BOM-less UTF-8. The Delphi StringListHelper ultimately falls back to the
    /// active ANSI code page (typically Windows-936 for a Simplified-Chinese installation).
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
            return false;

        foreach (var index in indexes)
            if (baseObject.GetQuestFlagStatus(index) != info.Param2)
                return false;
        return true;
    }

    private static bool TryParseFlagExpression(string expression, out List<int> indexes)
    {
        indexes = new List<int>();
        // Mirrors Classes.ExtractStrings([','], [' '], PChar(expression), SL):
        // spaces are skipped only at the start of each item, quotes toggle and remain
        // in the emitted token, and the PChar input stops at an embedded NUL.
        foreach (var token in SplitFlagTokens(expression))
        {
            var dash = token.IndexOf('-');
            if (dash >= 0)
            {
                if (!TryParseFlagInteger(token[..dash], out var first) ||
                    !TryParseFlagInteger(token[(dash + 1)..], out var last))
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
            else if (TryParseFlagInteger(token, out var value))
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

    private static List<string> SplitFlagTokens(string text)
    {
        var fields = new List<string>();
        if (text.Length == 0 || text[0] == '\0')
            return fields;

        var tail = 0;
        var inQuote = false;
        var quoteChar = '\0';
        while (true)
        {
            while (tail < text.Length && text[tail] is ' ' or '\r' or '\n')
                tail++;

            var head = tail;
            while (true)
            {
                while (tail < text.Length &&
                    ((inQuote && text[tail] != '\0' && text[tail] != quoteChar) ||
                     (!inQuote && !IsExtractStringsSeparator(text[tail]))))
                {
                    tail++;
                }

                if (tail < text.Length && text[tail] is '\'' or '"')
                {
                    if (quoteChar != '\0' && quoteChar == text[tail])
                        quoteChar = '\0';
                    else if (quoteChar == '\0')
                        quoteChar = text[tail];
                    inQuote = quoteChar != '\0';
                    tail++;
                }
                else
                {
                    break;
                }
            }

            var eos = tail >= text.Length || text[tail] == '\0';
            if (head != tail && text[head] != '\0')
                fields.Add(text[head..tail]);
            if (eos)
                break;
            tail++;
        }

        return fields;
    }

    private static bool IsExtractStringsSeparator(char value) =>
        value is '\0' or '\r' or '\n' or '\'' or '"' or ',';

    private static bool TryParseFlagInteger(string text, out int value)
    {
        // Mirrors System._ValLong used by SysUtils.TryStrToInt: only leading
        // ordinary spaces are skipped, the sign precedes hexadecimal prefixes,
        // trailing characters are not trimmed, and NUL terminates after at least
        // one digit.
        ReadOnlySpan<char> input = text.AsSpan();
        var index = 0;
        while (index < input.Length && input[index] == ' ')
            index++;

        var negative = false;
        if (index < input.Length && input[index] is '+' or '-')
        {
            negative = input[index] == '-';
            index++;
        }

        var result = 0;
        var empty = true;
        var hexadecimal = index < input.Length &&
            (((input[index] == '0') && (index + 1 < input.Length) && (input[index + 1] is 'x' or 'X')) ||
             (input[index] == '$') ||
             (input[index] is 'x' or 'X'));
        if (hexadecimal)
        {
            index += input[index] == '0' ? 2 : 1;
            while (index < input.Length)
            {
                var digit = HexDigit(input[index]);
                if (digit < 0)
                    break;
                if (result < 0 || result > (int.MaxValue >> 3))
                    break;
                result = unchecked((result << 4) + digit);
                index++;
                empty = false;
            }

            if (negative)
                result = unchecked(-result);
        }
        else
        {
            while (index < input.Length)
            {
                var digit = input[index] - '0';
                if ((uint)digit > 9)
                    break;
                if (result < 0 || result > int.MaxValue / 10)
                    break;
                result = unchecked(result * 10 + digit);
                index++;
                empty = false;
            }

            if (negative)
                result = unchecked(-result);
            if (result != 0 && negative != (result < 0))
                index--;
        }

        if (empty || (index < input.Length && input[index] != '\0'))
        {
            value = 0;
            return false;
        }

        value = result;
        return true;
    }

    private static int HexDigit(char value)
    {
        if (value is >= '0' and <= '9')
            return value - '0';
        if (value is >= 'A' and <= 'F')
            return value - 'A' + 10;
        if (value is >= 'a' and <= 'f')
            return value - 'a' + 10;
        return -1;
    }

    public static bool ConditionOfRandom(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => NextDelphiRandom(info.Param1) == 0;

    public static bool ConditionOfRandomEx(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => NextDelphiRandom(info.Param2) < info.Param1;

    private static int NextDelphiRandom(int range)
    {
        if (range == 0)
            return 0;

        var sample = (uint)Random.Shared.NextInt64(1L << 32);
        return unchecked((int)(((ulong)(uint)range * sample) >> 32));
    }

    public static bool ConditionOfGender(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info) => baseObject is not null &&
        (EqualsDelphiText(info.StringParam1, "MAN", caseSensitive: false)
            ? baseObject.Gender == 0
            : baseObject.Gender == 1);

    public static bool ConditionOfDateTime(TNormNpc? npc, QuestConditionObject? baseObject, QuestConditionPlayer? playObject,
        TQuestConditionInfo info, int gameTime)
    {
        var desired = ToUpperAscii(info.StringParam1 ?? string.Empty) switch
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
        if (CompareLStr(value, "WARRIOR", 3) || EqualsDelphiText(value, "战士", caseSensitive: false)) return job == 0;
        if (CompareLStr(value, "WIZARD", 3) || EqualsDelphiText(value, "法师", caseSensitive: false)) return job == 1;
        if (CompareLStr(value, "TAOIST", 3) || EqualsDelphiText(value, "道士", caseSensitive: false)) return job == 2;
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
        var expected = CompareLStr(value, "SUN", 3) ? DayOfWeek.Sunday :
            CompareLStr(value, "MON", 3) ? DayOfWeek.Monday :
            CompareLStr(value, "TUE", 3) ? DayOfWeek.Tuesday :
            CompareLStr(value, "WED", 3) ? DayOfWeek.Wednesday :
            CompareLStr(value, "THU", 3) ? DayOfWeek.Thursday :
            CompareLStr(value, "FRI", 3) ? DayOfWeek.Friday :
            CompareLStr(value, "SAT", 3) ? DayOfWeek.Saturday : (DayOfWeek?)null;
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
        return EqualsDelphiText(info.StringParam1, info.StringParam2, caseSensitive: false) &&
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
        fileName = ResolveListPath(fileName, absolutePath);
        if (!File.Exists(fileName)) { LogMessage?.Invoke("file not found => " + fileName); return false; }
        try
        {
            return ReadLines(fileName).Any(line =>
                EqualsDelphiText(TrimDelphi(line), value, caseSensitive));
        }
        catch (Exception exception) when (IsListFileFailure(exception))
        { LogMessage?.Invoke("loading fail.... => " + fileName); return false; }
    }

    public static bool CheckStringListEx(string value1, string value2, string fileName,
        bool absolutePath, bool caseSensitive)
    {
        fileName = ResolveListPath(fileName, absolutePath);
        if (!File.Exists(fileName)) { LogMessage?.Invoke("file not found => " + fileName); return false; }
        try
        {
            foreach (var line in ReadLines(fileName))
            {
                if (MatchesTextListPair(line, value1, value2, caseSensitive)) return true;
            }
        }
        catch (Exception exception) when (IsListFileFailure(exception))
        { LogMessage?.Invoke("loading fail.... => " + fileName); return false; }
        return false;
    }

    public static bool CheckCacheStringList(string value, string fileName, bool absolutePath, bool caseSensitive)
    {
        fileName = ResolveListPath(fileName, absolutePath);
        if (!TryGetCachedLines(fileName, out var lines))
        {
            LogMessage?.Invoke("file not found => " + fileName);
            return false;
        }
        return lines.Any(line => EqualsDelphiText(TrimDelphi(line), value, caseSensitive));
    }

    public static bool CheckCacheStringListEx(string value1, string value2, string fileName,
        bool absolutePath, bool caseSensitive)
    {
        fileName = ResolveListPath(fileName, absolutePath);
        if (!TryGetCachedLines(fileName, out var lines))
        {
            LogMessage?.Invoke("file not found => " + fileName);
            return false;
        }
        foreach (var line in lines)
        {
            if (MatchesTextListPair(line, value1, value2, caseSensitive)) return true;
        }
        return false;
    }

    private static bool MatchesTextListPair(string line, string value1, string value2,
        bool caseSensitive)
    {
        var remaining = TrimDelphi(line);
        if (remaining.Length == 0) return false;
        remaining = GetValidStr3Ex(remaining, out var field1, ' ');
        _ = GetValidStr3Ex(remaining, out var field2, ' ');
        if (field1.Length == 0) return false;

        // Delphi's Ex helpers contain a duplicated first-field emptiness check. As a
        // result, a single-field line is treated as an empty second field when value2 is empty.
        return EqualsDelphiText(field1, value1, caseSensitive) &&
               EqualsDelphiText(field2, value2, caseSensitive);
    }

    public static bool CheckAnsiContainsTextList(string value, string fileName)
    {
        // Delphi prefixes the environment directory unconditionally for this helper.
        fileName = EnvironmentDirectory + fileName;
        if (!File.Exists(fileName))
        {
            LogMessage?.Invoke("file not found => " + fileName);
            return false;
        }
        try
        {
            var needle = ToLowerAscii(value ?? string.Empty);
            return ReadLines(fileName).Any(line =>
            {
                var candidate = ToLowerAscii(TrimDelphi(line));
                return needle.Length != 0 && candidate.Contains(needle, StringComparison.Ordinal);
            });
        }
        catch (Exception exception) when (IsListFileFailure(exception))
        { LogMessage?.Invoke("loading fail.... => " + fileName); return false; }
    }

    private static string[] ReadLines(string fileName)
    {
        var fallback = TextFileEncoding ?? CreateDefaultTextFileEncoding();
        var buffer = File.ReadAllBytes(fileName);
        Encoding? selected = null;
        var preambleLength = GetBufferEncoding(buffer, ref selected, fallback);
        var encoding = selected ?? fallback;
        var text = encoding.GetString(buffer, preambleLength, buffer.Length - preambleLength);
        return SplitText(text);
    }

    private static int GetBufferEncoding(ReadOnlySpan<byte> buffer, ref Encoding? encoding,
        Encoding defaultEncoding)
    {
        if (encoding is null)
        {
            if (HasPrefix(buffer, Encoding.UTF8.GetPreamble()))
                encoding = Encoding.UTF8;
            else if (HasPrefix(buffer, Encoding.Unicode.GetPreamble()))
                encoding = Encoding.Unicode;
            else if (HasPrefix(buffer, Encoding.BigEndianUnicode.GetPreamble()))
                encoding = Encoding.BigEndianUnicode;
            else if (IsDelphiUtf8(buffer))
                encoding = Utf8NoBom;
            else
            {
                encoding = defaultEncoding;
                return 0;
            }

            return encoding.GetPreamble().Length;
        }

        var preamble = encoding.GetPreamble();
        return HasPrefix(buffer, preamble) ? preamble.Length : 0;
    }

    private static bool HasPrefix(ReadOnlySpan<byte> buffer, ReadOnlySpan<byte> prefix) =>
        prefix.Length <= buffer.Length && buffer[..prefix.Length].SequenceEqual(prefix);

    // Mirrors EncodingHelper.IsBufferUTF8 as used by StringListHelper.LoadFromFile.
    private static bool IsDelphiUtf8(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return false;
        var index = 0;
        while (index < bytes.Length && bytes[index] <= 0x7f) index++;
        if (index == bytes.Length) return false;

        while (index < bytes.Length)
        {
            var lead = bytes[index];
            var length = lead switch
            {
                <= 0x7f => 1,
                >= 0xc0 and <= 0xdf => 2,
                >= 0xe0 and <= 0xef => 3,
                >= 0xf0 and <= 0xf7 => 4,
                >= 0xf8 and <= 0xfb => 5,
                >= 0xfc and <= 0xfd => 6,
                _ => 0
            };
            if (length == 0 || index + length > bytes.Length) return false;
            for (var offset = 1; offset < length; offset++)
                if (bytes[index + offset] is < 0x80 or > 0xbf) return false;
            index += length;
        }

        return true;
    }

    // TStringList.SetTextStr splits CR, LF, and CRLF; a final terminator does not
    // add another row, while empty rows between terminators are retained.
    private static string[] SplitText(string text)
    {
        var lines = new List<string>();
        var start = 0;
        for (var index = 0; index < text.Length; index++)
        {
            var ch = text[index];
            if (ch is not ('\r' or '\n')) continue;
            lines.Add(text[start..index]);
            if (ch == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                index++;
            start = index + 1;
        }
        if (start < text.Length) lines.Add(text[start..]);
        return lines.ToArray();
    }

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

    private static string ResolveListPath(string fileName, bool absolutePath) =>
        absolutePath ? fileName : EnvironmentDirectory + fileName;

    private static bool IsListFileFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private static bool TryGetCachedLines(string fileName, out string[] lines)
    {
        var cacheKey = ToUpperAscii(fileName);
        if (TextFileCache.TryGetValue(cacheKey, out lines!)) return true;
        if (!File.Exists(cacheKey))
        {
            try
            {
                using (File.Create(cacheKey)) { }
            }
            catch (Exception exception) when (IsListFileFailure(exception))
            {
                lines = Array.Empty<string>();
                return false;
            }
        }

        var loaded = ReadLines(cacheKey);
        lines = TextFileCache.GetOrAdd(cacheKey, loaded);
        return true;
    }

    private static string TrimDelphi(string value)
    {
        // SysUtils.Trim removes only UTF-16 code units U+0000 through U+0020.
        var start = 0;
        var end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value[start..end];
    }

    private static string GetValidStr3Ex(string source, out string field, char divider)
    {
        field = source;
        var length = source.Length;
        if (length == 0) return string.Empty;

        var isStart = false;
        var startIndex = 0;
        for (var index = 0; index < length; index++)
        {
            var current = source[index];
            if (current == divider)
            {
                if (isStart)
                {
                    field = source[startIndex..index];
                    return source[(index + 1)..];
                }

                startIndex = index + 1;
            }
            else if (!isStart)
            {
                isStart = true;
                startIndex = index;
            }
        }

        if (startIndex > 0)
            field = source[startIndex..];
        return string.Empty;
    }

    private static bool EqualsDelphiText(string? left, string? right, bool caseSensitive)
    {
        left ??= string.Empty;
        right ??= string.Empty;
        if (caseSensitive)
            return string.Equals(left, right, StringComparison.Ordinal);
        if (left.Length != right.Length)
            return false;
        for (var index = 0; index < left.Length; index++)
            if (UpCaseAscii(left[index]) != UpCaseAscii(right[index]))
                return false;
        return true;
    }

    private static bool CompareLStr(string? source, string target, int count)
    {
        if (source is null || count <= 0 || source.Length < count || target.Length < count)
            return false;
        for (var index = 0; index < count; index++)
            if (UpCaseAscii(source[index]) != UpCaseAscii(target[index]))
                return false;
        return true;
    }

    private static char UpCaseAscii(char value) =>
        value is >= 'a' and <= 'z' ? (char)(value - ('a' - 'A')) : value;

    private static string ToUpperAscii(string value)
    {
        var first = 0;
        while (first < value.Length && value[first] is not (>= 'a' and <= 'z')) first++;
        if (first == value.Length) return value;

        var characters = value.ToCharArray();
        for (var index = first; index < characters.Length; index++)
            if (characters[index] is >= 'a' and <= 'z')
                characters[index] = (char)(characters[index] - ('a' - 'A'));
        return new string(characters);
    }

    private static string ToLowerAscii(string value)
    {
        var first = 0;
        while (first < value.Length && value[first] is not (>= 'A' and <= 'Z')) first++;
        if (first == value.Length) return value;

        var characters = value.ToCharArray();
        for (var index = first; index < characters.Length; index++)
            if (characters[index] is >= 'A' and <= 'Z')
                characters[index] = (char)(characters[index] + ('a' - 'A'));
        return new string(characters);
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

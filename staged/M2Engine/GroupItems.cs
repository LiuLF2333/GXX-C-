using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Host services that were global Delphi dependencies (g_Config, UserEngine,
/// IsValidMagicInSkillPowerItem and TIniFileEx). The host owns the item database
/// and supplies the source-compatible text encoding.
/// </summary>
public interface IGroupItemsHost
{
    string EnvironmentDirectory { get; }
    bool SupportsRenamedItems { get; }
    bool JewelryCalculatesGroupAbilities { get; }
    Encoding TextEncoding { get; }
    GroupStandardItem? GetStandardItem(int index);
    bool IsValidSkillPowerItem(int skillId);
    int ReadSkillPowerPercent(string filePath, string section, string key, int defaultValue);
    void WriteSkillPowerPercent(string filePath, string section, string key, int value);
}

public sealed record GroupStandardItem(string Name, int AnimationCount);

/// <summary>A managed counterpart of Delphi TUserItem fields used by this unit.</summary>
public sealed class GroupUserItem
{
    public int Index { get; set; }
    public string Name { get; set; } = string.Empty;
    public int[] Values { get; set; } = new int[14];
}

/// <summary>
/// Managed TGroupItem. Skill arrays retain Delphi's 1..114 indexing by leaving
/// slot zero unused.
/// </summary>
public sealed class GroupItem
{
    public int Index { get; set; }
    public int RequiredCount { get; set; }
    public string Description { get; set; } = string.Empty;
    public List<string> ItemNames { get; } = [];
    public bool[] Flags { get; } = new bool[40];
    public int[] Rates { get; } = new int[40];
    public int[] Values { get; } = new int[40];
    public byte[] AttackSkillPercent { get; } = new byte[115];
    public byte[] DefenseSkillPercent { get; } = new byte[115];
    public string HintMessage { get; set; } = string.Empty;
}

/// <summary>
/// Ports the group-item configuration, set matching, persistence, and rate
/// calculations from M2Engine/GroupItems.pas. Delphi pointer ownership is
/// replaced with ordinary managed object references; callers retain ownership
/// of the passed inventory/list objects.
/// </summary>
public sealed class GroupItems
{
    private const int UseItemCapacity = 30;
    private const int JewelryBoxItemCapacity = 6;
    private const int GodBlessItemCapacity = 12;

    private readonly IGroupItemsHost _host;
    private readonly List<GroupItem> _items = [];
    private int _recordCount;

    public GroupItems(IGroupItemsHost host) => _host = host ?? throw new ArgumentNullException(nameof(host));

    public int Count => _items.Count;
    public int RecordCount => _recordCount;
    public IReadOnlyList<GroupItem> Items => _items;
    public GroupItem this[int index] => _items[index];

    public void LoadFromFile()
    {
        _items.Clear();
        _recordCount = 0;

        var listPath = Path.Combine(_host.EnvironmentDirectory, "GroupItemList.txt");
        if (File.Exists(listPath))
        {
            foreach (var line in File.ReadAllLines(listPath, _host.TextEncoding))
            {
                if (line.Length == 0 || line[0] == ';')
                    continue;

                var rest = line;
                var indexText = TakeToken(ref rest);
                var countText = TakeToken(ref rest);
                var description = TakeToken(ref rest);
                var namesText = TakeToken(ref rest);
                var index = ParseInteger(indexText, -1);
                var count = ParseInteger(countText, -1);
                if (description.Length == 0 || namesText.Length == 0 || index < 0 || count <= 0)
                    continue;

                var item = new GroupItem
                {
                    Index = index,
                    RequiredCount = count,
                    Description = description
                };
                // TrimStringList deletes only entries whose Delphi-trimmed text is
                // empty; it does not rewrite entries that remain in the list.
                item.ItemNames.AddRange(SplitDelimited(TrimDelphi(namesText))
                    .Where(value => TrimDelphi(value).Length != 0));

                var flagsText = TakeToken(ref rest);
                var ratesText = TakeToken(ref rest);
                var valuesText = TakeToken(ref rest);
                item.HintMessage = TakeToken(ref rest);
                FillFlags(item.Flags, flagsText);
                FillIntegers(item.Rates, ratesText);
                FillIntegers(item.Values, valuesText);
                _items.Add(item);
                _recordCount++;
            }
        }

        var skillPath = Path.Combine(_host.EnvironmentDirectory, "GroupItemSkillPowerList.txt");
        if (File.Exists(skillPath))
        {
            foreach (var item in _items)
            {
                for (var skillId = 1; skillId < item.AttackSkillPercent.Length; skillId++)
                {
                    if (!_host.IsValidSkillPowerItem(skillId))
                        continue;
                    item.AttackSkillPercent[skillId] = unchecked((byte)_host.ReadSkillPowerPercent(
                        skillPath, item.Index.ToString(CultureInfo.InvariantCulture), "Attack" + skillId, 0));
                    item.DefenseSkillPercent[skillId] = unchecked((byte)_host.ReadSkillPowerPercent(
                        skillPath, item.Index.ToString(CultureInfo.InvariantCulture), "Defense" + skillId, 0));
                }
            }
        }
    }

    public void SaveToFile()
    {
        var listPath = Path.Combine(_host.EnvironmentDirectory, "GroupItemList.txt");
        var lines = new List<string>(_items.Count);
        foreach (var item in _items)
        {
            var names = string.Join('|', item.ItemNames);
            var flags = string.Join('|', item.Flags.Select(value => value ? "1" : "0"));
            var rates = string.Join('|', item.Rates.Select(value => value.ToString(CultureInfo.InvariantCulture)));
            var values = string.Join('|', item.Values.Select(value => value.ToString(CultureInfo.InvariantCulture)));
            lines.Add(string.Join('\t',
                item.Index.ToString(CultureInfo.InvariantCulture),
                item.RequiredCount.ToString(CultureInfo.InvariantCulture),
                item.Description,
                names,
                flags,
                rates,
                values,
                item.HintMessage));
        }
        File.WriteAllLines(listPath, lines, _host.TextEncoding);

        var skillPath = Path.Combine(_host.EnvironmentDirectory, "GroupItemSkillPowerList.txt");
        foreach (var item in _items)
        {
            var section = item.Index.ToString(CultureInfo.InvariantCulture);
            for (var skillId = 1; skillId < item.AttackSkillPercent.Length; skillId++)
            {
                if (!_host.IsValidSkillPowerItem(skillId))
                    continue;
                if (item.AttackSkillPercent[skillId] != 0)
                    _host.WriteSkillPowerPercent(skillPath, section, "Attack" + skillId, item.AttackSkillPercent[skillId]);
                if (item.DefenseSkillPercent[skillId] != 0)
                    _host.WriteSkillPowerPercent(skillPath, section, "Defense" + skillId, item.DefenseSkillPercent[skillId]);
            }
        }
    }

    /// <summary>
    /// Adds all groups satisfied by the supplied equipment collections to
    /// <paramref name="groupList"/> and returns that list's resulting count.
    /// Array order is significant, matching the source's first-match scan.
    /// </summary>
    public int Get(
        IReadOnlyList<GroupUserItem> useItems,
        IReadOnlyList<GroupUserItem> jewelryBoxItems,
        IReadOnlyList<GroupUserItem> godBlessItems,
        IReadOnlyList<GroupUserItem> fengHaoItems,
        int activeFengHao,
        IList<GroupItem> groupList)
    {
        ArgumentNullException.ThrowIfNull(useItems);
        ArgumentNullException.ThrowIfNull(jewelryBoxItems);
        ArgumentNullException.ThrowIfNull(godBlessItems);
        ArgumentNullException.ThrowIfNull(fengHaoItems);
        ArgumentNullException.ThrowIfNull(groupList);

        foreach (var group in _items)
        {
            var remaining = group.RequiredCount;
            var usedUse = new bool[Math.Min(useItems.Count, UseItemCapacity)];
            var usedJewelry = new bool[Math.Min(jewelryBoxItems.Count, JewelryBoxItemCapacity)];
            var usedBless = new bool[Math.Min(godBlessItems.Count, GodBlessItemCapacity)];
            // Delphi's fixed array is [0..59], and its loop exits at I >= High
            // (59), so the final slot is intentionally never considered.
            var usedFengHao = new bool[60];

            foreach (var name in group.ItemNames)
            {
                if (FindMatch(useItems, usedUse, name, null))
                    remaining--;
                else if (FindMatch(godBlessItems, usedBless, name, null))
                    remaining--;
                else if (_host.JewelryCalculatesGroupAbilities && FindMatch(jewelryBoxItems, usedJewelry, name, null))
                    remaining--;
                else if (FindFengHaoMatch(fengHaoItems, usedFengHao, name, activeFengHao))
                    remaining--;

                if (remaining <= 0)
                {
                    groupList.Add(group);
                    break;
                }
            }
        }

        return groupList.Count;
    }

    public bool FindIndex(int index) => _items.Any(item => item.Index == index);
    public bool Find(GroupItem? item) => item is not null && _items.Any(candidate => ReferenceEquals(candidate, item));

    public bool Add(GroupItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _items.Add(item);
        _recordCount++;
        return true;
    }

    public bool Delete(GroupItem? item)
    {
        if (item is null || !_items.Remove(item))
            return false;
        _recordCount--;
        return true;
    }

    public static int RateValue(int rate, int value)
    {
        if (rate <= 0)
            return value;
        var increased = (long)value + (long)Math.Round(value * (rate / 100.0), MidpointRounding.ToEven);
        return (int)Math.Max(Math.Min(increased, int.MaxValue), 0L);
    }

    public static long RateValue2(int rate, uint value)
    {
        if (rate <= 0)
            return value;
        var increased = (long)value + (long)Math.Round(value * (rate / 100.0), MidpointRounding.ToEven);
        return Math.Max(0L, increased);
    }

    private bool FindMatch(IReadOnlyList<GroupUserItem> items, bool[] used, string wantedName, int? activeIndex)
    {
        for (var index = 0; index < items.Count && index < used.Length; index++)
        {
            var userItem = items[index];
            if (userItem.Index <= 0 || used[index])
                continue;

            var standard = _host.GetStandardItem(userItem.Index);
            if (standard is null)
                continue;
            if (activeIndex.HasValue && standard.AnimationCount == 0 && activeIndex.Value != index)
                continue;

            var candidateName = _host.SupportsRenamedItems && HasRenameFlag(userItem)
                ? userItem.Name
                : standard.Name;
            if (!NamesEqual(wantedName, candidateName))
                continue;

            used[index] = true;
            return true;
        }
        return false;
    }

    private bool FindFengHaoMatch(IReadOnlyList<GroupUserItem> items, bool[] used, string wantedName, int activeIndex)
    {
        // Preserve the original loop boundary: I >= High(THumanFengHaoItems)
        // exits, with High equal to 59, before examining index 59.
        for (var index = 0; index < items.Count; index++)
        {
            if (index >= 59)
                return false;
            if (used[index])
                continue;

            var userItem = items[index];
            var standard = _host.GetStandardItem(userItem.Index);
            if (standard is null || (standard.AnimationCount == 0 && activeIndex != index))
                continue;

            var candidateName = _host.SupportsRenamedItems && HasRenameFlag(userItem)
                ? userItem.Name
                : standard.Name;
            if (!NamesEqual(wantedName, candidateName))
                continue;

            used[index] = true;
            return true;
        }
        return false;
    }

    private static bool HasRenameFlag(GroupUserItem item) => item.Values.Length > 13 && item.Values[13] == 1;

    private static bool NamesEqual(string left, string right) =>
        Wave9_083_GroupItemNameComparisonPolicy.NamesEqual(left, right);

    private static string TakeToken(ref string text)
    {
        var start = 0;
        while (start < text.Length && (text[start] == ' ' || text[start] == '\t'))
            start++;
        if (start == text.Length)
        {
            text = string.Empty;
            return string.Empty;
        }
        var end = start;
        while (end < text.Length && text[end] != ' ' && text[end] != '\t')
            end++;
        var token = text[start..end];
        text = end < text.Length ? text[(end + 1)..] : string.Empty;
        return token;
    }

    private static string TrimDelphi(string value)
    {
        // SysUtils.Trim removes only code units U+0000 through U+0020.
        var start = 0;
        var end = value.Length;
        while (start < end && value[start] <= '\u0020')
            start++;
        while (end > start && value[end - 1] <= '\u0020')
            end--;
        return value[start..end];
    }

    private static List<string> SplitDelimited(string text)
    {
        // Mirrors Classes.ExtractStrings(['|'], [], PChar(text)). Delphi adds
        // CR/LF to both separator and whitespace sets, adds NUL and quote
        // characters to separators, and preserves quote characters in items.
        var fields = new List<string>();
        if (text.Length == 0 || text[0] == '\0')
            return fields;

        var tail = 0;
        var inQuote = false;
        var quoteChar = '\0';
        while (true)
        {
            while (tail < text.Length && text[tail] is '\r' or '\n')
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
        value is '\0' or '\r' or '\n' or '\'' or '"' or '|';

    private static int ParseInteger(string text, int defaultValue)
    {
        // Mirrors System._ValLong used by SysUtils.StrToIntDef: only leading
        // ordinary spaces are skipped, the sign precedes hexadecimal prefixes,
        // and trailing characters are not trimmed.
        ReadOnlySpan<char> value = text.AsSpan();
        var index = 0;
        while (index < value.Length && value[index] == ' ')
            index++;

        var negative = false;
        if (index < value.Length && value[index] is '+' or '-')
        {
            negative = value[index] == '-';
            index++;
        }

        var result = 0;
        var empty = true;
        var hexadecimal = index < value.Length &&
            (((value[index] == '0') && (index + 1 < value.Length) && (value[index + 1] is 'x' or 'X')) ||
             (value[index] == '$') ||
             (value[index] is 'x' or 'X'));
        if (hexadecimal)
        {
            index += value[index] == '0' ? 2 : 1;
            while (index < value.Length)
            {
                var digit = HexDigit(value[index]);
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
            while (index < value.Length)
            {
                var digit = value[index] - '0';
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

        if (empty || (index < value.Length && value[index] != '\0'))
            return defaultValue;
        return result;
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

    private static void FillFlags(bool[] destination, string text)
    {
        // The Delphi loader trims the whole field with SysUtils.Trim before
        // ExtractStrings, then compares each extracted token with exactly "1".
        // Unlike item names, Delphi does not trim each flag token individually.
        var fields = SplitDelimited(TrimDelphi(text));
        for (var i = 0; i < Math.Min(destination.Length, fields.Count); i++)
            destination[i] = fields[i] == "1";
    }

    private static void FillIntegers(int[] destination, string text)
    {
        var fields = SplitDelimited(TrimDelphi(text));
        for (var i = 0; i < Math.Min(destination.Length, fields.Count); i++)
            destination[i] = ParseInteger(fields[i], 0);
    }
}

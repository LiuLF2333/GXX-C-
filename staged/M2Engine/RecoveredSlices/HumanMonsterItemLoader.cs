using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Represents only the standard-item fields inspected by the recovered loader.</summary>
public readonly record struct HumanMonsterStandardItem(int StdMode, int Shape);

/// <summary>Filesystem boundary for the monster's optional MonUseItems text file.</summary>
public interface IHumanMonsterItemFileSource
{
    bool Exists(string fileName);
    IReadOnlyList<string> ReadAllLines(string fileName);
}

/// <summary>
/// Item-engine boundary. This adapter must perform the real Delphi-compatible item decode/copy;
/// the parser never invents or substitutes an item representation.
/// </summary>
public interface IHumanMonsterItemTypeLoader
{
    string GoldItemName { get; }
    int ItemAddValueRate { get; }
    int ItemNewAddValueRate { get; }
    int NextRandom(int exclusiveUpperBound);
    HumanMonsterStandardItem? FindStandardItem(string itemName);
    bool TryCopyUserItemFromName(string itemName, HumanMonsterStandardItem standardItem, out object? userItem);
    void RandomUpgradeItem(object userItem);
    void GetUnknownItemValue(object userItem);
    void RandomItemNewAbility(int rate, object userItem);
    void AddButchItem(object userItem);
}

public interface IHumanMonsterItemLoadDiagnostics
{
    void WriteMessage(string message);
}

/// <summary>The parsed leading columns from a MonUseItems line; trailing columns are unused.</summary>
public readonly record struct HumanMonsterItemRule(int Numerator, int Denominator, string ItemName, string RemainingText);

/// <summary>
/// Parser/loader slice from THumMon.LoadMonitems. It preserves source ordering and the source's
/// partial-state behavior: if a later item callback throws, earlier successfully added items and
/// the accumulated result count remain; an exception marker is logged and the partial count returns.
/// </summary>
public sealed class HumanMonsterItemLoader
{
    private static readonly char[] ProbabilitySeparators = [' ', '/', '\t'];
    private static readonly char[] FieldSeparators = [' ', '\t'];
    private static readonly int[] MysteryStdModes = [15, 19, 20, 21, 22, 23, 24, 26];
    private static readonly int[] MysteryShapes = [130, 131, 132];

    private readonly IHumanMonsterItemFileSource _files;
    private readonly IHumanMonsterItemTypeLoader _items;
    private readonly IHumanMonsterItemLoadDiagnostics _diagnostics;

    public HumanMonsterItemLoader(IHumanMonsterItemFileSource files,
        IHumanMonsterItemTypeLoader items, IHumanMonsterItemLoadDiagnostics diagnostics)
    {
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
    }

    /// <summary>Parses exactly the first three fields used by LoadMonitems.</summary>
    public static HumanMonsterItemRule ParseRule(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        string remainder = line;
        string numeratorText = TakeField(ref remainder, ProbabilitySeparators);
        int numerator = DelphiInteger(numeratorText, -1);
        string denominatorText = TakeField(ref remainder, ProbabilitySeparators);
        int denominator = DelphiInteger(denominatorText, -1);
        string nameField = TakeField(ref remainder, FieldSeparators);
        if (nameField.Length > 0 && nameField[0] == '"')
            nameField = ExtractQuoted(nameField);
        return new HumanMonsterItemRule(numerator, denominator, nameField, remainder);
    }

    /// <summary>Loads one file and returns the number of entries actually appended.</summary>
    public int LoadMonItems(string fileName)
    {
        int result = 0;
        try
        {
            if (!_files.Exists(fileName)) return 0;

            // TStringList.LoadFromFile completes before the Delphi loop starts.
            IReadOnlyList<string> lines = _files.ReadAllLines(fileName);
            foreach (string rawLine in lines)
            {
                string line = rawLine ?? string.Empty;
                if (line.Length == 0 || line[0] == ';') continue; // no trim before comment check

                HumanMonsterItemRule rule = ParseRule(line);
                if (rule.Numerator <= 0 || rule.Denominator <= 0 || rule.ItemName.Length == 0) continue;
                if (_items.NextRandom(rule.Denominator) > rule.Numerator - 1) continue;
                if (string.Equals(rule.ItemName, _items.GoldItemName, StringComparison.OrdinalIgnoreCase)) continue;

                HumanMonsterStandardItem? standardItem = _items.FindStandardItem(rule.ItemName);
                if (standardItem is null) continue;
                if (!_items.TryCopyUserItemFromName(rule.ItemName, standardItem.Value, out object? userItem) || userItem is null)
                    continue;

                if (_items.NextRandom(_items.ItemAddValueRate) == 0)
                    _items.RandomUpgradeItem(userItem);

                if (MysteryStdModes.Contains(standardItem.Value.StdMode) &&
                    MysteryShapes.Contains(standardItem.Value.Shape))
                    _items.GetUnknownItemValue(userItem);

                _items.RandomItemNewAbility(_items.ItemNewAddValueRate, userItem);
                _items.AddButchItem(userItem);
                result++;
            }
        }
        catch
        {
            _diagnostics.WriteMessage("[Exception] THumMon:LoadMonitems");
        }

        return result;
    }

    private static string TakeField(ref string text, ReadOnlySpan<char> separators)
    {
        int start = 0;
        while (start < text.Length && separators.Contains(text[start])) start++;
        int end = start;
        while (end < text.Length && !separators.Contains(text[end])) end++;
        string field = text.Substring(start, end - start);
        text = end < text.Length ? text[(end + 1)..] : string.Empty;
        return field;
    }

    private static string ExtractQuoted(string field)
    {
        int end = field.IndexOf('"', 1);
        return end < 0 ? string.Empty : field.Substring(1, end - 1);
    }

    private static int DelphiInteger(string text, int defaultValue)
    {
        if (text.Length == 0 || !(text[0] is >= '0' and <= '9' or '+' or '-')) return defaultValue;
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : defaultValue;
    }
}

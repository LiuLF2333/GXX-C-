using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>One configured prize in a treasure box.</summary>
public sealed class BoxItem
{
    private readonly Encoding _legacyAnsiEncoding;
    private string _itemName = string.Empty;

    public BoxItem(string itemName, int itemCount, Encoding? legacyAnsiEncoding = null)
    {
        _legacyAnsiEncoding = legacyAnsiEncoding ?? BoxShortString.DefaultEncoding;
        ItemName = itemName ?? string.Empty;
        ItemCount = itemCount;
    }

    public string ItemName
    {
        get => _itemName;
        set => _itemName = BoxShortString.Truncate(value, _legacyAnsiEncoding, maximumBytes: 50);
    }

    public int ItemCount { get; set; }
}

internal static class BoxShortString
{
    internal static Encoding DefaultEncoding { get; } = BoxTextEncoding.DefaultEncoding;

    internal static string Truncate(string? value, Encoding encoding, int maximumBytes)
    {
        string text = value ?? string.Empty;
        byte[] bytes = encoding.GetBytes(text);
        if (bytes.Length <= maximumBytes)
            return text;

        // Delphi ShortString capacity counts encoded ANSI bytes, then decodes the
        // stored payload with replacement if the limit splits a multibyte character.
        return encoding.GetString(bytes, 0, maximumBytes);
    }

}

internal static class BoxTextEncoding
{
    internal static Encoding DefaultEncoding { get; } = CreateDefaultEncoding();

    private static Encoding CreateDefaultEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : Encoding.Default.CodePage;
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}

/// <summary>
/// The Delphi TBoxList behavior used by the box configuration editor: lookups
/// are case-insensitive and delete removes only the first matching row.
/// </summary>
public sealed class BoxItemList : IReadOnlyList<BoxItem>
{
    private readonly List<BoxItem> _items = new();

    public int Count => _items.Count;
    public BoxItem this[int index] => _items[index];
    public void Add(BoxItem item) => _items.Add(item ?? throw new ArgumentNullException(nameof(item)));
    public void Clear() => _items.Clear();

    public BoxItem? GetByName(string itemName) =>
        _items.FirstOrDefault(item => DelphiCompareText(item.ItemName, itemName));

    public BoxItem? GetByName(string itemName, int itemCount) =>
        _items.FirstOrDefault(item => DelphiCompareText(item.ItemName, itemName) && item.ItemCount == itemCount);

    public bool DeleteByName(string itemName) => DeleteFirst(item => DelphiCompareText(item.ItemName, itemName));

    public bool DeleteByName(string itemName, int itemCount) =>
        DeleteFirst(item => DelphiCompareText(item.ItemName, itemName) && item.ItemCount == itemCount);

    public IEnumerator<BoxItem> GetEnumerator() => _items.GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    private bool DeleteFirst(Predicate<BoxItem> predicate)
    {
        int index = _items.FindIndex(predicate);
        if (index < 0)
            return false;
        _items.RemoveAt(index);
        return true;
    }

    private static bool DelphiCompareText(string left, string right) =>
        string.Equals(left, right, StringComparison.CurrentCultureIgnoreCase);
}

/// <summary>Matches the Delphi TBoxSet fields and their original widths.</summary>
public struct BoxSet
{
    public bool Next;
    public int Gold;
    public int GameGold;
    public int AddGold;
    public int AddGameGold;
    public int EndGold;
    public int EndGameGold;
    public byte Count;
    public int NowGold;
    public int NowGameGold;
    public byte NowCount;
}

public sealed class TreasureBox
{
    public TreasureBox(int source, string name = "")
    {
        Source = source;
        Name = name;
    }

    public BoxSet Settings;
    public string Name { get; set; }
    public int Source { get; set; }
    public BoxItemList Give { get; } = new();
    public BoxItemList Center { get; } = new();
    public BoxItemList NoGive { get; } = new();
    public BoxItemList EndNoGive { get; } = new();
}

/// <summary>The subset of a standard item needed to materialize a box prize.</summary>
public struct BoxStandardItem
{
    public string Name;
    public int StdMode;
    public int Looks;
    public int Color;
    public int Price;
    public int DuraMax;
}

/// <summary>The client-facing result produced when a treasure-box prize is selected.</summary>
public struct BoxClientItem
{
    public int MakeIndex;
    public BoxStandardItem Standard;
    public int Dura;
    public int DuraMax;
}

/// <summary>Runtime services that belong to the M2 engine, not this data unit.</summary>
public interface IBoxRuntime
{
    string CreditPointName { get; }
    string GameDiamondName { get; }
    int NextRandom(int exclusiveUpperBound);
    bool TryGetStandardItem(string itemName, out BoxStandardItem item);
    bool IsOverlapItem(in BoxStandardItem item);
    void Log(string message);
}

public sealed class BoxStorageOptions
{
    public BoxStorageOptions(string directory, string listFile)
    {
        Directory = directory ?? throw new ArgumentNullException(nameof(directory));
        ListFile = listFile ?? throw new ArgumentNullException(nameof(listFile));
    }

    public string Directory { get; }
    public string ListFile { get; }
    /// <summary>Delphi's default ANSI text encoding; callers can override it for other files.</summary>
    public Encoding TextEncoding { get; init; } = BoxTextEncoding.DefaultEncoding;
    /// <summary>ANSI code page used when assigning names to Delphi ShortString[50] fields.</summary>
    public Encoding LegacyAnsiEncoding { get; init; } = BoxShortString.DefaultEncoding;
}

/// <summary>
/// Treasure-box configuration and prize selection. Files and item-engine
/// lookups are kept behind explicit inputs so this unit can be verified without
/// booting the M2 server.
/// </summary>
public sealed class BoxList : IReadOnlyList<TreasureBox>
{
    private const string DefaultListHeader1 = ";宝箱设置:StdMode=31 Shape=15--19(15=檀木宝箱,16=紫铜宝箱,17=白银宝箱,18=赤金宝箱,19=黄金宝箱 20-24=扩展的5个宝箱)";
    private const string DefaultListHeader2 = ";钥匙设置:StdMode=40 Shape=15--24";
    private const string DefaultListHeader3 = ";Source值对应宝箱开启对应的X.txt 例：赤金宝箱Source值为4，开启后对应4.txt的物品";
    private static readonly char[] Delimiters = [' ', '/', '\t'];
    private readonly List<TreasureBox> _boxes = new();
    private readonly BoxStorageOptions _storage;
    private readonly IBoxRuntime _runtime;

    public BoxList(BoxStorageOptions storage, IBoxRuntime runtime)
    {
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    }

    public int Count => _boxes.Count;
    public TreasureBox this[int index] => _boxes[index];

    public TreasureBox? Find(int source) => _boxes.FirstOrDefault(box => box.Source == source);

    public TreasureBox? Find(string itemName) => _boxes.FirstOrDefault(box =>
        string.Equals(box.Name, itemName, StringComparison.CurrentCultureIgnoreCase));

    /// <summary>Explicit add helper for host-side edits; the Delphi Add API was commented out.</summary>
    public void Add(TreasureBox box) => _boxes.Add(box ?? throw new ArgumentNullException(nameof(box)));

    public void Clear() => _boxes.Clear();

    /// <summary>
    /// Reloads the contiguous source-numbered list. A gap or missing detail file
    /// stops loading and leaves already loaded entries in place, matching the
    /// original early-exit behavior.
    /// </summary>
    public void LoadFromFile()
    {
        _boxes.Clear();
        if (!System.IO.Directory.Exists(_storage.Directory))
            System.IO.Directory.CreateDirectory(_storage.Directory);

        if (!File.Exists(_storage.ListFile))
            File.WriteAllLines(_storage.ListFile, [DefaultListHeader1, DefaultListHeader2, DefaultListHeader3], _storage.TextEncoding);

        if (!File.Exists(_storage.ListFile))
            return;

        int expectedSource = 0;
        foreach (string line in File.ReadLines(_storage.ListFile, _storage.TextEncoding))
        {
            int source = ParseInt(line, -1);
            if (source <= -1)
                continue;

            if (source != expectedSource)
                return;

            string detailFile = Path.Combine(_storage.Directory, source.ToString(CultureInfo.InvariantCulture) + ".txt");
            if (!LoadBoxItemList(detailFile, source))
                return;
            expectedSource++;
        }
    }

    public bool LoadBoxItemList(string fileName, int source)
    {
        if (!File.Exists(fileName))
            return false;

        var box = new TreasureBox(source);
        // New Delphi records are zero-initialized; the active counters are reset explicitly too.
        box.Settings.NowGold = 0;
        box.Settings.NowGameGold = 0;
        box.Settings.NowCount = 0;

        string[] lines = File.ReadAllLines(fileName, _storage.TextEncoding);
        if (lines.Length > 0)
        {
            string[] header = SplitTokens(lines[0]);
            box.Settings.Next = Token(header, 0) == "1";
            box.Settings.Gold = ParseInt(Token(header, 1), -1);
            box.Settings.GameGold = ParseInt(Token(header, 2), -1);
            box.Settings.AddGold = ParseInt(Token(header, 3), -1);
            box.Settings.AddGameGold = ParseInt(Token(header, 4), -1);
            box.Settings.EndGold = ParseInt(Token(header, 5), -1);
            box.Settings.EndGameGold = ParseInt(Token(header, 6), -1);
            box.Settings.Count = unchecked((byte)ParseInt(Token(header, 7), -1));

            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length == 0 || line[0] == ';')
                    continue;

                string[] tokens = SplitTokens(line);
                string itemName = Token(tokens, 0);
                string categoryText = Token(tokens, 1);
                int itemCount;

                if (TryParseCountedSpecial(itemName, "经验", out string normalized, out itemCount) ||
                    TryParseCountedSpecial(itemName, _runtime.CreditPointName, out normalized, out itemCount) ||
                    TryParseCountedSpecial(itemName, _runtime.GameDiamondName, out normalized, out itemCount))
                {
                    itemName = normalized;
                }
                else
                {
                    if (!_runtime.TryGetStandardItem(itemName, out _))
                    {
                        _runtime.Log($"宝箱[{source}] 物品[{itemName}] 不存在.");
                        continue;
                    }
                    itemCount = ParseInt(Token(tokens, 2), 1);
                }

                int category = ParseInt(categoryText, 0);
                var item = new BoxItem(itemName, itemCount, _storage.LegacyAnsiEncoding);
                switch (category)
                {
                    case 0: box.Give.Add(item); break;
                    case 1: box.NoGive.Add(item); break;
                    case 2: box.Center.Add(item); break;
                    default: box.EndNoGive.Add(item); break;
                }
            }
        }

        // TList.Add returns the new zero-based index. An out-of-order load is rejected.
        if (_boxes.Count != source)
            return false;
        _boxes.Add(box);
        return true;
    }

    /// <summary>
    /// Writes one numbered detail file per box. The separate BoxsList.txt is
    /// intentionally not rewritten, matching the Delphi implementation.
    /// </summary>
    public void SaveToFile()
    {
        foreach (TreasureBox box in _boxes)
        {
            string fileName = Path.Combine(_storage.Directory, box.Source.ToString(CultureInfo.InvariantCulture) + ".txt");
            var lines = new List<string>
            {
                string.Join('\t',
                    box.Settings.Next ? "1" : "0",
                    box.Settings.Gold.ToString(CultureInfo.InvariantCulture),
                    box.Settings.GameGold.ToString(CultureInfo.InvariantCulture),
                    box.Settings.AddGold.ToString(CultureInfo.InvariantCulture),
                    box.Settings.AddGameGold.ToString(CultureInfo.InvariantCulture),
                    box.Settings.EndGold.ToString(CultureInfo.InvariantCulture),
                    box.Settings.EndGameGold.ToString(CultureInfo.InvariantCulture),
                    box.Settings.Count.ToString(CultureInfo.InvariantCulture)) + "\t"
            };

            AddItems(lines, box.Give, 0);
            AddItems(lines, box.NoGive, 1);
            AddItems(lines, box.Center, 2);
            AddItems(lines, box.EndNoGive, 3);
            File.WriteAllLines(fileName, lines, _storage.TextEncoding);
        }
    }

    public BoxSet GetBoxItem(int listIndex, byte category, int makeIndex, ref BoxClientItem clientItem)
    {
        clientItem = default;
        BoxSet result = default;
        try
        {
            if (listIndex >= _boxes.Count)
                return default;

            TreasureBox box = _boxes[listIndex];
            result = box.Settings;
            BoxItemList selected = category switch
            {
                0 => box.Give,
                1 => box.NoGive,
                2 => box.Center,
                _ => box.EndNoGive
            };

            if (selected.Count == 0)
                return result;

            int selectedIndex = _runtime.NextRandom(selected.Count);
            if ((uint)selectedIndex >= (uint)selected.Count)
                throw new InvalidOperationException("The box runtime returned a random index outside the requested range.");

            BoxItem prize = selected[selectedIndex];
            clientItem.MakeIndex = makeIndex;
            BoxStandardItem item;
            if (string.Equals(prize.ItemName, "经验", StringComparison.Ordinal))
            {
                item = new BoxStandardItem { Name = prize.ItemName, StdMode = 255, Looks = 1186, Color = 255, Price = prize.ItemCount };
            }
            else if (string.Equals(prize.ItemName, "声望", StringComparison.Ordinal))
            {
                item = new BoxStandardItem { Name = _runtime.CreditPointName, StdMode = 255, Looks = 1185, Color = 255, Price = prize.ItemCount };
            }
            else if (string.Equals(prize.ItemName, "金刚石", StringComparison.Ordinal))
            {
                item = new BoxStandardItem { Name = _runtime.GameDiamondName, StdMode = 255, Looks = 1187, Color = 255, Price = prize.ItemCount };
            }
            else if (!_runtime.TryGetStandardItem(prize.ItemName, out item))
            {
                item = default;
            }

            item.Price = prize.ItemCount;
            clientItem.Standard = item;
            clientItem.DuraMax = item.DuraMax;
            clientItem.Dura = _runtime.IsOverlapItem(item) ? 0 : item.DuraMax;
            return result;
        }
        catch
        {
            _runtime.Log("[Exception] TBoxsList:GetBoxsItem");
            return result;
        }
    }

    public IEnumerator<TreasureBox> GetEnumerator() => _boxes.GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    private void AddItems(List<string> lines, BoxItemList items, int category)
    {
        foreach (BoxItem item in items)
        {
            string itemName = item.ItemName;
            if (itemName.StartsWith("经验", StringComparison.Ordinal) ||
                itemName.StartsWith(_runtime.CreditPointName, StringComparison.OrdinalIgnoreCase) ||
                itemName.StartsWith(_runtime.GameDiamondName, StringComparison.OrdinalIgnoreCase))
                itemName = string.Format(CultureInfo.InvariantCulture, "{0}({1})", itemName, item.ItemCount);

            lines.Add(itemName + "\t" + category.ToString(CultureInfo.InvariantCulture) + "\t" + item.ItemCount.ToString(CultureInfo.InvariantCulture));
        }
    }

    private static bool TryParseCountedSpecial(string value, string expectedName, out string normalizedName, out int count)
    {
        normalizedName = value;
        count = 0;
        if (string.IsNullOrEmpty(expectedName) || !value.StartsWith(expectedName + "(", StringComparison.OrdinalIgnoreCase))
            return false;
        int close = value.IndexOf(')', expectedName.Length + 1);
        if (close < 0)
            return false;

        count = ParseInt(value.Substring(expectedName.Length + 1, close - expectedName.Length - 1), 0);
        normalizedName = expectedName;
        return true;
    }

    private static string[] SplitTokens(string value) => value.Split(Delimiters, StringSplitOptions.RemoveEmptyEntries);
    private static string Token(string[] tokens, int index) => index < tokens.Length ? tokens[index] : string.Empty;

    private static int ParseInt(string value, int fallback) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : fallback;
}

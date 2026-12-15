using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.GameConfig;

internal static class FilterItemsEncoding
{
    public static Encoding CreateSystemAnsi()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int ansiCodePage = CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        if (ansiCodePage <= 0) ansiCodePage = 936;
        return Encoding.GetEncoding(ansiCodePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }
}

/// <summary>Numeric ordinals from GameConfigDlg.TItemType.</summary>
public enum FilterItemType
{
    All = 0,
    Other = 1,
    HpMpDrug = 2,
    Dress = 3,
    Weapon = 4,
    Jewelry = 5,
    Decoration = 6,
    Decorate = 7,
    Custom = 8
}

/// <summary>Process-wide state declared beside g_FileItemDB in FilterItems.pas.</summary>
public static class FilterItemsState
{
    public static bool ClientPickItemsChanged { get; set; }
    public static uint UploadPickItemsTick { get; set; }
    public static uint UploadPickItemsHash { get; set; }
}

/// <summary>Managed counterpart of GameConfigDlg.TShowItem.</summary>
public sealed class FilterShowItem
{
    public bool HintMessage { get; set; }
    public bool Pickup { get; set; }
    public bool ShowName { get; set; }
    public bool ShowSpecial { get; set; }
    public bool AutoMove { get; set; }
    public FilterItemType ItemType { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string ItemTypeName { get; set; } = "自定类";
    public bool FromSystem { get; set; }

    public FilterShowItem Clone() => new()
    {
        HintMessage = HintMessage,
        Pickup = Pickup,
        ShowName = ShowName,
        ShowSpecial = ShowSpecial,
        AutoMove = AutoMove,
        ItemType = ItemType,
        ItemName = ItemName,
        ItemTypeName = ItemTypeName,
        FromSystem = FromSystem
    };
}

public interface IFilterItemsHost
{
    string SelfFilePath { get; }
    string ServerName { get; }
    string PlayerName { get; }
    Encoding TextEncoding { get; }
    bool TryGetPlayerCoordinates(out int x, out int y);
    void AddHintMessage(string message);
}

/// <summary>
/// File-backed host for the game's per-server/per-character ItemFilter.dat.
/// A custom host can supply the real player/config globals and chat-board sink.
/// </summary>
public sealed class FileFilterItemsHost : IFilterItemsHost
{
    private readonly Func<(bool HasPlayer, int X, int Y)> _getPlayer;
    private readonly Action<string> _showHint;

    public FileFilterItemsHost(
        string selfFilePath,
        string serverName,
        Func<string> playerName,
        Func<(bool HasPlayer, int X, int Y)>? getPlayer = null,
        Action<string>? showHint = null,
        Encoding? textEncoding = null)
    {
        SelfFilePath = selfFilePath ?? throw new ArgumentNullException(nameof(selfFilePath));
        ServerName = serverName ?? string.Empty;
        PlayerNameProvider = playerName ?? throw new ArgumentNullException(nameof(playerName));
        _getPlayer = getPlayer ?? (() => (false, 0, 0));
        _showHint = showHint ?? (_ => { });
        TextEncoding = textEncoding ?? FilterItemsEncoding.CreateSystemAnsi();
    }

    private Func<string> PlayerNameProvider { get; }
    public string SelfFilePath { get; }
    public string ServerName { get; }
    public string PlayerName => PlayerNameProvider();
    public Encoding TextEncoding { get; }

    public bool TryGetPlayerCoordinates(out int x, out int y)
    {
        var player = _getPlayer();
        x = player.X;
        y = player.Y;
        return player.HasPlayer;
    }

    public void AddHintMessage(string message) => _showHint(message);
}

/// <summary>
/// Port of FilterItems.TFileItemDB: the shown list contains system and custom
/// entries, while the file list tracks only the user-persisted records. Import,
/// export, category lookup, and the legacy direction hint are kept here so the
/// WinForms configuration dialogs can share the same backing data.
/// </summary>
public sealed class FilterItemsDatabase : IDisposable
{
    private static readonly (FilterItemType Type, string Name)[] CategoryNames =
    [
        (FilterItemType.Other, "其它类"),
        (FilterItemType.HpMpDrug, "药品类"),
        (FilterItemType.Dress, "服装类"),
        (FilterItemType.Weapon, "武器类"),
        (FilterItemType.Jewelry, "首饰类"),
        (FilterItemType.Decoration, "饰品类"),
        (FilterItemType.Decorate, "装饰类"),
        (FilterItemType.Custom, "自定类")
    ];

    private readonly IFilterItemsHost _host;
    private readonly List<FilterShowItem> _shownItems = new();
    private readonly List<FilterShowItem> _fileItems = new();
    private bool _disposed;

    public FilterItemsDatabase(IFilterItemsHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public IReadOnlyList<FilterShowItem> ShownItems => _shownItems;
    public IReadOnlyList<FilterShowItem> FileItems => _fileItems;

    public static string GetSelectString(bool selected) => selected ? "√" : string.Empty;

    public static string GetItemTypeName(FilterItemType itemType)
    {
        foreach (var (type, name) in CategoryNames)
            if (type == itemType) return name;
        return string.Empty;
    }

    public static FilterItemType GetItemType(string? itemTypeName)
    {
        foreach (var (type, name) in CategoryNames)
            if (string.Equals(itemTypeName, name, StringComparison.Ordinal)) return type;
        return FilterItemType.Custom;
    }

    public static IReadOnlyList<(FilterItemType Type, string Name)> GetCategories() => CategoryNames;

    public FilterShowItem? Find(string itemName)
    {
        ThrowIfDisposed();
        return _shownItems.FirstOrDefault(item =>
            string.Equals(item.ItemName, itemName, StringComparison.OrdinalIgnoreCase));
    }

    public void Get(string itemTypeName, ICollection<FilterShowItem>? itemList)
    {
        ThrowIfDisposed();
        if (itemList is null) return;
        foreach (var item in _shownItems)
            if (itemTypeName == "(全部分类)" || item.ItemTypeName == itemTypeName)
                itemList.Add(item);
    }

    public void Get(FilterItemType itemType, ICollection<FilterShowItem>? itemList)
    {
        ThrowIfDisposed();
        if (itemList is null) return;
        foreach (var item in _shownItems)
            if (itemType == FilterItemType.All || item.ItemType == itemType)
                itemList.Add(item);
    }

    /// <summary>Adds to the shown list only, matching the pointer-list Add API.</summary>
    public bool Add(FilterShowItem showItem)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(showItem);
        if (Find(showItem.ItemName) is not null) return false;
        _shownItems.Add(showItem);
        return true;
    }

    /// <summary>
    /// Deletes the first non-system item by case-insensitive name. Delphi deletes
    /// the file-list item at the same index as the shown item; retain that index
    /// coupling for compatibility with existing configuration list ordering.
    /// </summary>
    public bool Delete(string itemName)
    {
        ThrowIfDisposed();
        for (int i = 0; i < _shownItems.Count; i++)
        {
            if (_shownItems[i].FromSystem ||
                !string.Equals(_shownItems[i].ItemName, itemName, StringComparison.OrdinalIgnoreCase))
                continue;

            _shownItems.RemoveAt(i);
            if (i < _fileItems.Count) _fileItems.RemoveAt(i);
            return true;
        }
        return false;
    }

    public void LoadFormList(IEnumerable<string> lines, bool fromSystem)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(lines);
        foreach (string? sourceLine in lines)
        {
            string line = TrimLikeDelphi(sourceLine ?? string.Empty);
            if (line.Length == 0 || line[0] == ';') continue;

            string[] fields = ParseLegacyFields(line, 7);
            if (!int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ordinal) ||
                ordinal < (int)FilterItemType.All || ordinal > (int)FilterItemType.Custom)
                continue;

            string itemName = fields[1];
            if (itemName.Length == 0) continue;
            var itemType = (FilterItemType)ordinal;
            FilterShowItem? showItem = Find(itemName);
            if (showItem is not null)
            {
                showItem.ItemType = itemType;
                showItem.ItemTypeName = GetItemTypeName(itemType);
                showItem.ItemName = itemName;
                if (!fromSystem)
                    SetFlags(showItem, fields);
                showItem.FromSystem = fromSystem;
                continue;
            }

            showItem = new FilterShowItem
            {
                ItemType = itemType,
                ItemTypeName = GetItemTypeName(itemType),
                ItemName = itemName,
                FromSystem = fromSystem
            };
            SetFlags(showItem, fields);
            if (!Add(showItem)) continue;
            _fileItems.Add(showItem.Clone());
        }
    }

    public void BackUp()
    {
        ThrowIfDisposed();
        // The original copies each file-list record into shown-list at the same
        // numeric index; this is intentionally not a name-based merge.
        for (int i = 0; i < _fileItems.Count && i < _shownItems.Count; i++)
            Copy(_fileItems[i], _shownItems[i]);
    }

    public void LoadFormFile()
    {
        ThrowIfDisposed();
        string path = GetPerCharacterFileName();
        if (!File.Exists(path)) return;
        try
        {
            LoadFormList(File.ReadAllLines(path, _host.TextEncoding), fromSystem: false);
        }
        catch
        {
            // FilterItems.LoadFormFile ignores malformed/unreadable user files.
        }
    }

    public void SaveToFile()
    {
        ThrowIfDisposed();
        if (string.IsNullOrEmpty(_host.PlayerName)) return;
        var lines = new List<string>();
        foreach (FilterShowItem fileItem in _fileItems)
        {
            FilterShowItem? item = Find(fileItem.ItemName);
            if (item is not null) lines.Add(Serialize(item));
        }
        try
        {
            string fileName = GetPerCharacterFileName();
            Directory.CreateDirectory(Path.GetDirectoryName(fileName)!);
            File.WriteAllLines(fileName, lines, _host.TextEncoding);
        }
        catch
        {
            // The Delphi implementation swallows write errors.
        }
    }

    public void ImportFormFile(string fileName)
    {
        ThrowIfDisposed();
        if (!File.Exists(fileName)) return;
        var lines = File.ReadAllLines(fileName, _host.TextEncoding);
        ImportFormStrings(lines);
    }

    public void ExportToFile(string fileName)
    {
        ThrowIfDisposed();
        var lines = new List<string>();
        ExportToStrings(lines);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(fileName))!);
            File.WriteAllLines(fileName, lines, _host.TextEncoding);
        }
        catch
        {
            // The Delphi implementation swallows write errors.
        }
    }

    public void ImportFormStrings(IEnumerable<string> lines)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(lines);
        _shownItems.Clear();
        _fileItems.Clear();
        try { LoadFormList(lines, fromSystem: false); }
        catch { /* source ImportFormStrings ignores conversion/import exceptions */ }
    }

    public void ExportToStrings(ICollection<string> lines)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(lines);
        foreach (FilterShowItem fileItem in _fileItems)
        {
            FilterShowItem? item = Find(fileItem.ItemName);
            if (item is not null) lines.Add(Serialize(item));
        }
    }

    public string GetPerCharacterFileName()
    {
        string directory = Path.Combine(_host.SelfFilePath, "Config");
        string safeName = SanitizeFileName(_host.PlayerName);
        return Path.Combine(directory, $"{_host.ServerName}.{safeName}.ItemFilter.dat");
    }

    public void Hint(string itemName, int x, int y)
    {
        ThrowIfDisposed();
        FilterShowItem? item = Find(itemName);
        if (item is null || !item.HintMessage || !_host.TryGetPlayerCoordinates(out int currentX, out int currentY))
            return;

        int direction = GetNextDirection(currentX, currentY, x, y);
        (string position, string arrow) = direction switch
        {
            0 => ("上", "↑"),
            1 => ("右上", "↗"),
            2 => ("右", "→"),
            3 => ("右下", "↘"),
            4 => ("下", "↓"),
            5 => ("左下", "↙"),
            6 => ("左", "←"),
            7 => ("左上", "↖"),
            _ => (string.Empty, string.Empty)
        };
        string message = string.Create(CultureInfo.InvariantCulture,
            $"发现[{itemName}]，方位:{position}{arrow}，坐标:({x},{y}).");
        _host.AddHintMessage(message);
    }

    public string GetActorDir(int x, int y)
    {
        ThrowIfDisposed();
        if (!_host.TryGetPlayerCoordinates(out int currentX, out int currentY)) return string.Empty;
        return GetDirectionArrow(GetNextDirection(currentX, currentY, x, y));
    }

    /// <summary>Client-HGE.ClFunc.GetNextDirection, with Delphi's axis clamps.</summary>
    public static int GetNextDirection(int sourceX, int sourceY, int destinationX, int destinationY)
    {
        int flagX = sourceX < destinationX ? 1 : sourceX == destinationX ? 0 : -1;
        if (Math.Abs((long)sourceY - destinationY) > 2 &&
            (sourceX >= destinationX - 1 && sourceX <= destinationX + 1))
            flagX = 0;

        int flagY = sourceY < destinationY ? 1 : sourceY == destinationY ? 0 : -1;
        if (Math.Abs((long)sourceX - destinationX) > 2 &&
            (sourceY > destinationY - 1 && sourceY <= destinationY + 1))
            flagY = 0;

        return (flagX, flagY) switch
        {
            (0, -1) => 0,
            (1, -1) => 1,
            (1, 0) => 2,
            (1, 1) => 3,
            (0, 1) => 4,
            (-1, 1) => 5,
            (-1, 0) => 6,
            (-1, -1) => 7,
            _ => 4 // Delphi initializes Result := DR_DOWN for equal coordinates.
        };
    }

    public static string SanitizeFileName(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Replace('/', '{').Replace('\\', '}').Replace(':', ';').Replace('*', '@')
            .Replace('?', '!').Replace('"', '~').Replace('<', '(').Replace('>', ')').Replace('|', '-');
    }

    private static string GetDirectionArrow(int direction) => direction switch
    {
        0 => "↑",
        1 => "↗",
        2 => "→",
        3 => "↘",
        4 => "↓",
        5 => "↙",
        6 => "←",
        7 => "↖",
        _ => string.Empty
    };

    public static string Serialize(FilterShowItem item) => string.Create(CultureInfo.InvariantCulture,
        $"{(int)item.ItemType},{item.ItemName},{BoolToInt(item.HintMessage)},{BoolToInt(item.Pickup)},{BoolToInt(item.ShowName)},{BoolToInt(item.ShowSpecial)},{BoolToInt(item.AutoMove)}");

    private static string[] ParseLegacyFields(string line, int count)
    {
        char[] delimiters = [',', '\t'];
        string[] fields = new string[count];
        string rest = line;
        for (int fieldIndex = 0; fieldIndex < count; fieldIndex++)
        {
            // HUtil32.GetValidStr3 skips a run of leading separators before a
            // token, then consumes through the next separator.
            int start = 0;
            while (start < rest.Length && delimiters.Contains(rest[start])) start++;
            if (start == rest.Length)
            {
                fields[fieldIndex] = string.Empty;
                rest = string.Empty;
                continue;
            }
            int split = rest.IndexOfAny(delimiters, start);
            if (split < 0)
            {
                fields[fieldIndex] = rest[start..];
                rest = string.Empty;
            }
            else
            {
                fields[fieldIndex] = rest[start..split];
                rest = rest[(split + 1)..];
            }
        }
        return fields;
    }

    // SysUtils.Trim removes edge UTF-16 code units through U+0020 only.
    // String.Trim() also removes Unicode whitespace such as NBSP, which Delphi preserves.
    private static string TrimLikeDelphi(string value)
    {
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= '\u0020') start++;
        while (end >= start && value[end] <= '\u0020') end--;
        return value.Substring(start, end - start + 1);
    }

    private static void SetFlags(FilterShowItem item, IReadOnlyList<string> fields)
    {
        item.HintMessage = fields[2] == "1";
        item.Pickup = fields[3] == "1";
        item.ShowName = fields[4] == "1";
        item.ShowSpecial = fields[5] == "1";
        item.AutoMove = fields[6] == "1";
    }

    private static void Copy(FilterShowItem source, FilterShowItem destination)
    {
        destination.HintMessage = source.HintMessage;
        destination.Pickup = source.Pickup;
        destination.ShowName = source.ShowName;
        destination.ShowSpecial = source.ShowSpecial;
        destination.AutoMove = source.AutoMove;
        destination.ItemType = source.ItemType;
        destination.ItemName = source.ItemName;
        destination.ItemTypeName = source.ItemTypeName;
        destination.FromSystem = source.FromSystem;
    }

    private static int BoolToInt(bool value) => value ? 1 : 0;

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (_disposed) return;
        _shownItems.Clear();
        _fileItems.Clear();
        _disposed = true;
    }
}

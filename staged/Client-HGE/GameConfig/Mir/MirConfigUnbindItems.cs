using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.GameConfig.Mir;

/// <summary>Exact integer values from Common/Grobal2.pas::TUnBindItemType.</summary>
public enum MirConfigUnbindItemType
{
    Unknown = 0,
    Hp = 1,
    Mp = 2,
    Special = 3,
    Book = 4,
    Poison = 5,
    Talisman = 6
}

public sealed record MirConfigUnbindItem(
    MirConfigUnbindItemType Type,
    string ItemName,
    string BindItemName,
    bool SpecialMp = false);

public enum MirConfigUnbindEditResult
{
    Changed,
    EmptyItemName,
    NoSelection
}

public sealed record MirConfigProtectionOptions(
    bool Enabled,
    IReadOnlyList<string> HpItems,
    IReadOnlyList<string> MpItems,
    bool SelectionWasCleared);

/// <summary>Host services for the custom unbind-item editor and protection dropdowns.</summary>
public interface IMirConfigUnbindItemsHost
{
    string BindListFilePath { get; }
    bool FileExists(string path);
    string ReadAllText(string path, Encoding encoding);
    void EnsureDirectory(string directory);
    void WriteAllText(string path, string text, Encoding encoding);

    bool CloseBookProtect { get; }
    bool CloseLogoutProtect { get; }
    int MedicaMode { get; }
    IReadOnlyList<string> NormalProtectItems { get; }
    void ClearCheckValues(int medicaMode);
    void SetProtectionOptions(MirConfigProtectionOptions options);

    void ShowMessage(string text);
    void FocusItemName();
}

/// <summary>
/// Behavioral slice of MirConfigDlg.pas for custom bound medicine/book items.
/// It ports the editor model, source enum-to-combo remapping, persistence format,
/// and filtering of HP/MP protection dropdown choices. DirectX widgets and global
/// client objects remain behind IMirConfigUnbindItemsHost.
/// </summary>
public sealed class MirConfigUnbindItems
{
    private readonly IMirConfigUnbindItemsHost _host;
    private readonly Encoding _encoding;
    private readonly List<MirConfigUnbindItem> _items = new();

    public MirConfigUnbindItems(IMirConfigUnbindItemsHost host, Encoding? legacyEncoding = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _encoding = legacyEncoding ?? CreateLegacyEncoding();
    }

    public IReadOnlyList<MirConfigUnbindItem> Items => _items.ToArray();
    public int SelectedIndex { get; private set; } = -1;
    public string ItemNameText { get; set; } = string.Empty;
    public string BindItemNameText { get; set; } = string.Empty;
    public int GroupItemIndex { get; set; }
    public bool DeleteEnabled { get; private set; }
    public bool EditEnabled { get; private set; }
    public bool SaveEnabled { get; private set; }

    /// <summary>Loads the current server's list; malformed rows are ignored and duplicates retained.</summary>
    public void Load()
    {
        _items.Clear();
        SelectedIndex = -1;
        DeleteEnabled = EditEnabled = SaveEnabled = false;
        try
        {
            string path = _host.BindListFilePath;
            if (!_host.FileExists(path)) return;
            using var reader = new StringReader(_host.ReadAllText(path, _encoding));
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                if (TryParseLine(line, out var item)) _items.Add(item);
            }
        }
        catch
        {
            // MShare.LoadNGCustomUnbindItemList swallows load/parse failures.
            // Any rows already appended before the failure remain in the list.
        }
    }

    /// <summary>Returns a defensive copy of the display names shown in the unbind list.</summary>
    public IReadOnlyList<string> GetDisplayItems() => _items.Select(item => item.ItemName).ToArray();

    public MirConfigUnbindEditResult Select(int index)
    {
        if (index < 0 || index >= _items.Count)
        {
            SelectedIndex = -1;
            DeleteEnabled = EditEnabled = false;
            return MirConfigUnbindEditResult.NoSelection;
        }

        SelectedIndex = index;
        var item = _items[index];
        GroupItemIndex = ToGroupIndex(item);
        ItemNameText = item.ItemName;
        BindItemNameText = item.BindItemName;
        DeleteEnabled = EditEnabled = true;
        return MirConfigUnbindEditResult.Changed;
    }

    public MirConfigUnbindEditResult Add()
    {
        if (ItemNameText.Length == 0) return RejectEmptyName();
        _items.Add(FromGroup(GroupItemIndex, ItemNameText, BindItemNameText));
        RebuildListState();
        SaveEnabled = true;
        RefreshProtectionOptions();
        return MirConfigUnbindEditResult.Changed;
    }

    public MirConfigUnbindEditResult EditSelected()
    {
        if (ItemNameText.Length == 0) return RejectEmptyName();
        if (!IsValidSelection()) return MirConfigUnbindEditResult.NoSelection;
        _items[SelectedIndex] = FromGroup(GroupItemIndex, ItemNameText, BindItemNameText);
        RebuildListState();
        SaveEnabled = true;
        RefreshProtectionOptions();
        return MirConfigUnbindEditResult.Changed;
    }

    public MirConfigUnbindEditResult DeleteSelected()
    {
        if (!IsValidSelection())
        {
            DeleteEnabled = EditEnabled = false;
            return MirConfigUnbindEditResult.NoSelection;
        }

        _items.RemoveAt(SelectedIndex);
        RebuildListState();
        SaveEnabled = true;
        // Source delete handler redraws the list but does not refresh the dropdowns.
        return MirConfigUnbindEditResult.Changed;
    }

    /// <summary>Persists the list in MShare's `type/name/bindName/specialMP` format.</summary>
    public void Save()
    {
        string directory = Path.GetDirectoryName(_host.BindListFilePath) ?? string.Empty;
        if (directory.Length != 0) _host.EnsureDirectory(directory);
        try
        {
            _host.WriteAllText(_host.BindListFilePath, Serialize(_items), _encoding);
        }
        catch
        {
            // MShare.SaveNGCustomUnbindItemList suppresses write errors; the form
            // still disables its Save button after that helper returns.
        }
        SaveEnabled = false;
    }

    /// <summary>Applies the source's book/logout protection filtering and updates live combo options.</summary>
    public MirConfigProtectionOptions RefreshProtectionOptions()
    {
        bool closeBook = _host.CloseBookProtect;
        bool closeLogout = _host.CloseLogoutProtect;
        if (closeBook && closeLogout)
        {
            _host.ClearCheckValues(_host.MedicaMode);
            return Publish(new MirConfigProtectionOptions(false, Array.Empty<string>(), Array.Empty<string>(), true));
        }

        var options = new List<string>();
        IReadOnlyList<string> normal = _host.NormalProtectItems;
        bool appendExitLast = false;

        if (closeBook)
        {
            foreach (string value in normal)
                if (EqualsName(value, "小退")) options.Add(value);
        }
        else
        {
            foreach (string value in normal)
            {
                if (closeLogout && EqualsName(value, "小退")) continue;
                options.Add(value);
            }

            if (!closeLogout && normal.Count > 0 && EqualsName(normal[^1], "小退"))
            {
                // The source first copies all base items, removes only the last
                // 小退 entry, appends custom books, then adds 小退 back at the end.
                options.RemoveAt(options.Count - 1);
                appendExitLast = true;
            }

            foreach (var item in _items)
                if (item.Type == MirConfigUnbindItemType.Book && IndexOfName(options, item.ItemName) < 0)
                    options.Add(item.ItemName);

            if (appendExitLast) options.Add(normal[^1]);
        }

        return Publish(new MirConfigProtectionOptions(true, options.ToArray(), options.ToArray(), false));
    }

    public static string Serialize(IEnumerable<MirConfigUnbindItem> items)
    {
        var lines = items.Select(item => string.Concat(
            ((int)item.Type).ToString(CultureInfo.InvariantCulture), "/", item.ItemName, "/", item.BindItemName, "/",
            (item.Type == MirConfigUnbindItemType.Special && item.SpecialMp ? "1" : "0")));
        string materialized = string.Join("\r\n", lines);
        return materialized.Length == 0 ? string.Empty : materialized + "\r\n";
    }

    public static bool TryParseLine(string rawLine, out MirConfigUnbindItem item)
    {
        item = default!;
        string line = rawLine.Trim();
        if (line.Length == 0) return false;
        string remainder = ExtractField(line, out string typeText);
        remainder = ExtractField(remainder, out string itemName);
        remainder = ExtractField(remainder, out string bindName);
        if (!int.TryParse(typeText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int type) ||
            type is < 1 or > 4 || itemName.Length == 0)
            return false;

        item = new MirConfigUnbindItem((MirConfigUnbindItemType)type, itemName, bindName, remainder == "1");
        return true;
    }

    /// <summary>Parses the custom GetValidStr3_Ex behavior, which skips leading separators.</summary>
    private static string ExtractField(string source, out string field)
    {
        int start = 0;
        while (start < source.Length && source[start] == '/') start++;
        int separator = source.IndexOf('/', start);
        if (separator >= 0)
        {
            field = source[start..separator];
            return source[(separator + 1)..];
        }
        field = start == 0 ? source : source[start..];
        return string.Empty;
    }

    private MirConfigProtectionOptions Publish(MirConfigProtectionOptions options)
    {
        _host.SetProtectionOptions(options);
        return options;
    }

    private void RebuildListState()
    {
        // TStringList.Clear in RefBindItemList clears the selected row.
        SelectedIndex = -1;
        DeleteEnabled = EditEnabled = false;
    }

    private bool IsValidSelection() => SelectedIndex >= 0 && SelectedIndex < _items.Count;

    private MirConfigUnbindEditResult RejectEmptyName()
    {
        _host.ShowMessage("请输入物品名称！");
        _host.FocusItemName();
        return MirConfigUnbindEditResult.EmptyItemName;
    }

    private static int ToGroupIndex(MirConfigUnbindItem item) => item.Type switch
    {
        MirConfigUnbindItemType.Special when item.SpecialMp => (int)item.Type,
        MirConfigUnbindItemType.Book => 4,
        _ => (int)item.Type - 1
    };

    private static MirConfigUnbindItem FromGroup(int groupIndex, string itemName, string bindName)
    {
        var type = (MirConfigUnbindItemType)(groupIndex + 1);
        bool specialMp = false;
        if (type == MirConfigUnbindItemType.Book)
        {
            type = MirConfigUnbindItemType.Special;
            specialMp = true;
        }
        else if (type == MirConfigUnbindItemType.Poison)
        {
            type = MirConfigUnbindItemType.Book;
        }
        return new MirConfigUnbindItem(type, itemName, bindName, specialMp);
    }

    private static bool EqualsName(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static int IndexOfName(IReadOnlyList<string> values, string value)
    {
        for (int i = 0; i < values.Count; i++)
            if (EqualsName(values[i], value)) return i;
        return -1;
    }

    private static Encoding CreateLegacyEncoding()
    {
        // Delphi's TStringList.LoadFromFile/SaveToFile use the active Windows
        // ANSI code page for this legacy, BOM-less settings file. Latin-1
        // corrupts Chinese item names when the client runs under CP936.
        if (OperatingSystem.IsWindows())
        {
            try
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding((int)GetACP(), EncoderFallback.ReplacementFallback,
                    DecoderFallback.ReplacementFallback);
            }
            catch (ArgumentException)
            {
                // Keep the historical non-Windows fallback below when the ACP
                // is unavailable from the runtime's code-page provider.
            }
        }

        return Encoding.Latin1;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}

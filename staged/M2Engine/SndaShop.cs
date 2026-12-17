#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Managed representation of a standard item used by the Snda shop.
/// Payload allows the host to retain the complete Delphi TStdItem record.</summary>
public sealed class SndaStandardItem
{
    public string Name { get; set; } = string.Empty;
    public int Looks { get; set; }
    public int Price { get; set; }
    public object? Payload { get; set; }

    public SndaStandardItem Clone() => new() { Name = Name, Looks = Looks, Price = Price, Payload = Payload };
}

public interface ISndaShopCatalog
{
    SndaStandardItem? GetStdItem(string name);
}

/// <summary>Port of Delphi TShopItem. Memo1 and Memo2 preserve the source
/// record's ShortString ANSI byte capacities on every assignment.</summary>
public sealed class SndaShopItem
{
    private const int Memo1CapacityBytes = 18;
    private const int Memo2CapacityBytes = 150;

    private Encoding _shortStringEncoding = SndaShopShortString.DefaultEncoding;
    private string _memo1Source = string.Empty;
    private string _memo2Source = string.Empty;
    private string _memo1 = string.Empty;
    private string _memo2 = string.Empty;

    public SndaShopItem() { }

    internal SndaShopItem(Encoding shortStringEncoding)
    {
        _shortStringEncoding = shortStringEncoding ?? throw new ArgumentNullException(nameof(shortStringEncoding));
    }

    public int ShopType { get; set; }
    public SndaStandardItem StdItem { get; set; } = new();
    public int GameMoney { get; set; }
    public int ImageIndex { get; set; }
    public int ImageCount { get; set; }

    public string Memo1
    {
        get => _memo1;
        set
        {
            _memo1Source = SndaShopShortString.LimitSource(value, Memo1CapacityBytes);
            _memo1 = SndaShopShortString.Truncate(_memo1Source, _shortStringEncoding, Memo1CapacityBytes);
        }
    }

    public string Memo2
    {
        get => _memo2;
        set
        {
            _memo2Source = SndaShopShortString.LimitSource(value, Memo2CapacityBytes);
            _memo2 = SndaShopShortString.Truncate(_memo2Source, _shortStringEncoding, Memo2CapacityBytes);
        }
    }

    public int ItemCount { get; set; } = 1;
    public bool BulkBuy { get; set; }
    public int BulkBuyCount { get; set; }

    internal void UseShortStringEncoding(Encoding encoding)
    {
        _shortStringEncoding = encoding ?? throw new ArgumentNullException(nameof(encoding));
        _memo1 = SndaShopShortString.Truncate(_memo1Source, _shortStringEncoding, Memo1CapacityBytes);
        _memo2 = SndaShopShortString.Truncate(_memo2Source, _shortStringEncoding, Memo2CapacityBytes);
    }
}

/// <summary>
/// Port of TSndaShopList. The original uses unmanaged TList/pointers; this class
/// owns managed item instances and retains the six shop buckets and file format.
/// </summary>
public sealed class SndaShopList : IDisposable
{
    private readonly List<List<SndaShopItem>> _itemList = Enumerable.Range(0, 6)
        .Select(_ => new List<SndaShopItem>()).ToList();
    private readonly ISndaShopCatalog _catalog;
    private readonly Func<string> _environmentDirectory;
    private readonly Encoding _encoding;
    private int _recordCount;
    private bool _disposed;

    public SndaShopList(ISndaShopCatalog catalog, Func<string>? environmentDirectory = null, Encoding? encoding = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _environmentDirectory = environmentDirectory ?? (() => string.Empty);
        _encoding = encoding ?? SndaShopShortString.DefaultEncoding;
    }

    public int RecordCount => _recordCount;
    public IReadOnlyList<SndaShopItem>? this[int index] => index is >= 0 and < 6 ? _itemList[index] : null;
    public IReadOnlyList<SndaShopItem> Items(int index) => this[index] ?? Array.Empty<SndaShopItem>();

    public SndaShopItem? Get(string itemName) => _itemList.SelectMany(x => x)
        .FirstOrDefault(x => Wave9_059_SndaShopNameSearchPolicy.SameText(x.StdItem.Name, itemName));

    public SndaShopItem? GetEx(string itemName, int moneyType) => _itemList.SelectMany(x => x)
        .FirstOrDefault(x => x.GameMoney == moneyType &&
            Wave9_059_SndaShopNameSearchPolicy.SameText(x.StdItem.Name, itemName));

    public bool Add(SndaShopItem? shopItem)
    {
        if (shopItem is null || shopItem.ShopType is < 0 or > 5) return false;
        if (_itemList.SelectMany(x => x).Any(x =>
                Wave9_059_SndaShopNameSearchPolicy.SameText(x.StdItem.Name, shopItem.StdItem.Name))) return false;
        shopItem.UseShortStringEncoding(_encoding);
        _itemList[shopItem.ShopType].Add(shopItem);
        _recordCount++;
        return true;
    }

    public bool Delete(SndaShopItem? shopItem)
    {
        if (shopItem is null) return false;
        foreach (var list in _itemList)
        {
            if (list.Remove(shopItem)) { _recordCount--; return true; }
        }
        return false;
    }

    public void Up(SndaShopItem? shopItem)
    {
        if (shopItem is null || shopItem.ShopType is < 0 or > 5) return;
        var list = _itemList[shopItem.ShopType];
        var index = list.IndexOf(shopItem);
        if (index > 0) { list.RemoveAt(index); list.Insert(index - 1, shopItem); }
    }

    public void Down(SndaShopItem? shopItem)
    {
        if (shopItem is null || shopItem.ShopType is < 0 or > 5) return;
        var list = _itemList[shopItem.ShopType];
        var index = list.IndexOf(shopItem);
        if (index >= 0 && index + 1 < list.Count) { list.RemoveAt(index); list.Insert(index + 1, shopItem); }
    }

    public void UpdateStdItem(SndaStandardItem? stdItem)
    {
        if (stdItem is null) return;
        foreach (var list in _itemList)
        {
            foreach (var item in list)
            {
                if (Wave9_059_SndaShopNameSearchPolicy.SameText(item.StdItem.Name, stdItem.Name))
                {
                    var price = item.StdItem.Price;
                    item.StdItem = stdItem.Clone();
                    item.StdItem.Price = price;
                    // Delphi only breaks the current bucket scan; continue with the next bucket.
                    break;
                }
            }
        }
    }

    public void SaveToFile()
    {
        var path = ShopFilePath();
        var lines = new List<string>();
        foreach (var item in _itemList.SelectMany(x => x))
        {
            item.UseShortStringEncoding(_encoding);
            // Delphi replaces CRLF in Memo2 with |, while Memo1 and Memo2 share a field.
            var memo2 = item.Memo2.Replace("\r\n", "|", StringComparison.Ordinal);
            lines.Add(string.Join('\t', item.ShopType.ToString(CultureInfo.InvariantCulture), item.StdItem.Name,
                item.StdItem.Looks.ToString(CultureInfo.InvariantCulture),
                item.StdItem.Price.ToString(CultureInfo.InvariantCulture) + "|" + item.GameMoney.ToString(CultureInfo.InvariantCulture),
                item.ImageIndex.ToString(CultureInfo.InvariantCulture), item.ImageCount.ToString(CultureInfo.InvariantCulture),
                item.Memo1 + "|" + memo2, item.ItemCount.ToString(CultureInfo.InvariantCulture),
                item.BulkBuy ? "1" : "0", item.BulkBuyCount.ToString(CultureInfo.InvariantCulture)));
        }
        try { File.WriteAllLines(path, lines, _encoding); }
        catch (Exception) { /* Delphi's bare except suppresses every save-file exception. */ }
    }

    public void LoadFromFile()
    {
        foreach (var list in _itemList) list.Clear();
        _recordCount = 0;
        var path = ShopFilePath();
        if (!File.Exists(path)) return;

        // Delphi TStringList.LoadFromFile finishes reading before parsing any rows.
        // Materialize here so a late read/decode failure cannot leave a partial list.
        string[] lines = File.ReadAllLines(path, _encoding);
        foreach (var raw in lines)
        {
            if (string.IsNullOrEmpty(raw) || raw[0] == ';') continue;
            ParseLine(raw);
        }
    }

    private void ParseLine(string line)
    {
        // ShopItemList.txt is tab separated. Memo2 may contain spaces, and | is its
        // persisted CRLF marker. Accept the old space-delimited form as a fallback.
        var rest = line;
        var shopTypeText = Take(ref rest, " \t");
        var name = Take(ref rest, " \t");
        var looksText = Take(ref rest, " \t");
        var priceAndMoney = Take(ref rest, " \t");
        var moneyRest = priceAndMoney;
        var priceText = Take(ref moneyRest, "|\t");
        var gameMoneyText = Take(ref moneyRest, "|\t");
        var imageIndexText = Take(ref rest, " \t");
        var imageCountText = Take(ref rest, " \t");
        var memoAndCount = Take(ref rest, "\t");
        var memoRest = memoAndCount;
        var memo1Text = Take(ref memoRest, "|");
        var memo2Text = memoRest.Replace("|", "\r\n", StringComparison.Ordinal);
        var itemCountText = Take(ref rest, " \t");
        var bulkBuyText = Take(ref rest, " \t");
        var bulkCountText = rest;

        var shopType = ParseInt(shopTypeText, -1);
        var looks = ParseInt(looksText, 0);
        // Source's variable names are reversed: first component is price, second is money type.
        var price = ParseInt(priceText, -1);
        var gameMoney = ParseInt(gameMoneyText, 0);
        var imageIndex = ParseInt(imageIndexText, -1);
        var imageCount = ParseInt(imageCountText, -1);
        var itemCount = Math.Max(1, ParseInt(itemCountText, 1));
        var bulkBuy = ParseInt(bulkBuyText, 0) != 0;
        var bulkCount = ParseInt(bulkCountText, 99);
        if (bulkCount < 0) bulkCount = 1;
        if (imageCount == 0) imageCount = 1;
        if (imageIndex == 0) imageIndex = 380;
        if (shopType is < 0 or > 5 || price < 0 || gameMoney is < 0 or > 4 ||
            string.IsNullOrEmpty(name) || string.IsNullOrEmpty(memo1Text)) return;
        var std = _catalog.GetStdItem(name);
        if (std is null) return;
        var item = new SndaShopItem(_encoding) { ShopType = shopType, StdItem = std.Clone(), GameMoney = gameMoney,
            ImageIndex = imageIndex, ImageCount = imageCount, Memo1 = memo1Text, Memo2 = memo2Text,
            ItemCount = itemCount, BulkBuy = bulkBuy, BulkBuyCount = bulkCount };
        item.StdItem.Price = price;
        _itemList[shopType].Add(item);
        _recordCount++;
    }

    private static string Take(ref string source, string dividers)
    {
        var index = 0;
        while (index < source.Length && dividers.IndexOf(source[index]) >= 0) index++;
        if (index == source.Length) { source = string.Empty; return string.Empty; }
        var start = index;
        while (index < source.Length && dividers.IndexOf(source[index]) < 0) index++;
        var value = source[start..index];
        source = index < source.Length ? source[(index + 1)..] : string.Empty;
        return value;
    }

    private static int ParseInt(string value, int fallback) => int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : fallback;

    private string ShopFilePath() => SndaShopFilePathPolicy.Build(_environmentDirectory());

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var list in _itemList) list.Clear();
        _recordCount = 0;
    }
}

internal static class SndaShopShortString
{
    internal static Encoding DefaultEncoding { get; } = CreateDefaultEncoding();

    internal static string Truncate(string? value, Encoding encoding, int maximumBytes)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        string text = LimitSource(value, maximumBytes);
        if (text.Length == 0) return string.Empty;

        byte[] bytes = EncodeLegacyAnsi(text, encoding);
        // ShortString[N] stores at most N ANSI bytes; reading the field decodes
        // exactly those bytes, so an incomplete trailing byte becomes a
        // replacement character instead of leaking into the next field.
        return encoding.GetString(bytes, 0, Math.Min(bytes.Length, maximumBytes));
    }

    internal static string LimitSource(string? value, int maximumCodeUnits)
    {
        string text = value ?? string.Empty;
        if (text.Length == 0 || maximumCodeUnits <= 0) return string.Empty;
        // Delphi _UStrToString clamps SourceLen to the target ShortString
        // capacity in UTF-16 units before code-page conversion.
        return text.Length <= maximumCodeUnits ? text : text[..maximumCodeUnits];
    }

    private static byte[] EncodeLegacyAnsi(string text, Encoding encoding)
    {
        if (!OperatingSystem.IsWindows() || encoding.CodePage <= 0)
            return encoding.GetBytes(text);

        uint codePage = checked((uint)encoding.CodePage);
        int required = WideCharToMultiByte(codePage, 0, text, text.Length, null, 0, IntPtr.Zero, IntPtr.Zero);
        if (required <= 0)
            return encoding.GetBytes(text);

        byte[] buffer = new byte[required];
        int written = WideCharToMultiByte(codePage, 0, text, text.Length, buffer, buffer.Length, IntPtr.Zero, IntPtr.Zero);
        return written == required ? buffer : encoding.GetBytes(text);
    }

    private static Encoding CreateDefaultEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : Encoding.Default.CodePage;
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int WideCharToMultiByte(
        uint codePage,
        uint flags,
        string wideChars,
        int wideCharCount,
        [Out] byte[]? multiBytes,
        int multiByteCount,
        IntPtr defaultChar,
        IntPtr usedDefaultChar);
}

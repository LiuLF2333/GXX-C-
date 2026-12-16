using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Auction-price bounds stored in the source unit's packed record.
/// </summary>
public sealed class AuctionItemPricesLime
{
    public const int TierCount = 5;
    public uint[] Min { get; } = new uint[TierCount];
    public uint[] Max { get; } = new uint[TierCount];

    public AuctionItemPricesLime Clone()
    {
        var copy = new AuctionItemPricesLime();
        Array.Copy(Min, copy.Min, TierCount);
        Array.Copy(Max, copy.Max, TierCount);
        return copy;
    }
}

/// <summary>
/// Managed counterpart of ItemRules.pas TItemRule. The original has 41 flags.
/// </summary>
public sealed class ItemRule
{
    public const int FlagCount = 41;

    public int ItemIndex { get; internal set; }
    public string ItemName { get; internal set; } = string.Empty;
    public bool[] Flags { get; } = new bool[FlagCount];
    public AuctionItemPricesLime Prices { get; } = new();

    internal ItemRule Clone()
    {
        var copy = new ItemRule { ItemIndex = ItemIndex, ItemName = ItemName };
        Array.Copy(Flags, copy.Flags, FlagCount);
        Array.Copy(Prices.Min, copy.Prices.Min, AuctionItemPricesLime.TierCount);
        Array.Copy(Prices.Max, copy.Prices.Max, AuctionItemPricesLime.TierCount);
        return copy;
    }
}

/// <summary>
/// Integrates the unit with M2Engine's item table, legacy ANSI encoding, zlib and CRC.
/// The compressor must return the same zLibCompressString byte representation as Delphi
/// for byte-for-byte protocol compatibility.
/// </summary>
public interface IItemRulesHost
{
    string EnvironmentDirectory { get; }
    int GetStandardItemIndex(string itemName);
    Encoding TextFileEncoding { get; }
    Encoding AnsiEncoding { get; }
    byte[] CompressLegacyZlib(ReadOnlyMemory<byte> data);
    uint BufferCrc(ReadOnlySpan<byte> data);
    void SendEnabledAuctionItemList();
}

/// <summary>
/// Sorted item-rule table migrated from M2Engine/ItemRules.pas.
/// The original Delphi implementation is not synchronized; callers must serialize
/// access if they use it from multiple threads.
/// </summary>
public sealed class ItemRules
{
    private const string RuleFileName = "ItemRuleList.txt";
    // Grobal2.pas ITEM_NAME_LEN = 60. TRulesActionItem is a packed ShortString
    // followed by ten 32-bit bounds: 1 length + 60 bytes + 40 bytes = 101 bytes.
    private const int PackedItemNameLength = 60;
    private const int PackedRuleRecordSize = 1 + PackedItemNameLength + 40;

    private readonly IItemRulesHost _host;
    private readonly List<ItemRule> _items = new();

    public ItemRules(IItemRulesHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public int Count => _items.Count;
    public ItemRule this[int index] => _items[index];

    /// <summary>Uncompressed record count in bytes, compressed listing and CRC shared with clients.</summary>
    public int EnabledAuctionItemListTextLength { get; private set; }
    public byte[] EnabledAuctionItemListText { get; private set; } = Array.Empty<byte>();
    public uint EnabledAuctionItemListCrc { get; private set; }

    public void Clear() => _items.Clear();

    /// <summary>
    /// Loads ItemRuleList.txt and rebuilds the packed auction-rule payload.
    /// Existing rules are cleared first, as in the Delphi unit.
    /// </summary>
    public void LoadFromFile()
    {
        Clear();
        byte[] uncompressedAuctionRecords = Array.Empty<byte>();
        string fileName = Path.Combine(_host.EnvironmentDirectory, RuleFileName);
        if (File.Exists(fileName))
        {
            Encoding encoding = _host.TextFileEncoding ?? Encoding.UTF8;
            foreach (string originalLine in File.ReadAllLines(fileName, encoding))
            {
                string line = originalLine;
                string itemName = TakeFirstToken(ref line, ' ', '\t');
                string flagsText = TakeFirstToken(ref line, '|');
                string auctionPricesText = line;
                line = TrimDelphi(flagsText);
                int itemIndex = _host.GetStandardItemIndex(itemName);

                if (itemName.Length == 0 || itemIndex < 0 || Search(itemIndex, out _))
                    continue;

                var item = new ItemRule { ItemIndex = itemIndex, ItemName = itemName };
                // Delphi ExtractStrings([' '], ...) splits flags on ASCII spaces only;
                // tabs inside a flag token remain part of that token.
                string[] flags = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                int flagLimit = Math.Min(ItemRule.FlagCount - 1, flags.Length - 1);
                for (int i = 0; i <= flagLimit; i++)
                    item.Flags[i] = flags[i] == "1";

                for (int tier = 0; tier < AuctionItemPricesLime.TierCount; tier++)
                {
                    string minText = TakeFirstToken(ref auctionPricesText, ' ', '\t');
                    item.Prices.Min[tier] = ParseUInt32OrZero(minText);
                    string maxText = TakeFirstToken(ref auctionPricesText, ' ', '\t');
                    item.Prices.Max[tier] = ParseUInt32OrZero(maxText);
                }

                if (item.Flags[27])
                    AppendPackedRecord(ref uncompressedAuctionRecords, item);
                _items.Insert(SearchInsertionIndex(itemIndex), item);
            }
        }

        EnabledAuctionItemListTextLength = uncompressedAuctionRecords.Length;
        EnabledAuctionItemListText = _host.CompressLegacyZlib(uncompressedAuctionRecords);
        EnabledAuctionItemListCrc = _host.BufferCrc(EnabledAuctionItemListText);
    }

    /// <summary>
    /// Saves rules and transmits the auction list only when its compressed CRC changes.
    /// The source deliberately suppresses file-save exceptions.
    /// </summary>
    public void SaveToFile()
    {
        var lines = new List<string>(_items.Count);
        byte[] uncompressedAuctionRecords = Array.Empty<byte>();

        foreach (ItemRule item in _items)
        {
            var line = new StringBuilder(item.ItemName).Append('\t');
            for (int i = 0; i < item.Flags.Length; i++)
                line.Append(item.Flags[i] ? '1' : '0').Append(' ');
            line.Append('|');

            for (int tier = 0; tier < AuctionItemPricesLime.TierCount; tier++)
            {
                line.Append(item.Prices.Min[tier].ToString(CultureInfo.InvariantCulture)).Append(' ');
                line.Append(item.Prices.Max[tier].ToString(CultureInfo.InvariantCulture)).Append(' ');
            }

            if (item.Flags[27])
                AppendPackedRecord(ref uncompressedAuctionRecords, item);
            lines.Add(TrimDelphi(line.ToString()));
        }

        byte[] compressed = _host.CompressLegacyZlib(uncompressedAuctionRecords);
        uint crc = _host.BufferCrc(compressed);
        if (crc != EnabledAuctionItemListCrc)
        {
            EnabledAuctionItemListCrc = crc;
            EnabledAuctionItemListTextLength = uncompressedAuctionRecords.Length;
            EnabledAuctionItemListText = compressed;
            _host.SendEnabledAuctionItemList();
        }

        try
        {
            File.WriteAllLines(Path.Combine(_host.EnvironmentDirectory, RuleFileName),
                lines, _host.TextFileEncoding ?? Encoding.UTF8);
        }
        catch
        {
            // Preserves the original SaveToFile behavior, which swallowed file exceptions.
        }
    }

    public ItemRule? Find(string itemName)
    {
        int itemIndex = _host.GetStandardItemIndex(itemName);
        return itemIndex < 0 || !Search(itemIndex, out int index) ? null : _items[index];
    }

    public ItemRule? Add(string itemName, bool[] flags, AuctionItemPricesLime prices)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(prices);
        if (flags.Length != ItemRule.FlagCount)
            throw new ArgumentException($"Exactly {ItemRule.FlagCount} flags are required.", nameof(flags));

        int itemIndex = _host.GetStandardItemIndex(itemName);
        if (itemIndex < 0 || Search(itemIndex, out _))
            return null;

        var item = new ItemRule { ItemIndex = itemIndex, ItemName = itemName };
        Array.Copy(flags, item.Flags, ItemRule.FlagCount);
        Array.Copy(prices.Min, item.Prices.Min, AuctionItemPricesLime.TierCount);
        Array.Copy(prices.Max, item.Prices.Max, AuctionItemPricesLime.TierCount);
        _items.Insert(SearchInsertionIndex(itemIndex), item);
        return item;
    }

    public bool Delete(string itemName)
    {
        int itemIndex = _host.GetStandardItemIndex(itemName);
        if (itemIndex < 0 || !Search(itemIndex, out int index))
            return false;
        _items.RemoveAt(index);
        return true;
    }

    public bool Get(int itemIndex, int flagIndex)
    {
        return flagIndex is >= 0 and < ItemRule.FlagCount
            && Search(itemIndex, out int index)
            && _items[index].Flags[flagIndex];
    }

    /// <summary>
    /// Mirrors GetEx: when the rule exists, copies prices even if the requested flag is false.
    /// </summary>
    public bool GetEx(int itemIndex, int flagIndex, ref AuctionItemPricesLime prices)
    {
        if (flagIndex is < 0 or >= ItemRule.FlagCount || !Search(itemIndex, out int index))
            return false;

        ItemRule rule = _items[index];
        Array.Copy(rule.Prices.Min, prices.Min, AuctionItemPricesLime.TierCount);
        Array.Copy(rule.Prices.Max, prices.Max, AuctionItemPricesLime.TierCount);
        return rule.Flags[flagIndex];
    }

    private bool Search(int itemIndex, out int index)
    {
        int low = 0;
        int high = _items.Count - 1;
        while (low <= high)
        {
            // The Delphi expression is L + ((H - L) shr 1).
            int middle = low + ((high - low) >> 1);
            int comparison = _items[middle].ItemIndex.CompareTo(itemIndex);
            if (comparison < 0)
                low = middle + 1;
            else
            {
                high = middle - 1;
                if (comparison == 0)
                {
                    index = middle;
                    // The Delphi loop continues leftward on equal items; uniqueness makes this identical.
                    while (index > 0 && _items[index - 1].ItemIndex == itemIndex)
                        index--;
                    return true;
                }
            }
        }
        index = low;
        return false;
    }

    private int SearchInsertionIndex(int itemIndex)
    {
        Search(itemIndex, out int index);
        return index;
    }

    private void AppendPackedRecord(ref byte[] destination, ItemRule item)
    {
        byte[] record = new byte[PackedRuleRecordSize];
        byte[] name = _host.AnsiEncoding.GetBytes(item.ItemName);
        int byteCount = Math.Min(name.Length, PackedItemNameLength);
        record[0] = (byte)byteCount;
        Array.Copy(name, 0, record, 1, byteCount);

        int offset = 1 + PackedItemNameLength;
        for (int tier = 0; tier < AuctionItemPricesLime.TierCount; tier++, offset += sizeof(uint))
            WriteUInt32LittleEndian(record, offset, item.Prices.Min[tier]);
        for (int tier = 0; tier < AuctionItemPricesLime.TierCount; tier++, offset += sizeof(uint))
            WriteUInt32LittleEndian(record, offset, item.Prices.Max[tier]);

        int oldLength = destination.Length;
        Array.Resize(ref destination, checked(oldLength + record.Length));
        Buffer.BlockCopy(record, 0, destination, oldLength, record.Length);
    }

    private static void WriteUInt32LittleEndian(byte[] buffer, int offset, uint value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
        buffer[offset + 2] = (byte)(value >> 16);
        buffer[offset + 3] = (byte)(value >> 24);
    }

    private static string TrimDelphi(string value)
    {
        // SysUtils.Trim removes code units through U+0020. String.Trim also strips
        // Unicode whitespace such as NBSP, which would change a valid item name.
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value[start..end];
    }

    internal static uint ParseUInt32OrZero(string value)
    {
        // Delphi parses a signed Integer with StrToIntDef(Trim(value), 0),
        // then assigns that bit pattern to LongWord. SysUtils.Trim removes only
        // UTF-16 code units through U+0020; unsigned parsing and .NET Trim differ.
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        ReadOnlySpan<char> text = value.AsSpan(start, end - start);
        if (text.IsEmpty) return 0;

        bool negative = false;
        if (text[0] is '+' or '-')
        {
            negative = text[0] == '-';
            text = text[1..];
            if (text.IsEmpty || text[0] is '+' or '-') return 0;
        }

        bool hexadecimal = false;
        if (text[0] == '$')
        {
            hexadecimal = true;
            text = text[1..];
        }
        else if (text.Length >= 2 && text[0] == '0' && text[1] is 'x' or 'X')
        {
            hexadecimal = true;
            text = text[2..];
        }
        else if (text[0] is 'x' or 'X')
        {
            hexadecimal = true;
            text = text[1..];
        }

        if (text.IsEmpty) return 0;
        if (hexadecimal)
        {
            if (!uint.TryParse(text, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint raw))
                return 0;
            int signed = unchecked((int)raw);
            return unchecked((uint)(negative ? -signed : signed));
        }

        if (!uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out uint magnitude))
            return 0;
        int parsed;
        if (negative)
        {
            if (magnitude > 0x80000000u) return 0;
            parsed = unchecked((int)-(long)magnitude);
        }
        else
        {
            if (magnitude > int.MaxValue) return 0;
            parsed = (int)magnitude;
        }
        return unchecked((uint)parsed);
    }

    /// <summary>Consumes and returns the first token, updating the source remainder.</summary>
    private static string TakeFirstToken(ref string value, params char[] delimiters)
    {
        int start = 0;
        while (start < value.Length && Array.IndexOf(delimiters, value[start]) >= 0)
            start++;
        int end = start;
        while (end < value.Length && Array.IndexOf(delimiters, value[end]) < 0)
            end++;
        string token = value.Substring(start, end - start);
        value = end < value.Length ? value[(end + 1)..] : string.Empty;
        return token;
    }
}
 

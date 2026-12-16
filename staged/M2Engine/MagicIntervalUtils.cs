using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Mutable counterpart of the Delphi <c>TMagicInterval</c> record. The original
/// API returned pointers to entries, so callers can update an entry in place.
/// </summary>
public sealed class MagicIntervalEntry
{
    public ushort MagicId;
    public uint Interval;

    public MagicIntervalEntry(ushort magicId, uint interval = 0)
    {
        MagicId = magicId;
        Interval = interval;
    }
}

/// <summary>
/// Sorted magic cooldown collection from <c>MagicIntervalUtils.pas</c>.
/// Methods intentionally do not acquire the critical section themselves: Delphi
/// callers explicitly bracket access with <see cref="Lock"/> and <see cref="Unlock"/>.
/// </summary>
public class MagicIntervalList : IDisposable
{
    private readonly List<MagicIntervalEntry> _items = new(40);
    private bool _disposed;

    /// <summary>
    /// Encoding used for legacy text files without a BOM. Set this to the
    /// application's Windows ANSI code page when it differs from .NET's default.
    /// </summary>
    public static Encoding LegacyTextEncoding { get; set; } = Encoding.Default;

    public bool Duplicates { get; set; }
    public int Count => _items.Count;

    public MagicIntervalEntry? this[int index] =>
        (uint)index < (uint)_items.Count ? _items[index] : null;

    public void Clear()
    {
        _items.Clear();
    }

    public MagicIntervalEntry? Add(ushort magicId)
    {
        int index;
        bool found = Search(magicId, out index);
        if (found && !Duplicates)
            return null;

        var item = new MagicIntervalEntry(magicId);
        _items.Insert(index, item);
        return item;
    }

    public MagicIntervalEntry? Add(ushort magicId, uint interval)
    {
        int index;
        bool found = Search(magicId, out index);
        if (found && !Duplicates)
            return null;

        var item = new MagicIntervalEntry(magicId, interval);
        _items.Insert(index, item);
        return item;
    }

    public MagicIntervalEntry? Find(ushort magicId)
    {
        return Search(magicId, out int index) ? _items[index] : null;
    }

    /// <summary>
    /// Finds the insertion index using Delphi's duplicate-sensitive binary search.
    /// With duplicates disabled, a match returns the first midpoint that matches;
    /// with duplicates enabled, the search continues left to the first match.
    /// </summary>
    public virtual bool Search(ushort magicId, out int index)
    {
        int low = 0;
        int high = _items.Count - 1;
        bool found = false;

        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int comparison = _items[middle].MagicId - magicId;
            if (comparison < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
                if (comparison == 0)
                {
                    found = true;
                    if (!Duplicates)
                        low = middle;
                }
            }
        }

        index = low;
        return found;
    }

    public void Lock()
    {
        ThrowIfDisposed();
        Monitor.Enter(this);
    }

    public void Unlock()
    {
        ThrowIfDisposed();
        Monitor.Exit(this);
    }

    public void SaveToFile(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        var lines = new string[_items.Count];
        for (int i = 0; i < _items.Count; i++)
        {
            MagicIntervalEntry item = _items[i];
            lines[i] = string.Create(CultureInfo.InvariantCulture,
                $"{item.MagicId}={item.Interval}");
        }

        File.WriteAllLines(fileName, lines, LegacyTextEncoding);
    }

    public void LoadFromFile(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        if (!File.Exists(fileName))
            return;

        Clear();
        foreach (string line in File.ReadAllLines(fileName, LegacyTextEncoding))
        {
            int separator = line.IndexOf('=');
            string name = TrimDelphi((separator < 0 ? string.Empty : line[..separator]));
            string value = TrimDelphi((separator < 0 ? string.Empty : line[(separator + 1)..]));

            if (!TryParseDelphiInteger(name, out int parsedId) || parsedId < 0 ||
                !TryParseDelphiInteger(value, out int parsedInterval) || parsedInterval < 0)
                continue;

            // Delphi's non-range-checked Integer-to-Word parameter conversion
            // truncates IDs above 65535. Keep that behavior for old config files.
            ushort magicId = unchecked((ushort)parsedId);
            MagicIntervalEntry? entry = Add(magicId);
            if (entry is not null)
                entry.Interval = (uint)parsedInterval;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        Clear();
        _disposed = true;
    }

    private static bool TryParseDelphiInteger(string text, out int value)
    {
        text = TrimDelphi(text);
        ReadOnlySpan<char> number = text.AsSpan();
        bool negative = false;
        if (!number.IsEmpty && number[0] is '+' or '-')
        {
            negative = number[0] == '-';
            number = number[1..];
        }

        bool isHex = false;
        if (!number.IsEmpty && number[0] == '$')
        {
            number = number[1..];
            isHex = true;
        }
        else if (number.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            number = number[2..];
            isHex = true;
        }
        else if (!number.IsEmpty && number[0] is 'x' or 'X')
        {
            number = number[1..];
            isHex = true;
        }

        if (isHex)
        {
            if (uint.TryParse(number, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint hexValue))
            {
                value = unchecked((int)hexValue);
                if (negative) value = unchecked(-value);
                return true;
            }

            value = 0;
            return false;
        }

        // TrimDelphi already handled the exact permitted edge characters. Disable
        // .NET's broader numeric whitespace handling here so NBSP remains invalid.
        return int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    // SysUtils.Trim in the Delphi source removes only leading/trailing characters
    // whose ordinal value is <= U+0020. .NET string.Trim also removes Unicode
    // whitespace such as NBSP, which changes which legacy config rows are accepted.
    private static string TrimDelphi(string text)
    {
        int start = 0;
        int end = text.Length;
        while (start < end && text[start] <= '\u0020') start++;
        while (end > start && text[end - 1] <= '\u0020') end--;
        return text[start..end];
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}

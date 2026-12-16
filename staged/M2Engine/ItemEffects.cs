using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// One row from M2Engine's EffectList.txt. Word fields intentionally retain Delphi's
/// unsigned 16-bit representation (including wraparound when legacy defaults are -1).
/// </summary>
public sealed class ItemEffect
{
    public ushort Index { get; set; }

    public short FileIndex1 { get; set; }
    public short FileIndex2 { get; set; }
    public short FileIndex3 { get; set; }
    public short FileIndex4 { get; set; }
    public short FileIndex5 { get; set; }

    public ushort StartIndex1 { get; set; }
    public ushort StartIndex2 { get; set; }
    public ushort StartIndex3 { get; set; }
    public ushort StartIndex4 { get; set; }
    public ushort StartIndex5 { get; set; }

    public ushort ImageCount1 { get; set; }
    public ushort ImageCount2 { get; set; }
    public ushort ImageCount3 { get; set; }
    public ushort ImageCount4 { get; set; }
    public ushort ImageCount5 { get; set; }

    public ushort Time1 { get; set; }
    public ushort Time2 { get; set; }
    public ushort Time3 { get; set; }
    public ushort Time4 { get; set; }
    public ushort Time5 { get; set; }

    public short OffSetX1 { get; set; }
    public short OffSetY1 { get; set; }
    public short OffSetX2 { get; set; }
    public short OffSetY2 { get; set; }
    public short OffSetX3 { get; set; }
    public short OffSetY3 { get; set; }
    public short OffSetX5 { get; set; }
    public short OffSetY5 { get; set; }

    public bool NoBlendMode2 { get; set; }
    public bool NoSex2 { get; set; }
    public bool DrawCenter1 { get; set; }
    public bool DrawCenter3 { get; set; }
    public bool DrawCenter5 { get; set; }
    public bool NoBlendMode1 { get; set; }
    public bool NoBlendMode3 { get; set; }
    public bool NoBlendMode5 { get; set; }
    public bool EffectBelowItem1 { get; set; }
    public bool EffectBelowItem5 { get; set; }

    public int AddEffectDrawOrder { get; set; }
    public bool AddEffectNoBlendMode { get; set; }
    public bool AddEffectDrawCenter { get; set; }
    public string EffectDesc { get; set; } = string.Empty;
}

/// <summary>
/// Managed port of the TItemEffects collection and EffectList.txt persistence.
/// A returned ItemEffect is the live mutable object, matching the original pointer API.
/// </summary>
public sealed class ItemEffects : IDisposable
{
    private const int ColumnCount = 42;
    private readonly List<ItemEffect> _items = new();
    private bool _disposed;

    public int Count => _items.Count;
    public int RecordCount { get; private set; }

    public ItemEffect this[int index] => _items[index];

    public bool Find(int index) => Get(index) is not null;

    public ItemEffect? Get(int index) => _items.FirstOrDefault(item => item.Index == index);

    /// <summary>Returns false when an item with the same Index is already present.</summary>
    public bool Add(ItemEffect itemEffect)
    {
        ArgumentNullException.ThrowIfNull(itemEffect);
        if (Find(itemEffect.Index))
            return false;

        _items.Add(itemEffect);
        RecordCount++;
        return true;
    }

    /// <summary>Deletes by object identity, as the Delphi method deletes by pointer identity.</summary>
    public bool Delete(ItemEffect itemEffect)
    {
        ArgumentNullException.ThrowIfNull(itemEffect);
        int position = _items.FindIndex(item => ReferenceEquals(item, itemEffect));
        if (position < 0)
            return false;

        _items.RemoveAt(position);
        RecordCount--;
        return true;
    }

    /// <summary>Deletes by zero-based list position, not by the effect Index field.</summary>
    public bool DeleteIndex(int index)
    {
        if ((uint)index >= (uint)_items.Count)
            return false;

        _items.RemoveAt(index);
        RecordCount--;
        return true;
    }

    /// <summary>
    /// Loads EffectList.txt semantics from the supplied path. The encoding parameter should
    /// be set to the source server's ANSI code page when effect descriptions contain legacy text.
    /// </summary>
    public void LoadFromFile(string fileName, Encoding? encoding = null)
    {
        ThrowIfDisposed();
        _items.Clear();
        RecordCount = 0;
        if (!File.Exists(fileName))
            return;

        foreach (string line in File.ReadAllLines(fileName, encoding ?? LegacyAnsiEncoding()))
        {
            if (line.Length == 0 || line[0] == ';')
                continue;

            string[] columns = SplitLegacyColumns(line, ColumnCount);
            ItemEffect? effect = Parse(columns);
            if (effect is not null)
                Add(effect); // duplicate indexes are ignored by the original loader too
        }
    }

    /// <summary>
    /// Saves the legacy 42-column tab-separated format. The Delphi source silently swallowed
    /// errors raised by the file write, while serialization work remains observable.
    /// </summary>
    public void SaveToFile(string fileName, Encoding? encoding = null)
    {
        ThrowIfDisposed();
        string[] lines = _items.Select(Serialize).ToArray();
        Wave6ItemEffectsSaveFailurePolicy.SaveSilently(() =>
            File.WriteAllLines(fileName, lines, encoding ?? LegacyAnsiEncoding()));
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _items.Clear();
        RecordCount = 0;
        _disposed = true;
    }

    private static string[] SplitLegacyColumns(string line, int count)
    {
        var fields = new string[count + 1];
        int cursor = 0;
        for (int column = 0; column < count; column++)
        {
            // HUtil32.GetValidStr3 drops any run of leading separators before each token.
            while (cursor < line.Length && (line[cursor] == ' ' || line[cursor] == '\t'))
                cursor++;

            int start = cursor;
            while (cursor < line.Length && line[cursor] != ' ' && line[cursor] != '\t')
                cursor++;
            fields[column] = line[start..cursor];
        }

        // The final GetValidStr3 call returns the text after the first delimiter
        // following the last token. Preserve any additional leading delimiters in
        // EffectDesc, as the Delphi call does.
        if (cursor < line.Length)
            cursor++;
        fields[count] = line[cursor..];
        return fields;
    }

    private static ItemEffect? Parse(string[] c)
    {
        int index = Number(c[0], -1);
        if (index <= 0)
            return null;

        // Delphi assigns integers to Word/SmallInt fields by narrowing the low 16 bits.
        static ushort Word(int value) => unchecked((ushort)value);
        static short SmallInt(int value) => unchecked((short)value);
        static bool Flag(string value) => Number(value, 0) != 0;

        return new ItemEffect
        {
            Index = Word(index),
            FileIndex1 = SmallInt(Number(c[1], -1)),
            FileIndex2 = SmallInt(Number(c[2], -1)),
            FileIndex3 = SmallInt(Number(c[3], -1)),
            FileIndex4 = SmallInt(Number(c[23], -1)),
            FileIndex5 = SmallInt(Number(c[33], -1)),
            StartIndex1 = Word(Number(c[4], -1)),
            StartIndex2 = Word(Number(c[5], -1)),
            StartIndex3 = Word(Number(c[6], -1)),
            StartIndex4 = Word(Number(c[25], -1)),
            StartIndex5 = Word(Number(c[34], 0)),
            ImageCount1 = Word(Number(c[7], -1)),
            ImageCount2 = Word(Number(c[8], -1)),
            ImageCount3 = Word(Number(c[9], -1)),
            ImageCount4 = Word(Number(c[26], 0)),
            ImageCount5 = Word(Number(c[35], 1)),
            Time1 = Word(Number(c[10], 1)),
            Time2 = Word(Number(c[11], 1)),
            Time3 = Word(Number(c[12], 1)),
            Time4 = Word(Number(c[27], 1)),
            Time5 = Word(Number(c[36], 1)),
            OffSetX1 = SmallInt(Number(c[13], -1)),
            OffSetY1 = SmallInt(Number(c[14], -1)),
            OffSetX2 = SmallInt(Number(c[15], -1)),
            OffSetY2 = SmallInt(Number(c[16], -1)),
            OffSetX3 = SmallInt(Number(c[17], -1)),
            OffSetY3 = SmallInt(Number(c[18], -1)),
            OffSetX5 = SmallInt(Number(c[37], 0)),
            OffSetY5 = SmallInt(Number(c[38], 0)),
            NoBlendMode2 = Flag(c[19]),
            NoSex2 = Flag(c[20]),
            DrawCenter1 = Flag(c[21]),
            DrawCenter3 = Flag(c[22]),
            AddEffectDrawOrder = Number(c[24], 0),
            AddEffectNoBlendMode = Flag(c[28]),
            AddEffectDrawCenter = Flag(c[29]),
            NoBlendMode1 = Flag(c[30]),
            NoBlendMode3 = Flag(c[31]),
            EffectBelowItem1 = Flag(c[32]),
            DrawCenter5 = Flag(c[39]),
            NoBlendMode5 = Flag(c[40]),
            EffectBelowItem5 = Flag(c[41]),
            EffectDesc = c[42]
        };
    }

    private static string Serialize(ItemEffect e)
    {
        string[] fields =
        {
            N(e.Index), N(e.FileIndex1), N(e.FileIndex2), N(e.FileIndex3),
            N(e.StartIndex1), N(e.StartIndex2), N(e.StartIndex3),
            N(e.ImageCount1), N(e.ImageCount2), N(e.ImageCount3),
            N(e.Time1), N(e.Time2), N(e.Time3),
            N(e.OffSetX1), N(e.OffSetY1), N(e.OffSetX2), N(e.OffSetY2),
            N(e.OffSetX3), N(e.OffSetY3), B(e.NoBlendMode2), B(e.NoSex2),
            B(e.DrawCenter1), B(e.DrawCenter3), N(e.FileIndex4), N(e.AddEffectDrawOrder),
            N(e.StartIndex4), N(e.ImageCount4), N(e.Time4), B(e.AddEffectNoBlendMode),
            B(e.AddEffectDrawCenter), B(e.NoBlendMode1), B(e.NoBlendMode3),
            B(e.EffectBelowItem1), N(e.FileIndex5), N(e.StartIndex5), N(e.ImageCount5),
            N(e.Time5), N(e.OffSetX5), N(e.OffSetY5), B(e.DrawCenter5), B(e.NoBlendMode5),
            B(e.EffectBelowItem5)
        };
        return string.Join('\t', fields) + "\t" + e.EffectDesc;
    }

    private static string N<T>(T value) where T : IFormattable => value.ToString(null, CultureInfo.InvariantCulture);
    private static string B(bool value) => value ? "1" : "0";
    private static int Number(string? value, int fallback)
    {
        // Delphi SysUtils.StrToIntDef -> Val skips leading U+0020 spaces only and
        // rejects trailing characters, except NUL after at least one digit.
        ReadOnlySpan<char> text = (value ?? string.Empty).AsSpan();
        while (!text.IsEmpty && text[0] == ' ')
            text = text[1..];
        int terminator = text.IndexOf('\0');
        if (terminator >= 0)
            text = text[..terminator];
        if (text.IsEmpty)
            return fallback;

        ReadOnlySpan<char> integer = text;
        bool negative = false;
        if (text[0] is '+' or '-')
        {
            negative = text[0] == '-';
            text = text[1..];
            if (text.IsEmpty || text[0] is '+' or '-')
                return fallback;
        }

        if (text[0] == '$')
        {
            text = text[1..];
        }
        else if (text.Length >= 2 && text[0] == '0' && text[1] is 'x' or 'X')
        {
            text = text[2..];
        }
        else if (text[0] is 'x' or 'X')
        {
            text = text[1..];
        }
        else
        {
            return int.TryParse(integer, NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out int result)
                ? result
                : fallback;
        }

        if (text.IsEmpty || !uint.TryParse(text, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out uint magnitude))
            return fallback;

        // Delphi accepts the full 32-bit hexadecimal bit pattern and applies a
        // leading minus with unchecked Integer arithmetic.
        int signedValue = unchecked((int)magnitude);
        return negative ? unchecked(-signedValue) : signedValue;
    }

    private static Encoding LegacyAnsiEncoding()
    {
        // Delphi TStringList.LoadFromFile/SaveToFile used the active Windows ANSI code page.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        // The Windows system ACP is independent of the thread's CurrentCulture.
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 1252;
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}

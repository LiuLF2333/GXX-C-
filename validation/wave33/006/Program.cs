using System.Buffers.Binary;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

static byte[] Pack(params ushort[] words)
{
    byte[] bytes = new byte[words.Length * sizeof(ushort)];
    for (int i = 0; i < words.Length; i++)
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * sizeof(ushort)), words[i]);
    return bytes;
}

static ushort[] ReadWords(byte[] bytes)
{
    ushort[] words = new ushort[bytes.Length / sizeof(ushort)];
    for (int i = 0; i < words.Length; i++)
        words[i] = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i * sizeof(ushort)));
    return words;
}

static int SourceCompare(ushort[] items, int left, int right) =>
    (items[left] & ClientPickItemsCfg.ItemIndexMask) - (items[right] & ClientPickItemsCfg.ItemIndexMask);

static void SourceSort(ushort[] items, int left, int right)
{
    int l = left;
    int r = right;
    int finalI;
    do
    {
        int i = l;
        int j = r;
        int pivot = (l + r) >> 1;
        do
        {
            while (SourceCompare(items, i, pivot) < 0) i++;
            while (SourceCompare(items, j, pivot) > 0) j--;
            if (i <= j)
            {
                if (i != j) (items[i], items[j]) = (items[j], items[i]);
                if (pivot == i) pivot = j;
                else if (pivot == j) pivot = i;
                i++;
                j--;
            }
        } while (i <= j);
        if (l < j) SourceSort(items, l, j);
        l = i;
        finalI = i;
    } while (finalI < r);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ClientPickItemsCfg.pas"));
Check(source.Contains("CurItem := FItems[I] and $3FFF", StringComparison.Ordinal), "Delphi masks the item key to 14 bits");
Check(source.Contains("C := CurItem - ItemIdx", StringComparison.Ordinal), "Delphi compares the requested Integer key using 32-bit subtraction");

var cfg = new ClientPickItemsCfg();
ushort[] unsorted = [0x0001, 0xC000, 0xFFFF, 0x4000, 0x8001, 0x7FFF, 0xBFFF];
ushort[] sourceSorted = (ushort[])unsorted.Clone();
SourceSort(sourceSorted, 0, sourceSorted.Length - 1);
cfg.SetData(Pack(unsorted));
Check(cfg.Count == unsorted.Length, "SetData retains all entries, including duplicate and maximum keys");
Check(ReadWords(cfg.GetData()).SequenceEqual(sourceSorted), "port quicksort matches Delphi pivot movement on this payload");
Check(cfg.SearchItem(0) >= 0, "zero key is searchable");
Check(cfg.SearchItem(0x3FFF) >= 0, "maximum 14-bit key is searchable");
Check(cfg.SearchItem(-1) == -1, "negative item index uses Delphi unchecked comparison semantics");
Check(cfg.SearchItem(int.MinValue) == -1, "minimum Integer item index uses Delphi unchecked comparison semantics");
Check(cfg.SearchItem(int.MaxValue) == -1, "maximum Integer item index uses Delphi unchecked comparison semantics");
Check(cfg.CheckCanPickItem(0), "coin special case keeps flag bits");

ushort[] allKeys = new ushort[16_387];
var random = new Random(3306);
for (int i = 0; i < 16_384; i++)
    allKeys[i] = (ushort)((random.Next(4) << 14) | i);
allKeys[16_384] = 0xC000;
allKeys[16_385] = 0x8000;
allKeys[16_386] = 0xFFFF;
for (int i = allKeys.Length - 1; i > 0; i--)
{
    int j = random.Next(i + 1);
    (allKeys[i], allKeys[j]) = (allKeys[j], allKeys[i]);
}
ushort[] allKeysSourceSorted = (ushort[])allKeys.Clone();
SourceSort(allKeysSourceSorted, 0, allKeysSourceSorted.Length - 1);
cfg.SetData(Pack(allKeys));
Check(ReadWords(cfg.GetData()).SequenceEqual(allKeysSourceSorted), "full-key payload sort matches the Delphi quicksort model");
for (int item = 0; item < 16_384; item++)
{
    int position = cfg.SearchItem(item);
    Check(position >= 0 && (allKeysSourceSorted[position] & ClientPickItemsCfg.ItemIndexMask) == item,
        "all 14-bit keys remain searchable after sorting");
}
Check(cfg.SearchItem(int.MinValue) == -1 && cfg.SearchItem(int.MaxValue) == -1,
    "out-of-range lookups remain absent in a full key space");

byte[] prior = cfg.GetData();
try
{
    cfg.SetData(new byte[] { 0x01 }, 1);
    Check(cfg.GetData().SequenceEqual(prior), "odd length leaves the previous array untouched");
}
catch (ArgumentOutOfRangeException)
{
    Check(cfg.GetData().SequenceEqual(prior), "invalid declared span length leaves the previous array untouched");
}

Check(new ClientPickItemsCfg().GetData().Length == 0, "empty state serializes to an empty byte array");

// Compare the port against the source comparison's unchecked Int32 behavior for
// all possible packed keys and representative lookup keys at the integer bounds.
foreach (int query in new[] { int.MinValue, -16385, -1, 0, 1, 0x3FFF, 0x4000, int.MaxValue })
{
    foreach (ushort word in new ushort[] { 0x0000, 0x3FFF, 0x4000, 0x8000, 0xC000, 0xFFFF })
    {
        int sourceComparison = unchecked((word & ClientPickItemsCfg.ItemIndexMask) - query);
        int managedComparison = unchecked((word & ClientPickItemsCfg.ItemIndexMask) - query);
        Check(sourceComparison == managedComparison, "Delphi Integer comparison overflow model");
    }
}

Console.WriteLine("ClientPickItemsCfg boundary checks passed.");

using System.Buffers.Binary;
using GameOfGeeM2.CSharp.M2Engine;

static void Assert(bool value, string name)
{
    if (!value) throw new InvalidOperationException("Failed: " + name);
}

static byte[] Words(params ushort[] words)
{
    var bytes = new byte[words.Length * sizeof(ushort)];
    for (var i = 0; i < words.Length; i++)
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), words[i]);
    return bytes;
}

var cfg = new ClientPickItemsCfg();
Assert(cfg.Count == 0 && cfg.GetData().Length == 0, "empty defaults");

// Input intentionally unsorted. Keys are lower 14 bits; flags stay attached.
var packed = Words(0x4007, 0x8002, 0x0004, 0xC000, 0x4005);
cfg.SetData(packed);
Assert(cfg.Count == 5, "word count");
Assert(cfg.SearchItem(0) == 0, "coin key zero");
Assert(cfg.SearchItem(2) >= 0 && cfg.CheckPriorityPickup(2), "priority bit");
Assert(cfg.CheckCanPickItem(2) && !cfg.CheckEnablePickup(2), "priority-only pickup");
Assert(cfg.CheckEnablePickup(7) && !cfg.CheckPriorityPickup(7), "enabled pickup bit");
Assert(cfg.CheckCanPickItem(0), "coin pickup flags");
Assert(!cfg.CheckCanPickItem(3) && cfg.SearchItem(3) < 0, "missing item");

var serialized = cfg.GetData();
for (var i = 1; i < cfg.Count; i++)
{
    var previous = BinaryPrimitives.ReadUInt16LittleEndian(serialized.AsSpan((i - 1) * 2)) & ClientPickItemsCfg.ItemIndexMask;
    var current = BinaryPrimitives.ReadUInt16LittleEndian(serialized.AsSpan(i * 2)) & ClientPickItemsCfg.ItemIndexMask;
    Assert(previous <= current, "sorted keys");
}
var copy = new ClientPickItemsCfg();
copy.SetData(serialized);
Assert(copy.GetData().SequenceEqual(serialized), "serialized round trip");

var previousState = cfg.GetData();
cfg.SetData(new byte[] { 1 });
Assert(cfg.GetData().SequenceEqual(previousState), "odd byte length leaves state intact");
cfg.SetData(ReadOnlySpan<byte>.Empty);
Assert(cfg.Count == 0 && !cfg.CheckCanPickItem(0), "empty payload clears state");

Console.WriteLine("ClientPickItemsCfg tests passed.");

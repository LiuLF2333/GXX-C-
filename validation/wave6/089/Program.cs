using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.M2Engine;

const int HeaderSize = 28;
const int RecordSize = 290;
const int ActionStart = 66;
const int ActionSize = 28;
var env = new TestEnvironment(Path.Combine(Path.GetTempPath(), "npc_export_validator_missing"));

// Exhaust all enable/disable arrangements of the eight Delphi direction records.
// The source performs two ordered passes: enabled entries first, then disabled entries.
for (int mask = 0; mask < 1 << CustomNpcConfig.DirectionCount; mask++)
{
    var config = new CustomNpcConfig((ushort)(0x1200 + mask), env);
    for (int direction = 0; direction < CustomNpcConfig.DirectionCount; direction++)
    {
        bool enabled = (mask & (1 << direction)) != 0;
        config.Directions[direction].Enabled = enabled;
        config.Directions[direction].StandFile = (ushort)(100 + direction);
        config.Directions[direction].ActionFile = (ushort)(200 + direction);
    }

    byte[] file = CustomNpcConfig.BuildClientConfigFile(new[] { config });
    Check(file.Length == HeaderSize + RecordSize, $"mask {mask}: fixed header/record size");
    byte[] record = file.AsSpan(HeaderSize, RecordSize).ToArray();
    int enabledCount = BitOperations.PopCount((uint)mask);
    Check(BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(2)) == enabledCount,
        $"mask {mask}: wDirCount counts enabled entries");

    int[] expected = Enumerable.Range(0, 8).Where(i => (mask & (1 << i)) != 0)
        .Concat(Enumerable.Range(0, 8).Where(i => (mask & (1 << i)) == 0)).ToArray();
    for (int slot = 0; slot < 8; slot++)
    {
        int offset = ActionStart + slot * ActionSize;
        int sourceDirection = expected[slot];
        // Delphi's 32-bit LongBool stores True as all bits set (-1), False as zero.
        int expectedEnabled = (mask & (1 << sourceDirection)) != 0 ? -1 : 0;
        Check(BinaryPrimitives.ReadInt32LittleEndian(record.AsSpan(offset)) == expectedEnabled,
            $"mask {mask}, slot {slot}: enabled flag follows stable partition");
        Check(BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(offset + 4)) == 100 + sourceDirection,
            $"mask {mask}, slot {slot}: stand payload retains source direction order");
        Check(BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(offset + 16)) == 200 + sourceDirection,
            $"mask {mask}, slot {slot}: action payload stays paired with direction");
    }

    uint recordedCrc = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(24));
    Check(recordedCrc == CheckUnit.BufferCrc(file.AsSpan(HeaderSize), RecordSize),
        $"mask {mask}: CRC covers reordered record bytes only");
}

var allEnabled = new CustomNpcConfig(1, env);
var before = allEnabled.Directions.Select(a => a.StandFile).ToArray();
allEnabled.Directions[0].Enabled = false;
allEnabled.Directions[1].Enabled = true;
allEnabled.Directions[0].StandFile = 0xCAFE;
byte[] snapshot = CustomNpcConfig.BuildClientConfigRecords(new[] { allEnabled });
allEnabled.Directions[0].StandFile = 0xDEAD;
Check(BinaryPrimitives.ReadUInt16LittleEndian(snapshot.AsSpan(ActionStart + 7 * ActionSize + 4)) == 0xCAFE,
    "export serializes the captured payload and does not expose a live direction-array view");
Check(before.Length == 8, "source config still exposes exactly eight direction slots");

Console.WriteLine("CustomNpc enabled-first direction export checks passed (256 arrangements).");

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException("Failed: " + detail);
}

sealed class TestEnvironment(string directory) : ICustomNpcConfigEnvironment
{
    public string SmartNpcDirectory { get; } = directory;
    public Encoding LegacyEncoding { get; } = Encoding.Latin1;
}

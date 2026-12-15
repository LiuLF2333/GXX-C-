using System.Buffers.Binary;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static ConfigClientArrayButtonGroup[] Groups() => Enumerable.Range(0, 7).Select(i => new ConfigClientArrayButtonGroup
{
    HorizontalAlignment = (byte)(i % 3),
    VerticalAlignment = (byte)((i + 1) % 3),
    OffsetX = -100 - i,
    OffsetY = 200 + i,
    NextOffsetX = int.MinValue + i,
    NextOffsetY = int.MaxValue - i
}).ToArray();

var groups = Groups();
var host = new Host();
ConfigClientProgramUseSave.SaveArrayButtonLayout(host, groups);

var expectedKeys = Enumerable.Range(0, 7)
    .SelectMany(i => new[] { "HorzAlign", "OffsetX", "VertAlign", "OffsetY", "NextOffsetX", "NextOffsetY" }
        .Select(key => "INI:ArrButton:" + key + i))
    .Concat(["CRC", "BUTTON:False"])
    .ToArray();
Check(host.Events.SequenceEqual(expectedKeys), "six source-order writes per index, CRC replacement, then button disable");
Check(host.Writes.Count == 42 && host.Writes.All(write => write.Section == "ArrButton"), "only ArrButton section is persisted");
Check(host.Writes[0].Value == 0 && host.Writes[1].Value == -100 && host.Writes[2].Value == 1, "horizontal/offset/vertical mapping");
Check(host.Writes[40].Value == int.MinValue + 6 && host.Writes[41].Value == int.MaxValue - 6, "integer boundary values preserved");
Check(!host.Enabled && host.CrcSetCount == 1, "only the button and CRC are updated after writes");
Check(host.DirtyFlag && host.ServerConfigPending, "unrelated flags remain untouched; source does not call uModValue or SendServerConfig");

byte[] packed = ConfigClientProgramUseSave.SerializeArrayButtonConfig(groups);
Check(packed.Length == 126, "packed 7 x 18-byte Delphi array length");
for (int i = 0; i < 7; i++)
{
    int start = i * 18;
    Check(packed[start] == groups[i].HorizontalAlignment && packed[start + 1] == groups[i].VerticalAlignment, "one-byte enum offsets");
    Check(BinaryPrimitives.ReadInt32LittleEndian(packed.AsSpan(start + 2, 4)) == groups[i].OffsetX, "OffsetX at +2");
    Check(BinaryPrimitives.ReadInt32LittleEndian(packed.AsSpan(start + 6, 4)) == groups[i].OffsetY, "OffsetY at +6");
    Check(BinaryPrimitives.ReadInt32LittleEndian(packed.AsSpan(start + 10, 4)) == groups[i].NextOffsetX, "NextOffsetX at +10");
    Check(BinaryPrimitives.ReadInt32LittleEndian(packed.AsSpan(start + 14, 4)) == groups[i].NextOffsetY, "NextOffsetY at +14");
}
Check(host.Crc == CheckUnit.BufferCrc(packed, packed.Length), "CRC matches existing Delphi BufferCrc implementation");

// Mutable live rows retain the source's read-at-write timing, and CRC is generated at the end.
var liveGroups = Groups();
liveGroups[6].HorizontalAlignment = 255;
liveGroups[6].VerticalAlignment = 254;
var live = new Host
{
    OnWrite = (_, key, _) =>
    {
        if (key == "HorzAlign0") liveGroups[0].OffsetX = 404;
        if (key == "NextOffsetY6") liveGroups[6].NextOffsetY = 505;
    }
};
ConfigClientProgramUseSave.SaveArrayButtonLayout(live, liveGroups);
Check(live.Writes[1].Value == 404, "later field reads see mutations of the live group");
Check(live.Writes[36].Value == 255 && live.Writes[38].Value == 254, "unchecked enum ordinals are preserved without validation or coercion");
byte[] livePacked = ConfigClientProgramUseSave.SerializeArrayButtonConfig(liveGroups);
Check(live.Crc == CheckUnit.BufferCrc(livePacked, livePacked.Length), "CRC sees post-write live bytes");

// A write failure keeps earlier writes and skips the success-only CRC/button changes.
var failing = new Host { ThrowOnKey = "OffsetY2" };
bool failed = false;
try { ConfigClientProgramUseSave.SaveArrayButtonLayout(failing, Groups()); }
catch (IOException) { failed = true; }
Check(failed && failing.Writes.Count == 15, "write exception propagates after exactly the successful prefix");
Check(failing.CrcSetCount == 0 && failing.Enabled, "write failure skips CRC replacement and button reset");

// CRC assignment failure must also leave the save button enabled, as in the source sequence.
var crcFailure = new Host { ThrowWhenSettingCrc = true };
failed = false;
try { ConfigClientProgramUseSave.SaveArrayButtonLayout(crcFailure, Groups()); }
catch (InvalidOperationException) { failed = true; }
Check(failed && crcFailure.Writes.Count == 42 && crcFailure.Enabled, "CRC assignment failure skips final button reset");

var wrongLength = new Host();
failed = false;
try { ConfigClientProgramUseSave.SaveArrayButtonLayout(wrongLength, Groups()[..6]); }
catch (ArgumentException) { failed = true; }
Check(failed && wrongLength.Events.Count == 0, "fixed Delphi array boundary enforced before effects");

Console.WriteLine("ConfigClient array-button save mapping checks passed.");

sealed record Write(string Section, string Key, int Value);

sealed class Host : IConfigClientArrayButtonSaveHost
{
    public List<string> Events { get; } = new();
    public List<Write> Writes { get; } = new();
    public uint Crc { get; private set; }
    public int CrcSetCount { get; private set; }
    public bool Enabled { get; private set; } = true;
    public bool DirtyFlag { get; } = true;
    public bool ServerConfigPending { get; } = true;
    public string? ThrowOnKey { get; init; }
    public bool ThrowWhenSettingCrc { get; init; }
    public Action<string, string, int>? OnWrite { get; init; }
    public uint ArrayButtonConfigCrc
    {
        set
        {
            if (ThrowWhenSettingCrc) throw new InvalidOperationException("CRC store failed");
            Crc = value; CrcSetCount++; Events.Add("CRC");
        }
    }
    public bool ArrayButtonSettingEnabled { set { Enabled = value; Events.Add("BUTTON:" + value); } }
    public void WriteInteger(string section, string key, int value)
    {
        if (key == ThrowOnKey) throw new IOException("INI write failed");
        Writes.Add(new Write(section, key, value)); Events.Add($"INI:{section}:{key}");
        OnWrite?.Invoke(section, key, value);
    }
}

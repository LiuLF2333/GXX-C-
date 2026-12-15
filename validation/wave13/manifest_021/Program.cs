using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.Client;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.Common;
using static GameOfGeeM2.CSharp.ClientHge.UpdateEngineProtocol;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

// uDropItemEffectList.pas and Grobal2.TDropItemEffect are byte-packed records.
DropItemEffectLayout.Validate();
Check(Marshal.SizeOf<DropItemEffect>() == 16, "drop effect packed size");
using (var effects = new DropItemEffectList())
{
    var held = effects.Add(new DropItemEffect { ItemEffectIndex = 12, FileIndex = -1 });
    effects.Add(new DropItemEffect { ItemEffectIndex = 2 });
    effects.Add(new DropItemEffect { ItemEffectIndex = ushort.MaxValue });
    Check(effects.Count == 3 && effects.IndexOf(12) == 0, "unsorted lookup");
    var replaced = effects.Add(new DropItemEffect { ItemEffectIndex = 12, FileIndex = 5 });
    Check(ReferenceEquals(held, replaced) && held.Value.FileIndex == 5 && effects.Count == 3,
        "duplicate update preserves separately allocated Pascal record reference");
    effects.Sort();
    Check(Enumerable.Range(0, effects.Count - 1).All(i =>
        effects[i]!.Value.ItemEffectIndex <= effects[i + 1]!.Value.ItemEffectIndex), "quicksort order");
    Check(effects.Get(ushort.MaxValue) is not null && effects[-1] is null && effects[effects.Count] is null,
        "lookup and property boundaries");
    effects.Clear();
    Check(effects.Count == 0 && effects.IndexOf(12) == -1, "clear releases entries and resets lookup");
}

// The active uExceptionStruct declarations represent Win32 pointers, not the commented
// FLOATING_SAVE_AREA/THREAD_CONTEXT/TExceptionRecord sketches.
ExceptionLayoutValidation.ValidateWin32Layout();
Check((byte)ExceptionDisposition.ContinueExecution == 0 &&
      (byte)ExceptionDisposition.ContinueSearch == 1 &&
      (byte)ExceptionDisposition.NestedException == 2 &&
      (byte)ExceptionDisposition.CollidedUnwind == 3, "SEH enum ABI");
Check(ExceptionStatus.ExecuteHandler == 1 && ExceptionStatus.ContinueSearch == 0 &&
      ExceptionStatus.ContinueExecution == -1 && ExceptionStatus.EhNestedCall == 0x10,
      "SEH status constants");

// Delphi TStrings.Text writes CRLF-delimited text; cancellation must leave the caller's list intact.
var lines = new List<string> { "one", "中文", "" };
Check(NGItemEditText.GetText(lines) == "one\r\n中文\r\n\r\n", "TStrings.Text serialization");
Check(NGItemEditText.SetText("a\r\nb\n\nc\r").SequenceEqual(new[] { "a", "b", "", "c" }),
    "TStrings.SetTextStr newline normalization");
Check(NGItemEditText.SetText("a\0ignored\r\nb").SequenceEqual(new[] { "a" }), "PChar null termination");
var accepted = new FakeDialog(true, "alpha\nbeta\n");
Check(NGItemEditText.ShowFrmNGItemEdit(lines, accepted) &&
      accepted.Initial == "one\r\n中文\r\n\r\n" && lines.SequenceEqual(new[] { "alpha", "beta" }),
      "accepted modal edit writes back normalized lines");
var unchanged = new List<string> { "keep", "as-is" };
Check(!NGItemEditText.ShowFrmNGItemEdit(unchanged, new FakeDialog(false, "discard")) &&
      unchanged.SequenceEqual(new[] { "keep", "as-is" }), "cancel leaves caller list unchanged");
using (var form = new FrmNGItemEdit("seed"))
{
    Check(form.FormBorderStyle == FormBorderStyle.FixedDialog && form.ClientSize == new System.Drawing.Size(449, 308),
        "DFM fixed-dialog dimensions");
    Check(form.Controls.OfType<TextBox>().Single() is { Name: "mmoItems", Multiline: true,
        ScrollBars: ScrollBars.Vertical } &&
        form.Controls.OfType<Button>().Single() is { Name: "btnOK", DialogResult: DialogResult.OK },
        "DFM memo and OK button");
}

// UpdateEngine.cs is a deliberately partial protocol/payload slice. These assertions
// lock down its implemented behavior; full worker/reconnect/archive behavior is not implied.
var client = new ClientHeader(UpdateSocketFlag, 0x12345678, CmUpdateBuffer,
    UpdateDataType.ImageWzl, 0xA5, -2, 3);
byte[] clientBytes = client.ToBytes();
Check(clientBytes.Length == 20 &&
      Convert.ToHexString(clientBytes) == "11EEDDBB78563412EA0304A5FEFFFFFF03000000" &&
      ClientHeader.FromBytes(clientBytes) == client, "packed client header wire vector");
ComputeCheckCodeHashes(0x12345678, 0x90ABCDEF, out uint hash1, out uint hash2);
Check(hash1 == 1401539522 && hash2 == 104587513, "WM_CHECK_CODE hashes");
byte[] payload = "manifest 021 payload"u8.ToArray();
var serverHeader = new ServerHeader(UpdateSocketFlag, 7, WmData, 0, CheckUnit.Crc32(payload), payload.Length);
byte[] frameBytes = serverHeader.ToBytes().Concat(payload).ToArray();
var accumulator = new UpdateFrameAccumulator();
accumulator.Append(frameBytes.AsSpan(0, 9));
Check(accumulator.TryRead(out _) == FrameReadStatus.NeedMoreData, "partial server frame retained");
accumulator.Append(frameBytes.AsSpan(9));
Check(accumulator.TryRead(out var frame) == FrameReadStatus.Frame && frame.Payload.SequenceEqual(payload),
    "frame completion and CRC accepted");
byte[] source = "compressed content"u8.ToArray();
using var compressed = new MemoryStream();
using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) zlib.Write(source);
var compressedFrame = new ServerFrame(new ServerHeader(UpdateSocketFlag, 1, WmCompData, 0, 0,
        checked((int)compressed.Length)),
    compressed.ToArray());
Check(UpdatePayloadExtractor.DecodePayload(compressedFrame).SequenceEqual(source), "zlib payload extraction");
try
{
    UpdatePayloadExtractor.ExtractFile(new ServerFrame(new ServerHeader(UpdateSocketFlag, 1, WmData, 0, 0,
            source.Length), source), UpdateDataType.ImagePak, "legacy.pak", 0, new NullSink());
    throw new InvalidOperationException("FAILED: unported Pak integration must stay explicit");
}
catch (NotSupportedException) { }

// uWeatherEffectDef.pas defines 22 active defaults and a 69-byte packed ShortString record.
Check(Marshal.SizeOf<TWeateherEffect>() == 69, "weather record size");
Check(Marshal.OffsetOf<TWeateherEffect>(nameof(TWeateherEffect.sMusic)).ToInt32() == 6 &&
      Marshal.OffsetOf<TWeateherEffect>(nameof(TWeateherEffect.dwStartOffset)).ToInt32() == 57,
      "weather field offsets");
var weather = WeatherEffectDefinitions.CreateDefaults();
Check(weather.Length == 22 && weather.All(x => !x.boIsUsed && !x.boIsDark && x.dwIndex == 0 && x.dwTick == 0),
    "weather default table state");
uint[] starts = [0, 30, 60, 90, 120, 150, 180, 210, 240, 270, 300, 360, 390, 420, 450, 480, 510, 540, 570];
uint[] ends = [29, 59, 89, 119, 149, 179, 209, 239, 269, 299, 359, 389, 419, 449, 479, 509, 539, 569, 599];
Check(weather[0].dwStartOffset == 0 && weather[0].dwEndOffset == 9 &&
      weather[1].dwStartOffset == 0 && weather[1].dwEndOffset == 9 &&
      weather[2].dwStartOffset == 110 && weather[2].dwEndOffset == 149,
      "sand, petal and snow effect ranges");
for (int i = 0; i < starts.Length; i++)
    Check(weather[i + WeatherEffectDefinitions.FirstNumberedEffectIndex].dwStartOffset == starts[i] &&
          weather[i + WeatherEffectDefinitions.FirstNumberedEffectIndex].dwEndOffset == ends[i],
        $"numbered weather range {i + 1}");
weather[0].SetMusic(new string('x', 80), Encoding.ASCII);
Check(weather[0].sMusic.Length == 51 && weather[0].sMusic[0] == 50 &&
      weather[0].GetMusic(Encoding.ASCII).Length == 50, "ShortString[50] storage and truncation");

Console.WriteLine("Manifest 021 Release checks passed.");

sealed class FakeDialog(bool accepted, string text) : INGItemEditDialogHost
{
    public string? Initial { get; private set; }
    public (bool Accepted, string EditedText) Edit(string initialText)
    {
        Initial = initialText;
        return (accepted, text);
    }
}

sealed class NullSink : IUpdatePayloadSink
{
    public void SaveOther(string fileName, Stream data) { }
    public void SaveWav(string fileName, int index, Stream data) { }
    public void SaveMap(string fileName, int mapPosition, Stream data) { }
}

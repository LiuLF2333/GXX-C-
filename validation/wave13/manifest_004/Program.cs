using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHGE;
using GameOfGeeM2.CSharp.ClientHGE.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

// Manifest-level checks ensure this validator continues to cover the exact task batch,
// and that production inclusion is explicit for the candidates intended for integration.
string root = FindRepoRoot(AppContext.BaseDirectory);
string manifestPath = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "validation", "wave11", "audit-assignments.json");
using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
JsonElement task = manifest.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(entry => entry.GetProperty("id").GetString() == "004");
var expectedSources = new Dictionary<string, string[]>(StringComparer.Ordinal)
{
    ["Client-HGE\\DrawScrn.pas"] = ["CSharpPort\\staged\\Client-HGE\\DrawScrn.cs"],
    ["Client-HGE\\DropItemsMgr.pas"] = ["CSharpPort\\staged\\Client-HGE\\DropItemsMgr.cs"],
    ["Client-HGE\\DxComponent\\AsphyreTimer.pas"] = ["CSharpPort\\staged\\Client-HGE\\DxComponent\\AsphyreTimer.cs"],
    ["Client-HGE\\DxComponent\\DIB.pas"] = ["CSharpPort\\staged\\Client-HGE\\DxComponent\\DIB.cs"],
    ["Client-HGE\\DxComponent\\DxCanvas.pas"] = ["CSharpPort\\staged\\Client-HGE\\DxComponent\\DxCanvas.cs"]
};
var assignments = task.GetProperty("files").EnumerateArray().ToArray();
Check(assignments.Length == expectedSources.Count, "manifest_004 has exactly five source assignments");
foreach (JsonElement assignment in assignments)
{
    string source = assignment.GetProperty("source").GetString()!;
    Check(expectedSources.TryGetValue(source, out string[]? candidates), $"known manifest source {source}");
    string[] actual = assignment.GetProperty("stagedCandidates").EnumerateArray()
        .Select(candidate => candidate.GetString()!).ToArray();
    Check(actual.SequenceEqual(candidates!), $"manifest candidate mapping for {source}");
    foreach (string candidate in actual)
        Check(File.Exists(Path.Combine(root, "GameOfGeeM2", candidate.Replace('\\', Path.DirectorySeparatorChar))),
            $"staged candidate exists: {candidate}");
}

string clientProject = File.ReadAllText(Path.Combine(root, "GameOfGeeM2", "CSharpPort", "ClientActor.Core.Port.csproj"));
string controlsProject = File.ReadAllText(Path.Combine(root, "GameOfGeeM2", "CSharpPort", "ClientControls.Port.csproj"));
Check(clientProject.Contains("staged\\Client-HGE\\DropItemsMgr.cs", StringComparison.Ordinal), "DropItemsMgr is production-included");
Check(controlsProject.Contains("staged\\Client-HGE\\DxComponent\\AsphyreTimer.cs", StringComparison.Ordinal), "AsphyreTimer is production-included");
Check(controlsProject.Contains("staged\\Client-HGE\\DxComponent\\DIB.cs", StringComparison.Ordinal), "DIB is production-included");
Check(controlsProject.Contains("staged\\Client-HGE\\DxComponent\\DxCanvas.cs", StringComparison.Ordinal) &&
      controlsProject.Contains("staged\\Client-HGE\\DxComponent\\DxCanvas.DefaultPalette.cs", StringComparison.Ordinal),
    "DxCanvas and its default-palette helper are production-included");
Check(!clientProject.Contains("staged\\Client-HGE\\DrawScrn.cs", StringComparison.Ordinal) &&
      !controlsProject.Contains("staged\\Client-HGE\\DrawScrn.cs", StringComparison.Ordinal),
    "DrawScrn remains a separately validated hint/input slice, not a production screen port");

string asphyreSource = File.ReadAllText(Path.Combine(root, "GameOfGeeM2", "Client-HGE", "DxComponent", "AsphyreTimer.pas"));
Check(asphyreSource.Contains("Mozilla Public License", StringComparison.Ordinal) &&
      asphyreSource.Contains("Version 1.1", StringComparison.Ordinal), "AsphyreTimer Pascal source identifies its MPL 1.1 terms");

VerifyDrawScreenSlice();
VerifyDropItemsShortString();
VerifyAsphyreTimer();
VerifyCompressedDibPixels();
VerifyDefaultPalette(root);
VerifyAlphaOnly32BitPixel();
Console.WriteLine("manifest_004 Release mapping, integration and behavior checks passed.");

static void VerifyDrawScreenSlice()
{
    var window = new DrawScreenHintWindow();
    window.Show(98, 48,
        [new("icon", 30, 12, IsItemIconText: true, Alignment: DrawScreenTextAlignment.Right),
         new("text", 12, 15, Alignment: DrawScreenTextAlignment.Center)],
        screenWidth: 100, screenHeight: 60, new DrawScreenInsets(4, 3, 5, 2), drawUp: true, drawLeft: true);
    Check(window.Width == 33 && window.Height == 27 && window.X == 65 && window.Y == 21,
        "DrawScrn hint placement preserves Delphi border and clamp arithmetic");
    Check(window.GetPlacements()[0].LineRect.Left == 57, "DrawScrn icon row preserves right alignment");

    var router = new DrawScreenInputRouter();
    var scene = new TestScene();
    router.CurrentScene = scene;
    router.KeyPress('x');
    router.MouseMove(1, 2, 3);
    Check(scene.Events.SequenceEqual(["press:x", "move:1:2:3"]), "DrawScrn input routes to the current scene");
}

static void VerifyDropItemsShortString()
{
    using var manager = new TDropItemsMgr(new TestDropRuntime());
    string name = new('中', 50); // 100 bytes in the target CP936 code page.
    DropItem item = manager.AddDropItem(1, 2, 3, name, 0, out bool isNew);
    Check(isNew && Encoding.GetEncoding(936).GetByteCount(item.DBName) == 60 && item.DBName.Length == 30,
        "new DropItem DBName is truncated to Delphi string[60] encoded bytes");
}

static void VerifyAsphyreTimer()
{
    var host = new TestTimerHost { Tick = 100 };
    var timer = new TAsphyreTimer(host) { Enabled = true };
    int calls = 0;
    timer.OnTimer += _ => calls++;
    host.Tick += 16;
    timer.OnIdle();
    Check(calls == 1 && timer.Latency > 0 && host.BeginPeriodCalls == 1,
        "AsphyreTimer idle callback and constructor timer period follow Delphi behavior");
    timer.Start();
    Check(host.IdleCallback is null, "AsphyreTimer Start detaches idle callback");
    timer.Stop();
    Check(host.IdleCallback is not null, "AsphyreTimer Stop restores idle callback");
}

static void VerifyCompressedDibPixels()
{
    byte[] bmp = MakeRle8Bmp();
    var image = DibCodec.LoadFromStream(new MemoryStream(bmp));
    Check(image.IsCompressed, "DIB preserves RLE payload until a pixel is requested");
    Check(image.GetPixel(0, 0) == 3 && image.GetPixel(3, 0) == 3,
        "DIB lazily decodes an RLE8 run before pixel access");
    Check(!image.IsCompressed && image.Compression == DibCodec.BiRgb,
        "DIB pixel access leaves the decoded buffer editable, as TDIB.Decompress does");
}

static void VerifyDefaultPalette(string root)
{
    string sourcePath = Path.Combine(root, "GameOfGeeM2", "Client-HGE", "ReadResources", "GameImages.pas");
    string source = File.ReadAllText(sourcePath);
    string literal = System.Text.RegularExpressions.Regex.Match(source,
        @"ColorArray:array\[0\.\.1023\] of byte = \((.*?)\);", System.Text.RegularExpressions.RegexOptions.Singleline).Groups[1].Value;
    byte[] sourceBytes = System.Text.RegularExpressions.Regex.Matches(literal, @"\$([0-9A-Fa-f]{2})")
        .Select(match => Convert.ToByte(match.Groups[1].Value, 16)).ToArray();
    Check(sourceBytes.Length == 1024, "Delphi default ColorArray has exactly 1024 bytes");

    byte[] targetBytes = DxCanvas.DefaultColorTable
        .SelectMany(color => new[] { color.Blue, color.Green, color.Red, color.Reserved }).ToArray();
    Check(targetBytes.SequenceEqual(sourceBytes), "DxCanvas default color table is byte-for-byte equal to Delphi ColorArray");
    Check(DxCanvas.ColorTable8To32[1] == 0xFF800000u, "default indexed lookup table is initialized from the game palette");

    byte[] output = new byte[4];
    DxCanvas.ConvertLine32_8([1], output, 1);
    Check(output.SequenceEqual(new byte[] { 0, 0, 128, 255 }), "default 8-bit conversion emits the palette RGB value and opaque alpha");

    // GameImages.BuildColorLevels uses FormatInfo[6] (A1R5G5B5) for the
    // normal indexed 16-bit table; gray/bright tables use explicit RGB565.
    Check(DxCanvas.ColorTable8To16[1] == 0xBC00,
        "normal indexed 8-bit table preserves Delphi A1R5G5B5 packing");
    Check((DxCanvas.ColorTableGray16[0xFFFF] & 0x8000) != 0,
        "16-bit gray table preserves Delphi A1R5G5B5 alpha bit");
}

static void VerifyAlphaOnly32BitPixel()
{
    byte[] source = [0, 0, 0, 1]; // Delphi Cardinal is nonzero although its RGB channels are black.
    byte[] destinationWithoutAlpha = [11, 22, 33, 44];
    DxCanvas.ConvertLine32(source, destinationWithoutAlpha, 1, 32, Array.Empty<RgbQuad>());
    Check(destinationWithoutAlpha.SequenceEqual(new byte[] { 0, 0, 0, 255 }),
        "normal 32-bit conversion writes opaque black when only the source alpha byte is nonzero");

    byte[] destinationWithAlpha = [11, 22, 33, 44];
    DxCanvas.ConvertLine32(source, destinationWithAlpha, 1, 32, Array.Empty<RgbQuad>(), [73]);
    Check(destinationWithAlpha.SequenceEqual(new byte[] { 0, 0, 0, 73 }),
        "normal 32-bit conversion writes RGB before applying the separate alpha plane");
}

static byte[] MakeRle8Bmp()
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
    const int paletteCount = 4;
    byte[] encoded = [4, 3, 0, 1];
    writer.Write(DibCodec.BmSignature);
    writer.Write((uint)(14 + 40 + paletteCount * 4 + encoded.Length));
    writer.Write((ushort)0); writer.Write((ushort)0); writer.Write((uint)(14 + 40 + paletteCount * 4));
    writer.Write((uint)40); writer.Write(4); writer.Write(1); writer.Write((ushort)1); writer.Write((ushort)8);
    writer.Write(DibCodec.BiRle8); writer.Write((uint)encoded.Length); writer.Write(0); writer.Write(0);
    writer.Write((uint)paletteCount); writer.Write(0);
    for (int index = 0; index < paletteCount; index++)
    {
        writer.Write((byte)index); writer.Write((byte)index); writer.Write((byte)index); writer.Write((byte)0);
    }
    writer.Write(encoded);
    writer.Flush();
    return stream.ToArray();
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string FindRepoRoot(string start)
{
    for (DirectoryInfo? directory = new(start); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "GameOfGeeM2", "Client-HGE", "DrawScrn.pas")))
            return directory.FullName;
    throw new DirectoryNotFoundException("Could not locate the GameOfGeeM2 workspace.");
}

sealed class TestScene : IDrawScreenSceneInput
{
    public List<string> Events { get; } = [];
    public void KeyPress(char key) => Events.Add($"press:{key}");
    public void KeyDown(ushort key, uint shiftState) => Events.Add($"down:{key}:{shiftState}");
    public void MouseMove(uint shiftState, int x, int y) => Events.Add($"move:{shiftState}:{x}:{y}");
    public void MouseDown(int button, uint shiftState, int x, int y) => Events.Add($"mouse:{button}:{shiftState}:{x}:{y}");
}

sealed class TestDropRuntime : IDropItemsRuntime
{
    public uint TickCount => 0;
    public bool PluginEnabled => false;
    public DropItemEffectList.Entry? GetEffect(int effectIndex) => null;
    public DropItemDisplayInfo? FindShowItem(string databaseName) => null;
}

sealed class TestTimerHost : IAsphyreTimerHost
{
    public uint Tick { get; set; }
    public int BeginPeriodCalls { get; private set; }
    public long PerformanceFrequency => 0;
    public AsphyreIdleCallback? IdleCallback { get; set; }
    public bool TryGetPerformanceCounter(out long counter) { counter = 0; return false; }
    public uint GetTickCount() => Tick;
    public void SleepEx(uint milliseconds, bool alertable) { }
    public void BeginPeriod(uint milliseconds) => BeginPeriodCalls++;
}

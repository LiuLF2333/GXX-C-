using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

Check.Require(TFrmMain_btnMakeGameLoginClick.ComputeTargetName("  demo  ", 0) == "demo.exe", "trim then add lowercase extension");
Check.Require(TFrmMain_btnMakeGameLoginClick.ComputeTargetName("demo.EXE", 0) == "demo.EXE.exe", "suffix comparison is case-sensitive");
Check.Require(TFrmMain_btnMakeGameLoginClick.ComputeTargetName("  \t  ", 4) == "GxxM2_传奇续章登录器.exe", "mode 4 default output name");
Check.Require(TFrmMain_btnMakeGameLoginClick.ComputeTargetName("", 9, "prior.exe") == "prior.exe", "unsupported mode leaves the prior target name unchanged");
Check.Require(TFrmMain_btnMakeGameLoginClick.TrimDelphi("\u00A0value\u00A0") == "\u00A0value\u00A0", "Delphi Trim only removes <= ASCII space");
Check.Require(TFrmMain_btnMakeGameLoginClick.ExtractLastPathSegment("https://host/path/name.exe") == "name.exe", "URL segment extraction");
Check.Require(TFrmMain_btnMakeGameLoginClick.ExtractLastPathSegment("name.exe") == string.Empty, "no slash returns empty segment");
Check.Require(TFrmMain_btnMakeGameLoginClick.ExtractFilePath("C:\\app\\run.exe") == "C:\\app\\", "Windows executable directory extraction");

var sentinel = new MemoryStream();
TFrmMain_btnMakeGameLoginClick.AppendSentinelTable(sentinel, 0x5000, 0xF000);
Check.Require(sentinel.Length == 40960, "sentinel table size rounds Abs(to-from) to dwords");
Check.Require(BinaryPrimitives.ReadUInt32LittleEndian(sentinel.ToArray()) == 0x7FFFFFFF &&
        BinaryPrimitives.ReadUInt32LittleEndian(sentinel.ToArray().AsSpan(40956)) == 0x7FFFFFFF,
    "sentinel table uses little-endian $7FFFFFFF entries");

// Folder cancellation still applies the GuiEdit patch mode but never disables the button.
var cancel = new FakeHost { GuiEditPatchModeIndex = 0, SelectDirectory = false, PatchMode = 2 };
TFrmMain_btnMakeGameLoginClick.Execute(cancel);
Check.Require(cancel.PatchMode == 3, "mode index 0 maps to patch mode 3 before folder selection");
Check.Require(!cancel.Events.Contains("button:false") && !cancel.Events.Contains("button:true"), "cancel occurs before button disable/finally scope");

// Path rejection occurs only after resources/client data/UI merge, then exits through finally.
var invalidPatch = new FakeHost
{
    GamePlanChecked = true,
    GamePlanText = " ../outside.pak ",
    LinkIconText = "",
    GuiEditPatchModeIndex = 1
};
TFrmMain_btnMakeGameLoginClick.Execute(invalidPatch);
Check.Require(invalidPatch.Messages.Single() == TFrmMain_btnMakeGameLoginClick.InvalidPatchFileNameMessage,
    "required patch names reject slash and backslash after Trim");
Check.Require(invalidPatch.Events.IndexOf("merge-ui") < invalidPatch.Events.IndexOf("message:" + TFrmMain_btnMakeGameLoginClick.InvalidPatchFileNameMessage) &&
        invalidPatch.Events.IndexOf("message:" + TFrmMain_btnMakeGameLoginClick.InvalidPatchFileNameMessage) < invalidPatch.Events.IndexOf("button:true"),
    "validation order and finally button re-enable");
Check.Require(!invalidPatch.Events.Contains("archive") && !invalidPatch.Events.Contains("progress:40"),
    "invalid required patch exits before Path.zip and progress step 40");
Check.Require(invalidPatch.OutputDirectory == "C:\\out\\", "selected output directory receives a backslash before work begins");

var missingPatch = new FakeHost { GamePlanChecked = true, GamePlanText = "missing.pak" };
TFrmMain_btnMakeGameLoginClick.Execute(missingPatch);
Check.Require(missingPatch.Messages.SequenceEqual(["没有发现补丁文件 C:\\app\\missing.pak！"]), "patch missing message uses literal appDir concatenation");
Check.Require(!missingPatch.Events.Contains("archive"), "missing required patch exits before archive");

// End-to-end recovered path uses the zlib fallback kernel, optional UI/file adapter calls,
// tail record encryption, deterministic trailer key, and final save in the original order.
var success = new FakeHost
{
    GuiEditPatchModeIndex = 8, // leaves PatchMode 4 untouched
    PatchMode = 4,
    RadioPackersChecked = true, // observed +0x57 gate remains false
    ResourcesChanged = true,
    PromptResult = 6,
    GamePlanChecked = false,
    LinkNameText = "  custom-name  ",
    ConfigUrlText = "https://cdn.example.org/client.exe"
};
success.Files["C:\\app\\servers.txt"] = Encoding.UTF8.GetBytes("[Server]\n0=127.0.0.1\n");
success.Files["C:\\app\\loginskin"] = [0x10, 0x11, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x77, 0x78];
success.ServerListFile = "C:\\app\\servers.txt";
success.ServerListEnabled = true;
TFrmMain_btnMakeGameLoginClick.Execute(success);

Check.Require(success.PatchMode == 4, "unsupported GUI index does not modify global patch mode");
Check.Require(success.OutputDirectory == "C:\\out\\", "selected output path is stored with source separator rule");
Check.Require(success.Events.IndexOf("skin-save:C:\\app\\loginskin") < success.Events.IndexOf("ini-create:C:\\app\\Config.ini"),
    "skin save precedes output-path INI write");
Check.Require(success.Events.IndexOf("client-record") < success.Events.IndexOf("merge-ui") &&
        success.Events.IndexOf("merge-ui") < success.Events.IndexOf("archive") &&
        success.Events.IndexOf("archive") < success.Events.IndexOf("progress:40"),
    "client record, NewUI, archive and progress retain source order");
Check.Require(success.Events.IndexOf("resource:KERNEL127:exe") < success.Events.IndexOf("resource:GameLogin2:exe"),
    "only absent KERNEL127 resource triggers GameLogin2 fallback");
Check.Require(!success.Events.Any(e => e.StartsWith("resource:BLACKMOON_LIB:", StringComparison.Ordinal)),
    "the original byte-at-0x57 gate stays false despite RadioPackers.Checked");
Check.Require(success.Files.ContainsKey("C:\\out\\custom-name.exe"), "final target path concatenates output directory and computed name");
Check.Require(success.PromptMessages.Count == 3 && success.PromptMessages[0].Caption == "提示" && success.PromptMessages[1].Caption == "询问" && success.PromptMessages[2].Caption == "提示",
    "success notice precedes save-config confirmation");
Check.Require(!success.ResourcesChanged && success.ConfigSaved && success.MainPageIndex == 0,
    "YES saves config, clears change flag, and returns to page zero");
Check.Require(success.Progress.SequenceEqual([0, 20, 40, 80, 95, 100]), "progress points preserve recovered order");
Check.Require(success.ButtonStates.SequenceEqual([false, true]), "button restores after successful completion");

byte[] finalImage = success.Files["C:\\out\\custom-name.exe"];
int prefixLength = success.LastMergedExecutablePrefixLength;
int trailerOffset = prefixLength + TFrmMain_btnMakeGameLoginClick.TailBufferLength;
Check.Require(finalImage.Length >= trailerOffset + 4128, "fixed encrypted payload and trailer were appended");
Check.Require(finalImage.AsSpan(trailerOffset, 16).SequenceEqual(new byte[]
    { 0x80, 0xBB, 0x59, 0x18, 0x00, 0x2F, 0x10, 0x3C, 0x80, 0xD4, 0x1A, 0x6D, 0x00, 0xE4, 0x70, 0x3D }),
    "trailer magic bytes match the recovered recipe");
int skip = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(finalImage.AsSpan(trailerOffset + 20, 4)));
Check.Require(skip > 0 && skip < TFrmMain_btnMakeGameLoginClick.TailBufferLength, "tail trailer carries skip count");
byte[] key = finalImage.AsSpan(trailerOffset + TFrmMain_btnMakeGameLoginClick.TailKeyOffset, 4096).ToArray();
Check.Require(key.Select((b, i) => b == (byte)i).All(x => x), "4096-byte random key is stored at offset 0x20");
byte[] plainCompressed = finalImage.AsSpan(prefixLength, TFrmMain_btnMakeGameLoginClick.TailBufferLength - skip).ToArray();
for (int i = 0; i < plainCompressed.Length; i++)
    plainCompressed[i] ^= key[i & 0xFFF];
using var inflatedTail = new MemoryStream();
using (var zlib = new ZLibStream(new MemoryStream(plainCompressed), CompressionMode.Decompress))
    zlib.CopyTo(inflatedTail);
byte[] container = inflatedTail.ToArray();
Check.Require(container.AsSpan(0, 16).SequenceEqual(success.Resources[("HDR16", "CONT")]), "container starts with HDR16 bytes");
Check.Require(container.AsSpan(16, 3).SequenceEqual(success.Resources[("IMAGE", "CONT")]), "IMAGE follows HDR16");
Check.Require(container.AsSpan(19, 4).SequenceEqual(success.Resources[("HEAD", "CONT")]), "HEAD follows IMAGE");
Check.Require(Encoding.UTF8.GetString(container).Contains("[Server]\r\n0=127.0.0.1\r\n", StringComparison.Ordinal),
    "server list is normalized to TStringList CRLF text inside the tail container");
byte[] tailPlainRecord = UnitDes.DecryptDes(container.AsSpan(container.Length - 3794), Encoding.ASCII.GetBytes("3230393649"));
Check.Require(BinaryPrimitives.ReadUInt32LittleEndian(tailPlainRecord.AsSpan(3489)) == Encoding.UTF8.GetByteCount("[Server]\r\n0=127.0.0.1\r\n"),
    "encrypted record stores the ANSI list byte length at offset 3489");
Check.Require(tailPlainRecord[0] == 4 && tailPlainRecord[1] == 15 && tailPlainRecord[2] == (byte)" "[0], "record writes current patch mode and link name fields");

// If a required resource open fails after the button is disabled, the exception propagates,
// while the function-level finally restores the button. SelectOutputDir exceptions occur earlier.
var resourceFailure = new FakeHost();
resourceFailure.Resources.Remove(("Client", "exe"));
bool threw = false;
try { TFrmMain_btnMakeGameLoginClick.Execute(resourceFailure); }
catch (KeyNotFoundException) { threw = true; }
Check.Require(threw && resourceFailure.ButtonStates.SequenceEqual([false, true]), "required resource failure propagates and re-enables button");

var selectorFailure = new FakeHost { ThrowOnSelect = true };
threw = false;
try { TFrmMain_btnMakeGameLoginClick.Execute(selectorFailure); }
catch (IOException) { threw = true; }
Check.Require(threw && selectorFailure.ButtonStates.Count == 0, "folder-picker exception happens outside the disabled-button finally scope");

Console.WriteLine("MGL fragment 058 validation and ordering checks passed.");

sealed class FakeHost : IMakeGameLoginGenerationHost
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false);
    public List<string> Events { get; } = [];
    public Dictionary<string, byte[]> Files { get; } = new(StringComparer.Ordinal);
    public Dictionary<(string Name, string Type), byte[]> Resources { get; } = new();
    public List<string> Messages { get; } = [];
    public List<(string Text, string Caption, uint Flags)> PromptMessages { get; } = [];
    public List<int> Progress { get; } = [];
    public List<bool> ButtonStates { get; } = [];
    public List<(string Section, string Key, string Value)> IniWrites { get; } = [];
    public int GuiEditPatchModeIndex { get; set; } = 9;
    public int PatchMode { get; set; } = 3;
    public string AppDirectory { get; } = "C:\\app\\";
    public string ExecutableName { get; } = "C:\\app\\MakeGameLogin.exe";
    public string OutputDirectory { get; set; } = "C:\\old\\";
    public string LinkIconText { get; set; } = string.Empty;
    public string LinkNameText { get; set; } = string.Empty;
    public string GamePlanText { get; set; } = string.Empty;
    public bool GamePlanChecked { get; set; }
    public bool RadioPackersChecked { get; set; }
    public string ConfigUrlText { get; set; } = "https://example.invalid/launcher.exe";
    public bool ResourcesChanged { get; set; }
    public string ServerListFile { get; set; } = string.Empty;
    public bool ServerListEnabled { get; set; }
    public Encoding LegacyAnsiEncoding => Utf8;
    public bool SelectDirectory { get; set; } = true;
    public bool ThrowOnSelect { get; set; }
    public int PromptResult { get; set; }
    public bool ConfigSaved { get; private set; }
    public int MainPageIndex { get; private set; } = -1;
    public int LastMergedExecutablePrefixLength { get; private set; }
    public string? iniConfigListFile { get; set; }

    public FakeHost()
    {
        Resources[("Client", "exe")] = [0x43, 0x4C, 0x49, 0x45, 0x4E, 0x54];
        Resources[("HDR16", "CONT")] = Enumerable.Range(0, 16).Select(i => (byte)i).ToArray();
        Resources[("IMAGE", "CONT")] = [0x49, 0x4D, 0x47];
        Resources[("HEAD", "CONT")] = [0x48, 0x45, 0x41, 0x44];
        Resources[("SKINPNG", "CONT")] = [0x89, 0x50, 0x4E, 0x47];
        var record = new byte[3794];
        Array.Fill(record, (byte)0x5A);
        Resources[("TAIL", "CONT")] = UnitDes.EncryptDes(record, Encoding.ASCII.GetBytes("3230393649"));
        Resources[("GameLogin2", "exe")] = Compress([0x4D, 0x5A, 0x50, 0x45, 0x01, 0x02, 0x03]);
        Files["C:\\app\\Config.ini"] = [];
    }

    public byte[]? GetSkinStreamBytes() => [0x10, 0x11, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x21];
    public bool SelectOutputDirectory(ref string directory)
    {
        Events.Add("select-directory");
        if (ThrowOnSelect) throw new IOException("picker failed");
        if (!SelectDirectory) return false;
        directory = "C:\\out";
        return true;
    }
    public void SetGenerateButtonEnabled(bool enabled) { ButtonStates.Add(enabled); Events.Add($"button:{enabled.ToString().ToLowerInvariant()}"); }
    public void SetProgress(int position) { Progress.Add(position); Events.Add($"progress:{position}"); }
    public void SetMainPageIndex(int index) { MainPageIndex = index; Events.Add($"page:{index}"); }
    public void Trace(string message) => Events.Add("trace:" + message);
    public int ShowMessage(string text, string caption, uint flags)
    {
        Messages.Add(text);
        PromptMessages.Add((text, caption, flags));
        Events.Add("message:" + text);
        return PromptResult;
    }
    public void SaveAllConfig() { ConfigSaved = true; Events.Add("save-config"); }
    public IGenerationIniFile CreateIniFile(string fileName) { Events.Add("ini-create:" + fileName); return new Ini(this); }
    public Stream OpenResource(string resourceName, string resourceType)
    {
        Events.Add($"resource:{resourceName}:{resourceType}");
        if (!Resources.TryGetValue((resourceName, resourceType), out byte[]? bytes))
            throw new KeyNotFoundException($"{resourceName}/{resourceType}");
        return new MemoryStream(bytes, writable: false);
    }
    public bool FileExists(string path) => Files.ContainsKey(path);
    public bool DirectoryExists(string path) => false;
    public byte[] ReadAllBytes(string path) => Files.TryGetValue(path, out byte[]? bytes) ? bytes.ToArray() : throw new FileNotFoundException(path);
    public void SaveStreamToFile(Stream source, string path)
    {
        using var copy = new MemoryStream();
        source.CopyTo(copy);
        Files[path] = copy.ToArray();
        Events.Add("save-file:" + path);
        if (path.EndsWith("loginskin", StringComparison.Ordinal))
            Events.Add("skin-save:" + path);
    }
    public int ApplyIconToExecutable(string iconPath, string executablePath) { Events.Add("icon:" + iconPath); return 0; }
    public void BuildClientDataRecord(Stream clientResourceCopy, Stream clientDataStream)
    {
        Events.Add("client-record");
        clientResourceCopy.Position = 0;
        Check.Require(clientResourceCopy.Length == Resources[("Client", "exe")].Length, "client template passed to record builder");
        clientDataStream.Write(Encoding.ASCII.GetBytes("record"));
    }
    public void MergeNewUiBlocks(string executableDirectory, string appDirectory, Stream executable, GenerationStreams streams)
    {
        Events.Add("merge-ui");
        streams.Work.Write(Encoding.ASCII.GetBytes("ui-work"));
        executable.Position = executable.Length;
        executable.Write(Encoding.ASCII.GetBytes("UI"));
        LastMergedExecutablePrefixLength = checked((int)executable.Length);
    }
    public void BuildPatchArchive(string patchDirectory, string archivePath, Stream workStream)
    {
        Events.Add("archive");
        Check.Require(patchDirectory == "C:\\app\\补丁文件夹\\" && archivePath == "C:\\app\\Path.zip", "Path.zip direct path construction");
        workStream.Position = 0;
        using var copy = new MemoryStream();
        workStream.CopyTo(copy);
        Files[archivePath] = copy.ToArray();
    }
    public string ReadServerListPath(string configIniPath) { Events.Add("read-list-path:" + configIniPath); return iniConfigListFile ?? string.Empty; }
    public LoginTailRecordFields GetTailRecordFields() => new(true, PatchMode, LinkNameText, "primary.example", 7000,
        "primary.lst", "backup.example", 7001, "backup.lst", "Client.exe", "Client.dat", "Resources",
        GamePlanText, "pw", "Login.ini", "Server", "Client", "Setup", "Server", "Upgrade");
    public void FillRandomBytes(Span<byte> destination) { for (int i = 0; i < destination.Length; i++) destination[i] = (byte)i; }
    public nint LoadNativeLibrary(string path) { Events.Add("load-library:" + path); return 0; }
    public HijackDelegate? FindProcessHijack(nint module, string exportName) => null;
    public void FreeNativeLibrary(nint module) => Events.Add("free-library");
    public int CallEmbeddedPacker(Stream packerResource, Stream executable, string outputPath, string iconPath) => 0;

    private static byte[] Compress(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize, leaveOpen: true)) zlib.Write(bytes);
        return output.ToArray();
    }

    private sealed class Ini(FakeHost host) : IGenerationIniFile
    {
        public void WriteString(string section, string key, string value)
        {
            host.IniWrites.Add((section, key, value));
            host.Events.Add($"ini-write:{section}:{key}:{value}");
        }
        public void Dispose() => host.Events.Add("ini-dispose");
    }
}

static class Check
{
    public static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Drawing;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string root = FindGameRoot();
ValidateManifest(root);
ValidateLanguages(root);
ValidateGuiLoader();
ValidateGuiExLoader();
ValidateWelcomeScene(root);
ValidateCharacterTickSampling();
ValidateCharacterNameTrim(root);
ValidateLogMutexEncoding(root);
Console.WriteLine("Wave13 manifest_015 Release mapping and behavior checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "Client-HGE", "IntroScn.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static string Read(string root, string relative) => File.ReadAllText(Path.Combine(root, relative));

static void ValidateManifest(string root)
{
    string manifestPath = Path.Combine(root, "CSharpPort", "validation", "wave11", "audit-assignments.json");
    using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
    JsonElement task = manifest.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(entry => entry.GetProperty("id").GetString() == "015");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["Client-HGE\\IntroScn.pas"] = ["CSharpPort\\staged\\Client-HGE\\IntroScn.cs"],
        ["Client-HGE\\LanguagesDEPfix.pas"] = ["CSharpPort\\staged\\Client-HGE\\LanguagesDEPfix.cs"],
        ["Client-HGE\\LoadDxControl.pas"] = ["CSharpPort\\staged\\Client-HGE\\LoadDxControl.cs"],
        ["Client-HGE\\LoadDxControlEx.pas"] = ["CSharpPort\\staged\\Client-HGE\\LoadDxControlEx.cs"],
        ["Client-HGE\\LogHelper.pas"] = ["CSharpPort\\staged\\Client-HGE\\LogHelper.cs"]
    };
    JsonElement[] assignments = task.GetProperty("files").EnumerateArray().ToArray();
    Check(assignments.Length == expected.Count, "task 015 contains exactly the five assigned source units");
    foreach (JsonElement assignment in assignments)
    {
        string source = assignment.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string[]? candidates), $"task 015 source mapping exists: {source}");
        string[] actual = assignment.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(actual.SequenceEqual(candidates!), $"task 015 candidate mapping matches for {source}");
        foreach (string candidate in actual)
            Check(File.Exists(Path.Combine(root, candidate.Replace('\\', Path.DirectorySeparatorChar))),
                $"mapped staged candidate exists: {candidate}");
    }

    foreach (string source in expected.Keys)
        Check(File.Exists(Path.Combine(root, source.Replace('\\', Path.DirectorySeparatorChar))),
            $"assigned Pascal source exists: {source}");
}

static void ValidateLanguages(string root)
{
    string source = Read(root, "Client-HGE/LanguagesDEPfix.pas");
    Check(source.Contains("EnumSystemLocales(@EnumLocalesCallback, LCID_SUPPORTED)", StringComparison.Ordinal) &&
          source.Contains("Copy(LocaleID, 5, 4)", StringComparison.Ordinal) &&
          source.Contains("LOCALE_SABBREVLANGNAME", StringComparison.Ordinal) &&
          source.Contains("LOCALE_SLANGUAGE", StringComparison.Ordinal),
        "locale enumeration keeps the source LCID slice and locale fields");
    Check(LanguagesDEPfix.TryParseLegacyLcid("00000409", out uint lcid) && lcid == 0x0409,
        "locale parser reads the source's four-character hexadecimal suffix");
    Check(!LanguagesDEPfix.TryParseLegacyLcid("000409", out _) &&
          !LanguagesDEPfix.TryParseLegacyLcid("0000G409", out _),
        "short and non-hex locale identifiers are rejected safely");

    var api = new FailedLocaleApi();
    IReadOnlyList<LegacyLangRec> records = LanguagesDEPfix.EnumerateSupported(api);
    Check(!api.EnumerationResult && records.Count == 1,
        "Delphi ignores EnumSystemLocales failure and keeps callbacks already delivered");
    Check(records[0].Lcid == 0x0409 && records[0].Abbreviation == "ENU" && records[0].Name.Length == 0,
        "a failed GetLocaleInfoW yields an empty string and still records the supported locale");
    Check(api.QueryOrder.SequenceEqual(new[] { "0409:3", "0409:2", "040C:3" }),
        "callback queries abbreviation first, skips empty abbreviations, and ignores malformed IDs");
}

static void ValidateGuiLoader()
{
    var factory = new RecordingFactory();
    var properties = new RecordingProperties();
    var loader = new DxGuiLoader(factory, properties, ansiEncoding: Encoding.Latin1);
    byte[] fixture = BuildGuiFixture(20160409, topAlignment: true);
    Check(loader.LoadControlFromMemory(fixture, null, "root") == 1, "basic GUI loader returns Pascal root count");
    DxGuiControl root = factory.Controls.Single();
    Check(root.Name == "Root" && !root.Visible && root.Left == 13 && root.Top == 17 &&
          root.Width == 640 && root.Height == 480 && root.Enabled && root.Transparent,
        "basic loader reads aligned 40-byte control header and hides only the root");
    Check(root.ReferenceX == 2 && root.AdjustYByHeight && !root.TopAlignment &&
          root.ShowName == "Show" && root.Hint == "Hint",
        "basic loader reads extension fields and applies the Pascal <= 20171106 alignment reset");
    Check(properties.Payloads.Single().SequenceEqual(new byte[] { 0xA5, 0xA6 }),
        "component reader begins after the 48-byte extension and text fields");

    var newerFactory = new RecordingFactory();
    var newer = new DxGuiLoader(newerFactory, new RecordingProperties(), new PassThroughDecryptor(), Encoding.Latin1);
    newer.LoadControlFromMemory(BuildGuiFixture(20171107, topAlignment: true), null);
    Check(newerFactory.Controls.Single().TopAlignment, "newer GUI versions retain the serialized top-alignment flag");
}

static byte[] BuildGuiFixture(int version, bool topAlignment)
{
    using var stream = new MemoryStream();
    var fileHeader = new byte[56];
    fileHeader[36] = 3;
    BinaryPrimitives.WriteUInt16LittleEndian(fileHeader.AsSpan(38), 1);
    BinaryPrimitives.WriteInt32LittleEndian(fileHeader.AsSpan(40), version);
    BinaryPrimitives.WriteInt32LittleEndian(fileHeader.AsSpan(44), 1);
    stream.Write(fileHeader);
    WriteInt32(stream, 5);
    stream.Write(Encoding.ASCII.GetBytes("Group"));

    var header = new byte[40];
    header[0] = (byte)GuiType.Form;
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(1), 13);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(5), 17);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(9), 640);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(13), 480);
    header[17] = 1;
    header[18] = 1;
    header[19] = 1;
    BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(24), 0x12345678);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(28), 4);
    stream.Write(header);
    stream.Write(Encoding.ASCII.GetBytes("Root"));

    var extension = new byte[48];
    BinaryPrimitives.WriteInt32LittleEndian(extension, 4);
    extension[4] = 2;
    extension[5] = 1;
    extension[6] = topAlignment ? (byte)1 : (byte)0;
    BinaryPrimitives.WriteUInt16LittleEndian(extension.AsSpan(8), 4);
    stream.Write(extension);
    stream.Write(Encoding.ASCII.GetBytes("ShowHint"));
    stream.Write(new byte[] { 0xA5, 0xA6 });
    return stream.ToArray();
}

static void ValidateGuiExLoader()
{
    using var baseStream = new MemoryStream([1, 2, 3, 4, 5]);
    using var bounded = new BoundedGuiStream(baseStream, 1, 2);
    Check(bounded.ReadByte() == 2 && bounded.ReadByte() == 3 && bounded.ReadByte() == -1,
        "bounded GUI stream prevents reading a sibling record");
    Check(bounded.Seek(10, SeekOrigin.Begin) == 2 && bounded.Seek(-10, SeekOrigin.Begin) == 0,
        "bounded GUI stream clamps seeks to the record window");
    Check(DxGuiExLoader.ReadGuiText(new MemoryStream([0x41]), 3, Encoding.ASCII) == "A\0\0",
        "GUI text reads zero-fill short stream reads");
    Check(DxGuiExLoader.ReadGuiText(new MemoryStream([0x41]), DxGuiExLoader.MaxGuiTextLength + 1, Encoding.ASCII) == string.Empty,
        "GUI text rejects values beyond the source maximum");
}

static void ValidateWelcomeScene(string root)
{
    string source = Read(root, "Client-HGE/IntroScn.pas");
    Check(source.Contains("g_BackImage.Width * g_BackImage.Height > 4", StringComparison.Ordinal) &&
          source.Contains("g_BackImage.Width >= 400", StringComparison.Ordinal) &&
          source.Contains("g_BackImage.Height >= 400", StringComparison.Ordinal) &&
          source.Contains("SCREENWIDTH - FTexture.Width", StringComparison.Ordinal),
        "welcome scene retains source image threshold, large-image path, and centering");

    var runtime = new FakeRuntime();
    var image = new FakeImage(400, 400);
    var host = new FakeWelcomeHost(runtime, image);
    using var scene = new TWelcomeScene(host);
    scene.Initialize();
    Check(image.RedBits == 8 && image.GreenBits == 8 && image.BlueBits == 8 && image.BitCountValue == 32,
        "welcome image is converted to the source 8:8:8 32-bit format");
    Check(host.TextureFromBytes && host.ColorKey == 0xFF000000 && host.Transparent,
        "large welcome image takes the source file-data texture path");
    scene.OpenScene();
    scene.RenderScene(null);
    Check(host.Draws.Single() == new DrawRecord(200, 100, 1, true),
        "welcome image is centered and starts the source fade-in");
    scene.CloseScene();
    Check(host.TextureDisposed && scene.BackgroundColor == Color.Black,
        "closing the welcome scene frees its texture and restores black background");
}

static void ValidateCharacterTickSampling()
{
    string gameRoot = FindGameRoot();
    string source = Read(gameRoot, "Client-HGE/IntroScn.pas");
    Check(source.Contains("ChrArr[m_nChrPage * 2].StartTime := MyGetTickCount;", StringComparison.Ordinal) &&
          source.Contains("ChrArr[m_nChrPage * 2].moretime := MyGetTickCount;", StringComparison.Ordinal) &&
          source.Contains("ChrArr[m_nChrPage * 2].startefftime := MyGetTickCount;", StringComparison.Ordinal) &&
          source.Contains("ChrArr[Index].StartTime := MyGetTickCount;", StringComparison.Ordinal) &&
          source.Contains("ChrArr[Index].moretime := MyGetTickCount;", StringComparison.Ordinal),
        "Delphi obtains each character animation timestamp independently");

    var runtime = new FakeRuntime { TickSamples = new Queue<uint>([101, 102, 103, 201, 202, 301, 302, 303]) };
    var scene = new TSelectChrScene(runtime, new FakeIntroDialogs(), new FakeIntroClient(), new FakeIntroAudio(), _ => "job");
    scene.AddChr("hero", 0, 0, 1, 0);
    scene.AddChr("second", 0, 0, 1, 0);
    scene.AddChr("third", 0, 0, 1, 0);
    scene.SelChrSelect1Click();
    Check(scene.ChrArr[0].StartTime == 101 && scene.ChrArr[0].moretime == 102 && scene.ChrArr[0].startefftime == 103,
        "character selection samples all three animation timestamps separately");

    scene.SelectChr(4);
    Check(scene.ChrArr[4].StartTime == 201 && scene.ChrArr[4].moretime == 202,
        "SelectChr samples start and motion timestamps separately");

    scene.SelChrSelect3Click();
    Check(scene.ChrArr[2].StartTime == 301 && scene.ChrArr[2].moretime == 302 && scene.ChrArr[2].startefftime == 303,
        "third-character selection samples all three animation timestamps separately");
    Check(runtime.TickSamples.Count == 0, "the three tested operations consumed exactly eight tick reads");
}

static void ValidateCharacterNameTrim(string root)
{
    string source = Read(root, "Client-HGE/IntroScn.pas");
    Check(source.Contains("chrname := Trim(FrmDlg.DEdChrName.Text);", StringComparison.Ordinal),
        "character creation uses Delphi SysUtils.Trim");
    Check(TSelectChrScene.DelphiTrim("\u00A0") == "\u00A0" &&
          TSelectChrScene.DelphiTrim("\u0009\u00A0\u000D") == "\u00A0",
        "Delphi Trim preserves NBSP while removing only edge characters through U+0020");

    var dialogs = new FakeIntroDialogs("\u00A0abc");
    var client = new FakeIntroClient();
    var scene = new TSelectChrScene(new FakeRuntime(), dialogs, client, new FakeIntroAudio(), _ => "job");
    scene.SelChrNewOk();
    Check(client.NewCharacterName == "\u00A0abc",
        "a name with leading NBSP retains that character through validation and submission");
}

static void ValidateLogMutexEncoding(string root)
{
    string source = Read(root, "Client-HGE/LogHelper.pas");
    Check(source.Contains("BinToHex(PChar(sName), @Result[1], Length(sName))", StringComparison.Ordinal),
        "mutex suffix follows the source ANSI PChar byte-count call");
    Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
    Encoding ansi = Encoding.GetEncoding(1252, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    string nonAsciiName = "éx";
    Check(TLogFile.GetUniqueMutexName(nonAsciiName, ansi) == "E978",
        "mutex suffix hex-encodes the Delphi ANSI bytes rather than UTF-16 bytes");
    var sink = new RecordingSink();
    using var logger = new TLogFile("relative\\sample.log", TLogMode.LogNew, sink,
        () => new DateTime(2025, 6, 7, 8, 9, 10));
    Check(logger.MutexName == "Global\\72656C61746976655C73616D706C652E6C6F67",
        "ASCII paths preserve Delphi's mutex suffix byte-for-character");
    logger.WriteLog("hello %d", 7);
    logger.Dispose();
    Check(sink.Entries.Single().Line == "[2025-06-07 08:09:10] hello 7",
        "logger retains Delphi timestamp and format behavior while using the corrected suffix");
}

static void WriteInt32(Stream stream, int value)
{
    Span<byte> bytes = stackalloc byte[4];
    BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
    stream.Write(bytes);
}

sealed class RecordingFactory : IDxGuiControlFactory
{
    public List<DxGuiControl> Controls { get; } = [];
    public DxGuiControl? Create(GuiType type, DxGuiControl? parent)
    {
        var control = new DxGuiControl();
        Controls.Add(control);
        return control;
    }
}

sealed class FailedLocaleApi : ILanguageLocaleApi
{
    public bool EnumerationResult { get; private set; }
    public List<string> QueryOrder { get; } = [];

    public bool EnumerateSupportedLocales(Action<string> callback)
    {
        callback("00000409");
        callback("0000040C");
        callback("0000G409");
        EnumerationResult = false;
        return EnumerationResult;
    }

    public string GetLocaleString(uint lcid, uint type)
    {
        QueryOrder.Add($"{lcid:X4}:{type}");
        if (lcid == 0x040C) return string.Empty;
        return type == 3 ? "ENU" : string.Empty;
    }
}

sealed class RecordingProperties : IDxGuiComponentPropertyReader
{
    public List<byte[]> Payloads { get; } = [];
    public void ReadProperties(GuiPayloadReader reader, DxGuiControl control, int guiVersion) =>
        Payloads.Add(reader.ReadBytesExactly(2));
}

sealed class PassThroughDecryptor : IDxGuiHeaderDecryptor
{
    public void Decrypt(Span<byte> header, int guiVersion) { }
}

sealed class FakeRuntime : IIntroRuntime
{
    private uint currentTick = 100;
    public Queue<uint>? TickSamples { get; set; }
    public uint TickCount
    {
        get => TickSamples is { Count: > 0 } ? TickSamples.Dequeue() : currentTick;
        set => currentTick = value;
    }
    public TClientVersion ClientVersion => TClientVersion.cvOther;
    public bool PlayOldVerSound => false;
    public bool ShowOpenDoor => false;
    public bool EnglishVersion => false;
    public bool DoFadeIn { get; set; }
    public bool DoFadeOut { get; set; }
    public int FadeIndex { get; set; }
    public void ChangeScene(TSceneType sceneType) { }
}

sealed class FakeIntroDialogs : IIntroDialogs
{
    public FakeIntroDialogs(string characterName = "") => DEdChrName = new FakeIntroTextInput(characterName);
    public IIntroTextInput DEdId => null!;
    public IIntroTextInput DEdPasswd => null!;
    public IIntroTextInput DEdNewId => null!;
    public IIntroTextInput DEdConfirm => null!;
    public IIntroTextInput DEdChrName { get; }
    public IIntroLabel? LabelSelectChrDlgCharName1 => null;
    public IIntroLabel? LabelSelectChrDlgLevel1 => null;
    public IIntroLabel? LabelSelectChrDlgJob1 => null;
    public IIntroLabel? LabelSelectChrDlgCharName2 => null;
    public IIntroLabel? LabelSelectChrDlgLevel2 => null;
    public IIntroLabel? LabelSelectChrDlgJob2 => null;
    public IIntroLabel? LabelSelectChrDlgCharName3 => null;
    public IIntroLabel? LabelSelectChrDlgLevel3 => null;
    public IIntroLabel? LabelSelectChrDlgJob3 => null;
    public bool DeleteHumanOwnerVisible => false;
    public string NewAccountTitle { get; set; } = string.Empty;
    public void OpenDLoginDlg() { }
    public void CloseDLoginDlg() { }
    public void OpenDNewAccountDlg() { }
    public void CloseDNewAccountDlg() { }
    public void OpenDChgPwDlg() { }
    public void CloseDChgPwDlg() { }
    public void OpenDRealNameDlg() { }
    public void CloseDRealNameDlg() { }
    public void CloseDGetPwdBackDlg() { }
    public void CloseDRegAccount() { }
    public void OpenDBindPhone() { }
    public void CloseDBindPhone() { }
    public void OpenDDoorDlg() { }
    public void CloseDSelServerDlg() { }
    public void OpenDSelectChrDlg() { }
    public void CloseDSelectChrDlg() { }
    public bool CheckUserEntrys() => true;
    public void NewAccountOk(ref TUserEntry entry, ref TUserEntryAdd additional) { }
    public void NewIdRetry(TUserEntry entry, TUserEntryAdd additional) { }
    public void MakeNewChar(int index, ref TUserCharacterInfo character) { }
    public void CloseDCreateChrDlg() { }
    public bool ConfirmDeleteUser(string message) => false;
    public void DMessageDlg(string message) { }
}

sealed class FakeIntroClient : IIntroClient
{
    public string? NewCharacterName { get; private set; }
    public void SendNewAccount(TUserEntry entry, TUserEntryAdd additional) { }
    public void SendUpdateAccount(TUserEntry entry, TUserEntryAdd additional) { }
    public void SelectChr(string name) { }
    public void SendSelChr(string name) { }
    public void SendDelChr(string name) { }
    public void SendQueryDeleteChr() { }
    public void SendNewChr(string loginId, string name, string hair, string job, string sex) => NewCharacterName = name;
    public string LoginID => string.Empty;
    public void Close() { }
}

sealed class FakeIntroTextInput(string text) : IIntroTextInput
{
    public bool Visible { get; set; }
    public bool Enabled { get; set; }
    public string Text { get; set; } = text;
    public void SetFocus() { }
}

sealed class FakeIntroAudio : IIntroAudio
{
    public void PlayBgm(TMusic music) { }
    public void PlaySound(TSound sound) { }
    public void SilenceSound() { }
    public void ClearChannel(int channel) { }
}

sealed class FakeImage(int width, int height) : IWelcomeImage
{
    public int Width => width;
    public int Height => height;
    public Color FirstPixel => Color.FromArgb(1, 2, 3);
    public int RedBits, GreenBits, BlueBits, BitCountValue;
    public void SetPixelFormat(int redBits, int greenBits, int blueBits) =>
        (RedBits, GreenBits, BlueBits) = (redBits, greenBits, blueBits);
    public int BitCount { set => BitCountValue = value; }
    public byte[] GetFileData() => [1, 2, 3];
}

sealed record DrawRecord(int X, int Y, int Alpha, bool IsAlpha);

sealed class FakeTexture(int width, int height, Action disposed) : IWelcomeTexture
{
    public int Width => width;
    public int Height => height;
    public void Dispose() => disposed();
}

sealed class FakeWelcomeHost(FakeRuntime runtime, IWelcomeImage image) : IWelcomeHost
{
    public IIntroRuntime Runtime => runtime;
    public IWelcomeImage? BackImage => image;
    public int ScreenWidth => 800;
    public int ScreenHeight => 600;
    public bool TextureFromBytes, Transparent, TextureDisposed;
    public uint ColorKey;
    public List<DrawRecord> Draws { get; } = [];
    public IWelcomeTexture CreateTexture(byte[] data, int width, int height, uint colorKey, bool transparent)
    {
        TextureFromBytes = true;
        ColorKey = colorKey;
        Transparent = transparent;
        return new FakeTexture(width, height, () => TextureDisposed = true);
    }
    public IWelcomeTexture CreateTexture(IWelcomeImage source) =>
        new FakeTexture(source.Width, source.Height, () => TextureDisposed = true);
    public void Draw(int x, int y, IWelcomeTexture texture) => Draws.Add(new DrawRecord(x, y, 255, false));
    public void DrawAlpha(int x, int y, IWelcomeTexture texture, int alpha) => Draws.Add(new DrawRecord(x, y, alpha, true));
}

sealed class RecordingSink : ILogFileSink
{
    public ConcurrentQueue<LogFileEntry> Entries { get; } = new();
    public void Initialize(string fileName, TLogMode mode) { }
    public void AppendLine(string fileName, string mutexName, string line, TimeSpan mutexTimeout) =>
        Entries.Enqueue(new LogFileEntry(fileName, mutexName, line));
}

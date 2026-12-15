using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

VerifySaveThenLegacyFileDesigner();
Verify205ResourceFallback();
VerifyNonOneVersionSelectorUsesLegacyUi();
VerifyExistingStreamSkipsFileAndResourceLoad();
VerifyMissingEmbeddedResourceStillCallsDesigner();
VerifyMissingStreamStopsAfterIniWrites();
VerifyIniFailurePreventsDesignerOpen();
Console.WriteLine("MakeGameLogin fragment 018 checks passed.");

static void VerifySaveThenLegacyFileDesigner()
{
    var host = new TestHost(versionIndex: 1);
    string path = Path.Combine(host.Ui.ExecutableDirectory, "NewUI", "Mir205.ui");
    host.Files.Files[path] = [0x4D, 0x49, 0x52, 0x32, 0x30, 0x35];

    TfrmGUI_btnGuiEditClick.Execute(host);

    Equal(12, host.Ini.Writes.Count, "all GUI settings persisted");
    Equal("C:\\App\\GUI_Config.ini", host.Ini.Writes[0].FileName, "GUI config path uses gAppDir concatenation");
    Equal(("Setup", "ImageLibrary", "D:\\Images"),
        (host.Ini.Writes[0].Section, host.Ini.Writes[0].Key, host.Ini.Writes[0].Value), "image library setting first");
    Equal(("Setup", "ResourcesDir", "C:\\Game\\Data"),
        (host.Ini.Writes[1].Section, host.Ini.Writes[1].Key, host.Ini.Writes[1].Value), "resource directory setting second");
    Equal(("NewUI1_PAK", "FileName", "NewUI1.PAK"),
        (host.Ini.Writes[2].Section, host.Ini.Writes[2].Key, host.Ini.Writes[2].Value), "first PAK filename");
    Equal(("NewUI5_PAK", "Password", "PW5"),
        (host.Ini.Writes[11].Section, host.Ini.Writes[11].Key, host.Ini.Writes[11].Value), "last PAK password");
    var expectedPakWrites = Enumerable.Range(1, 5).SelectMany(i => new[]
    {
        ($"NewUI{i}_PAK", "FileName", $"NewUI{i}.PAK"),
        ($"NewUI{i}_PAK", "Password", $"PW{i}")
    }).ToArray();
    for (int i = 0; i < expectedPakWrites.Length; i++)
    {
        var expected = expectedPakWrites[i];
        var actual = host.Ini.Writes[i + 2];
        Equal((expected.Item1, expected.Item2, expected.Item3), (actual.Section, actual.Key, actual.Value),
            $"PAK config write order {i}");
    }
    Equal(path, host.Files.OpenedPaths.Single(), "version 1 chooses Mir205.ui");
    Equal(0, host.Resources.OpenedResources.Count, "existing file takes precedence over resource fallback");
    Equal(1, host.Designer.Calls.Count, "designer shown after save and load");
    Equal(3, host.Designer.Calls[0].Slot, "205 stream slot is interface index + 3");
    Equal(0L, host.Designer.Calls[0].Position, "designer receives stream at beginning");
    SequenceEqual([0x4D, 0x49, 0x52, 0x32, 0x30, 0x35], host.Designer.Calls[0].InitialBytes,
        "file content copied to stream before designer");
    Assert(host.EventLog.IndexOf("ini:NewUI5_PAK.Password") < host.EventLog.IndexOf("ui:Version"),
        "version selector read only after all INI writes");
}

static void Verify205ResourceFallback()
{
    var host = new TestHost(versionIndex: 1);
    host.Resources.Resources[("Mir205", "GUI")] = [0x52, 0x45, 0x53];

    TfrmGUI_btnGuiEditClick.Execute(host);

    Equal(0, host.Files.OpenedPaths.Count, "missing Mir205.ui skips file read");
    Equal(("Mir205", "GUI"), host.Resources.OpenedResources.Single(), "embedded fallback name and resource type");
    Equal(3, host.Designer.Calls.Single().Slot, "resource loaded into 205 stream");
    SequenceEqual([0x52, 0x45, 0x53], host.Designer.Calls.Single().InitialBytes,
        "embedded resource copied into stream");
}

static void VerifyNonOneVersionSelectorUsesLegacyUi()
{
    var host = new TestHost(versionIndex: 2);
    host.Resources.Resources[("Mir", "GUI")] = [0x4D, 0x49, 0x52];

    TfrmGUI_btnGuiEditClick.Execute(host);

    Equal(("Mir", "GUI"), host.Resources.OpenedResources.Single(), "only item index 1 selects 205 interface");
    Equal(0, host.Designer.Calls.Single().Slot, "legacy UI stream is slot zero");
}

static void VerifyExistingStreamSkipsFileAndResourceLoad()
{
    var host = new TestHost(versionIndex: 0);
    host.Streams.Slots[0]!.Write([0x4F, 0x4C, 0x44]);
    host.Streams.Slots[0]!.Position = host.Streams.Slots[0]!.Length;

    TfrmGUI_btnGuiEditClick.Execute(host);

    Equal(0, host.Files.OpenedPaths.Count, "nonempty stream skips disk load");
    Equal(0, host.Files.ExistenceChecks.Count, "nonempty stream skips file existence probe");
    Equal(0, host.Resources.OpenedResources.Count, "nonempty stream skips resource load");
    Equal(0L, host.Designer.Calls.Single().Position, "existing stream rewound before designer");
    SequenceEqual([0x4F, 0x4C, 0x44], host.Designer.Calls.Single().InitialBytes,
        "existing stream contents retained");
}

static void VerifyMissingEmbeddedResourceStillCallsDesigner()
{
    var host = new TestHost(versionIndex: 0);

    TfrmGUI_btnGuiEditClick.Execute(host);

    Equal(Path.Combine(host.Ui.ExecutableDirectory, "NewUI", "Mir.ui"),
        host.Files.ExistenceChecks.Single(), "legacy file probe precedes resource fallback");
    Equal(("Mir", "GUI"), host.Resources.OpenedResources.Single(), "legacy embedded fallback key");
    Equal(0, host.Designer.Calls.Single().Slot, "missing resource retains legacy stream slot");
    Equal(0, host.Designer.Calls.Single().InitialBytes.Length,
        "missing resource is swallowed and designer receives the empty stream");
}

static void VerifyMissingStreamStopsAfterIniWrites()
{
    var host = new TestHost(versionIndex: 1);
    host.Streams.Slots[3] = null;

    TfrmGUI_btnGuiEditClick.Execute(host);

    Equal(12, host.Ini.Writes.Count, "INI is written before stream slot check");
    Equal(0, host.Files.OpenedPaths.Count, "null stream prevents file access");
    Equal(0, host.Designer.Calls.Count, "null stream prevents designer call");
}

static void VerifyIniFailurePreventsDesignerOpen()
{
    var host = new TestHost(versionIndex: 1);
    host.Ini.ThrowAtWrite = 4;
    bool threw = false;
    try
    {
        TfrmGUI_btnGuiEditClick.Execute(host);
    }
    catch (IOException)
    {
        threw = true;
    }

    Assert(threw, "INI failure propagates");
    Equal(4, host.Ini.Writes.Count, "INI writes stop at failure");
    Assert(!host.EventLog.Contains("ui:Version"), "version is not read after failed save");
    Equal(0, host.Designer.Calls.Count, "designer is not opened after failed save");
}

static void Assert(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static void SequenceEqual(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: expected {Convert.ToHexString(expected)}, got {Convert.ToHexString(actual)}");
}

sealed class TestHost : ITfrmGUIBtnGuiEditClickHost
{
    public TestHost(int versionIndex)
    {
        Ui = new TestUi(this, versionIndex);
        Ini = new TestIni(EventLog);
        Files = new TestFiles();
        Resources = new TestResources();
        Streams = new TestStreams();
        Designer = new TestDesigner(Streams, EventLog);
    }

    public ITfrmGUIBtnGuiEditClickUi Ui { get; }
    public TestIni Ini { get; }
    ITfrmGUIBtnGuiEditClickIni ITfrmGUIBtnGuiEditClickHost.Ini => Ini;
    public TestFiles Files { get; }
    ITfrmGUIBtnGuiEditClickFiles ITfrmGUIBtnGuiEditClickHost.Files => Files;
    public TestResources Resources { get; }
    ITfrmGUIBtnGuiEditClickResources ITfrmGUIBtnGuiEditClickHost.Resources => Resources;
    public TestStreams Streams { get; }
    ITfrmGUIBtnGuiEditClickStreams ITfrmGUIBtnGuiEditClickHost.Streams => Streams;
    public TestDesigner Designer { get; }
    ITfrmGUIBtnGuiEditClickDesigner ITfrmGUIBtnGuiEditClickHost.Designer => Designer;
    public string ApplicationDirectoryPrefix => "C:\\App\\";
    public List<string> EventLog { get; } = new();
}

sealed class TestUi(TestHost host, int versionIndex) : ITfrmGUIBtnGuiEditClickUi
{
    public string ImageLibraryDirectory => "D:\\Images";
    public string ResourcesDirectory => "C:\\Game\\Data";
    public string ExecutableDirectory => "C:\\App";
    public string GetUiPakFileName(int oneBasedIndex) => $"NewUI{oneBasedIndex}.PAK";
    public string GetUiPakPassword(int oneBasedIndex) => $"PW{oneBasedIndex}";
    public int ClientVersionItemIndex { get { host.EventLog.Add("ui:Version"); return versionIndex; } }
}

sealed class TestIni(List<string> eventLog) : ITfrmGUIBtnGuiEditClickIni
{
    public List<(string FileName, string Section, string Key, string Value)> Writes { get; } = new();
    public int? ThrowAtWrite { get; set; }

    public void WriteString(string fileName, string section, string key, string value)
    {
        Writes.Add((fileName, section, key, value));
        eventLog.Add($"ini:{section}.{key}");
        if (Writes.Count == ThrowAtWrite) throw new IOException("profile write failed");
    }
}

sealed class TestFiles : ITfrmGUIBtnGuiEditClickFiles
{
    public Dictionary<string, byte[]> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> ExistenceChecks { get; } = new();
    public List<string> OpenedPaths { get; } = new();
    public bool FileExists(string fileName)
    {
        ExistenceChecks.Add(fileName);
        return Files.ContainsKey(fileName);
    }
    public Stream OpenRead(string fileName)
    {
        OpenedPaths.Add(fileName);
        return new MemoryStream(Files[fileName], writable: false);
    }
}

sealed class TestResources : ITfrmGUIBtnGuiEditClickResources
{
    public Dictionary<(string Name, string Type), byte[]> Resources { get; } = new();
    public List<(string Name, string Type)> OpenedResources { get; } = new();
    public Stream? OpenUiResource(string resourceName, string resourceType)
    {
        OpenedResources.Add((resourceName, resourceType));
        return Resources.TryGetValue((resourceName, resourceType), out byte[]? bytes)
            ? new MemoryStream(bytes, writable: false)
            : null;
    }
}

sealed class TestStreams : ITfrmGUIBtnGuiEditClickStreams
{
    public MemoryStream?[] Slots { get; } = Enumerable.Range(0, 6).Select(_ => new MemoryStream()).ToArray();
    public MemoryStream? GetStream(int zeroBasedIndex) => Slots[zeroBasedIndex];
}

sealed class TestDesigner(TestStreams streams, List<string> eventLog) : ITfrmGUIBtnGuiEditClickDesigner
{
    public List<(int Slot, long Position, byte[] InitialBytes)> Calls { get; } = new();

    public void ShowDlg(Stream document)
    {
        int slot = Array.FindIndex(streams.Slots, item => ReferenceEquals(item, document));
        eventLog.Add("designer:ShowDlg");
        long position = document.Position;
        byte[] bytes = new byte[checked((int)document.Length)];
        document.ReadExactly(bytes);
        Calls.Add((slot, position, bytes));
        document.Position = 0;
        document.Write([0x45, 0x44]); // model the in-place edit returned by ShowDlg
        document.Position = 0;
    }
}

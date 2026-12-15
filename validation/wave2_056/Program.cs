using System.Text;
using GameOfGeeM2.CSharp.MakeGameLogin;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(GuiEditController.UiName(0, false) == "Mir" && GuiEditController.UiName(2, false) == "StateWin", "legacy UI name map");
Check(GuiEditController.UiName(0, true) == "Mir205" && GuiEditController.UiName(2, true) == "StateWin205", "205 UI name map");
Check(GuiEditController.UiName(3, false) == "" && GuiEditController.UiName(0, true) == "Mir205", "invalid/default names");
Check(GuiEditController.UiStreamIndex(2, true) == 5 && GuiEditController.UiStreamIndex(1, false) == 1, "stream slot mapping");
Check(GuiEditController.HintTextRowCount == 208 && GuiEditController.HintWindowSections.Length == 14, "fixed table shape");
Check(GuiEditController.HintTextSectionName(0) == "Weight" && GuiEditController.HintTextSectionName(207) == "HintDblClickOpenBagGrid", "hint section order");

var host = new FakeHost();
host.Ini.Values[FakeIni.Key(Path.Combine(host.ApplicationDirectory, "GUI_Config.ini"), "Setup", "ImageLibrary")] = @"E:\Assets";
host.Ini.Values[FakeIni.Key(Path.Combine(host.ApplicationDirectory, "GUI_Config.ini"), "NewUI2_PAK", "FileName")] = "custom.pak";
using var controller = new GuiEditController(host, Encoding.GetEncoding(936));
controller.LoadConfiguration();
Check(controller.ImageLibraryDirectory == @"E:\Assets", "config load image directory");
Check(controller.UiFileNames[0] == "NewUI1.PAK" && controller.UiFileNames[1] == "custom.pak", "config load defaults and values");
Check(controller.UiPasswords.All(password => password == "GEEM2"), "default PAK passwords");
controller.UiPasswords[4] = "secret";
controller.SaveConfiguration();
Check(host.Ini.Values[FakeIni.Key(Path.Combine(host.ApplicationDirectory, "GUI_Config.ini"), "Setup", "ResourcesDir")] == "Resources", "shared resource directory persisted");
Check(host.Ini.Values[FakeIni.Key(Path.Combine(host.ApplicationDirectory, "GUI_Config.ini"), "NewUI5_PAK", "Password")] == "secret", "fifth password persisted");
Check(host.Ini.WriteOrder.SequenceEqual(new[]
{
    "GUI_Config.ini/Setup/ImageLibrary", "GUI_Config.ini/Setup/ResourcesDir",
    "GUI_Config.ini/NewUI1_PAK/FileName", "GUI_Config.ini/NewUI1_PAK/Password", "GUI_Config.ini/NewUI2_PAK/FileName", "GUI_Config.ini/NewUI2_PAK/Password",
    "GUI_Config.ini/NewUI3_PAK/FileName", "GUI_Config.ini/NewUI3_PAK/Password", "GUI_Config.ini/NewUI4_PAK/FileName", "GUI_Config.ini/NewUI4_PAK/Password",
    "GUI_Config.ini/NewUI5_PAK/FileName", "GUI_Config.ini/NewUI5_PAK/Password"
}), "configuration write order");

Directory.CreateDirectory(Path.Combine(host.ExecutableDirectory, "NewUI"));
string mirPath = Path.Combine(host.ExecutableDirectory, "NewUI", "Mir.ui");
File.WriteAllBytes(mirPath, [1, 2, 3, 4]);
controller.OpenUiInDesigner(0, false);
Check(host.Edits.Single().Name == "Mir" && host.Edits.Single().Kind == 0, "default designer target");
Check(host.Edits.Single().Data.SequenceEqual(new byte[] { 1, 2, 3, 4 }) && host.Edits.Single().Position == 0,
    "file precedence and stream rewind");
host.Edits.Clear();
controller.OpenUiInDesigner(0, false);
Check(host.Edits.Single().Data.SequenceEqual(new byte[] { 1, 2, 3, 4 }), "load-once only when stream empty");

host.Edits.Clear();
controller.GetUiStream(4).Write([5, 6, 7]);
controller.GetUiStream(4).Position = 2;
controller.OpenUiButton(1, 1);
Check(host.Edits.Single().Name == "MirConfigDlg205" && host.Edits.Single().Kind == 4, "205 editor and config save route");
Check(host.Edits.Single().Data.SequenceEqual(new byte[] { 5, 6, 7 }) && host.Edits.Single().Position == 0,
    "in-place document is passed from its beginning");
host.Edits.Clear();

for (int slot = 0; slot < 6; slot++)
{
    controller.GetUiStream(slot).SetLength(0);
    controller.GetUiStream(slot).Position = 0;
    controller.GetUiStream(slot).Write([(byte)(slot + 1)]);
}
controller.SaveAllUiFiles();
string[] expectedFiles = ["Mir.ui", "MirConfigDlg.ui", "StateWin.ui", "Mir205.ui", "MirConfigDlg205.ui", "StateWin205.ui"];
Check(GuiEditController.GetUiFileSaveSequence().Select(item => item.StreamSlot).SequenceEqual(Enumerable.Range(0, 6)), "stream slots saved in source order");
Check(expectedFiles.All(name => File.ReadAllBytes(Path.Combine(host.ExecutableDirectory, "NewUI", name)).Length == 1),
    "UI stream files saved");

string emptyPath = Path.Combine(host.TempRoot, "empty", "no.ui");
Check(!GuiEditController.SaveUiStream(new MemoryStream(), emptyPath) && !File.Exists(emptyPath), "empty stream is omitted");
host.ResourceData["MirConfigDlg"] = [42, 43];
File.Delete(Path.Combine(host.ExecutableDirectory, "NewUI", "MirConfigDlg.ui"));
controller.GetUiStream(1).SetLength(0);
controller.OpenUiInDesigner(1, false);
Check(host.Edits.Single().Name == "MirConfigDlg" && host.Edits.Single().Data.SequenceEqual(new byte[] { 42, 43 }),
    "resource fallback only when no document file exists: " + host.Edits.Single().Name + ":" + string.Join(",", host.Edits.Single().Data));

var hintWindow = new byte[GuiEditController.HintWindowRows * GuiEditController.HintWindowRecordSize];
var hintText = new byte[GuiEditController.HintTextRows * GuiEditController.HintTextRecordSize];
for (int row = 0; row < GuiEditController.HintWindowRows; row++) hintWindow[row * 96] = (byte)row;
for (int row = 0; row < GuiEditController.HintTextRows; row++) hintText[row * 82] = (byte)(row % 3);
controller.LoadHintTables(hintWindow, hintText);
var windowNode = controller.CreateHintWindowNode(2);
Check(windowNode.Length == 96 && windowNode[0] == 2, "96-byte node copy");
controller.SetHintWindowChecked(2, windowNode, false);
Check(windowNode[2] == 0 && controller.HintTextSaveEnabled, "check state updates record and dirty flag");
windowNode[4] = 1;
controller.ToggleHintWindowIcon(2, windowNode);
Check(windowNode[4] == 0, "node click toggles icon flag");
var textNode = controller.CreateHintTextNode(0);
controller.RestoreHintText(textNode, HintTextStyle.Ask);
Check(controller.ReadHintText(textNode) == GuiEditController.AskHintTexts[0], "ASK default short string restore");
controller.RestoreHintText(textNode, HintTextStyle.Old);
Check(controller.ReadHintText(textNode) == "重量<$v>", "old default short string restore");
controller.MoveHintWindowRow(0, 2);
Check(controller.HintWindowTable[2 * 96] == 0, "record reordering");
var windowNodes = Enumerable.Range(0, 14).Select(controller.CreateHintWindowNode).ToList();
var textNodes = Enumerable.Range(0, 208).Select(controller.CreateHintTextNode).ToList();
controller.RestoreHintText(textNodes[3], HintTextStyle.Default);
controller.SaveHintTables(windowNodes, textNodes);
Check(host.Ini.WriteOrder.Count(row => row.StartsWith("ItemHintText.ini/", StringComparison.Ordinal)) == 416 &&
      host.Ini.WriteOrder.Count(row => row.StartsWith("ItemHint.ini/", StringComparison.Ordinal)) == 98,
    "table write-back field counts");
Check(host.Ini.WriteOrder[^3].StartsWith("ItemHint.ini/", StringComparison.Ordinal) && !controller.HintTextSaveEnabled,
    "save order and dirty reset");
Check(host.Ini.Values[FakeIni.Key(Path.Combine(host.ApplicationDirectory, "ItemHintText.ini"), "Quality", "HintText")] == "品质: <$v>",
    "hint text INI record written with CP936 decoding");
controller.MarkResourcesChanged();
Check(host.ResourcesChanged, "shared resource changed flag");

host.ResourceData["Mir"] = [77, 78];
controller.GetUiStream(0).SetLength(0);
controller.GetUiStream(0).Write([99]);
Check(controller.RestoreAllUiFiles(), "restore confirmation accepted");
controller.GetUiStream(0).Position = 0;
Check(controller.GetUiStream(0).ReadByte() == 77 && controller.GetUiStream(0).ReadByte() == 78, "default resource restored to UI stream");
host.Edits.Clear();
string jsyPath = Path.Combine(host.ExecutableDirectory, "NewUI", "JSY.ini");
File.WriteAllBytes(jsyPath, [10, 11]);
controller.OpenJsyDesigner();
Check(host.Edits.Single().Name == "JSY" && host.Edits.Single().Kind == -1 &&
      host.Edits.Single().Data.SequenceEqual(new byte[] { 10, 11 }) && host.Edits.Single().Position == 0,
    "JSY stream editor boundary and path loading");

Console.WriteLine("GuiEdit behavior checks passed.");

sealed class FakeIni : IGuiEditIniStore
{
    public Dictionary<(string File, string Section, string Key), string> Values { get; } = [];
    public List<string> WriteOrder { get; } = [];
    public static (string File, string Section, string Key) Key(string file, string section, string key) =>
        (Path.GetFullPath(file).ToUpperInvariant(), section.ToUpperInvariant(), key.ToUpperInvariant());
    public string ReadString(string fileName, string section, string key, string defaultValue) =>
        Values.GetValueOrDefault(Key(fileName, section, key), defaultValue);
    public void WriteString(string fileName, string section, string key, string value)
    {
        Values[Key(fileName, section, key)] = value;
        WriteOrder.Add(Path.GetFileName(fileName) + "/" + section + "/" + key);
    }
}

sealed class FakeHost : IGuiEditHost
{
    public string TempRoot { get; } = Path.Combine(Path.GetTempPath(), "gxx-guiedit-wave2-056-" + Guid.NewGuid().ToString("N"));
    public string ApplicationDirectory => Path.Combine(TempRoot, "app") + Path.DirectorySeparatorChar;
    public string ExecutableDirectory => Path.Combine(TempRoot, "exe");
    public string ResourcesDirectory => "Resources";
    public FakeIni Ini { get; } = new();
    IGuiEditIniStore IGuiEditHost.Ini => Ini;
    public List<(string Name, int Kind, byte[] Data, long Position)> Edits { get; } = [];
    public List<string> SavedUiOrder { get; } = [];
    public Dictionary<string, byte[]> ResourceData { get; } = [];
    public bool ResourcesChanged { get; private set; }
    public FakeHost() { Directory.CreateDirectory(ApplicationDirectory); Directory.CreateDirectory(ExecutableDirectory); }
    public bool EditUiDocument(string documentName, int interfaceKind, Stream document)
    {
        long initialPosition = document.Position;
        using var copy = new MemoryStream();
        document.CopyTo(copy);
        Edits.Add((documentName, interfaceKind, copy.ToArray(), initialPosition));
        return true;
    }
    public bool TryLoadDefaultUiResource(string documentName, out byte[] data) => ResourceData.TryGetValue(documentName, out data!);
    public bool Confirm(string title, string message) => true;
    public string? SelectImageLibraryDirectory(string currentDirectory) => currentDirectory;
    public void RefreshMainConfiguration() { }
    public void MarkResourcesChanged() => ResourcesChanged = true;
    public void Dispose() { try { Directory.Delete(TempRoot, recursive: true); } catch { } }
}

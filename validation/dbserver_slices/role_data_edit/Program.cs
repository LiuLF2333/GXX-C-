using System.Reflection;
using GameOfGeeM2.CSharp.DBServer;

Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);

CheckHumanSaveDelegation();
CheckHeroSaveDelegation();
CheckCancelledFileOperations();
CheckExportCodecContract();
CheckImportCodecContractAndIdentityPreservation();
Console.WriteLine("DBServer role data editor checks passed (packed record codec remains host-owned).");

static void CheckHumanSaveDelegation()
{
    var data = new HumanRoleData { Account = "acct", CharacterName = "hero", CurrentMap = "old", Level = 5 };
    var host = new TestHost();
    var form = NewForm(41, data, host);
    SetText(form, "CurrentMap", "  new-map  ");
    SetText(form, "CurrentX", "12");
    SetText(form, "CurrentY", "70000"); // invalid Delphi word input maps to zero
    SetText(form, "Level", "19");
    SetText(form, "Gold", "4294967295");
    var characterName = GetTextControl(form, "CharacterName");
    var account = GetTextControl(form, "Account");
    Check(characterName.ReadOnly && account.ReadOnly, "Character name and account editors are read-only like the Delphi DFM.");
    characterName.Text = "ignored-name";
    account.Text = "ignored-account";
    SetGridCell(form, "_uGrid", 0, 1, "23");
    SetGridCell(form, "_tGrid", 0, 1, "text-value");

    var pages = GetPages(form);
    Check(pages.TabPages.Cast<TabPage>().Any(page => page.Text == "U变量") && pages.TabPages.Cast<TabPage>().Any(page => page.Text == "T变量"),
        "Human edit mode exposes the U/T variable tabs.");

    Invoke(form, "SaveClicked");
    Check(host.Persistence.Calls.SequenceEqual(["human"]), "Human save delegates once to the human persistence method.");
    Check(host.Persistence.Id == 41 && ReferenceEquals(host.Persistence.Saved, data), "Save forwards the editor id and same edited record.");
    Check(data.CurrentMap == "new-map" && data.CurrentX == 12 && data.CurrentY == 0 && data.Level == 19 && data.Gold == uint.MaxValue,
        "Save pulls and normalizes the displayed values before persistence.");
    Check(data.CharacterName == "hero" && data.Account == "acct", "Save does not write back character name or account fields.");
    Check(data.UValues[0] == 23 && data.TValues[0] == "text-value", "Human save pulls variable grid edits before persistence.");
    Check(host.Events.SequenceEqual(["save-human", "message"]), "Save calls persistence before showing its result.");
    Check(host.Dialogs.Messages.Count == 1 && host.Dialogs.Messages[0].Contains("成功", StringComparison.Ordinal), "Save reports the persistence result through the dialog boundary.");
    form.Dispose();
}

static void CheckHeroSaveDelegation()
{
    var data = new HeroRoleData { Account = "hero-account", CharacterName = "blade", Level = 2 };
    var host = new TestHost();
    var form = NewForm(52, data, host);
    var characterName = GetTextControl(form, "CharacterName");
    var account = GetTextControl(form, "Account");
    Check(characterName.ReadOnly && account.ReadOnly, "Hero character name and account editors are read-only like the Delphi DFM.");
    Check(account.Text.Length == 0, "Hero edit leaves the account field blank, matching the commented Delphi assignment.");
    characterName.Text = "ignored-blade";
    account.Text = "ignored-hero-account";
    var pages = GetPages(form);
    Check(!pages.TabPages.Cast<TabPage>().Any(page => page.Text is "U变量" or "T变量"),
        "Hero edit mode hides the U/T variable tabs like Delphi.");
    SetText(form, "Level", "8");
    Invoke(form, "SaveClicked");
    Check(host.Persistence.Calls.SequenceEqual(["hero"]) && host.Persistence.Id == 52, "Hero save delegates to the hero persistence method with the selected id.");
    Check(ReferenceEquals(host.Persistence.Saved, data) && data.Level == 8, "Hero save passes the edited hero instance after pulling fields.");
    Check(data.CharacterName == "blade" && data.Account == "hero-account", "Hero save does not write back character name or account fields.");
    Check(host.Events.SequenceEqual(["save-hero", "message"]), "Hero save calls persistence before showing its result.");
    form.Dispose();
}

static void CheckCancelledFileOperations()
{
    var data = new HumanRoleData { Account = "account", CharacterName = "before", CurrentMap = "original" };
    var host = new TestHost();
    host.Dialogs.SaveResult = DialogResult.Cancel;
    host.Dialogs.OpenResult = DialogResult.Cancel;
    var form = NewForm(2, data, host);
    SetText(form, "CurrentMap", "  edited-before-export ");
    Invoke(form, "ExportClicked");
    Check(data.CurrentMap == "edited-before-export" && host.Codec.WriteCalls == 0,
        "Export pulls editor state before asking for a path, and cancel skips codec write.");
    Check(host.Events.SequenceEqual(["save-dialog"]), "Cancelled export stops after file selection.");

    SetText(form, "CurrentMap", "discard-on-import-cancel");
    Invoke(form, "ImportClicked");
    Check(data.CurrentMap == "edited-before-export" && host.Codec.ReadCalls == 0,
        "Import cancel leaves the current model unchanged and skips codec read.");
    Check(host.Events.SequenceEqual(["save-dialog", "open-dialog"]), "Cancelled import stops after file selection.");
    Check(host.Dialogs.SaveFileNames.SequenceEqual(["before"]) && host.Dialogs.OpenFileNames.SequenceEqual(["before"]),
        "Both file dialogs receive the current character name.");
    form.Dispose();
}

static void CheckImportCodecContractAndIdentityPreservation()
{
    string path = Path.Combine(Path.GetTempPath(), $"role-edit-{Guid.NewGuid():N}.hum");
    File.WriteAllBytes(path, [0x11, 0x22, 0x33]);
    try
    {
        var current = new HumanRoleData { Account = "keep-account", CharacterName = "keep-name", DearName = "keep-dear", HeroName = "keep-hero", DeputyHeroName = "keep-deputy", CurrentMap = "before" };
        var replacement = new HumanRoleData { Account = "import-account", CharacterName = "import-name", DearName = "import-dear", HeroName = "import-hero", DeputyHeroName = "import-deputy", CurrentMap = "imported", Level = 88, NativeRecord = new object() };
        var host = new TestHost();
        host.Dialogs.OpenResult = DialogResult.OK;
        host.Dialogs.OpenPath = path;
        host.Codec.ReadResult = replacement;
        var form = NewForm(9, current, host);

        Invoke(form, "ImportClicked");
        Check(host.Codec.ReadCalls == 1 && host.Codec.ReadKind == RoleDataKind.Human,
            "Import asks the packed-record codec to read the human record kind once.");
        Check(host.Codec.ReadBytes.SequenceEqual(new byte[] { 0x11, 0x22, 0x33 }), "Import supplies the selected file stream to the codec.");
        Check(host.Events.SequenceEqual(["open-dialog", "read", "message"]), "Import selects a file, delegates to the codec, then reports success.");
        Check(ReferenceEquals(GetData(form), replacement) && ReferenceEquals(replacement.NativeRecord, host.Codec.ExpectedNativeRecord),
            "The codec-returned record, including its opaque native packed record, becomes the edited data.");
        Check(replacement.Account == "keep-account" && replacement.CharacterName == "keep-name" && replacement.DearName == "keep-dear" && replacement.HeroName == "keep-hero" && replacement.DeputyHeroName == "keep-deputy",
            "Import preserves the existing account, role name and linked human names.");
        Check(replacement.CurrentMap == "imported" && replacement.Level == 88 && host.Dialogs.Messages.Single().Contains("成功", StringComparison.Ordinal),
            "Import retains codec data fields and reports success.");
        form.Dispose();
    }
    finally { File.Delete(path); }
}

static void CheckExportCodecContract()
{
    string path = Path.Combine(Path.GetTempPath(), $"role-edit-export-{Guid.NewGuid():N}.hum");
    try
    {
        var data = new HeroRoleData { Account = "acct", CharacterName = "exported", CurrentMap = "before", Level = 4 };
        var host = new TestHost();
        host.Dialogs.SaveResult = DialogResult.OK;
        host.Dialogs.SavePath = path;
        var form = NewForm(12, data, host);
        SetText(form, "CurrentMap", "after");
        SetText(form, "Level", "17");

        Invoke(form, "ExportClicked");
        Check(host.Codec.WriteCalls == 1 && host.Codec.WriteKind == RoleDataKind.Hero && ReferenceEquals(host.Codec.Written, data),
            "Export delegates the selected hero record and kind once to the packed-record codec.");
        Check(host.Codec.MapAtWrite == "after" && data.Level == 17, "Export pulls editor changes before codec delegation.");
        Check(File.ReadAllBytes(path).SequenceEqual(new byte[] { 0xC1, 0xD2 }), "Codec receives the selected output stream.");
        Check(host.Events.SequenceEqual(["save-dialog", "write", "message"]), "Export selects a path, delegates to the codec, then reports success.");
        Check(host.Dialogs.Messages.Single().Contains("成功", StringComparison.Ordinal), "Export reports successful codec completion.");
        form.Dispose();
    }
    finally { if (File.Exists(path)) File.Delete(path); }
}

static RoleDataEditForm NewForm(int id, RoleCharacterData data, TestHost host)
{
    var ctor = typeof(RoleDataEditForm).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
        [typeof(int), typeof(RoleCharacterData), typeof(RoleDataEditServices)], null)
        ?? throw new InvalidOperationException("RoleDataEditForm constructor was not found.");
    return (RoleDataEditForm)ctor.Invoke([id, data, new RoleDataEditServices { Persistence = host.Persistence, BinaryCodec = host.Codec, Dialogs = host.Dialogs }]);
}

static void Invoke(RoleDataEditForm form, string method) =>
    (typeof(RoleDataEditForm).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"Form callback {method} was not found."))
    .Invoke(form, [null, EventArgs.Empty]);

static void SetText(RoleDataEditForm form, string key, string value)
{
    if (TryGetTextControl(form, key, out var textBox))
    {
        textBox.Text = value;
        return;
    }

    var numberField = typeof(RoleDataEditForm).GetField("_numbers", BindingFlags.Instance | BindingFlags.NonPublic)!;
    var numbers = (Dictionary<string, NumericUpDown>)numberField.GetValue(form)!;
    if (numbers.TryGetValue(key, out var number) && decimal.TryParse(value, out var parsed))
    {
        number.Value = Math.Clamp(parsed, number.Minimum, number.Maximum);
        return;
    }

    throw new InvalidOperationException($"Editor control {key} was not found.");
}

static TextBox GetTextControl(RoleDataEditForm form, string key) =>
    TryGetTextControl(form, key, out var textBox) ? textBox : throw new InvalidOperationException($"Text editor {key} was not found.");

static bool TryGetTextControl(RoleDataEditForm form, string key, out TextBox textBox)
{
    var field = typeof(RoleDataEditForm).GetField("_text", BindingFlags.Instance | BindingFlags.NonPublic)!;
    var controls = (Dictionary<string, TextBox>)field.GetValue(form)!;
    return controls.TryGetValue(key, out textBox!);
}

static TabControl GetPages(RoleDataEditForm form) =>
    (TabControl)typeof(RoleDataEditForm).GetField("_pages", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;

static void SetGridCell(RoleDataEditForm form, string fieldName, int row, int column, string value)
{
    var grid = (DataGridView)typeof(RoleDataEditForm).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;
    grid.Rows[row].Cells[column].Value = value;
}

static RoleCharacterData GetData(RoleDataEditForm form) =>
    (RoleCharacterData)typeof(RoleDataEditForm).GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class TestHost
{
    public List<string> Events { get; } = new();
    public RecordingPersistence Persistence { get; }
    public RecordingCodec Codec { get; }
    public RecordingDialogs Dialogs { get; }
    public TestHost()
    {
        Persistence = new RecordingPersistence(Events);
        Codec = new RecordingCodec(Events);
        Dialogs = new RecordingDialogs(Events);
    }
}

sealed class RecordingPersistence : IRoleDataPersistence
{
    private readonly List<string> _events;
    public RecordingPersistence(List<string> events) => _events = events;
    public List<string> Calls { get; } = new();
    public int Id { get; private set; }
    public RoleCharacterData? Saved { get; private set; }
    public bool SaveHuman(int id, HumanRoleData data) { Calls.Add("human"); _events.Add("save-human"); Id = id; Saved = data; return true; }
    public bool SaveHero(int id, HeroRoleData data) { Calls.Add("hero"); _events.Add("save-hero"); Id = id; Saved = data; return true; }
}

sealed class RecordingCodec : IRoleDataBinaryCodec
{
    private readonly List<string> _events;
    public RecordingCodec(List<string> events) => _events = events;
    public int WriteCalls { get; private set; }
    public RoleDataKind? WriteKind { get; private set; }
    public RoleCharacterData? Written { get; private set; }
    public string? MapAtWrite { get; private set; }
    public int ReadCalls { get; private set; }
    public RoleDataKind? ReadKind { get; private set; }
    public RoleCharacterData ReadResult { get; set; } = new HumanRoleData();
    public object ExpectedNativeRecord { get; } = new();
    public byte[] ReadBytes { get; private set; } = [];
    public void Write(Stream destination, RoleDataKind kind, RoleCharacterData data)
    {
        WriteCalls++;
        _events.Add("write");
        WriteKind = kind;
        Written = data;
        MapAtWrite = data.CurrentMap;
        destination.Write(new byte[] { 0xC1, 0xD2 });
    }
    public RoleCharacterData Read(Stream source, RoleDataKind kind)
    {
        ReadCalls++;
        _events.Add("read");
        ReadKind = kind;
        using var copy = new MemoryStream();
        source.CopyTo(copy);
        ReadBytes = copy.ToArray();
        if (ReadResult is HumanRoleData human) human.NativeRecord = ExpectedNativeRecord;
        return ReadResult;
    }
}

sealed class RecordingDialogs : IRoleDataEditDialogs
{
    private readonly List<string> _events;
    public RecordingDialogs(List<string> events) => _events = events;
    public DialogResult SaveResult { get; set; } = DialogResult.Cancel;
    public DialogResult OpenResult { get; set; } = DialogResult.Cancel;
    public string SavePath { get; set; } = "";
    public string OpenPath { get; set; } = "";
    public List<string> SaveFileNames { get; } = new();
    public List<string> OpenFileNames { get; } = new();
    public List<string> Messages { get; } = new();
    public DialogResult ShowSaveFileDialog(IWin32Window? owner, string fileName, out string path)
    { _events.Add("save-dialog"); SaveFileNames.Add(fileName); path = SavePath; return SaveResult; }
    public DialogResult ShowOpenFileDialog(IWin32Window? owner, string fileName, out string path)
    { _events.Add("open-dialog"); OpenFileNames.Add(fileName); path = OpenPath; return OpenResult; }
    public void ShowMessage(IWin32Window? owner, string message, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
    { _events.Add("message"); Messages.Add(message); }
}

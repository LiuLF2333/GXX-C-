using System.Buffers.Binary;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);

string root = FindRoot();
CheckManifest(root);
CheckSourceEvidence(root);
CheckHumanInfoModel();
CheckIdSrvClientProtocol();
CheckInterMsgClient();
CheckInterServerMsg();
CheckItemSetController();
Console.WriteLine("Wave13 manifest_047 Delphi coverage passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"FAILED: {message}; expected {expected}, got {actual}");
}

static string FindRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "M2Engine", "Forms", "HumanInfo.pas")) &&
            File.Exists(Path.Combine(directory.FullName, "CSharpPort", "validation", "wave11", "audit-assignments.json")))
            return directory.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate the GameOfGeeM2 source root.");
}

static void CheckManifest(string root)
{
    string manifestPath = Path.Combine(root, "CSharpPort", "validation", "wave11", "audit-assignments.json");
    using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
    JsonElement task = manifest.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "047");
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["M2Engine\\Forms\\HumanInfo.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\HumanInfo.cs",
        ["M2Engine\\Forms\\IdSrvClient.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\IdSrvClient.cs",
        ["M2Engine\\Forms\\InterMsgClient.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\InterMsgClient.cs",
        ["M2Engine\\Forms\\InterServerMsg.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\InterServerMsg.cs",
        ["M2Engine\\Forms\\ItemSet.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\ItemSet.cs"
    };
    JsonElement[] assigned = task.GetProperty("files").EnumerateArray().ToArray();
    Check(assigned.Length == expected.Count, "manifest task 047 lists the five assigned sources");
    foreach (JsonElement file in assigned)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string? candidate), $"manifest task 047 source is expected: {source}");
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray().Select(item => item.GetString()!).ToArray();
        Check(candidates.SequenceEqual([candidate]), $"manifest candidate is exact for {source}");
        Check(File.Exists(Path.Combine(root, candidate!.Replace('\\', Path.DirectorySeparatorChar))),
            $"staged candidate exists: {candidate}");
    }
}

static void CheckSourceEvidence(string root)
{
    string Read(string relative) => File.ReadAllText(Path.Combine(root, relative)).Replace("\r\n", "\n", StringComparison.Ordinal);
    string human = Read("M2Engine/Forms/HumanInfo.pas");
    string humanPort = Read("CSharpPort/staged/M2Engine/Forms/HumanInfo.cs");
    Check(human.Contains("FVarUChanged: array [0 .. 499] of Boolean", StringComparison.Ordinal) &&
          human.Contains("FVarTChanged: array [0 .. 499] of Boolean", StringComparison.Ordinal) &&
          human.Contains("procedure TfrmHumanInfo.btnSaveUClick", StringComparison.Ordinal) &&
          humanPort.Contains("new bool[500]", StringComparison.Ordinal) &&
          humanPort.Contains("SaveVariables", StringComparison.Ordinal),
        "HumanInfo keeps four 500-entry dirty arrays and variable-save behavior");

    string id = Read("M2Engine/Forms/IdSrvClient.pas");
    string idPort = Read("CSharpPort/staged/M2Engine/Forms/IdSrvClient.cs");
    string protocol = Read("Common/Common.pas");
    string records = Read("Common/Grobal2.pas");
    Check(id.Contains("procedure IDSocketThread(ThreadInfo: pTThreadInfo); stdcall", StringComparison.Ordinal) &&
          id.Contains("function TFrmIDSoc.GetAdmissionEx", StringComparison.Ordinal) &&
          idPort.Contains("public IdSessionInfo? GetAdmissionEx", StringComparison.Ordinal) &&
          idPort.Contains("public static string Encode6Bit", StringComparison.Ordinal) &&
          protocol.Contains("SS_OPENSESSION = 1000", StringComparison.Ordinal) &&
          protocol.Contains("SS_CHANGEACCOUNTINFO = 1135", StringComparison.OrdinalIgnoreCase) &&
          records.Contains("TAccountInfo2 = packed record", StringComparison.Ordinal) &&
          records.Contains("AccountName: string[14]", StringComparison.Ordinal) &&
          records.Contains("L2Password: string[20]", StringComparison.Ordinal),
        "IdSrvClient APIs, protocol values, and packed account record match Delphi declarations");

    string interClient = Read("M2Engine/Forms/InterMsgClient.pas");
    string interClientPort = Read("CSharpPort/staged/M2Engine/Forms/InterMsgClient.cs");
    Check(interClient.Contains("if MyGetTickCount - dw2D4Tick > 20 * 1000", StringComparison.Ordinal) &&
          interClient.Contains("SS_214: ;", StringComparison.Ordinal) &&
          interClientPort.Contains("> 20_000", StringComparison.Ordinal) &&
          interClientPort.Contains("ParseCompleteFrames", StringComparison.Ordinal),
        "InterMsgClient keeps the strict reconnect threshold and empty message dispatch");

    string interServer = Read("M2Engine/Forms/InterServerMsg.pas");
    string interServerPort = Read("CSharpPort/staged/M2Engine/Forms/InterServerMsg.cs");
    Check(interServer.Contains("SrvArray: array[0..9]", StringComparison.Ordinal) &&
          interServer.Contains("if (nC <= High(SrvArray))", StringComparison.Ordinal) &&
          interServerPort.Contains("SlotCount = 10", StringComparison.Ordinal) &&
          interServerPort.Contains("MsgServerClientConnect", StringComparison.Ordinal),
        "InterServerMsg keeps ten slots and source connection/read callbacks");

    string item = Read("M2Engine/Forms/ItemSet.pas");
    string itemPort = Read("CSharpPort/staged/M2Engine/Forms/ItemSet.cs");
    Check(item.Contains("procedure TfrmItemSet.ButtonItemSetSaveClick", StringComparison.Ordinal) &&
          item.Contains("procedure TfrmItemSet.ButtonNewAbilSaveClick", StringComparison.Ordinal) &&
          Read("CSharpPort/staged/M2Engine/Forms/ItemSetCatalog.cs").Contains("NewAbilityTypeCount = 25", StringComparison.Ordinal) &&
          Read("CSharpPort/staged/M2Engine/Forms/ItemSetCatalog.cs").Contains("NewAbilityAttributeCount = 26", StringComparison.Ordinal),
        "ItemSet keeps the four save paths and 25 by 26 new-ability matrix");
}

static void CheckHumanInfoModel()
{
    var bonus = new HumanInfoBonusAbilities { Dc = 1, Mc = 2, Sc = 3, Ac = 4, Mac = 5, Hp = 6, Mp = 7, Hit = 8, Speed = 9, X2 = 10 };
    Equal(55, bonus.Total, "HumanInfo bonus total sums all ten source fields");
    var definition = new HumanInfoItemDefinition("刀", 1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
    Equal("刀", definition.Name, "HumanInfo item definition preserves item name");
    using var form = new HumanInfoForm(new HumanContext());
    Equal("角色信息", form.Text, "HumanInfo form caption");
    Check(form.Controls.OfType<TabControl>().Single().TabPages.Count == 4,
        "HumanInfo form builds base, stats, items, and variable pages");
}

static void CheckIdSrvClientProtocol()
{
    byte[] bytes = [0, 1, 2, 63, 64, 127, 128, 255];
    string encoded = IdSrvClient.Encode6Bit(bytes);
    Check(encoded.Length > 0, "IdSrvClient six-bit encoding produces text");
    Check(IdSrvClient.Decode6Bit(encoded).SequenceEqual(bytes), "IdSrvClient six-bit round trip");
    Equal(218, AccountInfo2.PackedSize, "TAccountInfo2 packed Win32 size");
    var host = new IdHost();
    using var client = new IdSrvClient(host);
    var account = new AccountInfo2
    {
        PlayObjectToken = 0x0102030405060708,
        NpcToken = 0x1112131415161718,
        AccountName = "A", Password = "B", UserName = "C", BirthDay = "D",
        Questions1 = "E", Answers1 = "F", Questions2 = "G", Answers2 = "H",
        MobilePhone = "I", Mail = "J", Level2Password = "K"
    };
    byte[] actual = (byte[])typeof(IdSrvClient).GetMethod("SerializeAccountInfo", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(client, [account])!;
    byte[] expected = new byte[218];
    BinaryPrimitives.WriteInt64LittleEndian(expected, account.PlayObjectToken);
    BinaryPrimitives.WriteInt64LittleEndian(expected.AsSpan(8), account.NpcToken);
    int offset = 16;
    foreach ((string value, int capacity) in new[]
    {
        ("A", 14), ("B", 10), ("C", 20), ("D", 10), ("E", 20), ("F", 12),
        ("G", 20), ("H", 12), ("I", 13), ("J", 40), ("K", 20)
    })
    {
        expected[offset++] = 1;
        expected[offset++] = (byte)value[0];
        offset += capacity - 1;
    }
    Check(actual.SequenceEqual(expected), "IdSrvClient serializes Delphi Int64 pointers and packed short strings");
    Equal(0, client.GetSessionCount(), "IdSrvClient starts with no sessions");
    Check(client.GetAdmission("missing", "127.0.0.1", 7, out int mode, out int payment) is null && mode == 0 && payment == 0,
        "missing admission returns null and zero outputs");
}

static void CheckInterMsgClient()
{
    var host = new MsgHost();
    var socket = new MsgSocket();
    var client = new InterMsgClient(host, socket);
    client.ConnectMsgServer();
    Check(!socket.Active && socket.Address == "10.2.3.4" && socket.Port == 4900,
        "InterMsgClient snapshots endpoint while inactive");
    socket.Connected = true;
    client.OnRead("(200/60");
    client.Run();
    Equal("(200/60", client.PendingText, "InterMsgClient retains incomplete frame");
    client.OnRead("/ignored)(214/61)");
    client.Run();
    Equal(0, client.PendingText.Length, "InterMsgClient consumes complete frames");
    Check(host.Decoded.SequenceEqual(["60", "61"]), "InterMsgClient decodes each complete frame");
    socket.Connected = false;
    host.Tick = 20_000; client.Run();
    Check(!socket.Active, "InterMsgClient waits for strictly more than 20 seconds");
    host.Tick = 20_001; client.Run();
    Check(socket.Active, "InterMsgClient retries after 20 seconds");
    var parsed = InterMsgClient.ParseCompleteFrames("noise(202/x/tail)(214/60)rest", value => value == "x" ? "bad" : value, out string remainder);
    Check(parsed.Count == 2 && parsed[0].DecodedValue == -1 && parsed[1].MessageType == 214 && remainder == "rest",
        "InterMsgClient parser preserves source token and remainder behavior");
}

static void CheckInterServerMsg()
{
    var host = new ServerHost();
    using var form = new TFrmSrvMsg(host);
    Check(form.Slots.Count == 10 && form.Slots.All(slot => slot.Socket is null), "InterServerMsg creates ten empty slots");
    var socket = new ServerSocket { Incoming = "abc" };
    form.MsgServerClientConnect(socket);
    Equal(9, socket.Index, "InterServerMsg source loop leaves final slot index");
    form.MsgServerClientRead(socket);
    Equal("abc", form.Slots[9].BufferedText, "InterServerMsg appends received text");
    form.SendSocketMsg("notice");
    Check(socket.Sent.Count == 10 && socket.Sent.All(text => text == "(notice)"), "InterServerMsg broadcasts to all populated slots");
    form.MsgServerClientDisconnect(socket);
    Check(form.Slots.All(slot => slot.Socket is null), "InterServerMsg disconnect clears matching slots");
}

static void CheckItemSetController()
{
    var host = new ItemHost();
    var controller = new ItemSetController(host);
    host.Modal = current =>
    {
        Check(current.IsOpened && !current.IsModified, "ItemSet Open clears dirty state");
        Check(current.ChangeControl("EditItemExpRate", 9), "ItemSet scalar edit is accepted");
        current.Save(ItemSetSaveGroup.Basic);
        Check(host.Writes.Any(write => write.Key == "ItemExpRate" && write.Value == 9), "ItemSet basic save writes mapped key");
        current.SelectNewAbilityType(24);
        Check(current.ChangeNewAbilityAttribute(25, true), "ItemSet selected new-ability attribute is accepted");
        current.ChangeNewAbilityValue("AddValueMaxLimit2", 22);
        current.Save(ItemSetSaveGroup.NewAbilities);
        Check(host.Writes.Count(write => write.Key.StartsWith("ItemNewAbil", StringComparison.Ordinal)) >= 25 * 26,
            "ItemSet new-ability save emits the complete attribute matrix");
    };
    controller.Open();
    Check(!controller.IsOpened, "ItemSet Open returns from modal host");
}

sealed class HumanContext : IHumanInfoContext
{
    public uint TickCount => 0;
    public int MaximumLevelMode => 0;
    public int MaximumNgLevel => 0;
    public bool LogGold => false;
    public bool LogGameGold => false;
    public bool LogGamePoint => false;
    public HumanInfoItemDefinition? GetStandardItem(ushort index) => null;
    public HumanInfoItemDefinition ApplyItemAddValue(HumanInfoUserItem item, HumanInfoItemDefinition definition) => definition;
    public void RecordChange(string kind, string name, object newValue, object oldValue, IHumanInfoObject target, string details) { }
    public void RefreshNameColor(IHumanInfoSmartTarget target) { }
    public void GameGoldChanged(IHumanInfoPlayer player) { }
    public void NewGamePointChanged(IHumanInfoPlayer player) { }
    public void SendGameGlory(IHumanInfoPlayer player) { }
    public void NotifyAbilityChanged(IHumanInfoSmartTarget target) { }
    public void LevelUp(IHumanInfoSmartTarget target) { }
    public void NgLevelUp(IHumanInfoSmartTarget target) { }
}

sealed class IdHost : IIdSrvClientHost
{
    public bool IsTestServer => false;
    public bool ViewAdmissionFailure => false;
    public string ServerName => "test";
    public int ServerIndex => 1;
    public int TotalHumanCount { private get; set; }
    public void SetConnected(bool connected) { }
    public void WriteLog(string message) { }
    public void KickUser(string account, int sessionId) { }
    public void HumanExpire(string account) { }
    public void SetServerLoad(int currentMonthly, int lastMonthly, int totalUsage, int grossTotal, int grossReset) { }
    public IIdSrvPlayer? GetPlayObjectByUserName(string userName) => null;
    public IIdSrvPlayer? ResolvePlayObject(long nativeToken) => null;
    public IIdSrvNpc? ResolveNpc(long nativeToken) => null;
}

sealed class MsgHost : IInterMsgClientHost
{
    public string MessageServerAddress => "10.2.3.4";
    public int MessageServerPort => 4900;
    public uint Tick { get; set; }
    public bool IsDebuggerPresent => false;
    public List<string> Decoded { get; } = [];
    public uint GetTickCount() => Tick;
    public void TerminateApplication() { }
    public string DecodeString(string encoded) { Decoded.Add(encoded); return encoded; }
    public void WriteLog(string message) { }
}

sealed class MsgSocket : IInterMsgClientTransport
{
    public bool Connected { get; set; }
    public string Address { get; set; } = "";
    public int Port { get; set; }
    public bool Active { get; set; }
    public void SendText(string text) { }
    public void Close() => Connected = false;
}

sealed class ServerHost : IInterServerMsgHost
{
    public string MessageServerAddress => "127.0.0.1";
    public int MessageServerPort => 7000;
    public bool IsDebuggerPresent => false;
    public void SetMessageServerActive(bool active) { }
    public void SetMessageServerEndpoint(string address, int port) { }
    public void MainOutMessage(string message) { }
    public void TerminateApplication() { }
}

sealed class ServerSocket : IServerMessageSocket
{
    public bool Connected { get; set; } = true;
    public int Index { get; set; }
    public string Incoming { get; set; } = "";
    public List<string> Sent { get; } = [];
    public string ReceiveText() { string value = Incoming; Incoming = ""; return value; }
    public void SendText(string text) => Sent.Add(text);
    public void Close() => Connected = false;
}

sealed class ItemHost : IItemSetHost
{
    public Dictionary<string, object> Config { get; } = new(StringComparer.Ordinal);
    public List<(string Key, int Value)> Writes { get; } = [];
    public Action<ItemSetController>? Modal { get; set; }
    public object? ReadConfigField(string fieldName)
    {
        if (Config.TryGetValue(fieldName, out object? value)) return value;
        if (fieldName.StartsWith("ItemNewAbil[", StringComparison.Ordinal)) return false;
        return fieldName.StartsWith("bo", StringComparison.Ordinal) ? false : 0;
    }
    public void WriteConfigField(string fieldName, object value) => Config[fieldName] = value;
    public void WriteSetupInteger(string key, int value) => Writes.Add((key, value));
    public void WriteSetupBoolean(string key, bool value) => Writes.Add((key, value ? 1 : 0));
    public void SendServerConfig() { }
    public void ShowWarning(string message, string caption) { }
    public void ShowModal(ItemSetController dialog) => Modal?.Invoke(dialog);
}

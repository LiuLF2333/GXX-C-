using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

internal static class Program
{
    [STAThread]
    private static async Task Main()
    {
        TestRoleDbContracts();
        TestSelectCharacterSlots();
        TestSelectClientProtocol();
        TestRouteManager();
        TestRouteEditorPolicies();
        await TestServerClientFraming();
        Console.WriteLine("Wave13 manifest 024 Release checks passed.");
    }

    private static void TestRouteEditorPolicies()
    {
        MethodInfo ipValidator = typeof(TfrmRouteEdit).GetMethod("IsIpAddress", BindingFlags.NonPublic | BindingFlags.Static)!;
        bool IsIp(string? value) => (bool)ipValidator.Invoke(null, [value])!;
        Check(IsIp("192.168.1.2") && IsIp("$C0.$0.$2.$1") && IsIp(" +127. -0. 0. 1"),
            "RouteEdit accepts the four SysUtils integer octets supported by Delphi");
        Check(!IsIp("::1") && !IsIp("192.168.1.2 ") && !IsIp("256.1.1.1") && !IsIp("1.2.3") && !IsIp(""),
            "RouteEdit rejects IPv6, trailing whitespace, out-of-range or incomplete addresses");

        var route = new RouteInfo
        {
            SelectGateIP = "127.0.0.1",
            GateCount = 1,
            GameGateDisconnectCount = 1
        };
        route.GameGateIP[0] = "127.0.0.2";
        route.GameGatePort[0] = 7000;
        ConstructorInfo constructor = typeof(TfrmRouteEdit).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null, [typeof(RouteInfo), typeof(bool)], modifiers: null)!;
        using var form = (TfrmRouteEdit)constructor.Invoke([route, true]);
        var threshold = (NumericUpDown)typeof(TfrmRouteEdit).GetField("_disconnectThreshold", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;
        threshold.Value = 3;
        typeof(TfrmRouteEdit).GetMethod("CommitRoute", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(form, null);
        bool changed = (bool)typeof(TfrmRouteEdit).GetField("_isChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;
        Check(route.GameGateDisconnectCount == 3 && !changed,
            "disconnect count is copied on OK but alone does not set Delphi FIsChanged");
    }

    private static void TestRoleDbContracts()
    {
        var human = new THumanList();
        var original = new THumData { btSex = 0, btJob = 1, Payload = [1, 2, 3] };
        THumData stored = human.Add(original);
        original.Payload[0] = 99;
        Check(human.Count == 1 && human[-1] is null && human[1] is null, "Delphi pointer-list count and invalid-index behavior");
        Check(human[0]!.Payload.SequenceEqual(new byte[] { 1, 2, 3 }), "list Add stores an independent record copy");
        var rank = new TRoleRankData { Level = 42 };
        rank.MasterCount = 7;
        Check(rank.Level == 7, "rank variant fields share storage semantics");

        using var roleDb = new ProbeRoleDb();
        ProbeHumanDb humans = roleDb.Humans;
        ProbeHeroDb heroes = roleDb.Heroes;
        var diagnostics = new List<string>();
        Action<string> previous = RoleDbDiagnostics.MainOutMessage;
        RoleDbDiagnostics.MainOutMessage = diagnostics.Add;
        try
        {
            humans.ThrowOnInit = true;
            Throws<ProbeFailure>(() => humans.Init(), "THumanDB.Init propagates backend exceptions");
            Throws<ProbeFailure>(() => humans.Fainal(), "THumanDB.Fainal propagates backend exceptions");
            humans.ThrowOnInit = false;
            heroes.ThrowOnInit = true;
            Throws<ProbeFailure>(() => heroes.Init(), "THeroDB.Init propagates backend exceptions");
            Throws<ProbeFailure>(() => heroes.Fainal(), "THeroDB.Fainal propagates backend exceptions");
            Check(diagnostics.Count == 0, "backend lifecycle exceptions are not converted into diagnostics");

            humans.ThrowOnGetId = true;
            Check(humans.GetID("bad") == -1 && diagnostics.SequenceEqual(new[] { "probe get id" }),
                "guarded DB methods retain the NO_ID fallback and report exceptions");
            humans.ThrowOnGetId = false;
            Check(humans.GetID("name") == 17 && humans.LockObserved, "DB operations execute under the owner monitor");

            Check(humans.Add("a", "b", false, 255, 255, 9) && humans.AddSex == 0 && humans.AddJob == 0,
                "human Add normalizes out-of-range sex/job before backend dispatch");
            var data = new THumData { btSex = 255, btJob = 255 };
            int humanId = -1;
            Check(humans.Get("a", "b", ref data, ref humanId) && data.btSex == 0 && data.btJob == 0 && humanId == 12,
                "human Get normalizes returned sex/job fields");
            data.btSex = 255;
            data.btJob = 255;
            Check(humans.Save(12, data) && humans.SavedSex == 0 && humans.SavedJob == 0,
                "human Save normalizes sex/job before backend dispatch");

            uint balance = 0;
            bool customResult = humans.ChangedGold("b", TDBChangeGoldType.cgtCustomMoney, 5, "token", ref balance);
            Check(!customResult && humans.CustomHumanId == 17 && humans.CustomMoneyName == "token" && balance == 23,
                "custom-money path invokes by human ID while preserving Delphi's false return value");
            Throws<ProbeFailure>(() => heroes.Init(), "hero lifecycle continues to expose direct backend failure");
        }
        finally
        {
            RoleDbDiagnostics.MainOutMessage = previous;
            humans.ThrowOnInit = false;
            heroes.ThrowOnInit = false;
        }
    }

    private static void TestSelectCharacterSlots()
    {
        var slots = new SelectCharList();
        Check(slots.Count == 1000 && slots[0] is { Index: -1 }, "select-character list has 1000 initialized slots");
        for (int i = 0; i < SelectCharList.Capacity; i++)
        {
            int index = slots.Add();
            Check(index == i, "new slots are allocated in ascending order");
            slots[index]!.Socket = new object();
        }
        Check(slots.Add() == -1, "full select-character list reports no free slot");
        slots.Finalize(4);
        slots.Finalize(1);
        Check(slots.Add() == 4 && slots.Add() == 1, "finalized slots are reused in FIFO order");
        Check(slots.OnlineItem(-1) is null && slots[-1] is null && slots[SelectCharList.Capacity] is null,
            "invalid slot and online indexes return null");
    }

    private static void TestSelectClientProtocol()
    {
        var host = new SelectHost();
        using var client = new SelectClient(host, new object()) { GateId = 258 };
        client.ExecGateBuffers("%S127.0.0.1$");
        client.ExecGateBuffers("%Oconn/10.0.0.8/192.168.0.8$");
        UserInfo user = client.SelectCharacters.OnlineUsers.Single();
        Check(user.Index == 0 && user.ConnectionId == "conn" && user.UserIpAddress == "10.0.0.8" &&
              user.GateIpAddress == "192.168.0.8" && user.SelectGateId == 2,
            $"open-user frame fields: {user.Index}/{user.ConnectionId}/{user.UserIpAddress}/{user.GateIpAddress}/{user.SelectGateId}");

        string messageBlock = "100".PadRight(SelectClient.DefinitionBlockSize, ' ');
        client.ExecGateBuffers("%Aconn/#" + messageBlock + "account/7!$");
        Check(user.Account == "account" && user.SessionId == 7 && user.CharacterQueried,
            $"query frame state: account={user.Account}, session={user.SessionId}, queried={user.CharacterQueried}, calls={host.HumanDatabase.QueryCount}, logs={string.Join("|", host.Logs)}");
        Check(host.HumanDatabase.QueryCount == 1 && host.NoPlaySessions.SequenceEqual(new[] { 7 }),
            "first character query dispatches to humans and marks session no-play");
        Check(host.Sent.Single() == "%conn/#M520:1:0:1:0*Hero/2/3/55/1/!$",
            "query response preserves count, selected marker and character field order: " + string.Join("|", host.Sent));

        client.ExecGateBuffers("%Aconn/#" + messageBlock + "account/7!$");
        Check(host.HumanDatabase.QueryCount == 1 && host.Logs.Last().StartsWith("[Hacker Attack] _QUERYCHR", StringComparison.Ordinal),
            "repeated query inside the 200 ms source window is throttled");
        host.TickCount = unchecked(host.TickCount + 201);
        client.ExecGateBuffers("%Aconn/#" + messageBlock + "account/7!$");
        Check(host.HumanDatabase.QueryCount == 2, "query is accepted after the source 200 ms window");
    }

    private static void TestRouteManager()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var host = new RouteHost();
        host.Routes[0].SelectGateIP = "10.0.0.1";
        host.Routes[0].GateCount = 1;
        host.Routes[0].GameGateIP[0] = "10.0.1.1";
        host.Routes[0].GameGatePort[0] = 7000;
        host.Routes[0].GameGateDBPort[0] = 5301;
        host.Routes[0].GameGateConnectTick[0] = 12345;
        host.Routes[0].RunGate2List.Add(new RunGateInfo { IP = "10.0.2.1", Port = 7100 });
        host.Routes[1].GateCount = 1;
        host.Routes[1].SelectGateIP = "10.0.0.2";

        using var form = new TfrmRouteManage(host);
        Check(form.AcceptButton is null && form.CancelButton is null,
            "RouteManage DFM declares no default or cancel button mapping");
        form.RefreshRoutes();
        Check(form.RouteList.Items.Count == 2 && form.RouteList.Items[0].SubItems[3].Text == " 10.0.1.1:7000 ",
            "route list stops at first empty slot and preserves Delphi gate-cell spacing");
        form.Show();
        Application.DoEvents();
        form.RouteList.Focus();
        form.RouteList.Items[0].Selected = true;
        Application.DoEvents();
        Check(form.RouteList.SelectedItems.Count == 1, "route item can be selected for deletion");
        form.DeleteSelectedRoute();
        RouteInfo deleted = host.Routes[0];
        Check(deleted.GateCount == 0 && deleted.SelectGateIP == "" && deleted.GameGateIP[0] == "" &&
              deleted.GameGatePort[0] == 0 && deleted.RunGate2List.Count == 0,
            $"delete clears active route and backup-gate data: {deleted.GateCount}/{deleted.SelectGateIP == ""}/{deleted.GameGateIP[0] == ""}/{deleted.GameGatePort[0]}/{deleted.RunGate2List.Count}; selected={form.RouteList.SelectedItems.Count}");
        Check(deleted.GameGateDBPort[0] == 5301 && deleted.GameGateConnectTick[0] == 12345,
            "delete preserves DB-port and tick arrays like Delphi");
        form.AddRoute();
        Check(host.EditCalls == 1 && host.LastIndex == 0 && !host.LastEditMode,
            "add uses the visible item count as the first route slot");
        foreach (RouteInfo route in host.Routes) route.GateCount = 1;
        form.RefreshRoutes();
        form.AddRoute();
        Check(host.LimitMessages == 1 && host.EditCalls == 1, "route manager enforces its 20-route limit");
        form.Hide();
    }

    private static async Task TestServerClientFraming()
    {
        const uint runGateCode = 0x7A31C2D4;
        var dispatcher = new PacketDispatcher();
        var log = new PacketLog();
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        using var client = new ServerClient(socket, runGateCode, dispatcher, log, _ => 0xAABBCCDD);
        byte[] frame = BuildFrame(runGateCode, new DefaultMessage(0x1020304050607080, 91, 2, 3, 4), [1, 2, 3]);
        client.ProcessServerPacket([0x00, 0x11, .. frame.AsSpan(0, 12).ToArray()]);
        Check(dispatcher.Packets.Count == 0, "partial server frame remains buffered");
        client.ProcessServerPacket(frame.AsSpan(12));
        Check(dispatcher.Packets.Count == 1 && dispatcher.Packets[0].Message.Ident == 91 &&
              dispatcher.Packets[0].Payload.SequenceEqual(new byte[] { 1, 2, 3 }),
            "server client scans garbage and dispatches a fragmented packet with its payload");
        Check(log.Messages.Count == 0, "valid server packet produces no diagnostic");
        await Task.CompletedTask;
    }

    private static byte[] BuildFrame(uint code, DefaultMessage message, byte[] payload)
    {
        byte[] frame = new byte[ServerClient.HeaderSize + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(frame, code);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4), 0xAABBCCDD);
        BinaryPrimitives.WriteInt64LittleEndian(frame.AsSpan(8), message.Recog);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(16), message.Ident);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(18), message.Param);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(20), message.Tag);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(22), message.Series);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(24), payload.Length);
        payload.CopyTo(frame.AsSpan(ServerClient.HeaderSize));
        return frame;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException("FAILED: " + message);
    }
}

internal sealed class ProbeFailure(string message = "probe failure") : Exception(message);

internal sealed class ProbeRoleDb : TRoleDB
{
    protected override THumanDB CreateHumanDB(TRoleDB owner) => new ProbeHumanDb(owner);
    protected override THeroDB CreateHeroDB(TRoleDB owner) => new ProbeHeroDb(owner);
    public ProbeHumanDb Humans => (ProbeHumanDb)HumanDB;
    public ProbeHeroDb Heroes => (ProbeHeroDb)HeroDB;
}

internal sealed class ProbeHumanDb(TRoleDB owner) : THumanDB(owner)
{
    public bool ThrowOnInit { get; set; }
    public bool ThrowOnGetId { get; set; }
    public bool LockObserved { get; private set; }
    public byte AddSex { get; private set; }
    public byte AddJob { get; private set; }
    public byte SavedSex { get; private set; }
    public byte SavedJob { get; private set; }
    public int CustomHumanId { get; private set; }
    public string CustomMoneyName { get; private set; } = "";
    protected override void DoInit() { if (ThrowOnInit) throw new ProbeFailure(); }
    protected override void DoFinal() { if (ThrowOnInit) throw new ProbeFailure(); }
    protected override int DoGetID(string humanName)
    {
        LockObserved = Monitor.IsEntered(Owner.SyncRoot);
        if (ThrowOnGetId) throw new ProbeFailure("probe get id");
        return 17;
    }
    protected override bool DoCheckHumanExists(string account, string humanName) => true;
    protected override int DoGetHumanCount(string account) => 0;
    protected override string DoGetOtherHumanName(string account, string humanName) => "";
    protected override bool DoGetHumanHeroName(string account, string humanName, ref string heroName, ref string deputyHeroName) => false;
    protected override bool DoGetBaseInfo(string humanName, ref int sex, ref int job, ref int level, ref int lastLogin) => false;
    protected override int DoQueryHumans(string account, TQueryHumanList list) => 0;
    protected override int DoQueryDeleteHumans(string account, TQueryHumanList list) => 0;
    protected override int DoSearchByAccount(string account, TSearchMatchType matchType, TSerarchRoleList list) => 0;
    protected override int DoSearchByName(string humanName, TSearchMatchType matchType, TSerarchRoleList list) => 0;
    protected override int DoSearchByLevel(int limitCount, int minLevel, TSerarchRoleList list) => 0;
    protected override int DoGetMobileNumbers(bool onlyBindMobile, IList<string> mobileNumbers) => 0;
    protected override bool DoSelect(string account, string humanName) => false;
    protected override bool DoGet(string account, string humanName, ref THumData humanData, ref int humanId)
    { humanData.btSex = humanData.btJob = 255; humanId = 12; return true; }
    protected override bool DoAdd(string account, string humanName, bool isSelect, byte sex, byte job, byte hair)
    { AddSex = sex; AddJob = job; return true; }
    protected override bool DoDelete(string account, string humanName) => false;
    protected override bool DoDeleteRestore(string account, string humanName) => false;
    protected override bool DoSetEnabled(string account, string humanName, int enabled) => false;
    protected override bool DoErase(string account, string humanName) => false;
    protected override bool DoRecordLoginTime(string account, string humanName) => false;
    protected override bool DoSave(int humanId, THumData humanData)
    { SavedSex = humanData.btSex; SavedJob = humanData.btJob; return true; }
    protected override bool DoRename(string account, string humanName, int humanId, string newName) => false;
    protected override bool DoChangedGold(string humanName, TDBChangeGoldType changeType, int changedValue, ref uint resultValue) => false;
    protected override bool DoChangedCustomMoney(int humanId, string customMoneyName, int changedValue, ref uint resultValue)
    { CustomHumanId = humanId; CustomMoneyName = customMoneyName; resultValue = 23; return true; }
    protected override void DoGetRankData(uint minLevel, uint maxLevel, uint topCount, TRoleRankList human, TRoleRankList warrior, TRoleRankList wizard, TRoleRankList taoist, TRoleRankList master) { }
    protected override bool DoBuyPlayer(string sellAccount, string sellHumanName, string buyAccount, string buyHumanName) => false;
}

internal sealed class ProbeHeroDb(TRoleDB owner) : THeroDB(owner)
{
    public bool ThrowOnInit { get; set; }
    protected override void DoInit() { if (ThrowOnInit) throw new ProbeFailure(); }
    protected override void DoFinal() { if (ThrowOnInit) throw new ProbeFailure(); }
    protected override int DoGetID(string heroName) => -1;
    protected override bool DoGetHumanInfo(string heroName, ref int humanId, ref string humanName) => false;
    protected override int DoSearchByAccount(string account, TSearchMatchType type, TSerarchRoleList list) => 0;
    protected override int DoSearchByName(string heroName, TSearchMatchType type, TSerarchRoleList list) => 0;
    protected override bool DoGet(string heroName, ref THeroData heroData, ref int heroId) => false;
    protected override bool DoAdd(string account, string humanName, int humanId, string heroName, byte sex, byte job, byte hair, bool isDeputyHero) => false;
    protected override bool DoErase(string heroName) => false;
    protected override bool DoSave(int heroId, THeroData heroData) => false;
    protected override bool DoRename(int heroId, string heroName, string newName) => false;
    protected override bool DoAssess(int heroId, string heroName, string deputyHeroName) => false;
    protected override void DoGetRankData(uint minLevel, uint maxLevel, uint topCount, TRoleRankList hero, TRoleRankList warrior, TRoleRankList wizard, TRoleRankList taoist) { }
}

internal sealed class SelectHost : ISelectClientHost
{
    public uint TickCount { get; set; } = 1000;
    public SelectDatabase HumanDatabase { get; } = new();
    public ISelectRoleDatabase Humans => HumanDatabase;
    public ISelectRoleDatabase Heroes { get; } = new SelectDatabase();
    public bool CanCreateCharacters => true;
    public bool CanDeleteCharacters => true;
    public bool CanRestoreDeletedCharacters => true;
    public bool UseActiveRunGate => false;
    public bool DynamicIpMode => false;
    public bool DenyCharacterNames => false;
    public bool ForbidNumberNames => false;
    public bool ForbidLetterNames => false;
    public bool ShowCharacterQueryLog => false;
    public int CreateCharacterLimit => 20;
    public int DeleteCharacterLowLevel => 45;
    public int CreateCharacterCount { get; set; }
    public long NoCharacterId => -1;
    public Encoding AnsiEncoding => Encoding.Latin1;
    public string[] FirstNames => ["First", "LastFirst"];
    public string[] LastNames => ["Name", "LastName"];
    public string RemoteAddress => "203.0.113.1";
    public List<string> Sent { get; } = [];
    public List<string> Logs { get; } = [];
    public List<int> NoPlaySessions { get; } = [];
    public bool CheckSession(string account, string userIp, int sessionId) => account == "account" && userIp == "10.0.0.8" && sessionId == 7;
    public bool GetGlobalSessionStatus(int sessionId) => sessionId == 7;
    public void SetGlobalSessionNoPlay(int sessionId) => NoPlaySessions.Add(sessionId);
    public void SetGlobalSessionPlay(int sessionId) { }
    public void SendSessionMessage(ushort ident, string message) { }
    public void CloseSession(string account, int sessionId) { }
    public void Log(string message) => Logs.Add(message);
    public string GetGateRouteIp(string gateIp, out int port) { port = 7000; return "198.51.100.1"; }
    public string GetActiveGateRouteIp(string gateIp, out int port) { port = 7000; return "198.51.100.1"; }
    public bool CheckActiveRunGate(string gateIp, int port) => true;
    public bool IsAllowedCharacterName(string name) => true;
    public bool CheckSpecialCharacters(string name) => true;
    public bool IsDeniedCharacterName(string name) => true;
    public bool IsFilteredNewCharacterName(string name) => false;
    public bool IsNumberName(string name) => false;
    public bool IsLetterName(string name) => false;
    public DefaultMessage DecodeMessage(string encodedMessage) =>
        new(0, ushort.TryParse(encodedMessage.AsSpan(0, 3), out ushort ident) ? ident : (ushort)0, 0, 0, 0);
    public string EncodeMessage(DefaultMessage message) => $"M{message.Ident}:{message.Recog}:{message.Param}:{message.Tag}:{message.Series}";
    public string EncodeString(string value) => value;
    public string DecodeString(string value) => value;
    public string EncodeBuffer(ReadOnlySpan<byte> value) => Convert.ToHexString(value);
    public void SendText(string text) => Sent.Add(text);
    public void SetModuleBuffer(string value) { }
}

internal sealed class SelectDatabase : ISelectRoleDatabase
{
    public int QueryCount { get; private set; }
    public IReadOnlyList<CharacterInfo> QueryCharacters(string account)
    { QueryCount++; return [new CharacterInfo("Hero", 55, 2, 1, 3, true)]; }
    public IReadOnlyList<DeletedCharacterInfo> QueryDeletedCharacters(string account) => [];
    public int GetCharacterCount(string account) => 0;
    public bool AddCharacter(string account, string name, bool firstCharacter, int sex, int job, int hair) => true;
    public bool SelectCharacter(string account, string name) => true;
    public bool DeleteCharacter(string account, string name) => true;
    public bool GetCharacterBaseInfo(string name, out int sex, out int job, out int level, out int lastLogin)
    { sex = 0; job = 0; level = 0; lastLogin = 0; return true; }
    public bool RestoreDeletedCharacter(string account, string name) => true;
    public long GetCharacterId(string name) => -1;
}

internal sealed class RouteHost : IRouteManageHost
{
    public RouteInfo[] Routes { get; } = Enumerable.Range(0, 20).Select(_ => new RouteInfo()).ToArray();
    public int EditCalls { get; private set; }
    public int LimitMessages { get; private set; }
    public int LastIndex { get; private set; } = -1;
    public bool LastEditMode { get; private set; }
    public bool ShowRouteEditor(RouteInfo route, bool isEdit, IWin32Window? owner)
    {
        EditCalls++;
        LastIndex = Array.IndexOf(Routes, route);
        LastEditMode = isEdit;
        route.GateCount = 1;
        route.SelectGateIP = "127.0.0.1";
        return true;
    }
    public void ShowRouteLimitMessage(IWin32Window? owner) => LimitMessages++;
}

internal sealed class PacketDispatcher : IServerMessageDispatcher
{
    public List<ServerPacket> Packets { get; } = [];
    public void ProcessServerMessage(DefaultMessage message, ReadOnlyMemory<byte> payload) =>
        Packets.Add(new ServerPacket(message, payload.ToArray(), 0));
}

internal sealed class PacketLog : IServerClientLog
{
    public List<string> Messages { get; } = [];
    public void Write(string message) => Messages.Add(message);
}

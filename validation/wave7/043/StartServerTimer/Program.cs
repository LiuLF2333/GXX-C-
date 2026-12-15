using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

VerifyMainStartOrderAndState();
VerifyMainListenFailureStopsAtRaise();
VerifyGatewayNullAndSuccessfulCompletion();
VerifyGatewayListenFailureStopsBeforeFinalization();
VerifyNilClientSlotThrowsAfterEarlierMutations();
Console.WriteLine("Wave7 tmrStartServerTimer checks passed.");

static void VerifyMainStartOrderAndState()
{
    var host = new ProbeHost { CacheManager = new object(), ResourceCount = 5 };
    host.ResourceNames.AddRange(["pak-a", "wzl-a", "data-a", "pak-b", "wzl-b"]);
    host.ResourceKinds.AddRange([0, 1, 2, 0, 1]);
    host.Gateway = new GatewayProbe();
    foreach (byte started in new byte[] { 1, 0, 1, 0 }) host.Slots.Add(new SlotProbe(started));

    StartServerTimerPolicy.OnTick(host);

    Check(host.Events.Take(4).SequenceEqual(["free-cache-objects", "free-cache", "cache-nil", "create-pak"]),
        "old cache contents release, free, and nil before new managers");
    Check(host.Pak.Added.SequenceEqual(["pak-a"]), "policy loop routes the first pak entry");
    Check(host.Wzl.Added.SequenceEqual(["wzl-a"]), "policy loop routes the first wzl entry");
    Check(host.Data.Added.SequenceEqual(["data-a"]), "other resource kinds route to data manager");
    Check(host.Pak.Cleared && host.Wzl.Cleared && host.Data.Cleared, "all managers clear before listener setup");
    Check(host.RegistrationCallbacks.SequenceEqual(["Method_7EE620", "Method_7F00A0"]), "main server callbacks registered in source order");
    Check(host.MainServerActiveCalls.SequenceEqual([false, true]), "main server is paused then started");
    Check(host.GatewaySingleton is not null, "created gateway singleton is stored in the form field");
    GatewayProbe gateway = host.Gateway ?? throw new InvalidOperationException("Gateway should have been created.");
    Check(gateway.Indexed.SequenceEqual([(2, "Method_7F02B0"), (3, "Method_7F03D0"), (0, "Method_7F0450")]),
        "gateway indexed callbacks use exact slots and order");
    Check(gateway.Port == 8081 && gateway.ActiveCalls.SequenceEqual([true]), "gateway uses UpdateGatePort and starts once");
    Check(gateway.Events.Take(5).SequenceEqual([
        "event:Method_7F01A0", "indexed:2:Method_7F02B0", "event:Method_7F0430",
        "indexed:3:Method_7F03D0", "indexed:0:Method_7F0450"]), "gateway callback wiring order");
    Check(host.RegistrationBufferClearSizes.SequenceEqual([0x960]), "global registration buffer clears 0x960 bytes");
    Check(host.RegisteredClientCount == 0, "registered count reset");
    Check(host.PanelTexts.SequenceEqual(["0:启动服务", "1:网关:8081  连接:0", "2:更新:8001  连接:0"]), "status panel writes preserve order and port mapping");
    Check(host.StoppedSlots.SequenceEqual([0, 2]), "only slots marked started are stopped");
    Check(host.Slots.All(s => s!.Terminated == 0), "every fixed slot has Terminated cleared");
    Check(host.MenuStates.SequenceEqual(["control:True", "start:False", "stop:True", "clear:False"]),
        "menus reflect running state in source order");
    Check(host.Events.TakeLast(2).SequenceEqual(["log:启动服务完成", "timer:False"]), "completion log precedes timer disable");
}

static void VerifyMainListenFailureStopsAtRaise()
{
    var failure = new InvalidOperationException("start listener failed");
    var host = new ProbeHost { ResourceCount = 0, MainServerActiveResults = new Queue<bool>([true, false]), RaiseFailure = failure };
    foreach (byte started in new byte[] { 0, 0, 0, 0 }) host.Slots.Add(new SlotProbe(started));
    bool same = false;
    try { StartServerTimerPolicy.OnTick(host); }
    catch (InvalidOperationException ex) when (ReferenceEquals(ex, failure)) { same = true; }
    Check(same, "main listener raise callback exception propagates");
    Check(host.Logs.SequenceEqual(["微端更新服务端口[8001]侦听失败"]), "main listener failure logs update-server port");
    Check(host.RegisteredBufferClearSizes.Count == 0 && host.MenuStates.Count == 0,
        "failure stops subsequent global reset and UI updates");
}

static void VerifyGatewayNullAndSuccessfulCompletion()
{
    var host = new ProbeHost { ResourceCount = 0, Gateway = null };
    foreach (byte started in new byte[] { 0, 0, 0, 0 }) host.Slots.Add(new SlotProbe(started));
    StartServerTimerPolicy.OnTick(host);
    Check(host.Logs.SequenceEqual(["微端网关连接服务未启动: 网关单例建立失败", "启动服务完成"]),
        "nil gateway logs error then continues through finalization");
    Check(host.MenuStates.Count == 4 && host.StartTimerStates.SequenceEqual([false]), "nil gateway still finalizes UI and disables timer");
}

static void VerifyGatewayListenFailureStopsBeforeFinalization()
{
    var failure = new InvalidOperationException("gateway listener failed");
    var host = new ProbeHost { ResourceCount = 0, Gateway = new GatewayProbe { ActiveResults = new Queue<bool>([false]) }, RaiseFailure = failure };
    foreach (byte started in new byte[] { 0, 0, 0, 0 }) host.Slots.Add(new SlotProbe(started));
    bool same = false;
    try { StartServerTimerPolicy.OnTick(host); }
    catch (InvalidOperationException ex) when (ReferenceEquals(ex, failure)) { same = true; }
    Check(same, "gateway listener raise callback exception propagates");
    Check(host.Logs.SequenceEqual(["微端网关连接服务端口[8081]侦听失败"]), "gateway listener failure logs gate port");
    Check(host.RegistrationBufferClearSizes.Count == 0 && host.PanelTexts.Count == 0,
        "gateway failure occurs after registration reset but before status UI writes");
}

static void VerifyNilClientSlotThrowsAfterEarlierMutations()
{
    var host = new ProbeHost { ResourceCount = 0 };
    host.Slots.AddRange([new SlotProbe(0), new SlotProbe(0), new SlotProbe(0), null]);
    bool nullFault = false;
    try { StartServerTimerPolicy.OnTick(host); }
    catch (NullReferenceException) { nullFault = true; }
    Check(nullFault, "nil fixed-array element preserves Delphi dereference failure");
    Check(host.MenuStates.Count == 0 && host.Logs.Count == 0, "nil slot prevents later menu/completion work");
}

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class ProbeHost : IStartServerTimerHost
{
    public object Self { get; } = new();
    private object? _cacheManager;
    public object? CacheManager
    {
        get => _cacheManager;
        set { _cacheManager = value; if (value is null) Events.Add("cache-nil"); }
    }
    public IStartServerResourceList PakManager { get; set; } = null!;
    public IStartServerResourceList WzlManager { get; set; } = null!;
    public IStartServerResourceList DataManager { get; set; } = null!;
    public ProbeResourceList Pak { get; } = new();
    public ProbeResourceList Wzl { get; } = new();
    public ProbeResourceList Data { get; } = new();
    public int ResourceCount { get; set; }
    public List<string> ResourceNames { get; } = [];
    public List<byte> ResourceKinds { get; } = [];
    public List<string> Events { get; } = [];
    public List<string> RegistrationCallbacks { get; } = [];
    public List<bool> MainServerActiveCalls { get; } = [];
    public Queue<bool> MainServerActiveResults { get; set; } = new([true]);
    public List<string> Logs { get; } = [];
    public Exception? RaiseFailure { get; set; }
    public object? GatewaySingleton { get; set; }
    public GatewayProbe? Gateway { get; set; } = new();
    public List<int> RegistrationBufferClearSizes { get; } = [];
    public List<int> RegisteredBufferClearSizes => RegistrationBufferClearSizes;
    public int RegisteredClientCount { get; set; }
    public List<string> PanelTexts { get; } = [];
    public List<IStartServerClientSlot?> Slots { get; } = [];
    public IReadOnlyList<IStartServerClientSlot?> ClientSlots => Slots;
    public List<int> StoppedSlots { get; } = [];
    public List<string> MenuStates { get; } = [];
    public List<bool> StartTimerStates { get; } = [];
    public ushort UpdateServerPort => 8001;
    public ushort UpdateGatePort => 8081;
    public bool MainServerRunning => true;

    public void FreeCachedObjects(object cacheManager) => Events.Add("free-cache-objects");
    public void FreeObject(object value)
    {
        Events.Add("free-cache");
        if (ReferenceEquals(GatewaySingleton, value)) GatewaySingleton = null;
    }
    public IStartServerResourceList CreatePakManager() { Events.Add("create-pak"); PakManager = Pak; return Pak; }
    public IStartServerResourceList CreateWzlManager() { Events.Add("create-wzl"); WzlManager = Wzl; return Wzl; }
    public IStartServerResourceList CreateDataManager() { Events.Add("create-data"); DataManager = Data; return Data; }
    public int ApplicationResourceNameCount => ResourceCount;
    public string GetApplicationResourceName(int index) { Events.Add($"name:{index}"); return ResourceNames[index]; }
    public byte GetApplicationResourceKind(int index) { Events.Add($"kind:{index}"); return ResourceKinds[index]; }
    public void RegisterMainServerCallback(string callbackName, object callbackData) { Events.Add($"main-event:{callbackName}"); RegistrationCallbacks.Add(callbackName); }
    public bool SetMainServerActive(bool active)
    {
        Events.Add($"main-active:{active}");
        MainServerActiveCalls.Add(active);
        return MainServerActiveResults.Count == 0 || MainServerActiveResults.Dequeue();
    }
    public void NotifyMainServerState(int state) => Events.Add($"notify:{state}");
    public void Log(string message, int level, bool withTime) { Events.Add($"log:{message}"); Logs.Add(message); }
    public void RaiseStartupFailure() { Events.Add("raise"); if (RaiseFailure is not null) throw RaiseFailure; }
    public IStartServerGatewaySingleton? GetOrCreateGatewaySingleton() { Events.Add("get-gateway"); return Gateway; }
    public void SetGatewayPort(ushort port) => Events.Add($"gateway-port:{port}");
    public bool SetGatewayActive(bool active) { Events.Add($"gateway-active:{active}"); return true; }
    public void ClearGlobalRegistrationBuffer(int byteCount) { Events.Add($"clear-reg:{byteCount}"); RegistrationBufferClearSizes.Add(byteCount); }
    public void SetStatusPanelText(int panelIndex, string text) { Events.Add($"panel:{panelIndex}:{text}"); PanelTexts.Add($"{panelIndex}:{text}"); }
    public void StopClient(IStartServerClientSlot slot) { int i = Slots.IndexOf(slot); Events.Add($"stop-slot:{i}"); StoppedSlots.Add(i); }
    public void SetControlMenuEnabled(bool enabled) { Events.Add($"menu-control:{enabled}"); MenuStates.Add($"control:{enabled}"); }
    public void SetStartMenuEnabled(bool enabled) { Events.Add($"menu-start:{enabled}"); MenuStates.Add($"start:{enabled}"); }
    public void SetStopMenuEnabled(bool enabled) { Events.Add($"menu-stop:{enabled}"); MenuStates.Add($"stop:{enabled}"); }
    public void SetClearCacheMenuEnabled(bool enabled) { Events.Add($"menu-clear:{enabled}"); MenuStates.Add($"clear:{enabled}"); }
    public void SetStartTimerEnabled(bool enabled) { Events.Add($"timer:{enabled}"); StartTimerStates.Add(enabled); }
}

sealed class ProbeResourceList : IStartServerResourceList
{
    public List<string> Added { get; } = [];
    public bool Cleared { get; private set; }
    public void Add(string name) => Added.Add(name);
    public void Clear() => Cleared = true;
}

sealed class SlotProbe(byte started) : IStartServerClientSlot
{
    public uint Terminated { get; set; } = 9;
    public byte Started { get; } = started;
}

sealed class GatewayProbe : IStartServerGatewaySingleton
{
    public List<string> Events { get; } = [];
    public List<(int, string)> Indexed { get; } = [];
    public List<bool> ActiveCalls { get; } = [];
    public Queue<bool> ActiveResults { get; set; } = new([true]);
    public ushort Port { get; private set; }
    public void SetEvent(string callbackName, object callbackData) => Events.Add($"event:{callbackName}");
    public void SetIndexedEvent(int slot, string callbackName, object callbackData)
    {
        Indexed.Add((slot, callbackName));
        Events.Add($"indexed:{slot}:{callbackName}");
    }
    public void SetPort(ushort port) { Port = port; Events.Add($"port:{port}"); }
    public bool SetActive(bool active) { ActiveCalls.Add(active); return ActiveResults.Count == 0 || ActiveResults.Dequeue(); }
}

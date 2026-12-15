using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new FakeHost { Start = true, GateAddress = "10.0.0.1", GatePort = 8000, ShowLog = true, CheckTime = 3000 };
Wave7_080_MirUpdateGateFormCreate.Execute(host);
Check(host.Events.SequenceEqual(new[] {
    "root-normal:null", "root-high:null", "counter:0", "tick", "tick-a:100",
    "flag:False", "tick", "tick-b:101", "load-config", "gate-address:10.0.0.1",
    "gate-port:8000", "show-log:True", "check-value:3000", "timer-interval:3000",
    "timer-enabled:False", "port-caption:网关端口：8000", "state-caption:未启动",
    "update-caption:1.0.0", "page:0", "status-title:GxxM2微端网关",
    "form-caption:GxxM2微端网关 1.0.0", "application-title:GxxM2微端网关",
    "exe-name", "extract-path:app.exe", "app-path:C:\\app\\", "should-start",
    "create-manager", "load-tree", "bind-sockets:True"
}), "FormCreate source-order projection differs");

var inactive = new FakeHost { Start = false };
Wave7_080_MirUpdateGateFormCreate.Execute(inactive);
Check(!inactive.Events.Contains("create-manager") && !inactive.Events.Contains("load-tree") &&
      !inactive.Events.Contains("bind-sockets:True"), "gateway-disabled branch must stop after condition");

var failure = new FakeHost { Start = true, FailAt = "load-tree" };
bool propagated = false;
try { Wave7_080_MirUpdateGateFormCreate.Execute(failure); }
catch (InvalidOperationException ex) when (ex.Message == "load-tree") { propagated = true; }
Check(propagated && failure.Events.TakeLast(3).SequenceEqual(new[] { "should-start", "create-manager", "load-tree" }) &&
      !failure.Events.Contains("bind-sockets:True"), "startup exception must short-circuit later callback");

Console.WriteLine("Wave7_080 FormCreate checks passed.");

sealed class FakeHost : IMirUpdateGateFormCreateHost
{
    public List<string> Events { get; } = [];
    public bool Start { get; set; }
    public string GateAddress { get; set; } = "10.0.0.1";
    public int GatePort { get; set; } = 8000;
    public bool ShowLog { get; set; } = true;
    public int CheckTime { get; set; } = 3000;
    public string? FailAt { get; set; }
    private uint _tick = 100;
    private void Add(string value) { Events.Add(value); if (FailAt == value.Split(':')[0]) throw new InvalidOperationException(FailAt); }
    public void SetOrdinaryTreeRoot(object? value) => Add("root-normal:null");
    public void SetHighDefenseTreeRoot(object? value) => Add("root-high:null");
    public void SetPrivateCounter(int value) => Add($"counter:{value}");
    public void SetPrivateTickA(uint value) => Add($"tick-a:{value}");
    public void SetPrivateFlag(bool value) => Add($"flag:{value}");
    public void SetPrivateTickB(uint value) => Add($"tick-b:{value}");
    public uint GetTickCount() { Add("tick"); return _tick++; }
    public void LoadConfiguration() => Add("load-config");
    public void SetGateAddressText(string value) => Add($"gate-address:{value}");
    public void SetGatePortText(string value) => Add($"gate-port:{value}");
    public void SetShowLogChecked(bool value) => Add($"show-log:{value}");
    public void SetCheckTimeValue(int value) => Add($"check-value:{value}");
    public void SetCheckTimerInterval(int value) => Add($"timer-interval:{value}");
    public void SetCheckTimerEnabled(bool value) => Add($"timer-enabled:{value}");
    public void SetGatePortStatusCaption(string value) => Add($"port-caption:{value}");
    public void SetGateStateStatusCaption(string value) => Add($"state-caption:{value}");
    public void SetUpdateTimeCaption(string value) => Add($"update-caption:{value}");
    public void SetMainPageIndex(int value) => Add($"page:{value}");
    public void SetStatusTitle(string value) => Add($"status-title:{value}");
    public void SetFormCaption(string value) => Add($"form-caption:{value}");
    public void SetApplicationTitle(string value) => Add($"application-title:{value}");
    public string GetApplicationExecutableName() { Add("exe-name"); return "C:\\app\\app.exe"; }
    public string ExtractFilePath(string fileName) { Add("extract-path:app.exe"); return "C:\\app\\"; }
    public void SetGlobalApplicationPath(string path) => Add($"app-path:{path}");
    public bool ShouldStartGateway() { Add("should-start"); return Start; }
    public void CreateAndAssignServerManager() => Add("create-manager");
    public void LoadServerInfoIntoTree() => Add("load-tree");
    public void BindExistingSocketEvents(bool includeReadEvent) => Add($"bind-sockets:{includeReadEvent}");
}

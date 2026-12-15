using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

// The Delphi routine reads all four input fields before applying its three guards.
var emptyIp = new TestHost { IpText = " \t", PortText = "7", GroupIndex = 3, KeywordText = " word " };
UpdateGateAddClickPolicy.Handle(emptyIp);
Sequence(["ip", "port", "parse:7", "group", "keyword"], emptyIp.Events,
    "empty IP is rejected only after the remaining inputs were read");
Check(emptyIp.AddCount == 0, "empty IP prevents the manager call");

var zeroPort = new TestHost { IpText = "host", PortText = "0", GroupIndex = 1, KeywordText = "key" };
UpdateGateAddClickPolicy.Handle(zeroPort);
Sequence(["ip", "port", "parse:0", "group", "keyword"], zeroPort.Events,
    "zero port still follows the full input-read sequence");
Check(zeroPort.AddCount == 0, "zero Word port prevents adding");

var emptyKeyword = new TestHost { IpText = "host", PortText = "42", GroupIndex = 0, KeywordText = " \t" };
UpdateGateAddClickPolicy.Handle(emptyKeyword);
Sequence(["ip", "port", "parse:42", "group", "keyword"], emptyKeyword.Events,
    "empty keyword is checked after parsing port and reading group");
Check(emptyKeyword.AddCount == 0, "empty keyword prevents adding");

var parseError = new TestHost { IpText = "ip", PortText = "bad", GroupIndex = 4, KeywordText = "key", ParseFailure = new FormatException("StrToInt") };
try
{
    UpdateGateAddClickPolicy.Handle(parseError);
    throw new InvalidOperationException("expected parse exception");
}
catch (FormatException error) when (error.Message == "StrToInt") { }
Sequence(["ip", "port", "parse:bad"], parseError.Events,
    "StrToInt failure stops before group and keyword reads");

// Delphi assigns the parsed LongInt to Word with range checks disabled: it wraps.
foreach (var (parsed, expectedWord) in new[] { (65537, (ushort)1), (-1, ushort.MaxValue) })
{
    var host = new TestHost { IpText = "  999.999.999.999 ", PortText = parsed.ToString(), GroupIndex = 5, KeywordText = " q " };
    UpdateGateAddClickPolicy.Handle(host);
    Check(host.Added?.Port == expectedWord, "port narrows to Word without range checking");
    Check(host.Added?.Ip == "999.999.999.999", "handler trims input but performs no IP format validation");
    Check(host.Added?.Keyword == "q" && host.Added.Group == 5, "keyword and group pass through after trimming/selection");
}

var wrappedZero = new TestHost { IpText = "host", PortText = "65536", GroupIndex = -2, KeywordText = "key" };
UpdateGateAddClickPolicy.Handle(wrappedZero);
Sequence(["ip", "port", "parse:65536", "group", "keyword"], wrappedZero.Events,
    "Word zero check happens after the complete input projection");
Check(wrappedZero.AddCount == 0, "65536 wraps to zero and is rejected");

// Group zero selects the general root; all four socket delegates precede persistence,
// and persistence precedes tree reads and UI feedback.
var success = new TestHost { IpText = " ip ", PortText = "1234", GroupIndex = 0, KeywordText = " key " };
UpdateGateAddClickPolicy.Handle(success);
Sequence([
    "ip", "port", "parse:1234", "group", "keyword", "add:ip:1234:0:key", "socket",
    "event:Connect:Method_4B3334", "event:Disconnect:Method_4B3478", "event:Read:Method_4B35D4",
    "event:Error:Method_4B3824", "client:NonBlocking", "rewrite", "tree", "root:general", "root:protected",
    "child:general:ip:1234 key", "invalidate", "message:添加成功"
], success.Events, "successful branch call order");

var protectedHost = new TestHost { IpText = "i", PortText = "2", GroupIndex = 9, KeywordText = "k" };
UpdateGateAddClickPolicy.Handle(protectedHost);
Check(protectedHost.Events.Contains("child:protected:i:2 k"), "nonzero group selects protected root");

var rootFallback = new TestHost { IpText = "i", PortText = "2", GroupIndex = 0, KeywordText = "k", GeneralRootValue = null };
UpdateGateAddClickPolicy.Handle(rootFallback);
Check(rootFallback.Events.Contains("tree.add:null:i:2 k"), "either missing root uses top-level AddObject");

// Every failure before the next source call site is observable and prevents later effects.
var eventFailure = new TestHost { IpText = "i", PortText = "2", GroupIndex = 0, KeywordText = "k", FailSocketEvent = UpdateGateSocketEvent.Read };
try { UpdateGateAddClickPolicy.Handle(eventFailure); throw new InvalidOperationException("expected socket failure"); }
catch (ApplicationException error) when (error.Message == "event Read") { }
Check(eventFailure.Events.Contains("event:Read:Method_4B35D4") &&
      !eventFailure.Events.Any(item => item.StartsWith("event:Error:", StringComparison.Ordinal)) &&
      !eventFailure.Events.Contains("rewrite"), "socket event failure short-circuits later setup");

var rewriteFailure = new TestHost { IpText = "i", PortText = "2", GroupIndex = 0, KeywordText = "k", RewriteFailure = new IOException("rewrite") };
try { UpdateGateAddClickPolicy.Handle(rewriteFailure); throw new InvalidOperationException("expected rewrite failure"); }
catch (IOException error) when (error.Message == "rewrite") { }
Check(!rewriteFailure.Events.Any(item => item.StartsWith("tree", StringComparison.Ordinal)),
    "persistence failure prevents tree mutations");

Console.WriteLine("Wave7/072 UpdateGate btnAdd differential checks passed.");

sealed class TestHost : IUpdateGateAddHost
{
    private string _ip = "host", _port = "1", _keyword = "key";
    private int _group;
    public List<string> Events { get; } = [];
    public string IpText { get { Events.Add("ip"); return _ip; } init => _ip = value; }
    public string PortText { get { Events.Add("port"); return _port; } init => _port = value; }
    public int GroupIndex { get { Events.Add("group"); return _group; } init => _group = value; }
    public string KeywordText { get { Events.Add("keyword"); return _keyword; } init => _keyword = value; }
    public object? GeneralRootValue { get; init; } = new();
    public object? ProtectedRootValue { get; init; } = new();
    public Exception? ParseFailure { get; init; }
    public Exception? AddFailure { get; init; }
    public Exception? RewriteFailure { get; init; }
    public UpdateGateSocketEvent? FailSocketEvent { get; init; }
    public int AddCount { get; private set; }
    public TestRecord? Added { get; private set; }
    public IUpdateGateAddTree Tree { get { Events.Add("tree"); return new TestTree(this); } }

    public int ParseDelphiStrToInt(string value)
    {
        Events.Add("parse:" + value);
        if (ParseFailure is not null) throw ParseFailure;
        return int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    public IUpdateGateAddServerRecord AddServer(string ip, ushort port, int group, string keyword)
    {
        Events.Add($"add:{ip}:{port}:{group}:{keyword}");
        AddCount++;
        if (AddFailure is not null) throw AddFailure;
        return Added = new TestRecord(this, ip, port, group, keyword);
    }

    public void RewriteServerInfoFile()
    {
        Events.Add("rewrite");
        if (RewriteFailure is not null) throw RewriteFailure;
    }

    public void ShowMessage(string text) => Events.Add("message:" + text);
}

sealed class TestRecord(TestHost host, string ip, ushort port, int group, string keyword) : IUpdateGateAddServerRecord
{
    public string Ip { get; } = ip;
    public ushort Port { get; } = port;
    public int Group { get; } = group;
    public string Keyword { get; } = keyword;
    public IUpdateGateAddSocket Socket { get { host.Events.Add("socket"); return new TestSocket(host); } }
}

sealed class TestSocket(TestHost host) : IUpdateGateAddSocket
{
    public void SetHandler(UpdateGateSocketEvent eventType, string handlerName)
    {
        host.Events.Add($"event:{eventType}:{handlerName}");
        if (host.FailSocketEvent == eventType) throw new ApplicationException("event " + eventType);
    }
    public void SetClientType(UpdateGateClientType clientType) => host.Events.Add("client:" + clientType);
}

sealed class TestTree(TestHost host) : IUpdateGateAddTree
{
    public object? GeneralRoot { get { host.Events.Add("root:general"); return host.GeneralRootValue; } }
    public object? ProtectedRoot { get { host.Events.Add("root:protected"); return host.ProtectedRootValue; } }
    public void AddChildObject(object parent, string text, IUpdateGateAddServerRecord record) =>
        host.Events.Add($"child:{(ReferenceEquals(parent, host.GeneralRootValue) ? "general" : "protected")}:{text}");
    public void AddObject(object? parent, string text, IUpdateGateAddServerRecord record) => host.Events.Add("tree.add:null:" + text);
    public void Invalidate() => host.Events.Add("invalidate");
}


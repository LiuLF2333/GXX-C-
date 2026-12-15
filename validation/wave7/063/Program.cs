using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}
static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual)) throw new InvalidOperationException(message + ": " + string.Join(",", actual));
}

var host = new Host { IpText = " \tbad ip\r", PortText = " 65537 ", GroupIndex = 2, KeywordText = " key " };
UpdateGateAddClickPolicy.Handle(host);
Check(host.Added!.Ip == "bad ip" && host.Added.Port == 1 && host.Added.Group == 2 && host.Added.Keyword == "key",
    "trims inputs but accepts arbitrary nonempty IP and narrows port to Word");
Sequence(new[] { "ip", "port", "parse:65537", "group", "keyword", "add:bad ip:1:2:key",
    "event:Connect", "event:Disconnect", "event:Read", "event:Error", "client:NonBlocking", "rewrite",
    "tree.general", "tree.protected", "child:protected:bad ip:1 key", "invalidate", "message:添加成功" }, host.Events,
    "full handler call order");

var rootless = new Host { IpText = "1.2.3.4", PortText = "80", GroupIndex = 0, KeywordText = "k", GeneralRoot = null };
UpdateGateAddClickPolicy.Handle(rootless);
Check(rootless.Events.Contains("tree.add:null:1.2.3.4:80 k"), "either missing group root selects top-level AddObject");

foreach (var input in new[]
{
    new Host { IpText = "", PortText = "80", GroupIndex = 0, KeywordText = "k" },
    new Host { IpText = "x", PortText = "0", GroupIndex = 0, KeywordText = "k" },
    new Host { IpText = "x", PortText = "10", GroupIndex = 0, KeywordText = " \t" }
})
{
    UpdateGateAddClickPolicy.Handle(input);
    Check(!input.Events.Any(e => e.StartsWith("add:", StringComparison.Ordinal)), "invalid required field prevents add");
}

var parseFailure = new Host { IpText = " x ", PortText = " 9 ", ParseFailure = new FormatException("bad port") };
try { UpdateGateAddClickPolicy.Handle(parseFailure); throw new Exception("expected parse exception"); }
catch (FormatException ex) { Check(ex.Message == "bad port", "parse exception identity"); }
Sequence(new[] { "ip", "port", "parse:9" }, parseFailure.Events, "port parse failure prevents reading remaining inputs");

var addFailure = new Host { IpText = "x", PortText = "3", AddFailure = new InvalidOperationException("add") };
try { UpdateGateAddClickPolicy.Handle(addFailure); throw new Exception("expected Add exception"); }
catch (InvalidOperationException ex) { Check(ex.Message == "add", "Add exception identity"); }
Check(!addFailure.Events.Any(e => e.StartsWith("event:", StringComparison.Ordinal)), "Add failure stops before socket setup");

var rewriteFailure = new Host { IpText = "x", PortText = "3", RewriteFailure = new IOException("write") };
try { UpdateGateAddClickPolicy.Handle(rewriteFailure); throw new Exception("expected rewrite exception"); }
catch (IOException ex) { Check(ex.Message == "write", "rewrite exception identity"); }
Check(!rewriteFailure.Events.Any(e => e.StartsWith("tree.", StringComparison.Ordinal)), "write exception stops before tree update");

Console.WriteLine("Wave7 063 UpdateGate add-click checks passed.");

sealed class Record(string ip, ushort port, int group, string keyword) : IUpdateGateAddServerRecord
{
    public string Ip { get; } = ip;
    public ushort Port { get; } = port;
    public int Group { get; } = group;
    public string Keyword { get; } = keyword;
    public IUpdateGateAddSocket Socket { get; } = new Socket();
}

sealed class Socket : IUpdateGateAddSocket
{
    private readonly Host _host;
    public Socket() => _host = Host.Current ?? throw new InvalidOperationException("host not installed");
    public void SetHandler(UpdateGateSocketEvent eventType, string handlerName) => _host.Events.Add($"event:{eventType}");
    public void SetClientType(UpdateGateClientType clientType) => _host.Events.Add($"client:{clientType}");
}

sealed class Tree(Host host) : IUpdateGateAddTree
{
    public object? GeneralRoot => ReadRoot("tree.general", host.GeneralRoot);
    public object? ProtectedRoot => ReadRoot("tree.protected", host.ProtectedRoot);
    private object? ReadRoot(string key, object? value) { host.Events.Add(key); return value; }
    public void AddChildObject(object parent, string text, IUpdateGateAddServerRecord record) =>
        host.Events.Add($"child:{(ReferenceEquals(parent, host.GeneralRoot) ? "general" : "protected")}:{text}");
    public void AddObject(object? parent, string text, IUpdateGateAddServerRecord record) => host.Events.Add($"tree.add:null:{text}");
    public void Invalidate() => host.Events.Add("invalidate");
}

sealed class Host : IUpdateGateAddHost
{
    public static Host? Current { get; private set; }
    public Host() => Current = this;
    private string _ip = "x", _port = "1", _keyword = "k";
    private int _group;
    public string IpText { get { Events.Add("ip"); return _ip; } init => _ip = value; }
    public string PortText { get { Events.Add("port"); return _port; } init => _port = value; }
    public int GroupIndex { get { Events.Add("group"); return _group; } init => _group = value; }
    public string KeywordText { get { Events.Add("keyword"); return _keyword; } init => _keyword = value; }
    public object? GeneralRoot { get; init; } = new object();
    public object? ProtectedRoot { get; init; } = new object();
    public List<string> Events { get; } = [];
    public Record? Added { get; private set; }
    public Exception? ParseFailure { get; init; }
    public Exception? AddFailure { get; init; }
    public Exception? RewriteFailure { get; init; }
    public IUpdateGateAddTree Tree => new Tree(this);
    public int ParseDelphiStrToInt(string value)
    {
        Events.Add("parse:" + value);
        if (ParseFailure is not null) throw ParseFailure;
        return int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    }
    public IUpdateGateAddServerRecord AddServer(string ip, ushort port, int group, string keyword)
    {
        Events.Add($"add:{ip}:{port}:{group}:{keyword}");
        if (AddFailure is not null) throw AddFailure;
        return Added = new Record(ip, port, group, keyword);
    }
    public void RewriteServerInfoFile()
    {
        Events.Add("rewrite");
        if (RewriteFailure is not null) throw RewriteFailure;
    }
    public void ShowMessage(string text) => Events.Add("message:" + text);
}



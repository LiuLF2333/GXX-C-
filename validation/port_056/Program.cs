using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var query = HttpServiceRequest.Parse("/api?Type=1&name=Alice+Smith&name=second&level=10-20#fragment");
Check(query["type"] == "1", "query parameter names should be case-insensitive");
Check(query["name"] == "Alice Smith", "form decoding and first duplicate value semantics");
Check(query["level"] == "10-20", "query values should be retained");
var post = HttpServiceRequest.Parse("/api?Type=0&Name=Query", "application/x-www-form-urlencoded; charset=utf-8", "Name=Body&Price=17");
Check(post["Name"] == "Query" && post["Price"] == "17", "query values precede body values");

HttpService.ParseLevelRange("10-20", out var low, out var high);
Check(low == 20 && high == 20, "Delphi token/remainder assignment order");
HttpService.ParseLevelRange("--12-", out low, out high);
Check(low == 0 && high == 12, "leading delimiters and empty remainder");
HttpService.ParseLevelRange("x-8", out low, out high);
Check(low == 8 && high == 8, "invalid token fallback is normalized against parsed remainder");
HttpService.ParseLevelRange("$A-$14", out low, out high);
Check(low == 20 && high == 20, "Delphi dollar-prefixed hexadecimal parsing and source assignment order");

var host = new FakeHost();
var listener = new FakeListener();
using (var service = new HttpService(host, listener))
{
    Check(listener.Address == "0.0.0.0" && listener.Port == 8888, "default bind endpoint");
    var bad = listener.Handler!(new HttpServiceRequest([new("Type", "bad")]));
    Check(bad.ContentText == "" && host.Logs.Last().Contains("无意义请求"), "invalid type leaves default empty response");

    var online = service.HandleRequest(new HttpServiceRequest([
        new("Type", "1"), new("dummy", "2"), new("level", "20-10"), new("job", "1")
    ]));
    Check(online.ContentType == "application/json" && online.ContentEncoding == "utf-8", "JSON response headers");
    using var json = JsonDocument.Parse(online.ContentText);
    var root = json.RootElement;
    Check(root.GetProperty("result").GetInt32() == 3, "result is unfiltered raw list count");
    var rows = root.GetProperty("list");
    Check(rows.GetArrayLength() == 1, "dummy mode, level and job filters");
    Check(rows[0].GetProperty("state").GetInt32() == 2, "dummy state marker");
    Check(rows[0].GetProperty("account").GetString() == "dummy-account", "online row mapping");

    var normal = service.HandleRequest(new HttpServiceRequest([
        new("type", "1"), new("dummy", "1"), new("level", "15-10")
    ]));
    using var normalJson = JsonDocument.Parse(normal.ContentText);
    Check(normalJson.RootElement.GetProperty("list").GetArrayLength() == 1, "max is raised to min as in Delphi");
    Check(normalJson.RootElement.GetProperty("list")[0].GetProperty("state").GetInt32() == 1, "offline normal player state");

    service.HandleRequest(new HttpServiceRequest([
        new("Type", "0"), new("Name", "Alice"), new("Account", "acct"), new("Price", "12"),
        new("Currencytype", "3"), new("isTest", "1"), new("id", "4"), new("type", "5")
    ]));
    var paid = host.ByAccount["acct"];
    Check(paid.Slots[0] == 0 && paid.Slots[1] == 3 && paid.Slots[2] == 1, "payment slot sequence");
    // Delphi TStrings.Values is case-insensitive by default, so Type/type resolves to the first `Type` entry.
    Check(paid.Label == "@PayMentSuccessful" && paid.PaymentId == 4 && paid.PaymentType == 0, "online payment callback and Type/type lookup semantics");

    service.HandleRequest(new HttpServiceRequest([
        new("Type", "0"), new("Name", "Missing"), new("Account", "deferred"), new("Price", "12"),
        new("Currencytype", "2"), new("isTest", "-1")
    ]));
    Check(host.Queued.Single().Payment.IsTest, "non-zero payment test flag");

    var view = service.HandleRequest(new HttpServiceRequest([new("Type", "2"), new("name", "Alice"), new("page", "Nobody")]));
    Check(JsonDocument.Parse(view.ContentText).RootElement.GetProperty("result").GetInt32() == 0,
        "view route preserves source's page-overwrites-name behavior");
    var kick = service.HandleRequest(new HttpServiceRequest([new("Type", "3"), new("name", "Alice")]));
    Check(JsonDocument.Parse(kick.ContentText).RootElement.GetProperty("result").GetInt32() == 1 && host.ByName["Alice"].Kicked,
        "kick route sets the host kick action");
}
Check(listener.Stopped, "listener stopped on disposal");
Console.WriteLine("HTTPService behavior checks passed.");

sealed class FakeListener : IHttpListenerAdapter
{
    public string Address { get; private set; } = "";
    public int Port { get; private set; }
    public Func<HttpServiceRequest, HttpServiceResponse>? Handler { get; private set; }
    public bool Stopped { get; private set; }
    public void Start(string bindAddress, int port, Func<HttpServiceRequest, HttpServiceResponse> handler)
    { Address = bindAddress; Port = port; Handler = handler; }
    public void Stop() => Stopped = true;
}

sealed class FakeHost : IHttpServiceHost
{
    public List<string> Logs { get; } = [];
    public Dictionary<string, FakePlayer> ByAccount { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, FakePlayer> ByName { get; } = new(StringComparer.Ordinal);
    public List<(string Account, PendingPayment Payment)> Queued { get; } = [];
    private readonly List<IHttpServicePlayer?> _players = [];
    public FakeHost()
    {
        Add(new FakePlayer("acct", "Alice", 15, 1, false, true));
        Add(new FakePlayer("dummy-account", "Dummy", 18, 1, true, false));
        _players.Add(null);
    }
    private void Add(FakePlayer player)
    { ByAccount[player.Account] = player; ByName[player.CharacterName] = player; _players.Add(player); }
    public void Log(string message) => Logs.Add(message);
    public IHttpServicePlayer? FindByAccount(string account) => ByAccount.GetValueOrDefault(account);
    public IHttpServicePlayer? FindByName(string characterName) => ByName.GetValueOrDefault(characterName);
    public void WithPlayersReadLock(Action<IReadOnlyList<IHttpServicePlayer?>> action) => action(_players);
    public void QueuePayment(string account, PendingPayment payment) => Queued.Add((account, payment));
}

sealed class FakePlayer(string account, string name, int level, int job, bool dummy, bool offline) : IHttpServicePlayer
{
    public string Account { get; } = account;
    public string CharacterName { get; } = name;
    public int Level { get; } = level;
    public int Job { get; } = job;
    public int Gold => 10;
    public int GameGold => 20;
    public int GamePoint => 30;
    public int GameDiamond => 40;
    public int GameGird => 50;
    public int GameGlory => 60;
    public bool IsDummy { get; } = dummy;
    public bool IsOffline { get; } = offline;
    public int[] Slots { get; } = new int[3];
    public string? Label { get; private set; }
    public int PaymentId { get; private set; }
    public int PaymentType { get; private set; }
    public bool Kicked { get; private set; }
    public void SetIntegerSlot(int index, int value) => Slots[index] = value;
    public void GotoLabel(string label, bool immediate) => Label = label;
    public void SendPaymentSuccess(int id, int type) { PaymentId = id; PaymentType = type; }
    public void RequestKick() => Kicked = true;
}

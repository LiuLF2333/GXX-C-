using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HTTPService.pas"));
Check(pas.Contains("StrToIntDef(sType, -1)", StringComparison.Ordinal) &&
      pas.Contains("StrToIntDef(ARequestInfo.Params.Values['Price'], 0)", StringComparison.Ordinal) &&
      pas.Contains("StrToIntDef(ARequestInfo.Params.Values['job'], -1)", StringComparison.Ordinal),
    "source routes use Delphi StrToIntDef for the route and numeric fields");

var host = new FakeHost();
using var service = new HttpService(host, new FakeListener());

foreach (string validOne in new[] { "$1", "0x1", "x1", "X1", "+$1", "-$FFFFFFFF", " 1" })
{
    int before = host.Logs.Count;
    HttpServiceResponse response = service.HandleRequest(new HttpServiceRequest([new("Type", validOne)]));
    Check(response.ContentType == "application/json" &&
          host.Logs.Count == before + 1 && !host.Logs[^1].Contains("无意义请求", StringComparison.Ordinal),
        $"Delphi StrToIntDef should route Type '{validOne}' to GET_ONLINE");
}

foreach (string invalid in new[] { "1 ", "1\t", "\t1", "1\0", "1\r", "1\u00A0", "\u00A01", "$", "0x", "x", "0x100000000", "2147483648", "--1" })
{
    int before = host.Logs.Count;
    HttpServiceResponse response = service.HandleRequest(new HttpServiceRequest([new("Type", invalid)]));
    Check(response.ContentText.Length == 0 && host.Logs.Count == before + 2 &&
          host.Logs[^1].Contains("无意义请求", StringComparison.Ordinal),
        $"Delphi StrToIntDef should use the invalid-route fallback for Type '{Escape(invalid)}'");
}

HttpServiceResponse payment = service.HandleRequest(new HttpServiceRequest([
    new("Type", "0"), new("Name", "missing"), new("Account", "acct"), new("Price", "-$FFFFFFFF")
]));
Check(payment == HttpServiceResponse.Empty && host.Queued.Single().Payment.Price == 1,
    "payment field parsing preserves Delphi signed 32-bit hexadecimal wrapping");

Console.WriteLine("HTTPService Delphi integer parsing checks passed.");

static string Escape(string value) => value.Replace("\0", "\\0", StringComparison.Ordinal)
    .Replace("\t", "\\t", StringComparison.Ordinal)
    .Replace("\r", "\\r", StringComparison.Ordinal)
    .Replace("\n", "\\n", StringComparison.Ordinal)
    .Replace("\u00A0", "\\u00A0", StringComparison.Ordinal);

sealed class FakeListener : IHttpListenerAdapter
{
    public void Start(string bindAddress, int port, Func<HttpServiceRequest, HttpServiceResponse> handler) { }
    public void Stop() { }
}

sealed class FakeHost : IHttpServiceHost
{
    public List<string> Logs { get; } = [];
    public List<(string Account, PendingPayment Payment)> Queued { get; } = [];
    public void Log(string message) => Logs.Add(message);
    public IHttpServicePlayer? FindByAccount(string account) => null;
    public IHttpServicePlayer? FindByName(string characterName) => null;
    public void WithPlayersReadLock(Action<IReadOnlyList<IHttpServicePlayer?>> action) => action(Array.Empty<IHttpServicePlayer?>());
    public void QueuePayment(string account, PendingPayment payment) => Queued.Add((account, payment));
}

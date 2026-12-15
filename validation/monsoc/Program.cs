using GameOfGeeM2.CSharp.LoginSrv;

sealed class Link : IMonSocConnection
{
    public string? Sent { get; private set; }
    public bool Closed { get; private set; }
    public void SendText(string text) => Sent = text;
    public void Close() => Closed = true;
}

sealed class Host : IMonSocHost
{
    public uint Now { get; set; }
    public Queue<uint>? TickSamples { get; set; }
    public IReadOnlyList<MonitoredServerStatus> Servers { get; set; } = Array.Empty<MonitoredServerStatus>();
    public IReadOnlyList<IMonSocConnection> Clients { get; set; } = Array.Empty<IMonSocConnection>();
    public uint GetTickCount() => TickSamples is { Count: > 0 } ? TickSamples.Dequeue() : Now;
    public IReadOnlyList<MonitoredServerStatus> SnapshotServerList() => Servers;
    public IReadOnlyList<IMonSocConnection> SnapshotMonitorConnections() => Clients;
}

static class Program
{
    static void Main()
    {
        var one = new Link();
        var two = new Link();
        var host = new Host
        {
            Now = 100_000,
            Servers = new[]
            {
                new MonitoredServerStatus("测试服", 1, 23, 71_001), // age=28,999 => 正常
                new MonitoredServerStatus("服2", 2, 44, 70_000), // age=30,000 => 超时
                new MonitoredServerStatus("", 0, 0, 100_000)
            },
            Clients = new IMonSocConnection[] { one, two }
        };
        var form = new TFrmMonSoc(host);
        form.FormCreate();
        if (form.MonSocketActive) throw new Exception("FormCreate should leave listener inactive");
        form.StartService();
        if (form.MonSocketActive) throw new Exception("source StartService is unreachable after exit");

        // Delphi assigns the whole accumulated message when it encounters an empty
        // server slot, so a trailing blank slot erases the earlier rows.
        var result = form.MonTimerTimer();
        const string expected = "3;-/-/-/-;";
        if (result != expected || one.Sent != expected || two.Sent != expected)
            throw new Exception("Empty-slot reset behavior mismatch: " + result);

        // GetTickCount is sampled inside Delphi's per-server loop; straddling the
        // strict 30-second edge must classify the second entry using the second tick.
        host.Servers = new[]
        {
            new MonitoredServerStatus("before", 1, 1, 70_001),
            new MonitoredServerStatus("after", 2, 2, 70_001)
        };
        host.TickSamples = new Queue<uint>(new uint[] { 100_000, 100_001 });
        const string rowTicks = "2;before/1/1/正常 ;after/2/2/超时 ;";
        if (form.MonTimerTimer() != rowTicks)
            throw new Exception("Per-row GetTickCount sampling mismatch");

        host.Now = 2;
        host.Servers = new[] { new MonitoredServerStatus("环回", 5, 6, uint.MaxValue - 10) };
        if (form.MonTimerTimer() != "1;环回/5/6/正常 ;")
            throw new Exception("Tick wraparound check failed");

        var errorClient = new Link();
        if (TFrmMonSoc.MonSocketClientError(errorClient, 10054) != 0 || !errorClient.Closed)
            throw new Exception("Socket error callback mismatch");
        Console.WriteLine("PASS payload, empty-slot reset, per-row tick sampling, inactive StartService, wrap and close callback");
    }
}

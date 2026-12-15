using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var inactiveHost = new TestHost { ServiceStarted = false };
var untouched = new List<IWave9_064_Session?> { new TestSession() };
Wave9_064_SessionTimeoutTimerPolicy.Run(inactiveHost, untouched);
Check(untouched.Count == 1 && inactiveHost.Events.Count == 0, "service stopped returns before temp-list mutation");

var session = new TestSession { TimeoutTick = 100, ServerObjectId = 42, Socket = 9, ClientIpAddress = "192.0.2.7" };
var skippedLogin = new TestSession { TimeoutTick = 0, HandleLogin = 3 };
var noServer = new TestSession { TimeoutTick = 0, HasLastGameServer = false };
var host = new TestHost { ServiceStarted = true, ClientTimeoutMilliseconds = 1000 };
session.EventsSink = host.Events;
host.Sessions.AddRange([session, null, skippedLogin, noServer]);
var temporary = new List<IWave9_064_Session?> { new TestSession() };
host.Ticks.Enqueue(1101);
host.Ticks.Enqueue(1102);
Wave9_064_SessionTimeoutTimerPolicy.Run(host, temporary);
Check(temporary.SequenceEqual(host.Sessions), "temp list is replaced by a locked shallow snapshot");
Check(host.Events.SequenceEqual(new[] { "lock", "count", "get:0", "get:1", "get:2", "get:3", "unlock", "tick", "tick", "send:528:42:0:0:0:", "block", "check-log:5", "log:Client Connect Time Out: 192.0.2.7" }),
    "first timeout preserves strict threshold, fresh tick, and source call order");
Check(session.KickFlag && session.TimeoutTick == 1102, "first timeout records fresh tick and marks session kicked");
Check(skippedLogin.TimeoutTick == 0 && noServer.TimeoutTick == 0, "login-complete and serverless sessions are skipped");

var kicked = new TestSession { KickFlag = true, TimeoutTick = uint.MaxValue - 20, Socket = 77 };
var kickedHost = new TestHost { ServiceStarted = true, ClientTimeoutMilliseconds = 20 };
kickedHost.Sessions.Add(kicked);
kickedHost.Ticks.Enqueue(5); // wrapping elapsed is 26, strictly greater than 20.
kickedHost.Ticks.Enqueue(6); // assignment uses a second GetTickCount call.
Wave9_064_SessionTimeoutTimerPolicy.Run(kickedHost, []);
Check(kicked.TimeoutTick == 6 && kickedHost.Events.TakeLast(3).SequenceEqual(new[] { "tick", "tick", "free:77" }),
    "kicked-session timeout wraps DWORD and resamples before socket free");

var boundary = new TestSession { TimeoutTick = 100 };
var boundaryHost = new TestHost { ServiceStarted = true, ClientTimeoutMilliseconds = 1000 };
boundaryHost.Sessions.Add(boundary);
boundaryHost.Ticks.Enqueue(1100);
Wave9_064_SessionTimeoutTimerPolicy.Run(boundaryHost, []);
Check(!boundary.KickFlag && boundaryHost.Events.Count(e => e == "tick") == 1,
    "timeout comparison is strict greater-than");

var quietTimeout = new TestSession { TimeoutTick = 0, ClientIpAddress = "198.51.100.4" };
var quietHost = new TestHost { ServiceStarted = true, ClientTimeoutMilliseconds = 10, LogEnabled = false };
quietTimeout.EventsSink = quietHost.Events;
quietHost.Sessions.Add(quietTimeout);
quietHost.Ticks.Enqueue(11);
quietHost.Ticks.Enqueue(12);
Wave9_064_SessionTimeoutTimerPolicy.Run(quietHost, []);
Check(quietTimeout.KickFlag && quietTimeout.TimeoutTick == 12 &&
      quietHost.Events.SequenceEqual(new[] { "lock", "count", "get:0", "unlock", "tick", "tick", "send:528:0:0:0:0:", "block", "check-log:5" }),
    "timeout still sends and blocks when level-5 logging is disabled");

var failureHost = new TestHost { ServiceStarted = true, FailGetIndex = 1 };
failureHost.Sessions.AddRange([new TestSession(), new TestSession()]);
var partialSnapshot = new List<IWave9_064_Session?>();
bool threw = false;
try { Wave9_064_SessionTimeoutTimerPolicy.Run(failureHost, partialSnapshot); }
catch (InvalidOperationException ex) when (ex.Message == "get") { threw = true; }
Check(threw && failureHost.Events.Last() == "unlock" && failureHost.LockDepth == 0 &&
      partialSnapshot.Count == 1,
    "snapshot failure unlocks, propagates, and retains the copied prefix");

Console.WriteLine("Wave9/064 SelGate session timeout policy checks passed.");

sealed class TestSession : IWave9_064_Session
{
    public bool HasLastGameServer { get; set; } = true;
    public bool KickFlag { get; set; }
    public byte HandleLogin { get; set; }
    public uint TimeoutTick { get; set; }
    public uint ClientTimeoutTick { get => TimeoutTick; set => TimeoutTick = value; }
    public int ServerObjectId { get; set; }
    public int Socket { get; set; }
    public string ClientIpAddress { get; set; } = "";
    public readonly List<string> Events = [];
    public List<string>? EventsSink { get; set; }
    public void SendDefMessage(int ident, int serverObjectId, int param, int tag, int series, string message) =>
        (EventsSink ?? Events).Add($"send:{ident}:{serverObjectId}:{param}:{tag}:{series}:{message}");
}

sealed class TestHost : IWave9_064_SessionTimeoutHost
{
    public bool ServiceStarted { get; set; }
    public int ClientTimeoutMilliseconds { get; set; }
    public readonly List<string> Events = [];
    public readonly List<IWave9_064_Session?> Sessions = [];
    public readonly Queue<uint> Ticks = new();
    public int? FailGetIndex { get; set; }
    public bool LogEnabled { get; set; } = true;
    public int LockDepth { get; private set; }
    public void LockSessions() { Events.Add("lock"); LockDepth++; }
    public void UnlockSessions() { Events.Add("unlock"); LockDepth--; }
    public int SessionCount { get { Require(LockDepth == 1, "count must be read under lock"); Events.Add("count"); return Sessions.Count; } }
    public IWave9_064_Session? GetSession(int index)
    {
        Require(LockDepth == 1, "session must be read under lock");
        Events.Add($"get:{index}");
        if (FailGetIndex == index) throw new InvalidOperationException("get");
        return Sessions[index];
    }
    public uint GetTickCount() { Events.Add("tick"); return Ticks.Dequeue(); }
    public void BlockUser(IWave9_064_Session session) => Events.Add("block");
    public void FreeSocket(int socket) => Events.Add($"free:{socket}");
    public bool CheckLogLevel(int level) { Events.Add($"check-log:{level}"); return LogEnabled; }
    public void Log(string message) => Events.Add("log:" + message);
    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
}

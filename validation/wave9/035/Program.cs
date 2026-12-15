using GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// The CloseIPConnect loop skips inactive, unrelated, and pre-login session entries.
var runtime = new Runtime { ServiceStarted = true };
var preLogin = new Session(0x01020304, handleLogin: 1, serverObjectId: 4);
var established = new Session(0x01020304, handleLogin: 2, serverObjectId: 9);
var inactive = new Session(0x01020304, handleLogin: 3, serverObjectId: 8) { LastGameServerActive = false };
var otherIp = new Session(0x05060708, handleLogin: 2, serverObjectId: 5);
runtime.AddUser(null);
runtime.AddUser(preLogin);
runtime.AddUser(established);
runtime.AddUser(inactive);
runtime.AddUser(otherIp);
Wave9_035_LoginGateMiscConnectionPolicy.CloseIpConnect(runtime, 0x01020304);
Check(preLogin.Events.SequenceEqual(["free-socket"]), "pre-login matching user closes socket");
Check(established.Events.SequenceEqual(["send:528:9:0:0:0:", "kick:True"]), "established matching user receives exact message before kick flag");
Check(inactive.Events.Count == 0 && otherIp.Events.Count == 0, "inactive and unrelated sessions are skipped");

// KickUser(IP) applies one of the configured rules and only closes matching sessions for block modes.
var disabled = new Runtime { KickOverPacketSize = false, BlockMethod = LoginGateMiscBlockMethod.TemporaryBlock };
Check(Wave9_035_LoginGateMiscConnectionPolicy.KickUser(disabled, 7), "disabled policy permits packet");
Check(disabled.Events.Count == 0, "disabled policy has no effects");

var disconnect = new Runtime { KickOverPacketSize = true, BlockMethod = LoginGateMiscBlockMethod.Disconnect };
Check(!Wave9_035_LoginGateMiscConnectionPolicy.KickUser(disconnect, 7), "disconnect policy rejects oversized packet");
Check(disconnect.Events.Count == 0, "disconnect policy does not block or scan users");

var temp = new Runtime { ServiceStarted = true, KickOverPacketSize = true, BlockMethod = LoginGateMiscBlockMethod.TemporaryBlock };
var tempSession = new Session(7, 0, 1);
temp.AddUser(tempSession);
Check(!Wave9_035_LoginGateMiscConnectionPolicy.KickUser(temp, 7), "temporary block policy rejects packet");
Check(temp.Events.SequenceEqual(["temp:7"]) && tempSession.Events.SequenceEqual(["free-socket"]),
    "temporary IP rule is added before closing active sessions");

var permanent = new Runtime { ServiceStarted = false, KickOverPacketSize = true, BlockMethod = LoginGateMiscBlockMethod.PermanentBlock };
Check(!Wave9_035_LoginGateMiscConnectionPolicy.KickUser(permanent, 11), "permanent block policy rejects packet");
Check(permanent.Events.SequenceEqual(["permanent:11"]), "permanent rule is added even when service is stopped");

// Per-session KickUser and BlockUser differ in socket closure and flag timing.
var kickSession = new Session(13, 3, 1);
Wave9_035_LoginGateMiscConnectionPolicy.KickUser(temp, kickSession);
Check(kickSession.Events.SequenceEqual(["free-socket", "kick:True"]) && temp.Events[^1] == "temp:13",
    "session KickUser frees socket, marks kick, then adds temporary IP");

var blockSession = new Session(14, 3, 1);
Wave9_035_LoginGateMiscConnectionPolicy.BlockUser(permanent, blockSession);
Check(blockSession.Events.SequenceEqual(["kick:True"]) && permanent.Events[^1] == "permanent:14",
    "BlockUser marks kick without closing socket, then adds permanent IP");

var noRules = new Runtime { KickOverPacketSize = true, BlockMethod = (LoginGateMiscBlockMethod)99 };
Check(Wave9_035_LoginGateMiscConnectionPolicy.KickUser(noRules, 1), "unknown IP enum preserves initialized true result");
Check(noRules.Events.Count == 0, "unknown IP enum creates no rule");

Console.WriteLine("Wave9/035 LoginGate Misc connection checks passed.");

sealed class Runtime : ILoginGateMiscRuntime
{
    public bool ServiceStarted { get; init; }
    public bool KickOverPacketSize { get; init; }
    public LoginGateMiscBlockMethod BlockMethod { get; init; }
    private readonly List<ILoginGateMiscSession?> _users = [];
    public IReadOnlyList<ILoginGateMiscSession?> Users => _users;
    public List<string> Events { get; } = [];
    public void AddUser(ILoginGateMiscSession? user) => _users.Add(user);
    public void AddToTemporaryBlockList(int nativeIpAddress) => Events.Add($"temp:{nativeIpAddress}");
    public void AddToPermanentBlockList(int nativeIpAddress) => Events.Add($"permanent:{nativeIpAddress}");
}

sealed class Session(int nativeIpAddress, int handleLogin, int serverObjectId) : ILoginGateMiscSession
{
    public bool HasLastGameServer { get; init; } = true;
    public bool LastGameServerActive { get; init; } = true;
    public int NativeIpAddress => nativeIpAddress;
    public int HandleLogin => handleLogin;
    public int ServerObjectId => serverObjectId;
    public bool KickFlag
    {
        get => _kickFlag;
        set { _kickFlag = value; Events.Add($"kick:{value}"); }
    }
    private bool _kickFlag;
    public List<string> Events { get; } = [];
    public void SendDefMessage(ushort messageId, int serverObjectId, int param3, int param4, int param5, string text) =>
        Events.Add($"send:{messageId}:{serverObjectId}:{param3}:{param4}:{param5}:{text}");
    public void FreeUserSocket() => Events.Add("free-socket");
}

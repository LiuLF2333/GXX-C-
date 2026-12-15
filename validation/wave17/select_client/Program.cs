using System.Text;
using GameOfGeeM2.CSharp.DBServer;

namespace GameOfGeeM2.CSharp.DBServer;

public readonly record struct DefaultMessage(long Recog, ushort Ident, ushort Param, ushort Tag, ushort Series);

internal static class Program
{
    private static void Main()
    {
        var host = new Host();
        using var client = new SelectClient(host, new object());

        client.ExecGateBuffers("noise$more$");
        Check(host.Sent.Count == 0, "unframed terminators must not dispatch a command");
        Check(client.PendingGateData.Length == 0, "repeated malformed terminators clear the receive buffer");

        client.ExecGateBuffers("noise$more$stray$%-$");
        Check(host.Sent.SequenceEqual(new[] { "%++$" }),
            "frame extraction searches for the first start marker before pairing its terminator");

        client.ExecGateBuffers("%-$");
        Check(host.Sent.SequenceEqual(new[] { "%++$", "%++$" }), "valid keepalive remains functional after malformed input");
        Console.WriteLine("Wave17 SelectClient malformed-frame Release check passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private sealed class Db : ISelectRoleDatabase
    {
        public IReadOnlyList<CharacterInfo> QueryCharacters(string account) => [];
        public IReadOnlyList<DeletedCharacterInfo> QueryDeletedCharacters(string account) => [];
        public int GetCharacterCount(string account) => 0;
        public bool AddCharacter(string account, string name, bool firstCharacter, int sex, int job, int hair) => false;
        public bool SelectCharacter(string account, string name) => false;
        public bool DeleteCharacter(string account, string name) => false;
        public bool GetCharacterBaseInfo(string name, out int sex, out int job, out int level, out int lastLogin)
        { sex = job = level = lastLogin = 0; return false; }
        public bool RestoreDeletedCharacter(string account, string name) => false;
        public long GetCharacterId(string name) => -1;
    }

    private sealed class Host : ISelectClientHost
    {
        private readonly Db _db = new();
        public uint TickCount => 1000;
        public ISelectRoleDatabase Humans => _db;
        public ISelectRoleDatabase Heroes => _db;
        public bool CanCreateCharacters => false;
        public bool CanDeleteCharacters => false;
        public bool CanRestoreDeletedCharacters => false;
        public bool UseActiveRunGate => false;
        public bool DynamicIpMode => false;
        public bool DenyCharacterNames => false;
        public bool ForbidNumberNames => false;
        public bool ForbidLetterNames => false;
        public bool ShowCharacterQueryLog => false;
        public int CreateCharacterLimit => 20;
        public int DeleteCharacterLowLevel => 0;
        public int CreateCharacterCount { get; set; }
        public long NoCharacterId => -1;
        public Encoding AnsiEncoding => Encoding.Latin1;
        public string[] FirstNames => [];
        public string[] LastNames => [];
        public bool CheckSession(string account, string userIp, int sessionId) => false;
        public bool GetGlobalSessionStatus(int sessionId) => false;
        public void SetGlobalSessionNoPlay(int sessionId) { }
        public void SetGlobalSessionPlay(int sessionId) { }
        public void SendSessionMessage(ushort ident, string message) { }
        public void CloseSession(string account, int sessionId) { }
        public void Log(string message) { }
        public string GetGateRouteIp(string gateIp, out int port) { port = 0; return string.Empty; }
        public string GetActiveGateRouteIp(string gateIp, out int port) { port = 0; return string.Empty; }
        public bool CheckActiveRunGate(string gateIp, int port) => false;
        public bool IsAllowedCharacterName(string name) => true;
        public bool CheckSpecialCharacters(string name) => true;
        public bool IsDeniedCharacterName(string name) => true;
        public bool IsFilteredNewCharacterName(string name) => false;
        public bool IsNumberName(string name) => false;
        public bool IsLetterName(string name) => false;
        public DefaultMessage DecodeMessage(string encodedMessage) => default;
        public string EncodeMessage(DefaultMessage message) => string.Empty;
        public string EncodeString(string value) => value;
        public string DecodeString(string value) => value;
        public string EncodeBuffer(ReadOnlySpan<byte> value) => Convert.ToBase64String(value);
        public string RemoteAddress => string.Empty;
        public List<string> Sent { get; } = [];
        public void SendText(string text) => Sent.Add(text);
        public void SetModuleBuffer(string value) { }
    }
}

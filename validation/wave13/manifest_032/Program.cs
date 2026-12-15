using System.Text.Json;
using GameOfGeeM2.CSharp.LogDataServer;
using GameOfGeeM2.CSharp.LoginGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var sourceRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../.."));
var manifestPath = Path.Combine(sourceRoot, "CSharpPort", "validation", "wave11", "audit-assignments.json");
using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
var task = manifest.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(candidate => candidate.GetProperty("id").GetString() == "032");
var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
{
    [@"LogDataServer\uFastFileStream.pas"] = [@"CSharpPort\staged\LogDataServer\uFastFileStream.cs"],
    [@"LogDataServer\uFrmRemoteQuerySetting.pas"] = [@"CSharpPort\staged\LogDataServer\uFrmRemoteQuerySetting.cs"],
    [@"LoginGate\AcceptExWorkedThread.pas"] = [@"CSharpPort\staged\LoginGate\AcceptExWorkedThread.cs", @"CSharpPort\staged\SelGate\AcceptExWorkedThread.cs"],
    [@"LoginGate\AppMain.pas"] = [@"CSharpPort\staged\LoginGate\AppMain.cs", @"CSharpPort\staged\SelGate\AppMain.cs"],
    [@"LoginGate\ClientSession.pas"] = [@"CSharpPort\staged\LoginGate\ClientSession.cs"]
};
var rows = task.GetProperty("files").EnumerateArray().ToArray();
Check(rows.Length == expected.Count, "wave11 task 032 contains exactly five source files");
foreach (var row in rows)
{
    var source = row.GetProperty("source").GetString() ?? throw new InvalidOperationException("Missing source path.");
    Check(expected.TryGetValue(source, out var candidates), $"source belongs to the assigned task: {source}");
    var actualCandidates = row.GetProperty("stagedCandidates").EnumerateArray().Select(x => x.GetString()!).ToArray();
    Check(actualCandidates.SequenceEqual(candidates!), $"candidate list exactly matches assignment for {source}");
    Check(File.Exists(Path.Combine(sourceRoot, source)), $"Delphi source exists: {source}");
    foreach (var candidate in actualCandidates)
        Check(File.Exists(Path.Combine(sourceRoot, candidate)), $"staged candidate exists: {candidate}");
}

string Delphi(string relative) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, relative));
string Staged(string relative) => File.ReadAllText(Path.Combine(sourceRoot, "CSharpPort", "staged", relative));
static void Has(string text, string token, string description) =>
    Check(text.Contains(token, StringComparison.Ordinal), description);

var fastPas = Delphi("DelphiFastFileStream.pas");
var fastCs = Staged("LogDataServer/uFastFileStream.cs");
Has(fastPas, "FVirtualSize := NewSize", "Delphi stream tracks logical size separately");
Has(fastPas, "FBufferSize * 4", "Delphi stream reserves four mapping windows on growth");
Has(fastPas, "SetFileSize(FVirtualSize, false)", "Delphi stream trims reserved bytes at destruction");
Has(fastCs, "RoundToNextGranularity(checked(_virtualSize + _bufferSize * 4))", "managed stream retains source preallocation policy");
Has(fastCs, "_file.SetLength(_virtualSize)", "managed stream truncates physical reserve on disposal");
Check(TFastFileStream.FmCreate == ushort.MaxValue && TFastFileStream.FmShareDenyNone == 0x40,
    "TFastFileStream exposes Delphi create and share mode constants");
Check(typeof(TFastFileStream).GetMethod("WriteCount") is not null,
    "TFastFileStream exposes Delphi's byte-counting Write result");

var tempRoot = Path.Combine(Path.GetTempPath(), "manifest032-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempRoot);
try
{
    var path = Path.Combine(tempRoot, "mapped.bin");
    var payload = Enumerable.Range(0, 180_000).Select(i => unchecked((byte)(i * 29 + 7))).ToArray();
    using (var stream = new TFastFileStream(path, TFastFileStream.FmCreate))
    {
        stream.BufferSize = 0;
        Check(stream.WriteCount(payload) == payload.Length, "TFastFileStream writes across multiple mapped windows");
        Check(stream.Length == payload.Length && new FileInfo(path).Length > stream.Length,
            "TFastFileStream separates logical size from reserved physical size while open");
        Check(stream.Seek(-1, SeekOrigin.Begin) == payload.Length, "negative begin seek leaves stream position unchanged");
        stream.Seek(0, SeekOrigin.Begin);
        var actual = new byte[payload.Length];
        Check(stream.Read(actual) == payload.Length && actual.SequenceEqual(payload),
            "TFastFileStream reads back the payload across mapped windows");
    }
    Check(new FileInfo(path).Length == payload.Length, "TFastFileStream disposal trims its physical reserve");

    var readOnlyPath = Path.Combine(tempRoot, "readonly.bin");
    File.WriteAllBytes(readOnlyPath, [1, 2, 3, 4]);
    using (var readOnly = new TFastFileStream(readOnlyPath, TFastFileStream.FmOpenRead))
    {
        readOnly.Seek(1, SeekOrigin.Begin);
        readOnly.SetLength(2);
        Check(readOnly.Length == 4 && readOnly.Position == 1 && readOnly.LastError == 5,
            "read-only SetLength matches Delphi's non-throwing access-denied exit");
    }
}
finally
{
    Directory.Delete(tempRoot, recursive: true);
}

var settingsPas = Delphi("DelphiRemoteQuerySetting.pas");
var settingsCs = Staged("LogDataServer/uFrmRemoteQuerySetting.cs");
var hutilPas = Delphi("DelphiHUtil32.pas");
Has(settingsPas, "g_ControlIPList.Lock", "Delphi remote settings lock the allow list");
Has(settingsPas, "g_ControlIPList.SaveToFile(g_ControlIPFile)", "Delphi remote settings persist allow-list edits");
Has(settingsCs, "using (_host.LockAllowedControlIps())", "managed remote settings lease the allow-list lock");
Has(hutilPas, "function IsIPaddr(Ip: string): Boolean", "IP validation is source-backed by HUtil32.IsIPaddr");
Check(RemoteQuerySettingsForm.IsLegacyIpAddress("192.168.1.10"), "allow-list validator accepts decimal IPv4");
Check(RemoteQuerySettingsForm.IsLegacyIpAddress("$C0.$A8.1.$0A"), "allow-list validator accepts Delphi hexadecimal octets");
Check(RemoteQuerySettingsForm.IsLegacyIpAddress("001.002.003.004"), "allow-list validator permits decimal leading zeros like Delphi");
Check(!RemoteQuerySettingsForm.IsLegacyIpAddress("256.1.1.1") &&
      !RemoteQuerySettingsForm.IsLegacyIpAddress("1.2.3") &&
      !RemoteQuerySettingsForm.IsLegacyIpAddress("0xC0.168.1.10"),
    "allow-list validator rejects out-of-range, incomplete, and non-Delphi hexadecimal addresses");

var acceptPas = Delphi("DelphiAcceptExWorkedThread.pas");
var acceptLoginCs = Staged("LoginGate/AcceptExWorkedThread.cs");
var acceptSelCs = Staged("SelGate/AcceptExWorkedThread.cs");
Has(acceptPas, "procedure TIOCPAccepter.SetActive", "LoginGate source toggles accepter listener state");
Has(acceptPas, "PostQueuedCompletionStatus", "LoginGate source wakes workers during shutdown");
Has(acceptLoginCs, "AcceptAsync(cancellationToken)", "LoginGate candidate uses cancellable socket accepts");
Has(acceptLoginCs, "_ipFilter?.OverConnectOfIP(remote)", "LoginGate candidate applies source admission filters");
Has(acceptSelCs, "public sealed class TIOCPAccepter", "alternate assigned SelGate candidate is inspected");
Has(acceptSelCs, "AcceptAsync(cancellationToken)", "alternate candidate uses cancellable socket accepts");

var appPas = Delphi("DelphiAppMain.pas");
var appLoginCs = Staged("LoginGate/AppMain.cs");
var appSelCs = Staged("SelGate/AppMain.cs");
Has(appPas, "procedure TFormMain.CltOnRead", "Delphi LoginGate form parses game-server frames");
Has(appPas, "ArrestStringEx_Ansi(SendMsg, '#', '!', S)", "Delphi app extracts nested client frames");
Has(appPas, "CmdPack.Recog = 0", "Delphi app normalizes missing-password responses");
Has(appLoginCs, "public void CltOnRead", "LoginGate candidate implements game-server frame parsing");
Has(appLoginCs, "ParseLegacyInteger", "LoginGate candidate parses legacy session identifiers");
Has(appPas, "nMsgCount >= g_pConfig.m_nMaxClientPacketCount", "Delphi app enforces a maximum client-frame count");
Has(appLoginCs, "messageCount >= host.MaximumClientPacketCount", "LoginGate candidate enforces a maximum client-frame count");
Has(appLoginCs, "session.GameServer = null", "LoginGate candidate clears the game-server reference on user leave");
Has(appSelCs, "public sealed class TFrmMain", "alternate assigned SelGate app candidate is inspected");
Has(appSelCs, "UserReadBuffer", "alternate candidate retains client stream parsing");

var sessionPas = Delphi("DelphiClientSession.pas");
var sessionCs = Staged("LoginGate/ClientSession.cs");
Has(sessionPas, "if Len < DEF_BLOCK_SIZE", "Delphi session rejects undersized command frames");
Has(sessionPas, "m_fHandleLogin := 2", "Delphi session transitions packet handling after handshake");
Has(sessionPas, "dwTemp[3] := m_dwProtocolPassword xor dwTemp[0] xor dwTemp[1] xor dwTemp[2]",
    "Delphi session masks its protocol password across four words");
Has(sessionCs, "if (packet.Length < commandFrameLength)", "managed session enforces the source command-frame boundary");
Has(sessionCs, "m_fHandleLogin = 2", "managed session preserves the post-handshake state transition");
Has(sessionPas, "dwTemp[3] := m_dwProtocolPassword xor dwTemp[0] xor dwTemp[1] xor dwTemp[2]",
    "Delphi session sends its XOR-masked protocol password");
Has(sessionCs, "BinaryPrimitives.WriteUInt32LittleEndian(seed[12..], m_dwProtocolPassword ^ passwordMask)",
    "managed session sends the matching XOR-masked protocol password");
Has(appPas, "m_tIOCPSender.DeleteSocket(m_pOverlapSend)", "Delphi app deletes a departed game-server route");
Has(sessionCs, "public void UserLeave()", "managed session provides disconnect cleanup");

var sessionType = typeof(TSessionObj);
var checkMethod = sessionType.GetMethod(nameof(TSessionObj.ComputeClientBodyCheck))
    ?? throw new InvalidOperationException("LoginGate checksum method missing.");
foreach (var length in new[] { 0, 1, 11, 12, 13, 27 })
{
    var body = Enumerable.Range(0, length).Select(i => unchecked((byte)(i * 73 + 19))).ToArray();
    var expectedCheck = DelphiChecksum(body, 0x6a09e667);
    var actualCheck = TSessionObj.ComputeClientBodyCheck(body, 0x6a09e667);
    Check(actualCheck == expectedCheck, $"LoginGate rolling body check matches Delphi at {length} bytes");
}

Console.WriteLine("Wave13 manifest task 032 checks passed.");

static uint DelphiChecksum(ReadOnlySpan<byte> body, uint password)
{
    Span<byte> shifts = stackalloc byte[8]
    {
        (byte)(password & 0x0f), (byte)(password & 0xf0), (byte)(password & 0x00000f00), (byte)(password & 0x0000f000),
        (byte)(password & 0x000f0000), (byte)(password & 0x00f00000), (byte)(password & 0x0f000000), (byte)(password & 0xf0000000)
    };
    uint a = 0x801B0D01, b = 0x5DAE409F, c = password;
    var offset = 0;
    var remaining = body.Length;
    unchecked
    {
        while (remaining >= 12)
        {
            a += System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(body[offset..]);
            b += System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(body[(offset + 4)..]);
            c += System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(body[(offset + 8)..]);
            Mix(ref a, ref b, ref c, shifts);
            offset += 12;
            remaining -= 12;
        }
        c += (uint)body.Length;
        if (remaining >= 11) c += (uint)body[offset + 10] << 24;
        if (remaining >= 10) c += (uint)body[offset + 9] << 16;
        if (remaining >= 9) c += (uint)body[offset + 8] << 8;
        if (remaining >= 8) b += (uint)body[offset + 7] << 24;
        if (remaining >= 7) b += (uint)body[offset + 6] << 16;
        if (remaining >= 6) b += (uint)body[offset + 5] << 8;
        if (remaining >= 5) b += body[offset + 4];
        if (remaining >= 4) a += (uint)body[offset + 3] << 24;
        if (remaining >= 3) a += (uint)body[offset + 2] << 16;
        if (remaining >= 2) a += (uint)body[offset + 1] << 8;
        if (remaining >= 1) a += body[offset];
        Final(ref a, ref b, ref c, shifts);
    }
    return c;
}

static void Mix(ref uint a, ref uint b, ref uint c, ReadOnlySpan<byte> s)
{
    unchecked
    {
        a -= b; a -= c; a ^= c >> s[5]; b -= c; b -= a; b ^= a << s[7]; c -= a; c -= b; c ^= b >> s[2];
        a -= b; a -= c; a ^= c >> s[4]; b -= c; b -= a; b ^= a << s[3]; c -= a; c -= b; c ^= b >> s[0];
        a -= b; a -= c; a ^= c >> s[6]; b -= c; b -= a; b ^= a << s[1]; c -= a; c -= b; c ^= b >> 3;
    }
}

static void Final(ref uint a, ref uint b, ref uint c, ReadOnlySpan<byte> s)
{
    unchecked
    {
        a -= b; a -= c; a ^= c >> s[5]; b -= c; b -= a; b ^= a << s[7]; c -= a; c -= b; c ^= b >> s[2];
        a -= b; a -= c; a ^= c >> s[4]; b -= c; b -= a; b ^= a << s[3]; c -= a; c -= b; c ^= b << s[0];
        a -= b; a -= c; a ^= c >> s[6]; b -= c; b -= a; b ^= a << s[1]; c -= a; c -= b; c ^= b >> 3;
    }
}

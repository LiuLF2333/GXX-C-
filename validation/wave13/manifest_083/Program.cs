using System.Text.Json;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.LoginSrv;
using GameOfGeeM2.CSharp.RunGateNewIocp2;
using GameOfGeeM2.CSharp.SelGate;

string csharpRoot = FindCSharpRoot(AppContext.BaseDirectory);
string gameRoot = Directory.GetParent(csharpRoot)?.FullName
    ?? throw new DirectoryNotFoundException("Could not locate the GameOfGeeM2 source directory.");
CheckManifest(csharpRoot, gameRoot);
CheckAssignedSourceContracts(csharpRoot, gameRoot);
CheckCompiledCandidateContracts();
CheckVerifyCodeWaveBounds();
CheckWinHttpDefaultsAndInvalidUrl();

Console.WriteLine("Wave13 manifest 083 Release checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckManifest(string csharpRoot, string gameRoot)
{
    string manifestPath = Path.Combine(csharpRoot, "validation", "wave11", "audit-assignments.json");
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "083");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["RunGate-NewIOCP2/VerifyCodeUtils.pas"] = ["CSharpPort/staged/LoginSrv/VerifyCodeUtils.cs"],
        ["RunGate-NewIOCP2/WinHttp.pas"] = ["CSharpPort/staged/RunGate-NewIOCP2/WinHttp.cs"],
        ["SelGate/AcceptExWorkedThread.pas"] =
            ["CSharpPort/staged/LoginGate/AcceptExWorkedThread.cs", "CSharpPort/staged/SelGate/AcceptExWorkedThread.cs"],
        ["SelGate/AppMain.pas"] =
            ["CSharpPort/staged/LoginGate/AppMain.cs", "CSharpPort/staged/SelGate/AppMain.cs"],
        ["SelGate/ClientSession.pas"] = ["CSharpPort/staged/LoginGate/ClientSession.cs"]
    };
    JsonElement[] rows = task.GetProperty("files").EnumerateArray().ToArray();
    Check(rows.Length == expected.Count, "task 083 has its exact five assigned Delphi sources");
    var actualSources = new HashSet<string>(StringComparer.Ordinal);
    foreach (JsonElement row in rows)
    {
        string source = Normalize(row.GetProperty("source").GetString());
        string[] candidates = row.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => Normalize(candidate.GetString())).ToArray();
        Check(actualSources.Add(source), $"task 083 source is unique: {source}");
        Check(expected.TryGetValue(source, out string[]? expectedCandidates) &&
              candidates.SequenceEqual(expectedCandidates), $"task 083 candidate mapping is exact for {source}");
        Check(File.Exists(Path.Combine(gameRoot, source)), $"assigned Delphi source exists: {source}");
        foreach (string candidate in candidates)
            Check(File.Exists(Path.Combine(gameRoot, candidate)), $"assigned candidate exists: {candidate}");
    }
}

static void CheckAssignedSourceContracts(string csharpRoot, string gameRoot)
{
    string Delphi(string path) => File.ReadAllText(Path.Combine(gameRoot, path));
    string Candidate(string path) => File.ReadAllText(Path.Combine(gameRoot, path));

    string verifyPas = Delphi("RunGate-NewIOCP2/VerifyCodeUtils.pas");
    string verifyCs = Candidate("CSharpPort/staged/LoginSrv/VerifyCodeUtils.cs");
    Has(verifyPas, "procedure MakeVerifyCode(Code: string; Bitmap: TBitmap; Font: TFont; WaveValue: Integer; DrawNoise: Boolean = True", "RunGate verification-code source exposes the assigned drawing contract");
    Has(verifyPas, "DrawBackGround(G, Bitmap.Canvas.ClipRect);", "RunGate source draws its noisy background independently of the DrawNoise flag");
    Has(verifyPas, "if DrawNoise then", "RunGate DrawNoise flag gates the final arbitrary shape");
    Has(verifyPas, "DrawArbitraryShape(G, Bitmap.Width, Bitmap.Height);", "RunGate source draws its optional arbitrary shape");
    Has(verifyPas, "nx := Round(x + (Distortion * Sin(PI * y / 90.0)))", "RunGate source defines the horizontal wave transform");
    Has(verifyPas, "ny := Round(y + (Distortion * Cos(PI * x / 48.0)))", "RunGate source defines the vertical wave transform");
    Has(verifyCs, "public static void MakeVerifyCode(", "mapped verification candidate exposes its renderer contract");
    Has(verifyCs, "Math.Sin(Math.PI * y / 90.0)", "mapped verification candidate retains the source horizontal transform");
    Has(verifyCs, "Math.Cos(Math.PI * x / 48.0)", "mapped verification candidate retains the source vertical transform");
    Has(verifyCs, "if (y >= height) continue;", "mapped verification candidate skips Delphi's invalid inclusive bitmap row instead of reproducing out-of-bounds access");
    // This candidate is also assigned to LoginSrv/VerifyCodeUtils.pas in task 040,
    // whose DrawNoise behavior differs from RunGate's. Keep the shared mapping visible
    // so later edits do not silently claim one implementation matches both sources.
    string loginVerifyPas = Delphi("LoginSrv/VerifyCodeUtils.pas");
    Check(loginVerifyPas.Contains("DrawBackGround(G, Bitmap.Canvas.ClipRect, DrawNoise);", StringComparison.Ordinal) &&
          verifyCs.Contains("DrawBackground(renderer, clip, drawNoise, random);", StringComparison.Ordinal),
        "shared verification candidate's DrawNoise background branch remains traceable to its LoginSrv assignment");

    string winPas = Delphi("RunGate-NewIOCP2/WinHttp.pas");
    string winCs = Candidate("CSharpPort/staged/RunGate-NewIOCP2/WinHttp.cs");
    Has(winPas, "TRequestStatus = (rsReadyToConnect, rsConnected, rsDoRequest, rsResponseOK, rsStreamBreak, rsStreamFinished)", "WinHttp source declares the request lifecycle states");
    Has(winPas, "FUseCookies := True;", "WinHttp source enables cookies by default");
    Has(winPas, "FAcceptTypes := 'text/html, */*';", "WinHttp source default accept types are retained");
    Has(winPas, "FAgent := 'Mozilla/4.0 (compatible; MSIE 6.0; Windows NT 5.1)';", "WinHttp source default user agent is retained");
    Has(winPas, "FTimeOut := 0;", "WinHttp source default timeout is retained");
    Has(winPas, "HTTP_STATUS_PARTIAL_CONTENT", "WinHttp source accepts partial-content responses");
    Has(winPas, "function TWinHttp.DownloadFile", "WinHttp source includes resumable file download support");
    Has(winCs, "public enum TRequestStatus", "WinHttp candidate exposes request lifecycle states");
    Has(winCs, "public bool CheckUrlValid(string url)", "WinHttp candidate exposes URL validation");
    Has(winCs, "public TRequestStatus DownloadFile(string url, string localFile, string localFileCfg)", "WinHttp candidate exposes resumable file download");
    Has(winCs, "HttpStatusCode.PartialContent", "WinHttp candidate accepts partial-content responses");
    Has(winCs, "AllowAutoRedirect = true", "WinHttp candidate configures HTTP redirection");
    Has(winCs, "certificate validation enabled", "WinHttp candidate documents its platform TLS validation boundary");

    string acceptPas = Delphi("SelGate/AcceptExWorkedThread.pas");
    string acceptCs = Candidate("CSharpPort/staged/SelGate/AcceptExWorkedThread.cs");
    foreach (string constant in new[]
    {
        "MAX_GAME_USER = 1000", "MAX_LOGIN_USER = MAX_GAME_USER + 48", "RECV_BUFFER_LEN = 08 * 1024",
        "RECV_PACKET_LEN = 01 * 1024", "ACCEPTEX_POST_COUNT = 128"
    }) Has(acceptPas, constant, $"SelGate accepter source defines {constant}");
    Has(acceptCs, "public void InitServer(int port, IGameServerConnection client)", "SelGate accepter candidate configures backend ports");
    Has(acceptCs, "await listener.AcceptAsync(cancellationToken)", "SelGate accepter candidate uses cancellable managed socket accepts");
    Has(acceptCs, "_addressFilter?.ShouldBlock(remote.Address)", "SelGate accepter candidate applies its address filter before registration");
    Has(acceptCs, "_addressFilter.TryAcquireConnection(remote.Address, out nativeIp)", "SelGate accepter candidate tracks the per-address limit");
    Has(acceptCs, "_addressFilter.ReleaseAcceptedConnection(acquiredIp)", "SelGate accepter candidate releases a reservation when admission fails");
    Has(acceptCs, "public const int ACCEPTEX_POST_COUNT = 128;", "SelGate accepter candidate preserves the assigned post count");

    string appPas = Delphi("SelGate/AppMain.pas");
    string protocolPas = Delphi("SelGate/Protocol.pas");
    string appCs = Candidate("CSharpPort/staged/SelGate/AppMain.cs");
    Has(protocolPas, "_STR_GRID_IP = '网关地址'", "SelGate grid address header is defined by Delphi protocol constants");
    Has(protocolPas, "_STR_GRID_ONLINE_USER = '通讯'", "SelGate grid traffic header is defined by Delphi protocol constants");
    Has(appPas, "GridSocketInfo.Cells[0, 0] := _STR_GRID_IP", "SelGate form uses the protocol address header");
    Has(appPas, "GridSocketInfo.Cells[3, 0] := _STR_GRID_ONLINE_USER", "SelGate form uses the protocol traffic header");
    Has(appCs, "_grid.Columns.Add(\"ip\", \"网关地址\")", "SelGate candidate preserves the localized grid address header");
    Has(appCs, "_grid.Columns.Add(\"traffic\", \"通讯\")", "SelGate candidate preserves the localized grid traffic header");
    Has(appPas, "procedure TFrmMain.CltOnRead", "SelGate app source defines game-server stream parsing");
    Has(appPas, "if pTRBuf^ <> '%' then", "SelGate app source scans for percent-framed messages");
    Has(appPas, "pTRBuffer^ <> '$'", "SelGate app source terminates percent-framed messages at dollar");
    Has(appPas, "UserOBJ.ProcessSvrData", "SelGate app source dispatches complete server packets to sessions");
    Has(appCs, "public int CltOnRead(ISelGateGameServerConnection client, ReadOnlySpan<byte> buffer)", "SelGate app candidate exposes its byte-stream parser");
    Has(appCs, "buffer[pos] != (byte)'%'", "SelGate app candidate preserves the percent frame start");
    Has(appCs, "IndexOf((byte)'$')", "SelGate app candidate searches for the dollar frame end");
    Has(appCs, "session.ProcessServerData", "SelGate app candidate dispatches complete server packets");
    Has(appCs, "client.ReaderDone(pos);", "SelGate app candidate reports only consumed bytes");

    string sessionPas = Delphi("SelGate/ClientSession.pas");
    string sessionCs = Candidate("CSharpPort/staged/LoginGate/ClientSession.cs");
    Has(sessionPas, "if Len < DEF_BLOCK_SIZE then", "SelGate session source rejects an incomplete fixed command frame");
    Has(sessionPas, "DecodeBuffer(PAnsiChar(Addr), DEF_BLOCK_SIZE", "SelGate session source decodes exactly one command header");
    Has(sessionPas, "m_fHandleLogin := 0;", "SelGate session source resets its login-state field");
    string loginSessionPas = Delphi("LoginGate/ClientSession.pas");
    Has(loginSessionPas, "if Len < DEF_BLOCK_SIZE then", "candidate's actual LoginGate source rejects incomplete fixed command frames");
    Has(loginSessionPas, "m_fHandleLogin := 2", "candidate's actual LoginGate source advances packet handling state");
    Has(sessionCs, "const int commandFrameLength = 22", "mapped LoginGate session candidate retains its source command boundary");
    Has(sessionCs, "if (packet.Length < commandFrameLength)", "mapped LoginGate session candidate rejects incomplete command frames");
    Has(sessionCs, "m_fHandleLogin = 2", "mapped LoginGate session candidate retains its source packet handling state");

    string acceptLoginCs = Candidate("CSharpPort/staged/LoginGate/AcceptExWorkedThread.cs");
    string appLoginCs = Candidate("CSharpPort/staged/LoginGate/AppMain.cs");
    Has(acceptLoginCs, "public sealed class TIOCPAccepter", "alternate LoginGate accepter candidate is present");
    Has(appLoginCs, "public void CltOnRead", "alternate LoginGate app candidate is present");
    Check(File.Exists(Path.Combine(csharpRoot, "validation", "wave12", "015", "SelGateAcceptedIpFilter.Check.csproj")),
        "wave12 already has a strict accepter/IP-filter validator");
    Check(File.Exists(Path.Combine(csharpRoot, "validation", "wave13", "manifest_032", "Program.cs")),
        "wave13 task 032 validator covers LoginGate candidate variants");
    Check(File.Exists(Path.Combine(csharpRoot, "validation", "wave13", "manifest_040", "Program.cs")),
        "wave13 task 040 validator covers the shared LoginSrv verification candidate");
}

static void CheckCompiledCandidateContracts()
{
    Check(typeof(GameOfGeeM2.CSharp.SelGate.TIOCPAccepter).GetMethod("InitServer") is not null,
        "SelGate accepter alternate is compiled by the referenced port project");
    Check(typeof(GameOfGeeM2.CSharp.SelGate.TFrmMain).GetMethod("CltOnRead") is not null,
        "SelGate app alternate is compiled by the referenced port project");
    Check(typeof(GameOfGeeM2.CSharp.LoginGate.TSessionObj).GetMethod("ProcessCltData") is not null,
        "mapped LoginGate session candidate is compiled by the wave13 task 032 project");
    Check(typeof(GameOfGeeM2.CSharp.LoginGate.AcceptExSettings).GetField("ACCEPTEX_POST_COUNT") is not null,
        "LoginGate accepter alternate is compiled by the wave13 task 032 project");
    Check(typeof(GameOfGeeM2.CSharp.LoginGate.AppMain).GetMethod("CltOnRead") is not null,
        "LoginGate app alternate is compiled by the wave13 task 032 project");
}

static void CheckVerifyCodeWaveBounds()
{
    var bitmap = new MemoryBitmap(3, 2);
    for (int y = 0; y < bitmap.Height; y++)
        for (int x = 0; x < bitmap.Width; x++) bitmap.Pixels[y * bitmap.Width + x] = 10 * y + x;
    VerifyCodeUtils.ProduceWave(bitmap, 0);
    Check(bitmap.Pixels.SequenceEqual([0, 1, 2, 10, 11, 12]),
        "zero wave distortion leaves all in-bounds pixels unchanged without invoking the invalid Delphi row");
}

static void CheckWinHttpDefaultsAndInvalidUrl()
{
    using var client = new TWinHttp();
    Check(client.UseCookies && !client.UseCache && client.AcceptTypes == "text/html, */*" &&
          client.Agent == "Mozilla/4.0 (compatible; MSIE 6.0; Windows NT 5.1)" && client.TimeOut == 0,
        "WinHttp candidate initializes the source defaults");
    Check(!client.CheckUrlValid("not a URL") && client.Status == TRequestStatus.ReadyToConnect,
        "WinHttp rejects a malformed URL before issuing a request");
}

static string FindCSharpRoot(string start)
{
    DirectoryInfo? current = new(start);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "validation", "wave11", "audit-assignments.json")))
            return current.FullName;
        current = current.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate the CSharpPort validation root.");
}

static string Normalize(string? path) => path?.Replace('\\', '/')
    ?? throw new InvalidOperationException("Manifest path must not be null.");

static void Has(string text, string token, string message) =>
    Check(text.Contains(token, StringComparison.Ordinal), message);

sealed class MemoryBitmap(int width, int height) : IVerifyCodeBitmap
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public int[] Pixels { get; } = new int[checked(width * height)];
    public int GetPixel(int x, int y) => Pixels[checked(y * Width + x)];
    public void SetPixel(int x, int y, int color) => Pixels[checked(y * Width + x)] = color;
    public void Dispose() { }
}

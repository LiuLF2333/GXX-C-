using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string Normalize(string source) =>
    string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

CheckSourceAnchors();
VerifyLookupOrderAndBoundaries();
VerifyManualRefreshAndFailure();
VerifyCapacityAndCleanup();
VerifyFileHostEncodingAndNewlines();
Console.WriteLine("Wave 39/031 NoticeM cache, encoding, and cleanup checks passed.");

static void CheckSourceAnchors()
{
    string noticePascal = Normalize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "NoticeM.pas")));
    string helperPascal = Normalize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "StringListHelper.pas")));

    Check(noticePascal.Contains("CompareText(NoticeList[n14].sMsg, sStr) = 0", StringComparison.Ordinal) &&
          noticePascal.Contains("if NoticeList[n14].sList <> nil then", StringComparison.Ordinal) &&
          noticePascal.Contains("LoadList.AddStrings(NoticeList[n14].sList);", StringComparison.Ordinal),
        "Delphi scans every cache slot with CompareText and appends populated matches");
    Check(noticePascal.Contains("sList.LoadFromFile(sFileName);", StringComparison.Ordinal) &&
          noticePascal.Contains("NoticeList[n14].sMsg := sStr;", StringComparison.Ordinal) &&
          noticePascal.Contains("Result := True;", StringComparison.Ordinal),
        "Delphi loads through the string-list helper and caches the source name");
    Check(noticePascal.Contains("if NoticeList[I].sList <> nil then NoticeList[I].sList.Free;", StringComparison.Ordinal),
        "Delphi releases every populated cache list in the destructor");
    Check(helperPascal.Contains("TEncoding.GetBufferEncoding(Buffer, Encoding, DefaultEncoding)", StringComparison.Ordinal) &&
          helperPascal.Contains("SetTextStr(Encoding.GetString(Buffer, Size, Length(Buffer) - Size))", StringComparison.Ordinal),
        "Delphi notice files use buffer encoding detection before SetTextStr splitting");
}

static void VerifyLookupOrderAndBoundaries()
{
    var clock = new FakeClock(new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero));
    var host = new FakeNoticeHost("notices\\");
    using var manager = new NoticeManager(host);

    host.SetFile("É", ["upper-accent"]);
    host.SetFile("é", ["lower-accent"]);
    var upper = new List<string>();
    Check(manager.GetNoticeMsg("É", upper) && upper.SequenceEqual(["upper-accent"]),
        "non-ASCII notice name loads from disk");

    int reads = host.ReadCount;
    var lower = new List<string>();
    Check(manager.GetNoticeMsg("é", lower) && lower.SequenceEqual(["lower-accent"]) &&
          host.ReadCount == reads + 1,
        "Delphi CompareText does not equate non-ASCII case variants");

    host.SetFile("Alpha", ["ascii-cache"]);
    var alpha = new List<string>();
    Check(manager.GetNoticeMsg("Alpha", alpha) && alpha.SequenceEqual(["ascii-cache"]),
        "ASCII notice name loads");
    reads = host.ReadCount;
    var alphaVariant = new List<string>();
    Check(manager.GetNoticeMsg("aLPHa", alphaVariant) && alphaVariant.SequenceEqual(["ascii-cache"]) &&
          host.ReadCount == reads,
        "ASCII letters still match cache entries case-insensitively");

    manager.NoticeList[3].Name = "Daily";
    manager.NoticeList[3].Lines = ["first-slot"];
    manager.NoticeList[7].Name = "DAILY";
    manager.NoticeList[7].Lines = ["second-slot"];
    var ordered = new List<string> { "existing-prefix" };
    Check(manager.GetNoticeMsg("daily", ordered) &&
          ordered.SequenceEqual(["existing-prefix", "first-slot", "second-slot"]) &&
          host.ReadCount == reads,
        "cache matches append in source slot order without replacing or sorting queued lines");

    manager.NoticeList[9].Name = "Unloaded";
    manager.NoticeList[9].Lines = null;
    host.SetFile("Unloaded", ["must-not-load"]);
    int fileChecks = host.FileChecks.Count;
    var unloadedOutput = new List<string>();
    Check(!manager.GetNoticeMsg("unloaded", unloadedOutput) && unloadedOutput.Count == 0 &&
          host.FileChecks.Count == fileChecks && host.ReadCount == reads,
        "a known cache name with a null list exits without disk fallback");

    host.SetFile("Ticker", ["tick-one"]);
    var ticker = new List<string>();
    Check(manager.GetNoticeMsg("Ticker", ticker) && ticker.SequenceEqual(["tick-one"]),
        "ticker notice loads");
    clock.Advance(TimeSpan.FromDays(365));
    reads = host.ReadCount;
    var afterYear = new List<string>();
    Check(manager.GetNoticeMsg("ticker", afterYear) && afterYear.SequenceEqual(["tick-one"]) &&
          host.ReadCount == reads,
        "advancing fake time does not expire or reload a notice cache entry");
}

static void VerifyManualRefreshAndFailure()
{
    var host = new FakeNoticeHost("notices\\");
    using var manager = new NoticeManager(host);
    var output = new List<string>();

    host.SetFile("Ticker", ["initial"]);
    Check(manager.GetNoticeMsg("Ticker", output) && output.SequenceEqual(["initial"]),
        "initial ticker load succeeds");

    host.SetFile("Ticker", ["refreshed-one", "refreshed-two"]);
    output.Clear();
    Check(manager.GetNoticeMsg("ticker", output) && output.SequenceEqual(["initial"]),
        "cache remains authoritative until LoadingNotice is called");

    int reads = host.ReadCount;
    manager.LoadingNotice();
    Check(host.ReadCount == reads + 1, "LoadingNotice rereads every named entry");
    output.Clear();
    Check(manager.GetNoticeMsg("TICKER", output) &&
          output.SequenceEqual(["refreshed-one", "refreshed-two"]),
        "LoadingNotice replaces cached lines");

    string tickerPath = host.PathFor("Ticker");
    host.SetFile("Ticker", ["unavailable-refresh"]);
    host.FailOnRead.Add(tickerPath);
    manager.LoadingNotice();
    Check(host.Logs.SequenceEqual(["Error in loading notice text. file name is " + tickerPath]),
        "LoadingNotice logs the exact Delphi error text on read failure");
    output.Clear();
    Check(manager.GetNoticeMsg("ticker", output) &&
          output.SequenceEqual(["refreshed-one", "refreshed-two"]),
        "failed LoadingNotice preserves previously cached lines");

    host.SetFile("Broken", ["after-recovery"]);
    string brokenPath = host.PathFor("Broken");
    host.FailOnRead.Add(brokenPath);
    var brokenOutput = new List<string>();
    Check(manager.GetNoticeMsg("Broken", brokenOutput) && brokenOutput.Count == 0 &&
          manager.NoticeList.Any(notice => notice.Name == "Broken" && notice.CachedLines is { Count: 0 }),
        "a new notice read failure still caches the name and returns success");

    host.FailOnRead.Clear();
    manager.LoadingNotice();
    brokenOutput.Clear();
    Check(manager.GetNoticeMsg("broken", brokenOutput) && brokenOutput.SequenceEqual(["after-recovery"]),
        "a later manual refresh recovers a previously failed cache slot");
}

static void VerifyCapacityAndCleanup()
{
    var host = new FakeNoticeHost("notices\\");
    using (var manager = new NoticeManager(host))
    {
        for (int index = 0; index < NoticeManager.Capacity; index++)
        {
            string name = "Notice" + index;
            host.SetFile(name, [name]);
            Check(manager.GetNoticeMsg(name, new List<string>()), "cache slot " + index + " loads");
        }

        host.SetFile("Overflow", ["not-loaded"]);
        int reads = host.ReadCount;
        int fileChecks = host.FileChecks.Count;
        var overflow = new List<string>();
        Check(!manager.GetNoticeMsg("Overflow", overflow) && overflow.Count == 0 &&
              host.ReadCount == reads && host.FileChecks.Count == fileChecks,
            "overflow lookup fails without reading or checking a file when all 100 slots are named");
    }

    var disposedHost = new FakeNoticeHost("notices\\");
    disposedHost.SetFile("First", ["one"]);
    disposedHost.SetFile("Second", ["two"]);
    var disposedManager = new NoticeManager(disposedHost);
    Check(disposedManager.GetNoticeMsg("First", new List<string>()) &&
          disposedManager.GetNoticeMsg("Second", new List<string>()),
        "cleanup fixture loads two slots");
    IReadOnlyList<string>? firstLines = disposedManager.NoticeList[0].CachedLines;
    IReadOnlyList<string>? secondLines = disposedManager.NoticeList[1].CachedLines;
    disposedManager.Dispose();
    Check(firstLines is { Count: 0 } && secondLines is { Count: 0 },
        "Dispose clears all cached line lists");
    disposedManager.Dispose();

    bool getRejected = false;
    try { disposedManager.GetNoticeMsg("First", new List<string>()); }
    catch (ObjectDisposedException) { getRejected = true; }
    Check(getRejected, "GetNoticeMsg rejects a disposed manager");

    bool loadRejected = false;
    try { disposedManager.LoadingNotice(); }
    catch (ObjectDisposedException) { loadRejected = true; }
    Check(loadRejected, "LoadingNotice rejects a disposed manager");
}

static void VerifyFileHostEncodingAndNewlines()
{
    string directory = Path.Combine(Path.GetTempPath(), "wave39-031-notice-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        string root = directory + Path.DirectorySeparatorChar;
        var host = new NoticeFileHost(root, Encoding.Latin1);
        Check(host.Encoding.CodePage == Encoding.Latin1.CodePage,
            "explicit fallback encoding remains available");

        string utf8Path = Path.Combine(directory, "bomless-utf8.txt");
        File.WriteAllBytes(utf8Path, Encoding.UTF8.GetBytes("第一行\r\n\r\n第二行\n第三行\r第四行\r\n"));
        Check(host.ReadAllLines(utf8Path).SequenceEqual(["第一行", "", "第二行", "第三行", "第四行"]),
            "BOM-less valid UTF-8 overrides fallback and splits CRLF, LF, CR, blanks, and trailing terminator");

        using (var fileManager = new NoticeManager(host))
        {
            var lines = new List<string>();
            Check(fileManager.GetNoticeMsg("bomless-utf8", lines) &&
                  lines.SequenceEqual(["第一行", "", "第二行", "第三行", "第四行"]),
                "NoticeManager uses BOM-less UTF-8 detection through NoticeFileHost");
        }

        string bomUtf8Path = Path.Combine(directory, "bom-utf8.txt");
        File.WriteAllBytes(bomUtf8Path,
            Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("bom-a\nbom-b")).ToArray());
        Check(host.ReadAllLines(bomUtf8Path).SequenceEqual(["bom-a", "bom-b"]),
            "UTF-8 BOM is stripped before line parsing");

        string utf16LePath = Path.Combine(directory, "utf16le.txt");
        File.WriteAllBytes(utf16LePath,
            Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("wide-a\r\nwide-b")).ToArray());
        Check(host.ReadAllLines(utf16LePath).SequenceEqual(["wide-a", "wide-b"]),
            "UTF-16LE BOM selects Unicode decoding");

        string utf16BePath = Path.Combine(directory, "utf16be.txt");
        File.WriteAllBytes(utf16BePath,
            Encoding.BigEndianUnicode.GetPreamble()
                .Concat(Encoding.BigEndianUnicode.GetBytes("big-a\rbig-b")).ToArray());
        Check(host.ReadAllLines(utf16BePath).SequenceEqual(["big-a", "big-b"]),
            "UTF-16BE BOM selects big-endian decoding");

        string legacyPath = Path.Combine(directory, "legacy.txt");
        File.WriteAllBytes(legacyPath, [0x41, 0xE9, 0x0D, 0x0A]);
        Check(host.ReadAllLines(legacyPath).SequenceEqual(["Aé"]),
            "malformed UTF-8 bytes fall back to the configured ANSI-compatible encoding");

        string emptyPath = Path.Combine(directory, "empty.txt");
        File.WriteAllBytes(emptyPath, []);
        Check(host.ReadAllLines(emptyPath).Count == 0,
            "empty notice files produce no lines");
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}

sealed class FakeClock(DateTimeOffset now)
{
    public DateTimeOffset Now { get; private set; } = now;
    public void Advance(TimeSpan duration) => Now += duration;
}

sealed class FakeNoticeHost(string noticeDirectory) : INoticeManagerHost
{
    private readonly Dictionary<string, IReadOnlyList<string>> _files = new(StringComparer.Ordinal);
    public string NoticeDirectory { get; } = noticeDirectory;
    public List<string> FileChecks { get; } = [];
    public List<string> Logs { get; } = [];
    public HashSet<string> FailOnRead { get; } = new(StringComparer.Ordinal);
    public int ReadCount { get; private set; }

    public void SetFile(string noticeName, IReadOnlyList<string> lines) =>
        _files[PathFor(noticeName)] = lines.ToArray();

    public string PathFor(string noticeName) => NoticeDirectory + noticeName + ".txt";

    public bool FileExists(string path)
    {
        FileChecks.Add(path);
        return _files.ContainsKey(path);
    }

    public IReadOnlyList<string> ReadAllLines(string path)
    {
        ReadCount++;
        if (FailOnRead.Contains(path)) throw new IOException("synthetic notice read failure");
        return _files.TryGetValue(path, out IReadOnlyList<string>? lines)
            ? lines.ToArray()
            : throw new FileNotFoundException("synthetic missing notice", path);
    }

    public void LogError(string message) => Logs.Add(message);
}

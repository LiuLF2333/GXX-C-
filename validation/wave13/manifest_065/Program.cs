using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;

string repositoryRoot = FindRepositoryRoot();
CheckManifest(repositoryRoot);
CheckRunSock();
CheckSafeAreas();
CheckSellPlayers();
CheckSndaShop(repositoryRoot);
CheckAuctionRules();
CheckAlternateSndaCandidate(repositoryRoot);

Console.WriteLine("Wave13 manifest 065 checks passed.");

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + description);
}

static string FindRepositoryRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "CSharpPort", "validation", "wave11", "audit-assignments.json")))
            return directory.FullName;
    }
    throw new DirectoryNotFoundException("Could not find the repository root containing the wave11 assignments.");
}

static void CheckManifest(string root)
{
    string manifestPath = Path.Combine(root, "CSharpPort", "validation", "wave11", "audit-assignments.json");
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "065");

    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [@"M2Engine\RunSock.pas"] = [@"CSharpPort\staged\M2Engine\RunSock.cs"],
        [@"M2Engine\SafeAreaManager.pas"] = [@"CSharpPort\staged\M2Engine\SafeAreaManager.cs"],
        [@"M2Engine\SellPlayer.pas"] = [@"CSharpPort\staged\M2Engine\SellPlayer.cs"],
        [@"M2Engine\SndaShop.pas"] = [@"CSharpPort\staged\M2Engine\SndaShop.cs", @"CSharpPort\staged\M2Engine\_snda_check\SndaShop.cs"],
        [@"M2Engine\SqliteAuctionDB.pas"] = [@"CSharpPort\staged\M2Engine\SqliteAuctionDB.cs"]
    };

    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "assignment 065 has exactly five Delphi source units");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(item => item.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string[]? mapped) && candidates.SequenceEqual(mapped),
            $"assignment 065 contains the exact candidate mapping for {source}");
        Check(File.Exists(Path.Combine(root, source.Replace('\\', Path.DirectorySeparatorChar))),
            $"Delphi source is present for {source}");
        foreach (string candidate in candidates)
            Check(File.Exists(Path.Combine(root, candidate.Replace('\\', Path.DirectorySeparatorChar))),
                $"staged candidate exists for {source}: {candidate}");
    }
}

static void CheckRunSock()
{
    var header = new RunGateMessageHeader(RunGateWireProtocol.RunGateCode, 0x12345678, 0x2345, 0x3456, 0x789ABCDE, -3);
    byte[] encoded = header.Encode();
    Check(encoded.Length == RunGateMessageHeader.Size &&
          Convert.ToHexString(encoded) == "55AA55AA7856341245235634DEBC9A78FDFFFFFF",
        "RunSock header preserves Delphi's packed little-endian wire layout");
    Check(RunGateMessageHeader.Decode(encoded) == header, "RunSock header round trips");

    byte[] frame = RunGateWireProtocol.CreateOutgoingFrame(5, 91, 7, 3,
        new RunGateDefaultMessage(0x0102030405060708, 0x1122, 0x3344, 0x5566, 0x7788), [1, 2, 3]);
    Check(BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(16)) == 19,
        "positive RunSock frame length includes the 16-byte default message");
    var decoder = new RunGateFrameDecoder();
    Check(decoder.Feed([0x11, 0x22, .. frame[..24]]).Count == 0 && decoder.BufferedByteCount == 24,
        "RunSock decoder retains an incomplete frame after discarding noise");
    IReadOnlyList<RunGateInboundFrame> decoded = decoder.Feed(frame[24..]);
    Check(decoded.Count == 1 && decoded[0].Payload.Span.SequenceEqual(new byte[] { 1, 2, 3 }),
        "RunSock decoder emits the completed payload once");

    var writer = new PartialWriter();
    var queue = new RunGateSendQueue(4);
    queue.Add([10, 11, 12, 13, 14]);
    Check(queue.SendPending(writer, 100) == 2 && queue.PendingByteCount == 3 && !queue.CanSend,
        "RunSock queue preserves the unsent suffix and applies block backoff");
    Check(queue.SendPending(writer, 201) == 3 && writer.Accepted.SequenceEqual(new byte[] { 10, 11, 12, 13, 14 }),
        "RunSock queue retries in byte order after the backoff");
}

static void CheckSafeAreas()
{
    var range = new TRangeSafeArea { MapName = "Map", CenterX = 20, CenterY = 30, Range = 4 };
    Check(!range.InSafeArea(20, 30), "range bounds remain unmaterialized before Recall");
    range.Recall();
    Check(range.InSafeArea(16, 26) && range.InSafeArea(24, 34) && !range.InSafeArea(25, 34),
        "range Recall creates inclusive Delphi bounds");

    var allotype = new TAllotypeSafeArea { MapName = "Map", ID = 7 };
    allotype.Add(10, 12, 1, 0);
    allotype.Add(20, 12, 2, 1);
    allotype.Add(5, 8, 3, 2);
    allotype.Recall();
    Check(allotype.GetCenterX() == 15 && allotype.GetCenterY() == 12 && allotype.InSafeArea(15, 12),
        "allotype center uses the median row and row X span");
    Check(!allotype.InSafeArea(15, 13), "allotype area rejects a missing row");

    var manager = new TSafeAreaManager();
    manager.Add(range);
    manager.Add(allotype);
    Check(manager.Count == 2 && manager[-1] is null && manager.MapSafeArea("map") == range &&
          manager.GetAllotypeSafeArea("MAP", 7) == allotype && manager.PointInSafeArea("Map", 16, 26),
        "safe-area manager preserves indexed access and map/ID lookup");
    manager.Clear();
    Check(manager.Count == 0, "safe-area manager Clear removes the areas");
    manager.Dispose();
}

static void CheckSellPlayers()
{
    var host = new SellHost();
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    Encoding encoding = Encoding.GetEncoding(1252, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    using var list = new SellPlayerList(host, encoding);
    Check(list.AddSellPlayer("account", "Zed", "Owner", 1, 100, DateTime.UnixEpoch, false, "") &&
          list.AddSellPlayer("account", "Alpha", "Owner", 1, 200, DateTime.UnixEpoch, false, ""),
        "SellPlayer accepts and sorts new entries");
    Check(list[0].Player == "Alpha" && list.Search("zed", out int index) && index == 1,
        "SellPlayer search uses the host's case-insensitive ordering");
    Check(!list.AddSellPlayer("other", "ALPHA", "Owner", 0, 1, default, false, ""),
        "SellPlayer rejects a duplicate character");
    Check(!list.DeletePlayer("Alpha", "Different") && list.DeletePlayer("Alpha", "owner") && list.Count == 1,
        "SellPlayer deletion checks the delegater and persists an accepted delete");
}

static void CheckSndaShop(string root)
{
    string tempDirectory = Path.Combine(Path.GetTempPath(), "manifest065-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    Directory.CreateDirectory(tempDirectory);
    try
    {
        var catalog = new Catalog();
        using var list = new SndaShopList(catalog, () => tempDirectory + Path.DirectorySeparatorChar, Encoding.UTF8);
        var potion = new SndaShopItem
        {
            ShopType = 0,
            StdItem = new SndaStandardItem { Name = "Potion", Looks = 21, Price = 30 },
            GameMoney = 2,
            ImageIndex = 380,
            ImageCount = 1,
            Memo1 = "Health",
            Memo2 = "restore\r\nquickly",
            ItemCount = 2,
            BulkBuy = true,
            BulkBuyCount = 9
        };
        var sword = new SndaShopItem
        {
            ShopType = 0,
            StdItem = new SndaStandardItem { Name = "Sword", Price = 60 },
            Memo1 = "Sharp"
        };
        Check(list.Add(potion) && list.Add(sword) && !list.Add(new SndaShopItem
            { ShopType = 4, StdItem = new SndaStandardItem { Name = "pOTION" } }),
            "SndaShop adds across six buckets and rejects duplicate names");
        Check(ReferenceEquals(list.Get("POTION"), potion) && ReferenceEquals(list.GetEx("potion", 2), potion) &&
              list.GetEx("potion", 1) is null, "SndaShop Get and GetEx search name and currency");
        list.Up(sword);
        Check(ReferenceEquals(list.Items(0)[0], sword), "SndaShop Up changes order inside its type bucket");
        list.Down(sword);
        Check(ReferenceEquals(list.Items(0)[1], sword), "SndaShop Down changes order inside its type bucket");
        potion.StdItem.Price = 30;
        list.UpdateStdItem(new SndaStandardItem { Name = "potion", Looks = 22, Price = 900 });
        Check(potion.StdItem.Looks == 22 && potion.StdItem.Price == 30,
            "SndaShop catalog refresh keeps the configured shop price");

        list.SaveToFile();
        string persisted = File.ReadAllText(Path.Combine(tempDirectory, "ShopItemList.txt"), Encoding.UTF8);
        Check(persisted.Contains("Health|restore|quickly", StringComparison.Ordinal),
            "SndaShop persists Memo2 line breaks using the Delphi pipe marker");
        list.LoadFromFile();
        SndaShopItem loaded = list.Get("potion") ?? throw new InvalidOperationException("FAILED: SndaShop reloads a saved item");
        Check(list.RecordCount == 2 && loaded.Memo2 == "restore\r\nquickly" && loaded.ItemCount == 2 &&
              loaded.BulkBuy && loaded.BulkBuyCount == 9 && loaded.StdItem.Price == 30,
            $"SndaShop restores delimited fields, defaults, and price (count={list.RecordCount}, memo2={loaded.Memo2.Replace("\r", "<CR>", StringComparison.Ordinal).Replace("\n", "<LF>", StringComparison.Ordinal)}, itemCount={loaded.ItemCount}, bulk={loaded.BulkBuy}, bulkCount={loaded.BulkBuyCount}, price={loaded.StdItem.Price})");
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void CheckAuctionRules()
{
    Check(AuctionItemClassifier.Classify(new(5, 0, 0)) == AuctionItemGroup.Weapon &&
          AuctionItemClassifier.Classify(new(19, 0, 4)) == AuctionItemGroup.Special &&
          AuctionItemClassifier.Classify(new(3, 12, 0)) == AuctionItemGroup.Drug &&
          AuctionItemClassifier.Classify(new(3, 11, 0)) == AuctionItemGroup.Other,
        "auction item groups follow Delphi StdMode, Overlap, and Shape cases");

    var options = new AuctionSearchOptions
    {
        ItemName = "blade%' OR 1=1 --",
        ItemGroup = AuctionItemGroup.Weapon,
        Page = 2,
        PageSize = 7,
        ExcludedAuctionId = 12,
        ItemColorMask = 0b001001,
        ConfiguredColors = [3, 4, 5, 6, 7, 8],
        SortField = 2,
        SortAscending = false,
        MoneyType = 2,
        MinPrice = 100,
        MaxPrice = 999
    };
    AuctionSqlQuery query = SqliteAuctionDB.BuildActiveListingsQuery(options);
    Check(query.CommandText.Contains("ORDER BY A.SellingPrice DESC", StringComparison.Ordinal) &&
          query.CommandText.Contains("LIMIT @limit OFFSET @offset", StringComparison.Ordinal) &&
          query.CommandText.Contains("A.ItemColor IN (@color0, @color3)", StringComparison.Ordinal),
        "auction query applies validated sorting, paging, and configured color mapping");
    Check(query.Parameters.Single(parameter => parameter.Name == "@offset").Value.Equals(7) &&
          query.Parameters.Single(parameter => parameter.Name == "@currencyType").Value.Equals(1) &&
          query.Parameters.Single(parameter => parameter.Name == "@itemName").Value.Equals("%blade%' OR 1=1 --%") &&
          !query.CommandText.Contains("blade%' OR 1=1", StringComparison.Ordinal),
        "auction values remain parameters and UI currency maps to zero-based storage");
    Check(SqliteAuctionDB.SellerProceeds(101, 50) == 51 && SqliteAuctionDB.SellerProceeds(99, 50) == 49,
        "auction settlement preserves Delphi banker rounding and currency bounds");
    Check(SqliteAuctionDB.AddCurrencyWithCap(uint.MaxValue - 2, 30) == uint.MaxValue,
        "auction currency additions retain the Delphi upper-bound cap");
    Check(SqliteAuctionDB.AddCurrencyWithCap(10, -30) == 4_294_967_276,
        "auction currency assignment preserves the low 32 bits when a negative Int64 is narrowed to LongWord");
}

static void CheckAlternateSndaCandidate(string root)
{
    string configuration = new DirectoryInfo(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)).Parent?.Name
        ?? throw new InvalidOperationException("FAILED: determine build configuration for alternate SndaShop validator");
    string assembly = Path.Combine(root, "CSharpPort", "validation", "wave13", "manifest_065", "alternate_snda",
        "bin", configuration, "net10.0", "Manifest065.AlternateSnda.Check.dll");
    Check(File.Exists(assembly), "alternate SndaShop candidate builds in its isolated assembly");

    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
    start.ArgumentList.Add(assembly);
    using Process process = Process.Start(start) ?? throw new InvalidOperationException("FAILED: start alternate SndaShop checks");
    string stdout = process.StandardOutput.ReadToEnd();
    string stderr = process.StandardError.ReadToEnd();
    process.WaitForExit();
    Check(process.ExitCode == 0, $"alternate SndaShop checks succeed: {stdout}{stderr}");
    Console.Write(stdout);
}

sealed class PartialWriter : IRunGateSocketWriter
{
    private int _calls;
    public bool Connected => true;
    public List<byte> Accepted { get; } = [];

    public RunGateSendResult Send(ReadOnlyMemory<byte> buffer)
    {
        int length = _calls++ == 0 ? 2 : buffer.Length;
        Accepted.AddRange(buffer.Span[..length].ToArray());
        return new RunGateSendResult(length, WouldBlock: _calls == 1);
    }
}

sealed class SellHost : ISellPlayerHost
{
    public string EnvironmentDirectory => "";
    public bool MultiThreadRun => false;
    public int PendingAutoLoadSellPlayerCount => 0;
    public bool FileExists(string path) => false;
    public ISellPlayerIni OpenIni(string path) => new MemoryIni();
    public int ComparePlayerNames(string left, string right) =>
        StringComparer.InvariantCultureIgnoreCase.Compare(left, right);
    public uint GetTickCount32() => 0;
    public void SetStartAutoLoadSellPlayer(bool value) { }
    public void LockAutoLoadSellPlayerWrite(int lockId) { }
    public void UnlockAutoLoadSellPlayerWrite() { }
    public void AddOfflineSaleLogin(SellPlayerOfflineLoadRequest request) { }
    public void MainOutMessage(string message) { }
}

sealed class MemoryIni : ISellPlayerIni
{
    public int ReadInteger(string section, string key, int defaultValue) => defaultValue;
    public string ReadString(string section, string key, string defaultValue) => defaultValue;
    public DateTime ReadFixedDateTime(string section, string key, DateTime defaultValue) => defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue) => defaultValue;
    public void WriteInteger(string section, string key, int value) { }
    public void WriteString(string section, string key, string value) { }
    public void WriteFixedDateTime(string section, string key, DateTime value) { }
    public void WriteBoolean(string section, string key, bool value) { }
    public void Dispose() { }
}

sealed class Catalog : ISndaShopCatalog
{
    public SndaStandardItem? GetStdItem(string name) =>
        new() { Name = name, Looks = 1, Price = 10 };
}

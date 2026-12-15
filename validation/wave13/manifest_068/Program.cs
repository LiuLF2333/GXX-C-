using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

CheckManifestAndCoverage();
CheckCustomNpc();
CheckMagicArmor();
CheckUserCommands();
CheckLegacyShopIndexesAndFiles();
CheckUserEngineIndexes();

Console.WriteLine("Wave13 manifest 068 checks passed.");

static void CheckManifestAndCoverage()
{
    string output = AppContext.BaseDirectory;
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "audit-assignments.json")));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(entry => entry.GetProperty("id").GetString() == "068");
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["M2Engine\\uCustomNpcUtils.pas"] = "CSharpPort\\staged\\M2Engine\\uCustomNpcUtils.cs",
        ["M2Engine\\uMagicACUtils.pas"] = "CSharpPort\\staged\\M2Engine\\uMagicACUtils.cs",
        ["M2Engine\\UserCmds.pas"] = "CSharpPort\\staged\\M2Engine\\UserCmds.cs",
        ["M2Engine\\UserShopDB_Old.pas"] = "CSharpPort\\staged\\M2Engine\\UserShopDB_Old.cs",
        ["M2Engine\\UsrEngn.pas"] = "CSharpPort\\staged\\M2Engine\\UsrEngn.cs"
    };
    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 068 assigns exactly five Pascal sources");
    string portRoot = FindPortRoot(output);
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string candidate = file.GetProperty("stagedCandidates").EnumerateArray().Single().GetString()!;
        Check(expected.TryGetValue(source, out string? mapped) && candidate == mapped,
            $"task 068 has the exact candidate mapping for {source}");
        Check(File.Exists(Path.Combine(output, Path.GetFileName(source))), $"assigned Delphi source is present for {source}");
        string candidateRelative = candidate.StartsWith("CSharpPort\\", StringComparison.Ordinal)
            ? candidate["CSharpPort\\".Length..]
            : candidate;
        Check(File.Exists(Path.Combine(portRoot, candidateRelative.Replace('\\', Path.DirectorySeparatorChar))),
            $"staged candidate is present for {source}");
    }

    string[] candidates = expected.Values
        .Select(candidate => Path.GetFullPath(Path.Combine(portRoot, candidate["CSharpPort\\".Length..]
            .Replace('\\', Path.DirectorySeparatorChar))))
        .ToArray();
    foreach (string wave in new[] { "wave12", "wave13" })
    {
        string validationRoot = Path.Combine(portRoot, "validation", wave);
        foreach (string project in Directory.EnumerateFiles(validationRoot, "*.csproj", SearchOption.AllDirectories))
        {
            if (Path.GetFullPath(project).StartsWith(
                    Path.Combine(portRoot, "validation", "wave13", "manifest_068") + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase)) continue;

            XDocument projectXml = XDocument.Load(project);
            string projectDirectory = Path.GetDirectoryName(project)!;
            string[] compileFiles = projectXml.Descendants("Compile")
                .Select(element => (string?)element.Attribute("Include"))
                .Where(include => !string.IsNullOrWhiteSpace(include))
                .SelectMany(include => include!.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Where(include => !include.Contains('*') && !include.Contains('?'))
                .Select(include => Path.GetFullPath(Path.IsPathRooted(include)
                    ? include
                    : Path.Combine(projectDirectory, include.Replace('\\', Path.DirectorySeparatorChar))))
                .ToArray();
            foreach (string candidate in candidates)
                Check(!compileFiles.Contains(candidate, StringComparer.OrdinalIgnoreCase),
                    $"{wave} has no validator project compiling task 068 candidate {Path.GetFileName(candidate)}");
        }
    }

    string npc = ReadSource("uCustomNpcUtils.pas");
    string magic = ReadSource("uMagicACUtils.pas");
    string commands = ReadSource("UserCmds.pas");
    string shop = ReadSource("UserShopDB_Old.pas");
    string engine = ReadSource("UsrEngn.pas");
    Check(npc.Contains("NpcDirSections: array [DR_UP .. DR_UPLEFT]", StringComparison.Ordinal) &&
          npc.Contains("DirAction.Enabled := IniFile.ReadBool", StringComparison.Ordinal) &&
          npc.Contains("ClientConfig.wDirCount := Index", StringComparison.Ordinal),
        "custom NPC tests are anchored to direction-section, enabled-order, and count behavior in Delphi");
    Check(magic.Contains("if MagicACInfo.wMagicId = MagicID then", StringComparison.Ordinal) &&
          magic.Contains("if MagicID = 12 then", StringComparison.Ordinal) &&
          magic.Contains("if not FIsSort and (FList.Count > 1) then", StringComparison.Ordinal),
        "magic armor tests are anchored to duplicate, magic-12-default, and sticky-sort source behavior");
    Check(commands.Contains("GetValidStr3(sLineText, sCmdName, [' ', #9])", StringComparison.Ordinal) &&
          commands.Contains("if (CompareText(sCmd, FCmdList.Strings[I]) = 0)", StringComparison.Ordinal) &&
          commands.Contains("'@UserCmd' + IntToStr(Index)", StringComparison.Ordinal),
        "user command tests are anchored to parsing, CompareText matching, and script dispatch");
    Check(shop.Contains("TUserShop = packed record", StringComparison.Ordinal) &&
          shop.Contains("TUserShopItem = packed record", StringComparison.Ordinal) &&
          shop.Contains("procedure TQuickNameList.AddRecord", StringComparison.Ordinal),
        "shop tests recognize packed source records and the source's name-index contract");
    Check(engine.Contains("C := AnsiCompareText(pTMonInfo(MonsterList.Items[I]).sName, sMonName)", StringComparison.Ordinal) &&
          engine.Contains("function TUserEngine.AddMapMonGenCount", StringComparison.Ordinal) &&
          engine.Contains("function TUserEngine.GetStdItem(nItemIdx: Integer)", StringComparison.Ordinal),
        "engine tests are anchored to source monster lookup, map counters, and standard-item lookup");
}

static void CheckCustomNpc()
{
    string root = NewTempDirectory("wave13-068-npc");
    try
    {
        string directory = root + Path.DirectorySeparatorChar;
        var environment = new NpcEnvironment(directory);
        var config = new CustomNpcConfig(0x1234, environment);
        Check(config.IniFilePath == directory + "4660.ini", "custom NPC INI path concatenates the configured directory verbatim");
        config.BaseConfig.HpBackgroundOffsetX = -3;
        config.BaseConfig.DrawOrder = CustomNpcDrawOrder.EffectCharacterKeep;
        config.Directions[0].Enabled = false;
        config.Directions[1].StandIndex = 321;
        config.SaveToIniFile();

        var loaded = new CustomNpcConfig(0x1234, environment);
        Check(loaded.BaseConfig.HpBackgroundOffsetX == -3 &&
              loaded.BaseConfig.DrawOrder == CustomNpcDrawOrder.EffectCharacterKeep &&
              !loaded.Directions[0].Enabled && loaded.Directions[1].StandIndex == 321,
            "custom NPC INI settings roundtrip through the staged candidate");
        byte[] bytes = CustomNpcConfig.BuildClientConfigFile([loaded]);
        Check(bytes.Length == 318 && CustomNpcConfig.PackedClientRecordSize == 290 &&
              BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(16)) == 1 &&
              BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(24)) == CheckUnit.Crc32(bytes.AsSpan(28)),
            "custom NPC output retains the Delphi count, packed-record length, and payload CRC");
        ReadOnlySpan<byte> record = bytes.AsSpan(28);
        Check(BinaryPrimitives.ReadUInt16LittleEndian(record) == 0x1234 &&
              BinaryPrimitives.ReadUInt16LittleEndian(record[2..]) == 7,
            "custom NPC enabled directions are counted and emitted before disabled directions");
    }
    finally
    {
        Directory.Delete(root, recursive: true);
    }
}

static void CheckMagicArmor()
{
    using var list = new MagicACList();
    MagicACInfo ordinary = list.Add(9, "ordinary");
    MagicACInfo defaultMagic = list.Add(12, null);
    Check(!ordinary.Enabled && ordinary.HumanArmorBreak == 0 && defaultMagic.Enabled &&
          defaultMagic.HumanArmorBreak == 100 && defaultMagic.MonsterArmorBreak == 100 && defaultMagic.HeroArmorBreak == 100,
        "magic 12 receives source defaults while ordinary entries start disabled");
    Check(ReferenceEquals(ordinary, list.Add(9, "replacement")) && ordinary.MagicName == "ordinary",
        "duplicate magic IDs return the existing record without overwriting it");
    list.Sort();
    Check(list.IsSorted && list.Get(9) == ordinary && list.Get(12) == defaultMagic,
        "sorted magic list supports source-style ID lookup");
}

static void CheckUserCommands()
{
    string root = NewTempDirectory("wave13-068-cmd");
    try
    {
        string file = Path.Combine(root, "UserCmd.txt");
        File.WriteAllText(file, "; comment\r\nhelp 1\r\nstatus\t42\r\ninvalid nope\r\n", Encoding.ASCII);
        var runtime = new RecordingRuntime();
        var commands = new TUserCmds(root, runtime, Encoding.ASCII);
        commands.LoadFromFile();
        Check(commands.Count == 2 && commands.RecordCount == 2 && commands.Get("HELP") == 1 && commands.Get("status") == 42,
            "command loader skips comments and invalid indexes while accepting spaces and tabs");
        commands.Add("HELP", 10);
        Check(commands.Delete("help") && commands.Get("help") == 10 && commands.RecordCount == 2,
            "command deletion removes the first case-insensitive duplicate and updates the counter");
        Check(commands.GotoLable(new object(), "help") &&
              runtime.Events.SequenceEqual(["reset", "goto:@UserCmd10:False"]),
            "command dispatch resets the script counter before invoking its source label");
        commands.SaveToFile();
        Check(File.ReadAllLines(file).SequenceEqual(["status\t42", "HELP\t10"]),
            "command save writes tab-separated rows in list order");
    }
    finally
    {
        Directory.Delete(root, recursive: true);
    }
}

static void CheckLegacyShopIndexesAndFiles()
{
    var names = new QuickNameList<string>();
    names.AddRecord("Bob", "b1");
    names.AddRecord("Alice", "a1");
    names.AddRecord("Bob", "b2");
    Check(names.GetIndex("Alice") == 0 && names.Get("Bob")!.SequenceEqual(["b1", "b2"]) &&
          names.GetIndex("bob") == -1,
        "shop name buckets remain sorted, group duplicates, and compare source names ordinally");

    string root = NewTempDirectory("wave13-068-shop");
    try
    {
        string shopPath = Path.Combine(root, "shops.dat");
        using var shops = new UserShopFile(new TestShopCodec());
        shops.LoadShopList(shopPath);
        Check(shops.Add("Alpha", "acct", "Alice") && shops.QueryCharName("Alice") &&
              shops.QueryShopName("Alpha") && shops.GetShop("Alice") is { Account: "acct", Business: true },
            "shop file indexes newly written shops by master and shop name");
        Check(!shops.Add("Beta", "acct", "Alice") && shops.ResetUserShopName("Alpha", "Gamma") == 0 &&
              shops.GetShopByName("Gamma")?.MasterName == "Alice" && shops.DeleteShop("Gamma") && shops.Count == 0,
            "shop update and delete paths maintain the in-memory indexes");

        string itemPath = Path.Combine(root, "items.dat");
        using var items = new UserShopItemFile(new TestShopCodec(), shops);
        items.LoadShopItemList(itemPath);
        var item = new LegacyUserShopItemRecord
        {
            AllowSell = true,
            ItemType = 2,
            Price = 75,
            Account = "acct",
            ShopName = "Gamma",
            MasterName = "Alice",
            UserItem = new ShopUserItem { MakeIndex = 41, Payload = [1, 2, 3] }
        };
        Check(items.Add(item) && items.Count == 1 && items.SellItemCount("Alice") == 1 &&
              items.ShopToStorage("Alice", 41) && items.SellItemCount("Alice") == 0 && items.StorageItemCount("Alice") == 1 &&
              items.StorageToShop("Alice", 41) && items.SellItemCount("Alice") == 1,
            "shop item indexes track add, shop-to-storage, and storage-to-shop operations");
    }
    finally
    {
        Directory.Delete(root, recursive: true);
    }
}

static void CheckUserEngineIndexes()
{
    var host = new UnusedEngineHost();
    using var engine = new UserEngine(host);
    engine.SetMonsterCatalog([
        new MonsterInfo("Boar", 1, 4, 100),
        new MonsterInfo("Dragon", 2, 5, 200),
        new MonsterInfo("Fox", 3, 6, 300)
    ]);
    Check(engine.GetMonInfo("dragon") is { Race: 2, RaceImage: 5, Appearance: 200 } &&
          engine.GetMonRace("absent") == -1 && engine.GetMonName(3) == "Fox",
        "monster catalog supports source case-insensitive lookup and missing-value defaults");
    engine.SetStandardItems([new StandardItem("Potion", 5), new StandardItem("", 0), new StandardItem("Sword", 20)]);
    int index = -77;
    Check(engine.GetStdItem(1)?.Name == "Potion" && engine.GetStdItem(2) is null &&
          engine.GetStdItemEx("Sword", ref index)?.Weight == 20 && index == 3 &&
          engine.GetStdItemWeight(2) == 0 && engine.GetStdItemWeight(99) == 0 && engine.GetStdItemName(99) == string.Empty,
        "standard item lookups preserve one-based indexes, blank-entry behavior, and missing defaults");
    index = 1234;
    Check(engine.GetStdItemEx("missing", ref index) is null && index == 1234,
        "GetStdItemEx leaves its Delphi var index unchanged when the name is absent");
    Check(engine.GetStdItemEx(string.Empty, ref index) is null && index == 1234,
        "GetStdItemEx leaves its Delphi var index unchanged for an empty name");
    engine.SetStandardItems([new StandardItem("Potion", 5), new StandardItem("", 17), new StandardItem("Sword", 20)]);
    Check(engine.GetStdItem(2) is null && engine.GetStdItemWeight(2) == 17,
        "weight lookup reads a blank standard-item slot even when named lookup suppresses it");
    Check(engine.AddMapMonGenCount("MapA", 2) == 2 && engine.AddMapMonGenCount("mapa", 3) == 5 &&
          engine.GetMapMonGenCount("MAPA") is { MonsterCount: 5 } && engine.GetMapMonsterCounts().Count == 1,
        "map monster counters combine case-insensitive map names");

    var ordinary = new TestPlayer("Human", "Acct", "MapA", x: 12, y: 12);
    var ghost = new TestPlayer("Ghost", "Acct", "MapA", x: 13, y: 10) { IsGhost = true };
    var boundary = new TestPlayer("Boundary", "Acct", "MapA", x: 13, y: 10);
    var dummy = new TestPlayer("Dummy", "Acct", "MapA", x: 10, y: 10) { IsDummy = true };
    var offline = new TestPlayer("Offline", "Acct", "MapA", x: 10, y: 10) { IsOffline = true };
    foreach (IPlayerObject player in new IPlayerObject[] { ordinary, ghost, boundary, dummy, offline })
        Check(engine.AddPlayObject(player), "register test player " + player.CharacterName);
    Check(engine.OnlinePlayObject == 5 && engine.PlayObjectCount == 5 &&
          engine.OnlineRealPlayObject == 4 && engine.OfflineCount == 1 &&
          engine.ReallyCount == 3 && engine.DummyObjectCount == 1,
        "Delphi total counts include ghosts, real counts exclude dummies, and really-count excludes offline and dummy players");
    Check(engine.GetMapOfRangeHumanCount("MapA", 10, 10, 3) == 3 &&
          engine.GetMapOfRangeHumanCount("MapA", 10, 10, 0) == 0,
        "range count uses strict coordinate bounds and excludes ghosts");
    Check(engine.HumanIsLogined("Acct", "Human"), "online non-ghost player is recognized as logged in");
    host.SavedLogin = ("Acct", "Queued");
    Check(engine.HumanIsLogined("Acct", "Queued"), "a human queued for save is recognized as logged in");
    host.SavedLogin = ("acct", "CaseSensitive");
    Check(!engine.HumanIsLogined("Acct", "CaseSensitive"), "save-list matching keeps Delphi case-sensitive string equality");

    string source = ReadSource("UsrEngn.pas").Replace("\r\n", "\n", StringComparison.Ordinal);
    Check(source.Contains("if (abs(PlayObject.m_nCurrX - nX) < nRange) and (abs(PlayObject.m_nCurrY - nY) < nRange)", StringComparison.Ordinal) &&
          source.Contains("if not Player.m_boDummyObject", StringComparison.Ordinal) &&
          source.Contains("if (not PlayObject.m_boOffLine) and (not PlayObject.m_boDummyObject)", StringComparison.Ordinal) &&
          source.Contains("function TUserEngine.GetStdItemWeight(nItemIdx: Integer)", StringComparison.Ordinal) &&
          source.Contains("StdItem := StdItemList.Items[nItemIdx];\n      Result := StdItem.Weight;", StringComparison.Ordinal) &&
          source.Contains("if DataEngine.CheckHumanInSaveList(sAccount, sChrName) then", StringComparison.Ordinal),
        "the range, count, blank-slot-weight, and pending-save checks remain anchored to Delphi source");
}

static string FindPortRoot(string start)
{
    DirectoryInfo? current = new(start);
    while (current is not null)
    {
        if (Directory.Exists(Path.Combine(current.FullName, "validation", "wave12")) &&
            Directory.Exists(Path.Combine(current.FullName, "validation", "wave13")) &&
            Directory.Exists(Path.Combine(current.FullName, "staged")))
            return current.FullName;
        current = current.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate the CSharpPort validation root.");
}

static string ReadSource(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

static string NewTempDirectory(string prefix)
{
    string path = Path.Combine(Path.GetTempPath(), prefix + "-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(path);
    return path;
}

sealed class NpcEnvironment(string directory) : ICustomNpcConfigEnvironment
{
    public string SmartNpcDirectory { get; } = directory;
    public Encoding LegacyEncoding { get; } = Encoding.Latin1;
}

sealed class RecordingRuntime : IUserCommandRuntime
{
    public List<string> Events { get; } = [];
    public void ResetScriptGotoCount(object playObject) => Events.Add("reset");
    public void GotoLabel(object playObject, string label, bool flag) => Events.Add($"goto:{label}:{flag}");
}

sealed class TestShopCodec : IUserShopBinaryCodec
{
    private const int TextWidth = 12;
    public int ShopRecordSize => 2 + TextWidth * 3;
    public int ShopItemRecordSize => 10 + TextWidth * 4;

    public LegacyUserShopRecord ReadShop(ReadOnlySpan<byte> bytes)
    {
        RequireSize(bytes, ShopRecordSize);
        return new LegacyUserShopRecord
        {
            Deleted = bytes[0] != 0,
            Business = bytes[1] != 0,
            Account = ReadText(bytes.Slice(2, TextWidth)),
            ShopName = ReadText(bytes.Slice(2 + TextWidth, TextWidth)),
            MasterName = ReadText(bytes.Slice(2 + TextWidth * 2, TextWidth))
        };
    }

    public void WriteShop(LegacyUserShopRecord record, Span<byte> destination)
    {
        RequireSize(destination, ShopRecordSize);
        destination.Clear();
        destination[0] = record.Deleted ? (byte)1 : (byte)0;
        destination[1] = record.Business ? (byte)1 : (byte)0;
        WriteText(record.Account, destination.Slice(2, TextWidth));
        WriteText(record.ShopName, destination.Slice(2 + TextWidth, TextWidth));
        WriteText(record.MasterName, destination.Slice(2 + TextWidth * 2, TextWidth));
    }

    public LegacyUserShopItemRecord ReadShopItem(ReadOnlySpan<byte> bytes)
    {
        RequireSize(bytes, ShopItemRecordSize);
        return new LegacyUserShopItemRecord
        {
            Deleted = bytes[0] != 0,
            AllowSell = bytes[1] != 0,
            ItemType = bytes[2],
            MoneyType = bytes[3],
            Price = BinaryPrimitives.ReadInt16LittleEndian(bytes[4..]),
            UserItem = new ShopUserItem { MakeIndex = BinaryPrimitives.ReadInt32LittleEndian(bytes[6..]) },
            Account = ReadText(bytes.Slice(10, TextWidth)),
            ShopName = ReadText(bytes.Slice(10 + TextWidth, TextWidth)),
            MasterName = ReadText(bytes.Slice(10 + TextWidth * 2, TextWidth)),
            BuyerName = ReadText(bytes.Slice(10 + TextWidth * 3, TextWidth))
        };
    }

    public void WriteShopItem(LegacyUserShopItemRecord record, Span<byte> destination)
    {
        RequireSize(destination, ShopItemRecordSize);
        destination.Clear();
        destination[0] = record.Deleted ? (byte)1 : (byte)0;
        destination[1] = record.AllowSell ? (byte)1 : (byte)0;
        destination[2] = record.ItemType;
        destination[3] = record.MoneyType;
        BinaryPrimitives.WriteInt16LittleEndian(destination[4..], checked((short)record.Price));
        BinaryPrimitives.WriteInt32LittleEndian(destination[6..], record.UserItem.MakeIndex);
        WriteText(record.Account, destination.Slice(10, TextWidth));
        WriteText(record.ShopName, destination.Slice(10 + TextWidth, TextWidth));
        WriteText(record.MasterName, destination.Slice(10 + TextWidth * 2, TextWidth));
        WriteText(record.BuyerName, destination.Slice(10 + TextWidth * 3, TextWidth));
    }

    private static void RequireSize(ReadOnlySpan<byte> bytes, int expected)
    {
        if (bytes.Length != expected) throw new ArgumentException("Unexpected test record length.", nameof(bytes));
    }

    private static void RequireSize(Span<byte> bytes, int expected)
    {
        if (bytes.Length != expected) throw new ArgumentException("Unexpected test record length.", nameof(bytes));
    }

    private static string ReadText(ReadOnlySpan<byte> bytes) => Encoding.ASCII.GetString(bytes).TrimEnd('\0');

    private static void WriteText(string text, Span<byte> destination)
    {
        int length = Encoding.ASCII.GetBytes(text.AsSpan(), destination);
        destination[length..].Clear();
    }
}

sealed class UnusedEngineHost : IUserEngineHost
{
    public (string Account, string Character)? SavedLogin { get; set; }
    public bool CheckHumanInSaveList(string account, string characterName) =>
        SavedLogin is { } saved && saved.Account == account && saved.Character == characterName;
    public IPlayerObject? CreateDummy(DummyLogon dummy) => throw new InvalidOperationException("Unexpected world mutation.");
    public string GetHomeMap(IPlayerObject player, out int x, out int y) => throw new InvalidOperationException("Unexpected world mutation.");
}

sealed class TestPlayer(string characterName, string account, string mapName, int x, int y) : IPlayerObject
{
    public string CharacterName { get; } = characterName;
    public string Account { get; } = account;
    public string MapName { get; } = mapName;
    public int X { get; } = x;
    public int Y { get; } = y;
    public bool IsGhost { get; init; }
    public bool IsOffline { get; init; }
    public bool IsDummy { get; init; }
    public bool IsPasswordLocked => false;
    public bool IsObserverMode => false;
    public bool IsAdminMode => false;
    public string HomeMap { get; set; } = string.Empty;
    public int HomeX { get; set; }
    public int HomeY { get; set; }
}

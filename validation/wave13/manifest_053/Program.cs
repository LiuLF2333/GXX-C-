using System.Reflection;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

ValidateManifestCoverage();
ValidateSourceEvidence();
ValidateSessionProjection();
ValidateCustomMoneyEditor();
ValidateOnlineHumanProjection();
ValidateGameEventLifetime();
ValidateGameEventWraparound();
ValidateMapEffectTimerBoundary();
ValidateMapMagicTimerBoundary();
ValidateDealFileRoundTrip();
Console.WriteLine("Wave13 manifest_053 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

static void ValidateManifestCoverage()
{
    using JsonDocument document = JsonDocument.Parse(Read("audit-assignments.json"));
    JsonElement assignment = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(task => task.GetProperty("id").GetString() == "053");
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["M2Engine\\Forms\\ViewList2.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\ViewList2.cs",
        ["M2Engine\\Forms\\ViewOnlineHuman.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\ViewOnlineHuman.cs",
        ["M2Engine\\Forms\\ViewSession.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\ViewSession.cs",
        ["M2Engine\\GameEvent.pas"] = "CSharpPort\\staged\\M2Engine\\GameEvent.cs",
        ["M2Engine\\GameGoldDealDB.pas"] = "CSharpPort\\staged\\M2Engine\\GameGoldDealDB.cs"
    };
    JsonElement[] files = assignment.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "manifest task 053 has five source units");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string? staged), $"task 053 includes only the expected source {source}");
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(candidates.SequenceEqual([staged]), $"candidate mapping for {source} is exact");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))), $"Delphi source is present for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(staged!))), $"staged candidate is present for {source}");
    }
}

static void ValidateSourceEvidence()
{
    string sessionSource = Read("ViewSession.pas");
    string onlineSource = Read("ViewOnlineHuman.pas");
    string moneySource = Read("ViewList2.pas");
    string eventSource = Read("GameEvent.pas");
    string dealSource = Read("GameGoldDealDB.pas");
    string recordSource = Read("Grobal2.pas");

    Check(sessionSource.Contains("FrmIDSoc.m_SessionList.Lock", StringComparison.Ordinal) &&
          sessionSource.Contains("finally\r\n    FrmIDSoc.m_SessionList.UnLock", StringComparison.Ordinal) &&
          sessionSource.Contains("if not SessInfo.boClose then", StringComparison.Ordinal),
        "ViewSession source locks while reading and omits closed sessions");
    Check(onlineSource.Contains("if chkHumanHero.Checked or chkDummyHero.Checked", StringComparison.Ordinal) &&
          onlineSource.Contains("if chkDummy.Checked or chkHuman.Checked", StringComparison.Ordinal) &&
          onlineSource.Contains("if (MyGetTickCount - dwTimeOutTick > 100000)", StringComparison.Ordinal),
        "ViewOnlineHuman source applies actor filters and the strict cache timeout");
    Check(moneySource.Contains("CustomMoney.sName := '输入货币名称'", StringComparison.Ordinal) &&
          moneySource.Contains("CustomMoney.boCanSellPlayer := False", StringComparison.Ordinal) &&
          moneySource.Contains("SaveCustomMoney();\r\n  btnSaveCustomMoney.Enabled := False", StringComparison.Ordinal),
        "ViewList2 source defines the new custom-money defaults and save action");
    Check(eventSource.Contains("if MyGetTickCount - m_dwOpenStartTick > m_dwContinueTime", StringComparison.Ordinal) &&
          eventSource.Contains("Event.m_boActive and (tick_diff(Event.m_dwRunStart, MyGetTickCount) > 250)", StringComparison.Ordinal) &&
          eventSource.Contains("m_Envir.DeleteFromMap(m_nX, m_nY, Self)", StringComparison.Ordinal) &&
          eventSource.Contains("if MyGetTickCount > m_dwSpeedTick then", StringComparison.Ordinal) &&
          eventSource.Contains("if (m_Envir <> nil) and ((MyGetTickCount - m_dwRunTick) >= FAttackTime * 1000) then", StringComparison.Ordinal),
        "GameEvent source defines strict expiry, manager cadence, map removal, and distinct effect timer boundaries");
    Check(dealSource.Contains("m_FileStream.Read(DBHeader, SizeOf(TItemCount))", StringComparison.Ordinal) &&
          dealSource.Contains("DBRecord.Dealing.DealState = s_None", StringComparison.Ordinal) &&
          dealSource.Contains("DealingInfo.Dealing.DealState := s_Cancel", StringComparison.Ordinal) &&
          recordSource.Contains("TGameGoldDeal = packed record", StringComparison.Ordinal) &&
          recordSource.Contains("SellDateTime: TDateTime", StringComparison.Ordinal),
        "GameGoldDealDB source uses packed fixed records with cancel-state persistence");
}

static void ValidateSessionProjection()
{
    using var form = new TfrmViewSession(new SessionSource(
    [
        new TSessInfo("alpha", "10.0.0.1", 11, 12, 1),
        new TSessInfo("closed", "10.0.0.2", 22, 23, 2, Close: true),
        new TSessInfo("beta", "10.0.0.3", 33, 34, 3)
    ]));
    SessionSource source = (SessionSource)GetField(form, "_sessions");
    form.RefGridSession();
    Check(source.LockCount == 1 && source.UnlockCount == 1, "session list is unlocked after refresh");
    Check(form.GridSession.RowCount == 4 && Cell(form.GridSession, 1, 0) == "0" &&
          Cell(form.GridSession, 2, 0) == string.Empty && Cell(form.GridSession, 3, 0) == "2",
        "session refresh preserves source ordinals and leaves closed-session rows blank");
    Check(Cell(form.GridSession, 1, 1) == "alpha" && Cell(form.GridSession, 3, 5) == "3",
        "session refresh projects account and payment fields");

    var failingSource = new SessionSource([], throwOnRead: true);
    using var failingForm = new TfrmViewSession(failingSource);
    try { failingForm.RefGridSession(); }
    catch (InvalidOperationException) { }
    Check(failingSource.LockCount == 1 && failingSource.UnlockCount == 1,
        "session source lock is released when row access throws");
}

static void ValidateCustomMoneyEditor()
{
    var host = new CustomMoneyHost();
    using var form = new TFrmViewList2(host);
    CustomMoneyEntry added = form.AddDefaultEntry();
    Check(added.Name == "输入货币名称" && added.Group == 0 && added.Index == 0 &&
          !added.Log && !added.CanMyShop && !added.CanGameShop && !added.CanAuction && !added.CanSellPlayer,
        "custom-money insertion matches Delphi defaults");
    Check(form.DeleteSelectedEntry() && host.CustomMoney.Count == 0 && form.IsDirty,
        "custom-money delete updates the source list and marks it dirty");
    form.SaveCustomMoney();
    Check(host.SaveCount == 1 && !form.IsDirty && !form.SaveCustomMoneyButton.Enabled,
        "custom-money save invokes the host and clears the dirty state");
}

static void ValidateOnlineHumanProjection()
{
    var host = new OnlineHumanHost();
    using var form = new ViewOnlineHumanForm(host);
    Invoke(form, "LoadOnlineList");
    Invoke(form, "RenderRows");
    var grid = (DataGridView)GetField(form, "_grid");
    Check(grid.Rows.Count == 4 && Cell(grid, 0, 1) == "hero" && Cell(grid, 1, 1) == "dummy hero" &&
          Cell(grid, 2, 1) == "player" && Cell(grid, 3, 1) == "dummy",
        "online-human list uses Delphi's hero-first then player filtering order");
    Check(Cell(grid, 0, 9) == "master-ip" && Cell(grid, 0, 12) == "0" &&
          Cell(grid, 2, 12) == "42" && Cell(grid, 2, 17) == "是",
        "online-human rows project hero-master and player-only fields");

    IReadOnlyList<string> keys = Wave9_079_OnlineHumanSortKeyCarryPolicy.IpKeys(
    [host.Hero, host.Player, host.MasterlessHero]);
    Check(keys.SequenceEqual(["master-ip", "player-ip", "player-ip"]),
        "IP sort carries the previous Delphi local across a masterless hero");
}

static void ValidateGameEventLifetime()
{
    Check(TGameEvent.TickDiff(0xFFFFFFFEu, 0u) == 1u &&
          TGameEvent.TickDiff(uint.MaxValue, 0u) == 0u,
        "DWORD tick difference preserves M2Share.tick_diff's source formula at rollover boundaries");
    var runtime = new FakeEventRuntime { TickCount = 1000 };
    IGameEventRuntime previousRuntime = GameEventRuntime.Current;
    GameEventRuntime.Current = runtime;
    try
    {
        var environment = new EventEnvironment();
        var gameEvent = new TGameEvent(environment, 4, 7, 9, 100, true);
        Check(environment.Added.SequenceEqual([(4, 7, gameEvent)]) && gameEvent.m_boVisible,
            "visible event registers with its environment at creation");
        runtime.TickCount = 1100;
        gameEvent.Run();
        Check(!gameEvent.m_boClosed, "event remains open at the strict duration boundary");
        runtime.TickCount = 1101;
        gameEvent.Run();
        Check(gameEvent.m_boClosed && !gameEvent.m_boVisible && gameEvent.m_Envir is null &&
              environment.Deleted.SequenceEqual([(4, 7, gameEvent)]),
            "event expires after the strict boundary and removes itself from the map");

        var manager = new TEventManager();
        var active = new TGameEvent(environment, 2, 3, 5, 1000, false);
        manager.AddEvent(active);
        Check(ReferenceEquals(manager.GetGameEvent(environment, 2, 3, 5), active) &&
              manager.GetGameEvent(environment, 2, 3, 6) is null,
            "event manager lookup matches environment, coordinates, and type");
        manager.Dispose();
        gameEvent.Dispose();
    }
    finally
    {
        GameEventRuntime.Current = previousRuntime;
    }
}

static void ValidateGameEventWraparound()
{
    var runtime = new FakeEventRuntime { TickCount = 0xFFFFFFF0u };
    IGameEventRuntime previousRuntime = GameEventRuntime.Current;
    GameEventRuntime.Current = runtime;
    try
    {
        var gameEvent = new TGameEvent(null, 0, 0, 1, 100, false);
        runtime.TickCount = 0x54u;
        gameEvent.Run();
        Check(!gameEvent.m_boClosed, "event remains open below Delphi's strict duration boundary across DWORD wrap");
        runtime.TickCount = 0x55u;
        gameEvent.Run();
        Check(!gameEvent.m_boClosed, "Delphi rollover formula reaches the strict duration boundary one tick later");
        runtime.TickCount = 0x56u;
        gameEvent.Run();
        Check(gameEvent.m_boClosed, "event expires after its strict duration across DWORD wrap");
        gameEvent.Dispose();
    }
    finally
    {
        GameEventRuntime.Current = previousRuntime;
    }
}

static void ValidateMapEffectTimerBoundary()
{
    var runtime = new FakeEventRuntime { TickCount = 1000 };
    IGameEventRuntime previousRuntime = GameEventRuntime.Current;
    GameEventRuntime.Current = runtime;
    try
    {
        var environment = new EventEnvironment();
        var effect = new TMapEffectEvent(null, environment, 3, 4, 1, 0, 2, 3, 10, false, 0, 7);
        Check(effect.m_dwSpeedTick == 1060, "map-effect end tick uses speed, frame count, and loop count");
        runtime.TickCount = 1060;
        effect.Run();
        Check(!effect.m_boClosed, "map effect remains open exactly at its strict end tick");
        runtime.TickCount = 1061;
        effect.Run();
        Check(effect.m_boClosed && environment.Deleted.SequenceEqual([(3, 4, effect)]),
            "map effect closes and removes itself only after its end tick");
        effect.Dispose();
    }
    finally
    {
        GameEventRuntime.Current = previousRuntime;
    }
}

static void ValidateMapMagicTimerBoundary()
{
    var runtime = new FakeEventRuntime { TickCount = 1000 };
    IGameEventRuntime previousRuntime = GameEventRuntime.Current;
    GameEventRuntime.Current = runtime;
    try
    {
        var actor = new EventActor { RaceServer = GameEventConstants.RC_PLAYOBJECT };
        var environment = new EventEnvironment();
        environment.Actors.Add(actor);
        var effect = new TMapMagicGameEvent(environment, 8, 9, GameEventConstants.ET_SPRINGS1)
        {
            AttackTime = 2,
            m_nDamage = 5
        };
        runtime.TickCount = 2499;
        effect.Run();
        Check(actor.DamageCount == 0, "map-magic effect remains idle just before its inclusive attack interval");
        runtime.TickCount = 2500;
        effect.Run();
        Check(actor.DamageCount == 1, "map-magic effect applies damage at the inclusive attack interval boundary");
        effect.Dispose();
    }
    finally
    {
        GameEventRuntime.Current = previousRuntime;
    }
}

static void ValidateDealFileRoundTrip()
{
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    Encoding encoding = Encoding.GetEncoding(1252, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    var codec = new PackedGameGoldDealCodec(itemRecordSize: 1, encoding);
    Check(codec.DataRecordSize == 105, "fixed deal record size includes two 48-byte headers and nine item records");

    string directory = Path.Combine(Path.GetTempPath(), $"manifest053-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    string file = Path.Combine(directory, "deals.dat");
    try
    {
        var items = new DealItemsPayload([1, 2, 3, 4, 5, 6, 7, 8, 9]);
        using (var database = new GameGoldDealDB(codec))
        {
            database.LoadFromFile(file);
            var deal = new GameGoldDeal
            {
                DealState = GameGoldDealState.Normal,
                SellCharacterName = "Seller",
                BuyCharacterName = "Buyer",
                GameGold = 250,
                GameDiamond = 7,
                SellDateTime = DateTime.Now,
                ItemCount = 1
            };
            Check(database.Sell(deal, items) == 1 && database.Header == 1,
                "new sale appends one source record and increments the file header");
            Check(database.QueryDeal("Buyer", out GameGoldDeal? current, out DealItemsPayload? currentItems) &&
                  current?.SellCharacterName == "Seller" && currentItems?.Bytes.SequenceEqual(items.Bytes) == true,
                "buyer query returns the listing and its nine item bytes");
            Check(database.BuyerCancel("Buyer"), "buyer cancellation removes the active buyer index");
            Check(database.QuerySell("Seller", out GameGoldDeal? cancelled, out _) &&
                  cancelled?.DealState == GameGoldDealState.Cancel,
                "seller query exposes a cancelled listing");
            Check(database.SellerCancel("Seller", 0, out GameGoldDeal? returned, out DealItemsPayload? returnedItems) &&
                  returned?.DealState == GameGoldDealState.Cancel && returnedItems?.Bytes.SequenceEqual(items.Bytes) == true,
                "seller cancellation returns the persisted deal and item data");
        }

        Check(new FileInfo(file).Length == 4 + codec.DataRecordSize,
            "deal persistence writes a four-byte count followed by one packed record");
        using var reopened = new GameGoldDealDB(codec);
        reopened.LoadFromFile(file);
        var replacement = new GameGoldDeal
        {
            DealState = GameGoldDealState.Normal,
            SellCharacterName = "Seller2",
            BuyCharacterName = "Buyer2",
            GameGold = 10,
            SellDateTime = DateTime.Now
        };
        Check(reopened.Header == 1 && reopened.Sell(replacement, items) == 1 && reopened.Header == 1 &&
              reopened.QueryDeal("Buyer2", out GameGoldDeal? reloaded, out _) && reloaded?.SellCharacterName == "Seller2",
            "deal reload collects empty records for reuse without growing the packed file header");
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}

static object GetField(object instance, string name) =>
    instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(instance)
    ?? throw new InvalidOperationException($"Missing field {instance.GetType().Name}.{name}");

static void Invoke(object instance, string name) =>
    (instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"Missing method {instance.GetType().Name}.{name}"))
    .Invoke(instance, null);

static string Cell(DataGridView grid, int row, int column) =>
    Convert.ToString(grid.Rows[row].Cells[column].Value) ?? string.Empty;

sealed class SessionSource(IReadOnlyList<TSessInfo> items, bool throwOnRead = false) : IViewSessionSource
{
    public int LockCount { get; private set; }
    public int UnlockCount { get; private set; }
    public int Count => items.Count;
    public void Lock() => LockCount++;
    public void Unlock() => UnlockCount++;
    public TSessInfo GetItem(int index) => throwOnRead
        ? throw new InvalidOperationException("injected source failure")
        : items[index];
}

sealed class CustomMoneyHost : IViewList2CustomMoneyHost
{
    public IList<CustomMoneyEntry> CustomMoney { get; } = new List<CustomMoneyEntry>();
    public int SaveCount { get; private set; }
    public void SaveCustomMoney() => SaveCount++;
}

sealed class OnlineHumanHost : IViewOnlineHumanHost
{
    public OnlineHumanEntry Master { get; } = new("master", OnlineHumanKind.Player, false, 0, 0, 1, "Map", 0, 0,
        LoginIp: "master-ip", Permission: 3, LocalArea: "north");
    public OnlineHumanEntry Hero { get; }
    public OnlineHumanEntry Player { get; } = new("player", OnlineHumanKind.Player, false, 1, 2, 35, "Map2", 5, 6,
        AccountName: "account", LoginIp: "player-ip", Permission: 4, LocalArea: "south", GameGold: 42,
        IsOffline: true, AutoReply: "away");
    public OnlineHumanEntry MasterlessHero { get; }

    public OnlineHumanHost()
    {
        Hero = new OnlineHumanEntry("hero", OnlineHumanKind.Hero, false, 0, 1, 20, "HeroMap", 1, 2, Master: Master);
        MasterlessHero = new OnlineHumanEntry("masterless", OnlineHumanKind.Hero, false, 0, 1, 20, "HeroMap", 1, 2);
        Players = [Player, new OnlineHumanEntry("dummy", OnlineHumanKind.Player, true, 1, 1, 5, "Map", 0, 0)];
        Heroes = [Hero, new OnlineHumanEntry("dummy hero", OnlineHumanKind.Hero, true, 0, 1, 5, "Map", 0, 0)];
    }

    private IReadOnlyList<OnlineHumanEntry> Players { get; }
    private IReadOnlyList<OnlineHumanEntry> Heroes { get; }
    public IReadOnlyList<OnlineHumanEntry> GetPlayersSnapshot() => Players;
    public IReadOnlyList<OnlineHumanEntry> GetHeroesSnapshot() => Heroes;
    public uint TickCount => 0;
    public string GameGoldName => "Gold";
    public string GamePointName => "Point";
    public string PaymentPointName => "Payment";
    public string GameDiamondName => "Diamond";
    public string GameGirdName => "Gird";
    public int OnlineUserRefreshTime { get; set; }
    public void SaveOnlineUserRefreshTime(int index) { }
    public void MakeOfflinePlayersGhostExceptSellingPlayers() { }
    public void MakeDummyPlayersGhost() { }
    public void OpenHumanInfo(object? nativeObject, IWin32Window owner, int left, int top) { }
    public string GenderName(int value) => value.ToString();
    public string JobName(int value) => value.ToString();
    public void ShowMessage(string text, string caption, MessageBoxIcon icon) { }
}

sealed class FakeEventRuntime : IGameEventRuntime
{
    public uint TickCount { get; set; }
    public bool DisableChangeMapFireCross => false;
    public int Random(int exclusiveUpperBound) => 0;
    public int GetFireWallDamage(int damage, IGameEventActor source, IGameEventActor target, int magicIndex) => damage;
    public void LogException(string message) { }
}

sealed class EventEnvironment : IGameEventEnvironment
{
    public List<(int X, int Y, TGameEvent Event)> Added { get; } = new();
    public List<(int X, int Y, TGameEvent Event)> Deleted { get; } = new();
    public List<IGameEventActor> Actors { get; } = new();
    public void AddToMap(int x, int y, TGameEvent gameEvent) => Added.Add((x, y, gameEvent));
    public void DeleteFromMap(int x, int y, TGameEvent gameEvent) => Deleted.Add((x, y, gameEvent));
    public IReadOnlyList<IGameEventActor> GetBaseObjects(int x, int y, bool includeAll) => Actors;
    public IGameEventActor? GetMovingObject(int x, int y, bool includeAll) => null;
    public IReadOnlyList<IGameEventActor> GetRangeBaseObjects(int x, int y, int range, bool includeAll) => Array.Empty<IGameEventActor>();
}

sealed class EventActor : IGameEventActor
{
    public IGameEventEnvironment? Environment => null;
    public int X => 0;
    public int Y => 0;
    public int Direction => 0;
    public int RaceServer { get; init; }
    public bool IsGhost => false;
    public bool IsDead => false;
    public bool UnFireCross => false;
    public bool UnPoison => false;
    public bool UnParalysis => false;
    public bool UnFrozen => false;
    public bool UnCobwebWinding => false;
    public bool UnForeverFrozen => false;
    public int UnForeverFrozenRate => 0;
    public bool CobwebWindingStatus => false;
    public GameEventAbilities Abilities { get; } = new();
    public int DamageCount { get; private set; }

    public bool IsProperTarget(IGameEventActor target) => true;
    public object? UserMagicAt(int index) => null;
    public int GetMagStruckDamage(IGameEventActor attacker, int damage) => damage;
    public int NewAbilPower(int abilityIndex, int damage) => damage;
    public void SendMsg(IGameEventActor? source, int messageId, int p1, int p2, int p3, int p4, string text) { }
    public void SendRefMsg(int messageId, long p1, object? p2, long p3, long p4, string text, int delay = 0) { }
    public void OpenCobwebWinding(int seconds) { }
    public void OpenForeverFrozen(int seconds) { }
    public void OpenZeroAC(int seconds) { }
    public void OpenZeroMAC(int seconds) { }
    public void MakePosion(int poisonType, int seconds, int power) { }
    public void MakeFrozen(int seconds) { }
    public void DamageHealth(int damage) => DamageCount++;
    public void HealthSpellChanged(int value) { }
    public int StatusTime(int statusType) => 1;
}

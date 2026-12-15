using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.NewStateWin;
using GameOfGeeM2.CSharp.ClientHge.State;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ValidateManifestAndSourceEvidence();
ValidateStateWindowSlice();
ValidateFStateSlice();
ValidateHerbActorSlice();
ValidateIeCacheSlice();
ValidateImmSlice();
Console.WriteLine("Wave13 manifest_014 mapping, source, model, and ABI checks passed.");

static void ValidateManifestAndSourceEvidence()
{
    var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    var task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "014");
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Client-HGE\\GUI\\NewStateWin\\StateWindows.pas"] = "CSharpPort\\staged\\Client-HGE\\GUI\\NewStateWin\\StateWindows.cs",
        ["Client-HGE\\GUI\\Share\\FState.pas"] = "CSharpPort\\staged\\Client-HGE\\GUI\\Share\\FState.cs",
        ["Client-HGE\\HerbActor.pas"] = "CSharpPort\\staged\\Client-HGE\\HerbActor.cs",
        ["Client-HGE\\IECache.pas"] = "CSharpPort\\staged\\Client-HGE\\IECache.cs",
        ["Client-HGE\\imm.pas"] = "CSharpPort\\staged\\Client-HGE\\imm.cs"
    };
    var files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 014 contains exactly the assigned five Pascal units");
    foreach (var file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string candidate = file.GetProperty("stagedCandidates").EnumerateArray().Single().GetString()!;
        Check(expected.TryGetValue(source, out string? expectedCandidate) && candidate == expectedCandidate,
            $"task 014 maps {source} to its assigned staged candidate");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))),
            $"Pascal source evidence is copied for {source}");
    }

    string stateSource = ReadSource("StateWindows.pas");
    string statePort = ReadCandidate("GUI/NewStateWin/StateWindows.cs");
    Check(stateSource.Contains("if not Initialized then Exit;\r\n  if g_MySelf = nil then Exit;\r\n  DStateWin.Visible := not DStateWin.Visible", StringComparison.Ordinal) &&
          statePort.Contains("if (!Initialized || _host.Self is not { } self) return;\n        SelfVisible = !SelfVisible;", StringComparison.Ordinal),
        "StateWindows keeps the initialization/character guard before toggling the self panel");
    Check(stateSource.Contains("DStatePageControl.ActivePageIndex := 0;\r\n    DBasicPageControl.ActivePageIndex := 0;", StringComparison.Ordinal) &&
          stateSource.Contains("if g_MySelf.m_boTrainingXF then", StringComparison.Ordinal) &&
          stateSource.Contains("else if g_MySelf.m_boTrainingNG then", StringComparison.Ordinal) &&
          statePort.Contains("SelfBasicPageIndex = 0;", StringComparison.Ordinal) &&
          statePort.Contains("SelfMainTabsVisible[1] = self.TrainingInnerPower || self.TrainingMeridians;", StringComparison.Ordinal) &&
          statePort.Contains("SelfMainTabsVisible[2] = self.TrainingMeridians;", StringComparison.Ordinal),
        "StateWindows carries the source page defaults and the two training-derived tab gates");
    Check(stateSource.Contains("DStateWin.Left := SCREENWIDTH - DStateWin.Width - DStateWinEx.Width;", StringComparison.Ordinal) &&
          statePort.Contains("SelfPanel.Left = _host.ScreenWidth - SelfPanel.Width - ExtendedPanel.Width;", StringComparison.Ordinal),
        "StateWindows uses the source's right-edge placement formula for the extended panel");

    string fStateSource = ReadSource("FState.pas");
    string fStatePort = ReadCandidate("GUI/Share/FState.cs");
    Check(fStateSource.Contains("BOTTOMBOARD800 = 371", StringComparison.Ordinal) &&
          fStateSource.Contains("BOTTOMBOARD1024 = 2", StringComparison.Ordinal) &&
          fStateSource.Contains("AdjustAbilHints:array[0..8]", StringComparison.Ordinal) &&
          fStatePort.Contains("BottomBoard800 = 371", StringComparison.Ordinal) &&
          fStatePort.Contains("BottomBoard1024 = 2", StringComparison.Ordinal) &&
          fStatePort.Contains("AdjustAbilityHints =", StringComparison.Ordinal),
        "FState retains the shared layout constants and ability-hint table");
    Check(fStateSource.Contains("TDiceInfo = record", StringComparison.Ordinal) &&
          fStateSource.Contains("dwPlayTick:longword", StringComparison.Ordinal) &&
          fStatePort.Contains("public struct DiceInfo", StringComparison.Ordinal) &&
          fStatePort.Contains("Pack = 1", StringComparison.Ordinal),
        "FState represents the Delphi dice fields as a packed candidate record");
    Check(fStateSource.Contains("if SameText(TGuildGroup(FList.Items[I]).Name, AName)", StringComparison.Ordinal) &&
          fStatePort.Contains("StringComparison.OrdinalIgnoreCase", StringComparison.Ordinal) &&
          fStateSource.Contains("OnlineCount > P.OnlineCount", StringComparison.Ordinal) &&
          fStatePort.Contains("left.OnlineCount.CompareTo(right.OnlineCount)", StringComparison.Ordinal),
        "FState retains case-insensitive group lookup and descending online-count sort intent");

    string herbSource = ReadSource("HerbActor.pas");
    string herbPort = ReadCandidate("HerbActor.cs");
    Check(herbSource.Contains("BEEQUEENBASE = 600", StringComparison.Ordinal) &&
          herbSource.Contains("DOORDEATHEFFECTBASE = 120", StringComparison.Ordinal) &&
          herbSource.Contains("WALLLEFTBROKENEFFECTBASE = 224", StringComparison.Ordinal) &&
          herbSource.Contains("WALLRIGHTBROKENEFFECTBASE = 240", StringComparison.Ordinal) &&
          herbPort.Contains("BEEQUEENBASE = 600", StringComparison.Ordinal) &&
          herbPort.Contains("DOORDEATHEFFECTBASE = 120", StringComparison.Ordinal) &&
          herbPort.Contains("WALLLEFTBROKENEFFECTBASE = 224", StringComparison.Ordinal) &&
          herbPort.Contains("WALLRIGHTBROKENEFFECTBASE = 240", StringComparison.Ordinal),
        "HerbActor effect frame bases match the Pascal declarations");
    Check(herbSource.Contains("TDoorState = (dsOpen, dsClose, dsBroken)", StringComparison.Ordinal) &&
          herbPort.Contains("TDoorState { dsOpen, dsClose, dsBroken }", StringComparison.Ordinal) &&
          herbSource.Contains("m_nCurrentAction = SM_ATTACK06", StringComparison.Ordinal) &&
          herbPort.Contains("SM_ATTACK04 or SM_ATTACK05 or SM_ATTACK06", StringComparison.Ordinal),
        "HerbActor preserves door-state ordinals and the six basic attack actions");

    string ieSource = ReadSource("IECache.pas");
    string iePort = ReadCandidate("IECache.cs");
    Check(ieSource.Contains("acardFilterOptionValues:array[TFilterOption] of Cardinal = (\r\n    $00000001, $00000002, $00000004, $00100000, $00200000,\r\n    $00000010, $00000020, $00010000, $00020000)", StringComparison.Ordinal) &&
          iePort.Contains("NormalEntry = 0x00000001", StringComparison.Ordinal) &&
          iePort.Contains("CookieEntry = 0x00100000", StringComparison.Ordinal) &&
          iePort.Contains("UrlHistoryEntry = 0x00200000", StringComparison.Ordinal) &&
          iePort.Contains("OcxEntry = 0x00020000", StringComparison.Ordinal),
        "IECache filter flags preserve the Pascal ordinal-to-native-mask table");
    Check(ieSource.Contains("GROUPNAME_MAX_LENGTH = 120", StringComparison.Ordinal) &&
          ieSource.Contains("GROUP_OWNER_STORAGE_SIZE = 4", StringComparison.Ordinal) &&
          iePort.Contains("SizeConst = 120", StringComparison.Ordinal) &&
          iePort.Contains("SizeConst = 4", StringComparison.Ordinal),
        "IECache preserves native group name and owner-storage capacities");
    Check(ieSource.Contains("RetrieveUrlCacheEntryStream(PChar(Url), T^, D, TRUE, 0)", StringComparison.Ordinal) &&
          iePort.Contains("ref infoSize, true, 0)", StringComparison.Ordinal),
        "IECache opens cache streams with random-read mode before offset reads");

    Type native = typeof(IECache).GetNestedType("Native", BindingFlags.NonPublic)!;
    Type entryInfo = native.GetNestedType("NativeCacheEntryInfo", BindingFlags.NonPublic)!;
    Type reservedUnion = native.GetNestedType("NativeCacheEntryReserved", BindingFlags.NonPublic)!;
    int expectedInfoSize = IntPtr.Size == 8 ? 112 : 80;
    int expectedUnionOffset = IntPtr.Size == 8 ? 104 : 76;
    Check(Marshal.SizeOf(entryInfo) == expectedInfoSize &&
          Marshal.OffsetOf(entryInfo, "ReservedFields").ToInt32() == expectedUnionOffset,
        "IECache native entry structure size and trailing union offset match WinINet ABI");
    Check(Marshal.SizeOf(reservedUnion) == sizeof(uint) &&
          Marshal.OffsetOf(reservedUnion, "Reserved").ToInt32() == 0 &&
          Marshal.OffsetOf(reservedUnion, "ExemptDelta").ToInt32() == 0,
        "IECache dwReserved and dwExemptDelta share the native DWORD union storage");

    string immSource = ReadSource("imm.pas");
    string immPort = ReadCandidate("imm.cs");
    Check(immSource.Contains("STYLE_DESCRIPTION_SIZE = 32", StringComparison.Ordinal) &&
          immSource.Contains("VK_PROCESSKEY = $E5", StringComparison.Ordinal) &&
          immSource.Contains("IMM_ERROR_NODATA = -1", StringComparison.Ordinal) &&
          immPort.Contains("STYLE_DESCRIPTION_SIZE = 32U", StringComparison.Ordinal) &&
          immPort.Contains("VK_PROCESSKEY = 0xE5U", StringComparison.Ordinal) &&
          immPort.Contains("IMM_ERROR_NODATA = -1", StringComparison.Ordinal),
        "IMM keeps the source key, style-description capacity, and signed error values");
    Check(immSource.Contains("function ImmGetCompositionString; external imm32 name 'ImmGetCompositionStringA'", StringComparison.Ordinal) &&
          immSource.Contains("function ImmGetCompositionStringW; external imm32 name 'ImmGetCompositionStringW'", StringComparison.Ordinal) &&
          immPort.Contains("EntryPoint = \"ImmGetCompositionStringA\"", StringComparison.Ordinal) &&
          immPort.Contains("EntryPoint = \"ImmGetCompositionStringW\"", StringComparison.Ordinal),
        "IMM retains the ANSI default and explicit Unicode composition-string entry points");
}

static void ValidateStateWindowSlice()
{
    var host = new StateHost
    {
        SelfValue = new(false, false, false, "Alice", 42),
        ScreenWidthValue = 800,
        ShowExtended = true
    };
    var state = new StateWindows(host, 250, 440, 180, 440);
    state.OpenMyStatus();
    Check(!state.SelfVisible, "uninitialized status action is a no-op");
    state.SelfPanel.Left = 500;
    state.Initialize();
    state.OpenMyStatus();
    Check(state.SelfVisible && state.SelfName == "Alice" && !state.SelfIsMale,
        "opening self status refreshes the character's source fields");
    Check(state.ExtendedVisible && state.SelfPanel.Left == 370 && state.ExtendedPanel.Left == 620,
        "default extended panel is positioned by the source right-edge formula");
    state.OpenMyStatus();
    Check(!state.SelfVisible && !state.ExtendedVisible && !state.ExtendedButtonOpen,
        "toggling self status closed also hides the extended panel");
    state.OpenMyMagic();
    Check(state.SelfVisible && state.SelfMainPageIndex == 0 && state.SelfBasicPageIndex == 5,
        "magic shortcut selects the sixth basic page");
    state.SetSelfMainTabs(new(false, true, false, "", 0));
    Check(state.SelfMainTabsVisible.SequenceEqual([true, true, false]), "inner-power training exposes two self tabs");
    state.SetSelfMainTabs(new(false, false, true, "", 0));
    Check(state.SelfMainTabsVisible.SequenceEqual([true, true, true]), "meridian training exposes all self tabs");
    host.HeroValue = new(true, false, true, "Hero", 7);
    state.OpenHeroStateWinDlg();
    Check(state.HeroVisible && state.HeroMainTabsVisible.SequenceEqual([true, true, true]),
        "hero tab visibility follows the same training gate");
    state.Close();
    Check(!state.SelfVisible && !state.HeroVisible && state.SelectedPetIndex == -1,
        "global close hides state panels and clears the selected pet");
}

static void ValidateFStateSlice()
{
    Check(FStateLayout.BottomBoard800 == 371 && FStateLayout.BottomBoard1024 == 2 &&
          FStateLayout.AdjustAbilityHints.Length == 9 && FStateLayout.NormalizeHintWindow(-1) == 0 &&
          FStateLayout.NormalizeHintWindow(2) == 2 && (int)SpotDialogMode.PleaseDrink == 4,
        "FState constants, hint range, and spot-dialog ordinal");
    Check(Marshal.SizeOf<DiceInfo>() == 28 && Marshal.OffsetOf<DiceInfo>(nameof(DiceInfo.PlayTick)).ToInt32() == 24,
        "FState packed dice record retains the Pascal size and field offset");

    var guilds = new ShowGuildList();
    guilds.Add("low", 2, 100);
    guilds.Add("high-total", 5, 20);
    guilds.Add("high-small", 5, 10);
    guilds.Add("high-total-2", 5, 20);
    guilds.DoSort();
    Check(guilds.Snapshot().Select(item => item.GuildName)
            .SequenceEqual(["high-total-2", "high-total", "high-small", "low"]),
        "FState midpoint quicksort retains its tie exchange order");
    var groups = new GuildGroupList();
    groups.Add(1, "战士");
    Check(groups.FindGroupIndex("战士") == 0 && groups.FindGroupIndex("戰士") == -1,
        "guild-group name lookup follows source case-insensitive text matching");
}

static void ValidateHerbActorSlice()
{
    Check(HerbActorConstants.BEEQUEENBASE == 600 && HerbActorConstants.DOORDEATHEFFECTBASE == 120 &&
          HerbActorConstants.WALLLEFTBROKENEFFECTBASE == 224 && HerbActorConstants.WALLRIGHTBROKENEFFECTBASE == 240,
        "HerbActor frame base constants compile with their source values");
    Check((int)TDoorState.dsOpen == 0 && (int)TDoorState.dsClose == 1 && (int)TDoorState.dsBroken == 2,
        "HerbActor door state enum ordinals");
    Check(TKillingHerb.IsBasicAttack(GameOfGeeM2.CSharp.ClientHge.Engine.TActor.SM_ATTACK01) &&
          TKillingHerb.IsBasicAttack(GameOfGeeM2.CSharp.ClientHge.Engine.TActor.SM_ATTACK06) &&
          !TKillingHerb.IsBasicAttack(GameOfGeeM2.CSharp.ClientHge.Engine.TActor.SM_HIT),
        "HerbActor basic-attack classifier uses the six source attack actions");
}

static void ValidateIeCacheSlice()
{
    Check((uint)CacheEntryFilterOptions.NormalEntry == 0x00000001 &&
          (uint)CacheEntryFilterOptions.CookieEntry == 0x00100000 &&
          (uint)CacheEntryFilterOptions.UrlHistoryEntry == 0x00200000 &&
          (uint)CacheEntryFilterOptions.OcxEntry == 0x00020000,
        "IECache native cache-entry flag values");
    using var cache = new IECache();
    Check(cache.FilterOptions == (CacheEntryFilterOptions.NormalEntry | CacheEntryFilterOptions.CookieEntry |
          CacheEntryFilterOptions.UrlHistoryEntry | CacheEntryFilterOptions.TrackOfflineEntry |
          CacheEntryFilterOptions.TrackOnlineEntry | CacheEntryFilterOptions.StickyEntry),
        "IECache default selected filters match the Pascal component constructor");
}

static void ValidateImmSlice()
{
    Check(Imm.VK_PROCESSKEY == 0xE5 && Imm.STYLE_DESCRIPTION_SIZE == 32 &&
          Imm.IMM_ERROR_NODATA == -1 && Imm.IMM_ERROR_GENERAL == -2 && Imm.CFS_SCREEN == 4,
        "IMM source constants and signed error ordinals");
    Check(Marshal.SizeOf<COMPOSITIONFORM>() == 28 && Marshal.SizeOf<CANDIDATEFORM>() == 32 &&
          Marshal.SizeOf<CANDIDATELIST>() == 28 && Marshal.SizeOf<REGISTERWORDA>() == IntPtr.Size * 2,
        "IMM native structure layouts follow the Windows declarations");
    MethodInfo ansi = typeof(Imm).GetMethod(nameof(Imm.ImmGetCompositionStringA))!;
    MethodInfo unicode = typeof(Imm).GetMethod(nameof(Imm.ImmGetCompositionStringW))!;
    Check(ansi.GetCustomAttribute<DllImportAttribute>()?.EntryPoint == "ImmGetCompositionStringA" &&
          unicode.GetCustomAttribute<DllImportAttribute>()?.EntryPoint == "ImmGetCompositionStringW",
        "IMM ANSI and Unicode P/Invoke entry points");
}

static string ReadSource(string fileName) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName));

static string ReadCandidate(string relativePath)
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        string path = Path.Combine(directory.FullName, "staged", "Client-HGE", relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(path)) return File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
    }
    throw new FileNotFoundException($"Could not locate staged candidate {relativePath}.");
}

sealed class StateHost : IStateWindowsHost
{
    public StateWindowCharacter? SelfValue { get; set; }
    public StateWindowCharacter? HeroValue { get; set; }
    public StateWindowUser CurrentUser { get; set; }
    public bool ShowExtended { get; set; }
    public int ScreenWidthValue { get; set; }
    public StateWindowCharacter? Self => SelfValue;
    public StateWindowCharacter? Hero => HeroValue;
    public bool ShowExtendedPanelByDefault => ShowExtended;
    public int ScreenWidth => ScreenWidthValue;
    public void RefreshSelfFashionAndJewelry() { }
    public void RefreshHeroFashionAndJewelry() { }
    public void RefreshUserFashionAndJewelry() { }
    public void RefreshExtendedPanel() { }
    public void ClearTitleHint() { }
}

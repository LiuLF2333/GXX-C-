using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Bass;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string gameRoot = FindGameRoot();
ValidateSourceEvidence(gameRoot);
ValidateBassSound();
ValidateDllLoader();
ValidateProcessModules();
ValidateClientEvents();
ValidateClFunc();
Console.WriteLine("Wave13 manifest_002 production-linked checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Client-HGE", "Bass", "BassSound.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void ValidateSourceEvidence(string root)
{
    string Read(string relative) => File.ReadAllText(Path.Combine(root, relative));
    string bassSource = Read("Client-HGE/Bass/BassSound.pas");
    string bassPort = Read("CSharpPort/staged/Client-HGE/Bass/BassSound.cs");
    Check(bassSource.Contains("if FActive then\r\n          BASS_ChannelSetAttribute(Sound.FHandle, BASS_ATTRIB_VOL, g_SoundVolume / 100)", StringComparison.Ordinal) &&
          bassPort.Contains("sound.SetVolume(_active ? SoundVolume / 100f : 0f);", StringComparison.Ordinal),
        "RepeatMusic updates volume in the same pass as loop count");
    Check(bassSource.Contains("FFileNameList.AddObject(FileName, TObject(0))", StringComparison.Ordinal) &&
          !bassSource.Contains("FFileNameList.Delete", StringComparison.Ordinal) &&
          bassPort.Contains("DecrementFileUse(oldest.FileName)", StringComparison.Ordinal) &&
          bassPort.Contains("DecrementFileUse(sound.FileName)", StringComparison.Ordinal),
        "burst-use counts are only decremented by timer cleanup in the port, not Stop/deactivation");
    Check(bassSource.Contains("sntMOD: Handle := BASS_MusicLoad", StringComparison.Ordinal) &&
          bassSource.Contains("if (Handle = 0) then begin", StringComparison.Ordinal) &&
          bassPort.Contains("if (type == SoundType.Mod)", StringComparison.Ordinal) &&
          bassPort.Contains("ErrorEvent($\"Unable to load sound {fileName} - BASS errocode {_backend.GetErrorCode()}\")", StringComparison.Ordinal),
        "unsupported MOD playback preserves the source's zero-handle error callback");

    string loaderSource = Read("Client-HGE/Bass/DLLLoader.pas");
    string loaderPort = Read("CSharpPort/staged/Client-HGE/Bass/DLLLoader.cs");
    Check(loaderSource.Contains("if ASSIGNED(Stream) then begin", StringComparison.Ordinal) &&
          loaderPort.Contains("if (stream is null) return false;", StringComparison.Ordinal),
        "null stream preserves TDLLLoader.Load false-return behavior");
    Check(loaderSource.Contains("IMAGE_REL_BASED_HIGHADJ: begin\r\n                // ???\r\n              end", StringComparison.Ordinal) &&
          loaderPort.Contains("The Delphi loader's relocation case has no default arm", StringComparison.Ordinal),
        "unsupported relocation entries remain ignored like the source switch");

    string eventSource = Read("Client-HGE/clEvent.pas");
    string eventPort = Read("CSharpPort/staged/Client-HGE/clEvent.cs");
    Check(eventSource.Contains("constructor Create(svid:Int64; ax, ay, evtype:Integer);", StringComparison.Ordinal) &&
          eventPort.Contains("public TClEvent(long serverId, int x, int y, int eventType)", StringComparison.Ordinal),
        "base client event construction stays public");
    Check(eventSource.Contains("ET_FIREDRAGON:begin\r\n        if m_dwCurframe >= 35 then begin", StringComparison.Ordinal) &&
          eventPort.Contains("ClEventConstants.FireDragon: RunExpiring(35, null, fireFrame != m_dwCurfRame, stopEvenWhenKept: true)", StringComparison.Ordinal),
        "fire dragon follows unconditional source expiry even when KeepShow is set");

    string processSource = Read("Client-HGE/CheckProcessModules.pas");
    string processPort = Read("CSharpPort/staged/Client-HGE/CheckProcessModules.cs");
    Check(processSource.Contains("if BlackModuleMD5List.Exists(sMD5) then begin", StringComparison.Ordinal) &&
          processPort.Contains("if (_blackModuleMd5.Contains(md5))", StringComparison.Ordinal) &&
          processSource.Contains("if sCopyright <> '' then begin", StringComparison.Ordinal) &&
          processPort.Contains("copyright.Contains(known, StringComparison.OrdinalIgnoreCase)", StringComparison.Ordinal),
        "blacklist precedence and copyright trust checks retain source order/intent");

    string funcSource = Read("Client-HGE/ClFunc.pas");
    string funcPort = Read("CSharpPort/staged/Client-HGE/ClFunc.cs");
    Check(funcSource.Contains("function CheckItemNeed(BagItem:PTClientItem):Boolean;", StringComparison.Ordinal) &&
          funcPort.Contains("public static bool CheckItemNeed(ItemProfile item, CharacterRequirements player)", StringComparison.Ordinal) &&
          funcSource.Contains("function GetFlyDirection16(sx, sy, ttx, tty:Integer):Integer;", StringComparison.Ordinal) &&
          funcPort.Contains("public static int GetFlyDirection16(int sx, int sy, int targetX, int targetY)", StringComparison.Ordinal),
        "the deterministic client helpers remain mapped to their Pascal entry points");
}

static void ValidateBassSound()
{
    string mp3 = TempFile("manifest002", ".mp3");
    string mod = TempFile("manifest002", ".mod");
    File.WriteAllBytes(mp3, Array.Empty<byte>());
    File.WriteAllBytes(mod, Array.Empty<byte>());
    try
    {
        BassSound.SoundVolume = 100;
        BassSound.LogonTick = 500;
        var backend = new FakeBassBackend();
        using (var manager = NewSoundManager(backend, () => 2500))
        {
            manager.Initialize(IntPtr.Zero);
            manager.Active = true;
            manager.PlayMusic(mp3, -1, stopBefore: true);
            BassSound.SoundVolume = 37;
            manager.RepeatMusic(false);
            Check(backend.LastVolume == 0.37f, "RepeatMusic writes current active volume");
            manager.Active = false;
            Check(backend.LastVolume == 0f, "deactivation mutes music");
            manager.FinalizeSounds();
        }

        CheckStartupBurstPersistsAfterStop(mp3);
        CheckStartupBurstPersistsAfterDeactivation(mp3);
        CheckStopMusicLeavesSfxBurstCount(mp3);

        BassSound.LogonTick = 0;
        var modBackend = new FakeBassBackend { ErrorCode = 21 };
        var errors = new List<string>();
        using (var manager = new BassSound(modBackend, () => 2500, onError: (_, message) => errors.Add(message), autoInitializeBass: true))
        {
            manager.Initialize(IntPtr.Zero);
            manager.Active = true;
            manager.Play(mod);
            Check(modBackend.StreamLoadCount == 0, "MOD's source loader remains disabled");
            Check(errors.SequenceEqual([$"Unable to load sound {mod} - BASS errocode 21"]),
                "recognized but unsupported MOD fires the zero-handle error callback");
            manager.FinalizeSounds();
        }
    }
    finally
    {
        BassSound.SoundVolume = 100;
        BassSound.LogonTick = 0;
        File.Delete(mp3);
        File.Delete(mod);
    }
}

static BassSound NewSoundManager(FakeBassBackend backend, Func<uint> tickCount) =>
    new(backend, tickCount, autoInitializeBass: true);

static void CheckStartupBurstPersistsAfterStop(string fileName)
{
    var backend = new FakeBassBackend();
    using var manager = NewSoundManager(backend, () => 2500);
    manager.Initialize(IntPtr.Zero);
    manager.Active = true;
    manager.Play(fileName);
    manager.Play(fileName);
    manager.Stop(fileName);
    manager.Stop(fileName);
    manager.Play(fileName);
    Check(manager.SoundCount == 0 && backend.StreamLoadCount == 2,
        "stopping SFX leaves the startup burst counter unchanged");
    manager.FinalizeSounds();
}

static void CheckStartupBurstPersistsAfterDeactivation(string fileName)
{
    var backend = new FakeBassBackend();
    using var manager = NewSoundManager(backend, () => 2500);
    manager.Initialize(IntPtr.Zero);
    manager.Active = true;
    manager.Play(fileName);
    manager.Play(fileName);
    manager.Active = false;
    manager.Active = true;
    manager.Play(fileName);
    Check(manager.SoundCount == 0 && backend.StreamLoadCount == 2,
        "deactivation leaves the startup burst counter unchanged");
    manager.FinalizeSounds();
}

static void CheckStopMusicLeavesSfxBurstCount(string fileName)
{
    var backend = new FakeBassBackend();
    using var manager = NewSoundManager(backend, () => 2500);
    manager.Initialize(IntPtr.Zero);
    manager.Active = true;
    manager.Play(fileName);
    manager.Play(fileName);
    manager.PlayMusic(fileName, -1, stopBefore: true);
    manager.StopMusic(fileName);
    manager.Play(fileName);
    Check(manager.SoundCount == 2 && backend.StreamLoadCount == 3,
        "stopping music does not decrement the path's SFX startup count");
    manager.FinalizeSounds();
}

static void ValidateDllLoader()
{
    using var loader = new DllLoader();
    Check(!loader.Load(null!), "TDLLLoader.Load(nil) returns false");
    Check(!loader.IsLoaded && loader.FindExport("missing") == IntPtr.Zero,
        "empty loader has no image or named exports");
    Check(loader.FindExportPerIndex(0) == IntPtr.Zero && loader.GetExportList().Count == 0,
        "empty loader has no ordinal-index export or names");
}

static void ValidateProcessModules()
{
    var api = new FakeProcessModuleApi();
    api.Folders[SpecialFolderIds.System] = "C:\\Windows\\System32";
    api.Folders[SpecialFolderIds.SystemX86] = "C:\\Windows\\SysWOW64";
    api.Md5["C:\\mods\\blocked.dll"] = "blocked";
    api.Copyrights["C:\\mods\\blocked.dll"] = "Known Publisher";
    api.Md5["C:\\mods\\trusted.dll"] = "server-hash";
    api.Copyrights["C:\\mods\\copyright.dll"] = "Known Publisher Corporation";
    var checker = new TCheckProcessModules(api);
    checker.AddBlackModuleMd5("blocked");
    checker.AddServerModuleMd5("server-hash");
    Check(!checker.CheckProcessModule("C:\\mods\\blocked.dll"), "blacklist MD5 beats trusted copyright");
    Check(checker.CheckProcessModule("C:\\mods\\trusted.dll"), "server MD5 list trusts module");
    Check(checker.CheckProcessModule("C:\\mods\\copyright.dll"), "publisher substring trusts module");
}

static void ValidateClientEvents()
{
    var runtime = new FakeEventRuntime { TickCount = 1000 };
    TClEvent.Runtime = runtime;
    var plain = new TClEvent(7, 2, 3, 44);
    Check(plain.m_nServerId == 7 && plain.m_nEventType == 44 && plain.m_boVisible,
        "public base-event constructor initializes source fields");

    var dragon = new TClEvent(8, 0, 0, ClEventConstants.FireDragon)
    {
        m_boKeepShow = true,
        m_dwCurfRame = 34,
        m_dwFrameTime = 1000
    };
    runtime.TickCount = 1021;
    dragon.Run();
    Check(!dragon.m_boVisible && dragon.m_dwCurfRame == 0,
        "fire dragon expires at 35 frames even when KeepShow is true");
}

static void ValidateClFunc()
{
    var player = new ClFunc.CharacterRequirements(45, 50, 60, 70, 10, 3, 1);
    Check(ClFunc.CheckItemNeed(new ClFunc.ItemProfile("level", NeedLevel: 45, Need: 0), player),
        "level requirement helper");
    Check(ClFunc.CheckItemNeed(new ClFunc.ItemProfile("job", NeedLevel: (4u << 16) | 1u, Need: 10), player),
        "packed job and level requirement helper");
    Check(ClFunc.CompareItem(new ClFunc.ItemProfile("new", Dc1: 11, Dc2: 21),
        new ClFunc.ItemProfile("old", Dc1: 10, Dc2: 20), 0, 0), "job-specific compare helper");
    Check(ClFunc.GetDistance(1, 2, 5, 5) == 4 && ClFunc.GetBack(ClFunc.DR_UP) == ClFunc.DR_DOWN,
        "movement helper behavior");
    Check(ClFunc.GetFlyDirection16(0, 0, 0, -1) == 0 && ClFunc.GetTakeOnPosition(25, 0, 0) == ClFunc.U_ARMRINGL,
        "16-direction and legacy item-slot helper behavior");
    Check(ClFunc.Fmstr("abc", 3) == "abc " && ClFunc.GetGoldStr(1234567) == "1,234,567",
        "text and currency helpers");
}

static string TempFile(string stem, string extension) => Path.Combine(Path.GetTempPath(), stem + Guid.NewGuid().ToString("N") + extension);

sealed class FakeBassBackend : IBassSoundBackend
{
    private uint _nextHandle = 1;
    private readonly HashSet<uint> _playing = new();
    public bool IsAvailable => true;
    public int StreamLoadCount { get; private set; }
    public int ErrorCode { get; init; }
    public float LastVolume { get; private set; }
    public uint GetVersion() => 0x02040000;
    public int GetErrorCode() => ErrorCode;
    public bool Initialize(int device, uint frequency, uint flags, IntPtr window) => true;
    public bool Start() => true;
    public bool Stop() => true;
    public uint LoadStream(string fileName, Encoding encoding) { StreamLoadCount++; return _nextHandle++; }
    public bool FreeStream(uint handle) { _playing.Remove(handle); return true; }
    public bool IsPlaying(uint handle) => _playing.Contains(handle);
    public bool IsPaused(uint handle) => false;
    public bool Play(uint handle, bool restart) { _playing.Add(handle); return true; }
    public bool Pause(uint handle) => true;
    public bool StopChannel(uint handle) { _playing.Remove(handle); return true; }
    public bool SetPosition(uint handle, long position, uint mode) => true;
    public bool SetFlags(uint handle, uint flags, uint mask) => true;
    public bool SetVolume(uint handle, float volume) { LastVolume = volume; return true; }
    public void SetEndSync(uint handle, Action<uint>? callback) { }
}

sealed class FakeProcessModuleApi : IProcessModuleApi
{
    public Dictionary<int, string> Folders { get; } = new();
    public Dictionary<string, string> Md5 { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Copyrights { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string GetSpecialFolderPath(int csidl) => Folders.GetValueOrDefault(csidl) ?? string.Empty;
    public IReadOnlyList<ProcessDescriptor> EnumerateProcesses() => Array.Empty<ProcessDescriptor>();
    public IReadOnlyList<string> EnumerateModules(int processId) => Array.Empty<string>();
    public string? GetProcessImagePath(int processId) => null;
    public string GetFileMd5(string fileName) => Md5.GetValueOrDefault(fileName, string.Empty);
    public string GetLegalCopyright(string fileName) => Copyrights.GetValueOrDefault(fileName, string.Empty);
    public string DecryptCopyrightString(string encryptedText) => encryptedText == "cQHSXsW?PoUSQfMRTsbJ" ? "Known Publisher" : string.Empty;
}

sealed class FakeEventRuntime : IClEventRuntime
{
    public uint TickCount { get; set; }
    public bool CanvasActive => true;
    public bool CanvasInitialized => true;
    public bool HasPlayer => true;
    public bool PlayerDead => false;
    public bool DimFireEffectEnabled => false;
    public int EffectImageCount => 1;
    public int FireworkSoundId => 0;
    public IReadOnlyList<CustomMonsterEffectConfig> CustomMonsterConfigs => Array.Empty<CustomMonsterEffectConfig>();
    public IReadOnlyList<CustomMagicEffectConfig> CustomMagicConfigs => Array.Empty<CustomMagicEffectConfig>();
    public IEventTexture? GetImage(EventImageSet set, int frame, ref int x, ref int y, bool gray = false, int collectionIndex = 0) => null;
    public IEventTexture? GetEffectImage(int fileIndex, int frame, ref int x, ref int y, bool gray = false) => null;
    public IEventTexture? GetMonsterAppearanceImage(ushort appearance, int frame, ref int x, ref int y, bool gray = false) => null;
    public void Draw(int x, int y, IEventTexture texture) { }
    public void DrawBlend(int x, int y, IEventTexture texture) { }
    public void DrawAlpha(int x, int y, IEventTexture texture, byte alpha) { }
    public void DrawColorAlpha(int x, int y, object? sourceRect, IEventTexture texture, uint color, byte alpha, int blendMode) { }
    public void PlaySound(int soundId) { }
    public void LoadSurface(TClEvent evn) { evn.LoadSurface(); }
    public void ScheduleDeferredFree(TClEvent evn) { }
}


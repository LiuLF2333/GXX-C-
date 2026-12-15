using System.Security.Cryptography;
using System.Text;
using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.PlugIn;
using GameOfGeeM2.CSharp.ClientHge.QRCode;

CheckPlayScene();
CheckActorSelectionLockLifetime();
CheckProgress();
CheckProgressKeepsNonDelphiWhitespace();
CheckPlugInLifecycle();
CheckCipherCandidates();
CheckQrVectors();
Console.WriteLine("Wave13 manifest_018 Release checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Throws<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException("FAILED: " + message);
}

static void CheckPlayScene()
{
    var source = new ActorSource
    {
        Self = new ScenePlayerPosition(10, 20, 5, -3),
        MapClientLeft = 10,
        MapClientTop = 20
    };
    var drops = new DropRuntime();
    var scene = new PlayScene(source, drops, new PlaySceneGeometry(48, 32, 100, 80, 0, 0));

    int sx = -1, sy = -1;
    scene.ScreenXYfromMCXY(11, 19, ref sx, ref sy);
    Check(sx == 143 && sy == 51, "map-to-screen conversion uses tile units and player shifts");
    Check(scene.TryCXYfromMouseXY(125, 80, out int mx, out int my) && mx == 11 && my == 20,
        "mouse-to-map preserves the source remainder threshold and shift stages");
    int unchangedX = 77, unchangedY = 88;
    source.Self = null;
    scene.CXYfromMouseXY(10, 20, ref unchangedX, ref unchangedY);
    Check(unchangedX == 77 && unchangedY == 88, "no-player legacy conversion leaves ref outputs unchanged");
    source.Self = new ScenePlayerPosition(10, 20, 0, 0);

    var first = new TestActor { MapX = 10, MapY = 21, CurrentY = 20, CharacterWidth = 20, CharacterHeight = 20 };
    var last = new TestActor { MapX = 10, MapY = 21, CurrentY = 20, CharacterWidth = 20, CharacterHeight = 20 };
    source.Actors.AddRange([first, last]);
    var picked = scene.GetCharacter(100, 80, 0, out int nowSelect, liveOnly: false);
    Check(ReferenceEquals(last, picked) && nowSelect == 0, "actor picking scans reverse list order and starts selection at zero");
    picked = scene.GetCharacter(100, 80, 1, out nowSelect, liveOnly: false);
    Check(ReferenceEquals(first, picked) && nowSelect == 1, "actor selection index follows the original scan order");

    source.Actors.Clear();
    var fallback = new TestActor
    {
        MapX = 11, MapY = 22, CurrentY = 20, CharacterWidth = 0, CharacterHeight = 0,
        HasBodySurface = false, SelectionResult = false
    };
    source.Actors.Add(fallback);
    picked = scene.GetAttackFocusCharacter(95, 80, 0, out nowSelect, liveOnly: false);
    Check(ReferenceEquals(fallback, picked) && nowSelect == 0,
        "attack focus applies the source minimum rectangle when hit testing cannot use a missing sprite");

    var drop = new TestDrop { X = 10, Y = 20, Looks = 4, Name = "Potion", Visible = true, TextureWidth = 32, TextureHeight = 32 };
    drops.AtTile[(10, 20)] = [drop];
    drops.TextureSizes[4] = (32, 32);
    IPlaySceneDropItem? hit = scene.GetDropItems(100, 80, out string names);
    Check(ReferenceEquals(drop, hit) && names == "Potion\\", "ground item center hit and trailing name separator");
    drops.OpaquePixels.Add((4, 16, 16));
    hit = scene.GetDropItemsForHint(100, 80).SingleOrDefault();
    Check(ReferenceEquals(drop, hit), "hint item hit uses source sprite alpha lookup");
    Check(ReferenceEquals(drop, scene.GetXYDropItems(10, 20)), "exact-tile lookup returns the first visible item");
    var destination = new List<IPlaySceneDropItem>();
    scene.GetXYDropItemsList(10, 20, destination);
    Check(destination.Count == 1 && ReferenceEquals(destination[0], drop), "plural exact-tile API adds only the first result");
}

static void CheckProgress()
{
    ProgressController.g_boCheckSrceenBitCount = false;
    string directory = Path.Combine(Path.GetTempPath(), "manifest018-progress-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(directory, "Data"));
    try
    {
        File.WriteAllText(Path.Combine(directory, "Data", "Tips.dat"), "\r\nfirst\r\n  \r\nsecond\r\nlast\r\n", Encoding.ASCII);
        var env = new TestProgressEnvironment { BitsPerPixel = 32, FullscreenChangeSucceeds = false };
        var view = new TestProgressRenderer();
        var controller = new ProgressController(env, view, maximum: 2, nextRandom: max => max - 1, tipsEncoding: Encoding.ASCII);
        controller.Initialize(directory);
        Check(view.BackgroundPath is null, "absent background image is passed as null");
        Check(view.Message == "second" && view.CenterCalls == 1, "tip selection filters blanks and uses Random(Count - 1) range");
        Check(controller.TimerEnabled && view.TimerEnabled && view.TimerInterval == 10, "progress timer starts at the original interval");
        controller.OnTimerTick();
        Check(ProgressController.g_boCheckSrceenBitCount && env.FullscreenCalls == 1 && env.SettingsCalls == 1,
            "display-depth check is one-shot and uses the fallback change call");
        Check(controller.Position == 1 && view.Position == 1, "timer tick advances progress once");
        controller.OnTimerTick();
        Check(controller.IsClosed && !controller.TimerEnabled && view.CloseCalls == 1 && view.Position == 2,
            "progress closes with OK at the configured maximum");
        controller.OnTimerTick();
        Check(view.Position == 2, "closed progress controller ignores later timer ticks");
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
        ProgressController.g_boCheckSrceenBitCount = false;
    }
}

static void CheckActorSelectionLockLifetime()
{
    var source = new ActorSource
    {
        Self = new ScenePlayerPosition(10, 20, 0, 0),
        MapClientLeft = 10,
        MapClientTop = 20
    };
    var actor = new TestActor
    {
        MapX = 10,
        MapY = 21,
        CurrentY = 20,
        CharacterWidth = 60,
        CharacterHeight = 80,
        SelectionResult = false
    };
    source.Actors.Add(actor);
    var scene = new PlayScene(source, new DropRuntime(), new PlaySceneGeometry(48, 32, 100, 80, 0, 0));
    bool mutationEnteredDuringPixelTest = false;
    bool mutationEnteredDuringFallbackReads = false;
    actor.OnCheckSelect = () =>
        mutationEnteredDuringPixelTest = source.TryMutateFromOtherThread(() => actor.IsDisposed = true);
    actor.OnCharacterWidthRead = () =>
        mutationEnteredDuringFallbackReads = source.TryMutateFromOtherThread(() => actor.IsDisposed = true);

    IPlaySceneActor? selected = scene.GetAttackFocusCharacter(20, 20, 0, out int nowSelect, liveOnly: false);

    Check(ReferenceEquals(actor, selected) && nowSelect == 0,
        "attack-focus fallback selects the live actor after protected property reads");
    Check(!mutationEnteredDuringPixelTest && !mutationEnteredDuringFallbackReads && !actor.IsDisposed,
        "actor-list mutation/disposal cannot enter during CheckSelect or fallback property reads");
}

static void CheckProgressKeepsNonDelphiWhitespace()
{
    ProgressController.g_boCheckSrceenBitCount = false;
    string directory = Path.Combine(Path.GetTempPath(), "manifest018-progress-trim-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(directory, "Data"));
    try
    {
        File.WriteAllText(Path.Combine(directory, "Data", "Tips.dat"), "\u00A0\r\nordinary tip\r\n", new UTF8Encoding(false));
        var view = new TestProgressRenderer();
        var controller = new ProgressController(
            new TestProgressEnvironment { BitsPerPixel = 32 }, view,
            nextRandom: maximum => maximum - 1,
            tipsEncoding: new UTF8Encoding(false));
        controller.Initialize(directory);

        Check(view.Message == "\u00A0",
            "NBSP-only tips remain nonblank under Delphi SysUtils.Trim semantics");
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
        ProgressController.g_boCheckSrceenBitCount = false;
    }
}

static void CheckPlugInLifecycle()
{
    Throws<ArgumentException>(() => new ClientPluginApiBlock(IntPtr.Zero, 12).Validate(), "null client API pointer is rejected");
    Throws<ArgumentOutOfRangeException>(() => new ClientPluginApiBlock(new IntPtr(1), 0).Validate(), "empty client API size is rejected");
    var runtime = new TestPluginRuntime();
    IntPtr initializedApi = IntPtr.Zero;
    int initializedApiSize = 0;
    runtime.Add("empty.dll", [], module: null);
    runtime.Add("load.dll", [1], module: null);
    runtime.Add("noinit.dll", [2], new TestPluginModule(null, null));
    runtime.Add("badsize.dll", [3], new TestPluginModule((_, _) => 11, null));
    runtime.Add("ok.dll", [4, 5], new TestPluginModule((pointer, size) =>
    {
        initializedApi = pointer;
        initializedApiSize = size;
        return size;
    }, () => runtime.UninitCalls++));
    var host = new TestPluginHost(runtime)
    {
        Names = [" ; ignored", "", "missing.dll", "empty.dll", "load.dll", "noinit.dll", "badsize.dll", " ok.dll "]
    };
    using (var manager = new TPlugInManage(host))
    {
        manager.LoadPlugIn();
        Check(manager.PlugList.Count == 1, "valid plugin loads after source-ordered failure cases");
        var loaded = manager.PlugList[0];
        Check(loaded.FileName.EndsWith(Path.Combine("PlugIn", "ok.dll"), StringComparison.Ordinal), "plugin path uses PlugIn subdirectory and trimmed name");
        Check(loaded.ImageBytes.Span.SequenceEqual(new byte[] { 4, 5 }) && loaded.MD5 == "digest", "plugin retains module bytes and checksum");
        Check(initializedApi == host.ClientApi.Pointer && initializedApiSize == host.ClientApi.Size,
            "CInit receives the original host API pointer and exact declared size");
        Check(runtime.Logs.SequenceEqual(new[]
        {
            "[Exception] LoadPlugIn 1 " + runtime.Path("empty.dll"),
            "[Exception] LoadPlugIn 2 " + runtime.Path("load.dll"),
            "[Exception] LoadPlugIn 3 " + runtime.Path("noinit.dll"),
            "[Exception] LoadPlugIn 4 " + runtime.Path("badsize.dll") + " PLUGAPISIZE:11 SizeOf(TClientAPI):12"
        }), "failure diagnostics preserve Delphi case numbers and order");
    }
        Check(runtime.UninitCalls == 1 && runtime.Modules.All(static module => module.Disposed),
            "failed and loaded modules are all released; unload invokes optional CUnInit");
}

static void CheckQrVectors()
{
    static string MatrixText(DelphiZXingQRCode qr)
    {
        var text = new StringBuilder();
        for (var y = 0; y < qr.Rows; y++)
        {
            for (var x = 0; x < qr.Columns; x++) text.Append(qr.IsBlack(y, x) ? '1' : '0');
            text.Append('\n');
        }
        return text.ToString();
    }
    static void Vector(DelphiZXingQRCode qr, string data, QrCodeEncoding encoding, string hash, string label)
    {
        qr.Encoding = encoding;
        qr.Data = data;
        string actual = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(MatrixText(qr))));
        Check(actual == hash, $"{label}; expected {hash}, got {actual}");
    }

    var qr = new DelphiZXingQRCode();
    Check(qr.Rows == 0 && qr.Columns == 0, "constructor starts empty");
    Vector(qr, "HELLO", QrCodeEncoding.Auto, "1FF417D4AE4EE5AFE15BC73BEFF24821ACD40C74394C2BA616FA5D75A1871752", "Delphi auto alphanumeric matrix");
    Vector(qr, "", QrCodeEncoding.Auto, "85504B3F816FECAA94BFAF21BD9B714D16F680F89184550B0F64DADD61BF0763", "Delphi auto empty-input matrix");
    Vector(qr, "0123456789", QrCodeEncoding.Auto, "D9C746336E1E3928DA4002B97B1E820E57A5393693F931D78418C0C23F776A13", "Delphi auto numeric matrix");
    Vector(qr, "AB 12", QrCodeEncoding.Auto, "FBDC5148BE816B0441E48B25732622842A2D74BCB4FEF876034454863CB4C746", "Delphi alphanumeric with spaces");
    Vector(qr, "hello", QrCodeEncoding.Auto, "F860963C7A5CCD62701BF7E43020B5BA235AF96642C74880625C5504B23FDF30", "Delphi auto ISO-8859-1 matrix");
    Vector(qr, "A1B2", QrCodeEncoding.Numeric, "114385C4BB28944762B693D3BFCE9F1060B5CF95B1CA9F680DA7085B06891A37", "Delphi explicit numeric filtering");
    Vector(qr, "A!B", QrCodeEncoding.Alphanumeric, "9A12CA95DEDA18E266DC141C7BE2F86BC48B59BF27ABAD68F07604EC7A06AE19", "Delphi explicit alphanumeric filtering");
    Vector(qr, "HELLO", QrCodeEncoding.ISO88591, "1803B7894C867D5A2DD26AF8ED916C35B8F21C5BB22F770B436A5B805B6336B1", "Delphi ISO-8859-1 enum ordinal");
    Vector(qr, "HELLO", QrCodeEncoding.UTF8NoBOM, "327DB3AB73444B279F27F244BDBD126A0D19006AF25604DD3C90E7D911925098", "Delphi qrUTF8NoBOM enum ordinal");
    Vector(qr, "HELLO", QrCodeEncoding.UTF8BOM, "1803B7894C867D5A2DD26AF8ED916C35B8F21C5BB22F770B436A5B805B6336B1", "Delphi qrUTF8BOM enum ordinal");

    qr.QuietZone = 0;
    Check(qr.Rows == 21 && qr.Columns == 21 && qr.IsBlack(0, 0), "zero quiet zone exposes finder at top-left");
    qr.QuietZone = 101;
    Check(qr.Rows == 21, "invalid quiet zone value is ignored");
    Check(qr.EncodeMatrix("HELLO").Length == 21, "matrix accessor returns version-one payload");
    Check(qr.EncodeToPbm("HELLO").AsSpan().StartsWith("P4\n21 21\n"u8), "PBM header carries matrix dimensions");
    using var bitmap = qr.EncodeToBitmap("HELLO", dotSize: 0);
    Check(bitmap is { Width: 21, Height: 21 }, "bitmap clamps nonpositive dot size to one as Delphi does");

    qr.QuietZone = 1;
    using var scaled = qr.EncodeToBitmap("HELLO", dotSize: 3, foreground: Color.Black, background: Color.Lime);
    Check(scaled is { Width: 69, Height: 69 }, "scaled bitmap retains dot-size dimensions");
    Check(scaled!.GetPixel(1, 1).ToArgb() == Color.Lime.ToArgb(), "background fills Delphi's unscaled top-left rectangle");
    Check(scaled.GetPixel(30, 1).ToArgb() == Color.Black.ToArgb(), "foreground modules remain scaled by dot size");
    Check(scaled.GetPixel(40, 40).ToArgb() != Color.Lime.ToArgb(),
        "pixels beyond Delphi's background rectangle are not cleared by a scaled fill");
}

static void CheckCipherCandidates()
{
    const string key = "Manifest018-Key";
    var candidates = new (string Name, Action<byte[], byte[]> Encrypt, Action<byte[], byte[]> Decrypt)[]
    {
        ("Client-HGE/ReadResources", (input, output) => GameOfGeeM2.CSharp.ClientHge.ReadResources.DesUtils.EncryptDesNew(input, output, key),
            (input, output) => GameOfGeeM2.CSharp.ClientHge.ReadResources.DesUtils.DecryptDesNew(input, output, key)),
        ("Launcher/ClientDatBuilder", (input, output) => GameOfGeeM2.CSharp.Launcher.ClientDatBuilder.DesUtils.EncryptDesNew(input, output, key),
            (input, output) => GameOfGeeM2.CSharp.Launcher.ClientDatBuilder.DesUtils.DecryptDesNew(input, output, key)),
        ("LoginGate", (input, output) => GameOfGeeM2.CSharp.LoginGate.DesUtils.EncryptDes_New(input, output, input.Length, key),
            (input, output) => GameOfGeeM2.CSharp.LoginGate.DesUtils.DecryptDes_New(input, output, input.Length, key)),
        ("M2Engine", (input, output) => GameOfGeeM2.CSharp.M2Engine.DesUtils.EncryptDesNew(input, output, input.Length, key),
            (input, output) => GameOfGeeM2.CSharp.M2Engine.DesUtils.DecryptDesNew(input, output, input.Length, key)),
        ("MicroServer/vendor", (input, output) => GameOfGeeM2.CSharp.MircroServer.Vendor.Crypto.DesUtils.EncryptDesNew(input, output, input.Length, key),
            (input, output) => GameOfGeeM2.CSharp.MircroServer.Vendor.Crypto.DesUtils.DecryptDesNew(input, output, input.Length, key)),
        ("RunGate-NewIOCP2", (input, output) => GameOfGeeM2.CSharp.RunGateNewIocp2.DesUtils.EncryptDesNew(input, output, key),
            (input, output) => GameOfGeeM2.CSharp.RunGateNewIocp2.DesUtils.DecryptDesNew(input, output, key))
    };

    foreach (var candidate in candidates)
    foreach (int length in new[] { 0, 1, 7, 8, 9, 15, 16, 17, 19, 20, 21, 39, 40, 41, 64 })
    {
        byte[] plain = Enumerable.Range(0, length).Select(i => unchecked((byte)(i * 37 + 11))).ToArray();
        byte[] cipher = new byte[length];
        byte[] recovered = new byte[length];
        candidate.Encrypt(plain, cipher);
        candidate.Decrypt(cipher, recovered);
        Check(plain.AsSpan().SequenceEqual(recovered), $"{candidate.Name} encrypt/decrypt lengths around 20-byte chain boundaries ({length})");
    }
}

sealed class ActorSource : IPlaySceneActorSource
{
    private readonly object _actorLock = new();
    public ScenePlayerPosition? Self { get; set; }
    public List<IPlaySceneActor> Actors { get; } = [];
    public TResult WithActorListLocked<TResult>(Func<IReadOnlyList<IPlaySceneActor>, TResult> selection)
    {
        lock (_actorLock)
            return selection(Actors.ToArray());
    }

    public bool TryMutateFromOtherThread(Action mutation)
    {
        bool entered = false;
        var thread = new Thread(() =>
        {
            if (!Monitor.TryEnter(_actorLock)) return;
            try
            {
                entered = true;
                mutation();
            }
            finally { Monitor.Exit(_actorLock); }
        }) { IsBackground = true };
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(5)))
            throw new TimeoutException("The actor-list mutation probe did not finish within five seconds.");
        return entered;
    }

    public bool HidePetEntities { get; set; }
    public int MapClientLeft { get; set; }
    public int MapClientTop { get; set; }
}

sealed class TestActor : IPlaySceneActor
{
    public int MapX { get; set; }
    public int MapY { get; set; }
    public int CurrentY { get; set; }
    public int PixelX { get; set; }
    public int PixelY { get; set; }
    public int ShiftX { get; set; }
    public int ShiftY { get; set; }
    private int _characterWidth;
    public int CharacterWidth
    {
        get { OnCharacterWidthRead?.Invoke(); return _characterWidth; }
        set => _characterWidth = value;
    }
    public int CharacterHeight { get; set; }
    public int Race { get; set; }
    public bool IsDead { get; set; }
    public bool IsGhost { get; set; }
    public bool IsSelf { get; set; }
    public bool HoldsPlace { get; set; } = true;
    public bool IsVisible { get; set; } = true;
    public bool IsGamePet { get; set; }
    public bool IsMounted { get; set; }
    public bool HasHorseSurface { get; set; } = true;
    public bool HasBodySurface { get; set; } = true;
    public bool SelectionResult { get; set; } = true;
    public Action? OnCheckSelect { get; set; }
    public Action? OnCharacterWidthRead { get; set; }
    public bool IsDisposed { get; set; }
    public bool CheckSelect(int localX, int localY)
    {
        if (IsDisposed) throw new ObjectDisposedException(nameof(TestActor));
        OnCheckSelect?.Invoke();
        return SelectionResult;
    }
}

sealed class TestDrop : IPlaySceneDropItem
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Looks { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool Visible { get; set; }
    public int TextureWidth { get; set; }
    public int TextureHeight { get; set; }
}

sealed class DropRuntime : IPlaySceneDropRuntime
{
    public Dictionary<(int X, int Y), IReadOnlyList<IPlaySceneDropItem>> AtTile { get; } = [];
    public Dictionary<int, (int Width, int Height)> TextureSizes { get; } = [];
    public HashSet<(int Looks, int X, int Y)> OpaquePixels { get; } = [];
    public IReadOnlyList<IPlaySceneDropItem> GetDropsAtSnapshot(int mapX, int mapY) => AtTile.GetValueOrDefault((mapX, mapY), []);
    public IReadOnlyList<IPlaySceneDropItem> GetVisibleDropsSnapshot() => AtTile.Values.SelectMany(static items => items).Where(static item => item.Visible).ToArray();
    public bool TryGetTextureSize(int looks, out int width, out int height)
    {
        if (TextureSizes.TryGetValue(looks, out var size)) { width = size.Width; height = size.Height; return true; }
        width = height = 0; return false;
    }
    public bool IsTexturePixelOpaque(int looks, int x, int y) => OpaquePixels.Contains((looks, x, y));
}

sealed class TestProgressEnvironment : IProgressEnvironment
{
    public bool IsWindowMode => true;
    public bool ChangeScreenBitCountEnabled => true;
    public int BitsPerPixel { get; set; }
    public bool FullscreenChangeSucceeds { get; set; }
    public int FullscreenCalls { get; private set; }
    public int SettingsCalls { get; private set; }
    public bool TryGetCurrentBitsPerPixel(out int bitsPerPixel) { bitsPerPixel = BitsPerPixel; return true; }
    public bool TryChangeTo16BitFullscreen() { FullscreenCalls++; return FullscreenChangeSucceeds; }
    public void ChangeTo16BitDisplaySettings() => SettingsCalls++;
}

sealed class TestProgressRenderer : IProgressRenderer
{
    public string? BackgroundPath { get; private set; }
    public string? Message { get; private set; }
    public int CenterCalls { get; private set; }
    public int Position { get; private set; }
    public int TimerInterval { get; private set; }
    public bool TimerEnabled { get; private set; }
    public int CloseCalls { get; private set; }
    public void SetBackgroundImage(string? path) => BackgroundPath = path;
    public void SetMessage(string message) => Message = message;
    public void CenterMessage() => CenterCalls++;
    public void SetProgress(int position, int maximum) => Position = position;
    public void SetTimerEnabled(bool enabled, int intervalMilliseconds) { TimerEnabled = enabled; TimerInterval = intervalMilliseconds; }
    public void CloseWithOkResult() => CloseCalls++;
}

sealed class TestPluginHost(IClientPluginRuntime runtime) : IClientPluginHost
{
    public string SelfFilePath => OperatingSystem.IsWindows() ? "C:\\client" : "/client";
    public IList<string> PlugNameList => Names;
    public List<string> Names { get; set; } = [];
    public ClientPluginApiBlock ClientApi => new(new IntPtr(1), 12);
    public IClientPluginRuntime Runtime => runtime;
}

sealed class TestPluginRuntime : IClientPluginRuntime
{
    private readonly Dictionary<string, (byte[] Bytes, IClientPluginModule? Module)> _files = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Logs { get; } = [];
    public List<TestPluginModule> Modules { get; } = [];
    public int UninitCalls { get; set; }
    public string Path(string name) => System.IO.Path.Combine(OperatingSystem.IsWindows() ? "C:\\client" : "/client", "PlugIn", name);
    public void Add(string name, byte[] bytes, IClientPluginModule? module)
    {
        if (module is TestPluginModule testModule) Modules.Add(testModule);
        _files.Add(Path(name), (bytes, module));
    }
    public bool FileExists(string path) => _files.ContainsKey(path);
    public byte[] ReadAllBytes(string path) => _files[path].Bytes;
    public IClientPluginModule? LoadLibrary(string path) => _files[path].Module;
    public string RivestFile(string path) => "digest";
    public void DebugOutStr(string message) => Logs.Add(message);
}

sealed class TestPluginModule(Func<IntPtr, int, int>? initialize, Action? uninitialize) : IClientPluginModule
{
    public bool Disposed { get; private set; }
    public TPlugInit? GetInitialize() => initialize is null ? null : (pointer, size) => initialize(pointer, size);
    public TPlugUnInit? GetUninitialize() => uninitialize is null ? null : () => uninitialize();
    public void Dispose() => Disposed = true;
}




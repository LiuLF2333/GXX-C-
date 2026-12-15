using System.Text;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Bass;
using GameOfGeeM2.CSharp.M2Engine;

internal static class SoundUtilChecks
{
    public static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "soundutil-check-" + Guid.NewGuid().ToString("N"));
        string game = Path.Combine(root, "game") + Path.DirectorySeparatorChar;
        string resources = Path.Combine(root, "resources") + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(game);
        Directory.CreateDirectory(resources);
        try
        {
            CheckSoundListLoading(game, resources);
            CheckSoundListUpdateFlags(game, resources);
            CheckSaveSoundFileCompatibility(game);
            CheckBackgroundMusicListCompatibility(game);
            CheckQueueDispatch(game, resources);
            CheckQueueFreshnessAndBound(game);
            CheckMusicDispatch(game);
            CheckItemRouting(game);
        }
        finally
        {
            BassSound.LogonTick = 0;
            Directory.Delete(root, recursive: true);
        }
    }

    private static void CheckSoundListLoading(string game, string resources)
    {
        using var manager = NewManager();
        var host = new SoundHost(manager, game, resources) { AutoUpdateEnabled = true };
        host.Bundled.Add("resource.wav");
        using var sound = new SoundUtil(host);

        string list = Path.Combine(game, "sound.lst");
        File.WriteAllText(list, "; comment\nlocal-a.wav 1\nlocal-b.wav:3\nignored.wav 2\nresource.wav 5\n", Encoding.UTF8);
        sound.LoadSoundList(list, Encoding.UTF8);
        var entries = sound.SoundList;
        Check(host.SoundInitialized, "valid sound.lst initializes sound dispatch");
        Check(entries.Count == 54 && entries[0] is null && entries[1]?.Path == "local-a.wav" &&
            entries[2] is null && entries[3]?.Path == "local-b.wav" && entries[4] is null &&
            entries[5]?.Path == "resource.wav" && entries[6]?.Path == SoundUtil.SoundOpenBox,
            $"sound.lst preserves indexed gaps, ignores out-of-order rows, and appends built-ins (count={entries.Count}, open={entries[6]?.Path == SoundUtil.SoundOpenBox}): " + string.Join("|", entries.Select(entry => entry?.Path ?? "<null>")));
        Check(host.SoundIndices["s_Openbox"] == 6 && host.SoundIndices["s_dare_win"] == 53,
            "built-in sound indexes match Delphi offsets");

        File.WriteAllText(list, "; existing but no valid entries\n", Encoding.UTF8);
        sound.LoadSoundList(list, Encoding.UTF8);
        Check(host.SoundInitialized, "an existing empty/comment-only sound.lst marks sound initialized");

        File.WriteAllText(list, "bad-index.wav: not-a-number\n", Encoding.UTF8);
        sound.LoadSoundList(list, Encoding.UTF8);
        Check(host.SoundInitialized, "an existing sound.lst with no valid indexed rows remains initialized");

        File.Delete(list);
        sound.LoadSoundList(list, Encoding.UTF8);
        Check(!host.SoundInitialized && host.Updates.Any(update => update.Index == -1 && update.Path.EndsWith("wav\\sound.lst", StringComparison.OrdinalIgnoreCase)),
            "missing sound.lst remains uninitialized and queues auto-update");
        manager.Clear();
    }

    private static void CheckSoundListUpdateFlags(string game, string resources)
    {
        string list = Path.Combine(game, "flag-sound.lst");
        File.WriteAllText(list, "local.wav:1\n", Encoding.UTF8);
        using var manager = NewManager();
        var host = new SoundHost(manager, game, resources);
        using var sound = new SoundUtil(host);
        sound.LoadSoundList(list, Encoding.UTF8);
        Check(host.UpdateFlags.Count == sound.SoundList.Count && host.UpdateFlags.All(value => value),
            "loading an existing sound.lst resets every sound update flag to true");
    }

    private static void CheckSaveSoundFileCompatibility(string game)
    {
        string original = Environment.CurrentDirectory;
        string relative = @".\wav\sound.lst";
        string working = Path.Combine(game, "save-working-directory");
        Directory.CreateDirectory(working);
        string expected = Path.GetFullPath(relative, working);
        Directory.CreateDirectory(Path.GetDirectoryName(expected)!);
        string saved = Path.Combine(game, "saved.LsT");
        File.WriteAllText(expected, "reload.wav:1\n", Encoding.UTF8);
        try
        {
            Environment.CurrentDirectory = working;
            using var manager = NewManager();
            var host = new SoundHost(manager, game, game);
            using var sound = new SoundUtil(host);
            sound.LoadSoundList(expected, Encoding.UTF8);
            host.UpdateFlags[0] = true;
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("new sound list"));
            sound.SaveSoundFile(stream, 0, saved);
            Check(File.Exists(saved), "SaveSoundFile writes the requested LST when absent");
            Check(sound.SoundList[1]?.Path == "reload.wav", "any case variant of the LST extension reloads the fixed sound.lst path");
            Check(!host.UpdateFlags[0], "SaveSoundFile clears the associated update flag after reloading an LST");
            host.UpdateFlags[0] = true;
            sound.SaveSoundFile(null, 0, Path.Combine(game, "ignored.bin"));
            Check(!host.UpdateFlags[0], "SaveSoundFile clears an in-range update flag even when it saves no stream");
        }
        finally
        {
            Environment.CurrentDirectory = original;
            Directory.Delete(working, recursive: true);
        }
    }

    private static void CheckBackgroundMusicListCompatibility(string game)
    {
        string first = Path.Combine(game, "bg-first.lst");
        string second = Path.Combine(game, "bg-second.lst");
        File.WriteAllText(first, "; comment\nMapA: first.mp3\nmapa second.mp3\nMapB: third.mp3\n", Encoding.UTF8);
        File.WriteAllText(second, "MAPA: fourth.mp3\n", Encoding.UTF8);
        using var manager = NewManager();
        var host = new SoundHost(manager, game, game);
        using var sound = new SoundUtil(host);
        sound.LoadBackgroundMusicList(first, Encoding.UTF8);
        Check(sound.GetBackgroundMusic("MAPA") == "first.mp3", "background music keys use TStringList's case-insensitive first-match lookup");
        sound.LoadBackgroundMusicList(second, Encoding.UTF8);
        Check(sound.GetBackgroundMusic("mApA") == "first.mp3" && sound.GetBackgroundMusic("mapb") == "third.mp3",
            "subsequent background music loads append while preserving the first duplicate and prior entries");
        sound.LoadBackgroundMusicList(Path.Combine(game, "missing.lst"), Encoding.UTF8);
        Check(sound.GetBackgroundMusic("mapa") == "first.mp3", "loading a missing background list leaves existing entries intact");
    }

    private static void CheckQueueDispatch(string game, string resources)
    {
        string local = Path.Combine(game, "local.wav");
        string bundled = Path.Combine(resources, "bundle.wav");
        File.WriteAllBytes(local, [1]);
        File.WriteAllBytes(bundled, [1]);

        var backend = new RecordingBackend();
        using var manager = NewManager(backend);
        var host = new SoundHost(manager, game, resources) { AutoUpdateEnabled = true };
        host.Bundled.Add("bundle.wav");
        host.UpdateFlags.AddRange([true, true, true, false, true]);
        using var sound = new SoundUtil(host);
        sound.ReplaceSoundList([
            new SoundListEntry("local.wav", false),
            new SoundListEntry("bundle.wav", false),
            new SoundListEntry("missing-update.wav", false),
            new SoundListEntry("missing-no-update.wav", false),
            null
        ]);

        sound.QueueSound(0);
        sound.QueueSound(1);
        sound.QueueSound(2);
        sound.QueueSound(3);
        sound.QueueSound(4);
        sound.QueueSound(-1);
        sound.QueueSound(99);
        int dispatched = sound.ProcessPendingSounds();

        Check(dispatched == 2 && backend.LoadedPaths.SequenceEqual([local, bundled]),
            "queued dispatch plays local and bundled paths, skipping holes and missing files");
        Check(host.Updates.Count == 1 && host.Updates[0] == (Path.Combine(game, "missing-update.wav"), 2),
            "only an eligible missing local sound queues a WAV update with its index");
    }

    private static void CheckQueueFreshnessAndBound(string game)
    {
        string recent = Path.Combine(game, "recent.wav");
        File.WriteAllBytes(recent, [1]);
        var staleBackend = new RecordingBackend();
        using (var manager = NewManager(staleBackend))
        {
            var staleHost = new SoundHost(manager, game, game);
            using var sound = new SoundUtil(staleHost);
            sound.ReplaceSoundList([new SoundListEntry("recent.wav", false)]);
            sound.QueueSound(0);
            Thread.Sleep(SoundUtil.RecentRequestMilliseconds + 40);
            Check(sound.ProcessPendingSounds() == 0 && staleBackend.LoadedPaths.Count == 0,
                "queued effects older than Delphi's 80 ms freshness window are ignored");
        }

        string[] paths = Enumerable.Range(0, SoundUtil.MaxSoundCount + 1)
            .Select(i => $"bound-{i:00}.wav").ToArray();
        foreach (string path in paths) File.WriteAllBytes(Path.Combine(game, path), [1]);
        var boundBackend = new RecordingBackend();
        using (var manager = NewManager(boundBackend))
        {
            var boundHost = new SoundHost(manager, game, game);
            using var sound = new SoundUtil(boundHost);
            sound.ReplaceSoundList(paths.Select(path => new SoundListEntry(path, false)));
            for (int i = 0; i < paths.Length; i++) sound.QueueSound(i);
            Check(sound.ProcessPendingSounds() == SoundUtil.MaxSoundCount &&
                boundBackend.LoadedPaths.Count == SoundUtil.MaxSoundCount &&
                !boundBackend.LoadedPaths.Contains(Path.Combine(game, paths[0])) &&
                boundBackend.LoadedPaths.Contains(Path.Combine(game, paths[^1])),
                "dispatch retains only the newest 50 requests");
        }
    }

    private static void CheckMusicDispatch(string game)
    {
        string track = Path.Combine(game, "track.mp3");
        File.WriteAllBytes(track, [1]);
        var backend = new RecordingBackend();
        using var manager = NewManager(backend);
        var host = new SoundHost(manager, game, game) { RepeatBackgroundSound = false };
        using var sound = new SoundUtil(host);

        sound.PlayMusic("track.mp3", loopCount: 4, stopBefore: true);
        Check(manager.MusicCount == 1 && backend.EndCallbacks.Values.All(callback => callback is null),
            "non-repeating background music forces the requested loop count to zero");

        manager.Clear();
        host.SoundEnabled = false;
        sound.PlayMusic("track.mp3");
        Check(manager.MusicCount == 0, "music respects the sound-enabled gate by default");
        host.RepeatBackgroundSound = true;
        sound.PlayMusic("track.mp3", alwaysPlay: true);
        Check(manager.MusicCount == 1 && backend.EndCallbacks.Values.Any(callback => callback is not null),
            "AlwaysPlay bypasses the sound gate and forces endless playback");
        uint handle = backend.EndCallbacks.Single(pair => pair.Value is not null).Key;
        backend.EndCallbacks[handle]!(handle);
        Check(backend.PositionResetCount != 0, "endless music rewinds when the backend signals completion");

        host.SoundEnabled = true;
        host.BackgroundSoundEnabled = true;
        sound.PlayBgm("track.mp3");
        Check(manager.MusicCount == 1, "PlayBgm clears prior music before starting its track");
        sound.PlayMp3(string.Empty, enabled: false);
        Check(manager.MusicCount == 0, "disabled MP3/map playback clears the music manager");
    }

    private static void CheckItemRouting(string game)
    {
        string[] paths = Enumerable.Range(0, 120).Select(i => $"item-{i}.wav").ToArray();
        foreach (string path in paths) File.WriteAllBytes(Path.Combine(game, path), [1]);
        var backend = new RecordingBackend();
        using var manager = NewManager(backend);
        var host = new SoundHost(manager, game, game);
        using var sound = new SoundUtil(host);
        sound.ReplaceSoundList(paths.Select(path => new SoundListEntry(path, false)));

        var item = NewItem(24, "青铜手镯");
        sound.ItemClickSound(item);
        Check(backend.LoadedPaths[^1] == Path.Combine(game, paths[SoundUtil.ClickGrobes]),
            "bracelet click sound selects the glove/bracer effect");
        item = NewItem(24, "青铜戒指");
        sound.ItemClickSound(item);
        Check(backend.LoadedPaths[^1] == Path.Combine(game, paths[SoundUtil.ClickArmRing]),
            "other arm-slot item click selects the arm-ring effect");
        item = NewItem(2, string.Empty, shape: 3);
        sound.ItemUseSound(item);
        Check(backend.LoadedPaths[^1] == Path.Combine(game, paths[SoundUtil.GenericItemClick]),
            "shape 1 through 3 item use selects the generic click effect");
        item = NewItem(2, string.Empty, shape: 4);
        sound.ItemUseSound(item);
        Check(backend.LoadedPaths[^1] == Path.Combine(game, paths[SoundUtil.EatDrug]),
            "other shape item use selects the eat-drug effect");
    }

    private static BassSound NewManager(RecordingBackend? backend = null)
    {
        BassSound.LogonTick = 0;
        var manager = new BassSound(backend ?? new RecordingBackend(), () => 3000, autoInitializeBass: true);
        manager.Initialize(IntPtr.Zero);
        manager.Active = true;
        return manager;
    }

    private static TStdItem NewItem(byte mode, string name, ushort shape = 0) => new()
    {
        StdMode = mode,
        Shape = shape,
        Name = Encoding.Default.GetBytes(name)
    };

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private sealed class SoundHost(BassSound manager, string game, string resources) : ISoundUtilHost
    {
        public BassSound SoundManager { get; } = manager;
        public bool SoundEnabled { get; set; } = true;
        public bool BackgroundSoundEnabled { get; set; } = true;
        public bool RepeatBackgroundSound { get; set; } = true;
        public bool AutoUpdateEnabled { get; set; }
        public bool AppExiting { get; set; }
        public bool SoundInitialized { get; set; } = true;
        public string SelfFilePath { get; } = game;
        public string SelfResourcePath { get; } = resources;
        public string? CurrentMapMusic { get; set; }
        public List<bool> UpdateFlags { get; } = [];
        public IReadOnlyList<bool> SoundUpdateList => UpdateFlags;
        public HashSet<string> Bundled { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<(string Path, int Index)> Updates { get; } = [];
        public Dictionary<string, int> SoundIndices { get; } = new(StringComparer.Ordinal);
        public bool IsBundledResource(string relativePath) => Bundled.Contains(relativePath);
        public void QueueWavUpdate(string path, int soundIndex) => Updates.Add((path, soundIndex));
        public string ResolveAbsolutePath(string basePath, string relativePath) => Path.GetFullPath(Path.Combine(basePath, relativePath));
        public void SetMapSoundInitialized(bool value) => SoundInitialized = value;
        public void ResetSoundUpdateFlags(int count)
        {
            UpdateFlags.Clear();
            UpdateFlags.AddRange(Enumerable.Repeat(true, count));
        }
        public void SetSoundUpdateFlag(int index, bool value) => UpdateFlags[index] = value;
        public void SetSoundIndex(string name, int index) => SoundIndices[name] = index;
    }

    private sealed class RecordingBackend : IBassSoundBackend
    {
        private uint _nextHandle = 1;
        private readonly HashSet<uint> _playing = [];
        public bool IsAvailable => true;
        public List<string> LoadedPaths { get; } = [];
        public Dictionary<uint, Action<uint>?> EndCallbacks { get; } = [];
        public int PositionResetCount { get; private set; }
        public uint GetVersion() => 0x02040000;
        public int GetErrorCode() => 0;
        public bool Initialize(int device, uint frequency, uint flags, IntPtr window) => true;
        public bool Start() => true;
        public bool Stop() => true;
        public uint LoadStream(string fileName, Encoding encoding) { LoadedPaths.Add(fileName); return _nextHandle++; }
        public bool FreeStream(uint handle) { _playing.Remove(handle); return true; }
        public bool IsPlaying(uint handle) => _playing.Contains(handle);
        public bool IsPaused(uint handle) => false;
        public bool Play(uint handle, bool restart) { _playing.Add(handle); return true; }
        public bool Pause(uint handle) => true;
        public bool StopChannel(uint handle) { _playing.Remove(handle); return true; }
        public bool SetPosition(uint handle, long position, uint mode) { PositionResetCount++; return true; }
        public bool SetFlags(uint handle, uint flags, uint mask) => true;
        public bool SetVolume(uint handle, float volume) => true;
        public void SetEndSync(uint handle, Action<uint>? callback) => EndCallbacks[handle] = callback;
    }
}

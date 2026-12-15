using GameOfGeeM2.CSharp.ClientHge.Bass;
using GameOfGeeM2.CSharp.ClientHge;

var temp = Path.Combine(Path.GetTempPath(), "basssound-check.mp3");
var mod = Path.Combine(Path.GetTempPath(), "basssound-check.mod");
File.WriteAllBytes(temp, Array.Empty<byte>());
File.WriteAllBytes(mod, Array.Empty<byte>());
try
{
    if (BassSound.GetSoundTypeFromFilename(temp) != SoundType.Mp3) throw new Exception("mp3 format detection");
    if (BassSound.GetSoundTypeFromFilename(mod) != SoundType.Mod) throw new Exception("mod format detection");
    var backend = new FakeBackend();
    using var manager = new BassSound(backend, () => 2500, autoInitializeBass: true);
    manager.Initialize(IntPtr.Zero);
    manager.Active = true;
    manager.Play(temp);
    manager.Play(temp);
    if (manager.SoundCount != 2) throw new Exception("sound queue count");
    manager.PlayMusic(temp, -1, true);
    manager.PlayMusic(temp, 3, true);
    if (manager.MusicCount != 1 || backend.LastVolume != 1f) throw new Exception("music reuse/volume");
    BassSound.SoundVolume = 37;
    manager.RepeatMusic(false);
    if (backend.LastVolume != 0.37f) throw new Exception("repeat music updates the current volume");
    manager.Active = false;
    if (manager.SoundCount != 0 || backend.LastVolume != 0f) throw new Exception("inactive cleanup/mute");
    BassSound.SoundVolume = 100;
    manager.FinalizeSounds();

    CheckStoppedEffectsKeepStartupBurstCount(temp);
    CheckDeactivationKeepsStartupBurstCount(temp);
    CheckStopMusicKeepsStartupBurstCount(temp);
    CheckModFailureReportsLegacyError(mod);
    SoundUtilChecks.Run();

    Console.WriteLine("ClientBass behavior checks passed");
}
finally { File.Delete(temp); File.Delete(mod); }

static void CheckStoppedEffectsKeepStartupBurstCount(string fileName)
{
    BassSound.LogonTick = 500;
    var backend = new FakeBackend();
    using var manager = new BassSound(backend, () => 2500, autoInitializeBass: true);
    manager.Initialize(IntPtr.Zero);
    manager.Active = true;
    manager.Play(fileName);
    manager.Play(fileName);
    Check(backend.LoadCount == 2, "two startup effects loaded before the legacy burst cap");
    manager.Stop(fileName);
    manager.Stop(fileName);
    manager.Play(fileName);
    Check(manager.SoundCount == 0 && backend.LoadCount == 2,
        "stopping effects does not decrement the legacy startup burst counter");
    manager.FinalizeSounds();
}

static void CheckDeactivationKeepsStartupBurstCount(string fileName)
{
    BassSound.LogonTick = 500;
    var backend = new FakeBackend();
    using var manager = new BassSound(backend, () => 2500, autoInitializeBass: true);
    manager.Initialize(IntPtr.Zero);
    manager.Active = true;
    manager.Play(fileName);
    manager.Play(fileName);
    manager.Active = false;
    manager.Active = true;
    manager.Play(fileName);
    Check(manager.SoundCount == 0 && backend.LoadCount == 2,
        "deactivating effects does not decrement the legacy startup burst counter");
    manager.FinalizeSounds();
}

static void CheckStopMusicKeepsStartupBurstCount(string fileName)
{
    BassSound.LogonTick = 500;
    var backend = new FakeBackend();
    using var manager = new BassSound(backend, () => 2500, autoInitializeBass: true);
    manager.Initialize(IntPtr.Zero);
    manager.Active = true;
    manager.Play(fileName);
    manager.Play(fileName);
    manager.PlayMusic(fileName, -1, true);
    manager.StopMusic(fileName);
    manager.Play(fileName);
    Check(manager.SoundCount == 2 && backend.LoadCount == 3,
        "stopping music does not decrement the same-path SFX startup burst counter");
    manager.FinalizeSounds();
}

static void CheckModFailureReportsLegacyError(string fileName)
{
    BassSound.LogonTick = 0;
    var backend = new FakeBackend { ErrorCode = 21 };
    var errors = new List<string>();
    using var manager = new BassSound(backend, () => 2500, onError: (_, message) => errors.Add(message), autoInitializeBass: true);
    manager.Initialize(IntPtr.Zero);
    manager.Active = true;
    manager.Play(fileName);
    Check(backend.LoadCount == 0 && errors.SequenceEqual([$"Unable to load sound {fileName} - BASS errocode 21"]),
        "recognized MOD files fail to load and report the source BASS error callback");
    manager.FinalizeSounds();
}

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class FakeBackend : IBassSoundBackend
{
    private uint _next = 1;
    private readonly HashSet<uint> _playing = new();
    public bool IsAvailable => true;
    public float LastVolume { get; private set; }
    public int LoadCount { get; private set; }
    public int ErrorCode { get; init; }
    public uint GetVersion() => 0x02040000;
    public int GetErrorCode() => ErrorCode;
    public bool Initialize(int device, uint frequency, uint flags, IntPtr window) => true;
    public bool Start() => true;
    public bool Stop() => true;
    public uint LoadStream(string fileName, System.Text.Encoding encoding) { LoadCount++; return _next++; }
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

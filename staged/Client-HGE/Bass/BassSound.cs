// Managed port of Client-HGE/Bass/BassSound.pas.
// The sound manager keeps the original file-type decisions, list limits, loop
// counts, startup burst limit and idle cleanup policy. BASS calls are isolated
// behind IBassSoundBackend so a host can use the staged Bass.cs declarations or
// a test backend without initializing native audio during construction.

using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace GameOfGeeM2.CSharp.ClientHge.Bass;

public enum SoundType
{
    NotSupported,
    Mod,
    Mp3,
    Ogg,
    Wav
}

public interface IBassSoundBackend
{
    bool IsAvailable { get; }
    uint GetVersion();
    int GetErrorCode();
    bool Initialize(int device, uint frequency, uint flags, IntPtr window);
    bool Start();
    bool Stop();
    uint LoadStream(string fileName, Encoding encoding);
    bool FreeStream(uint handle);
    bool IsPlaying(uint handle);
    bool IsPaused(uint handle);
    bool Play(uint handle, bool restart);
    bool Pause(uint handle);
    bool StopChannel(uint handle);
    bool SetPosition(uint handle, long position, uint mode);
    bool SetFlags(uint handle, uint flags, uint mask);
    bool SetVolume(uint handle, float volume);
    void SetEndSync(uint handle, Action<uint>? callback);
}

/// <summary>Bridge to the function-pointer table in the staged <see cref="Bass"/> unit.</summary>
public sealed class NativeBassSoundBackend : IBassSoundBackend
{
    private sealed record SyncRegistration(Bass.SYNCPROC Procedure, GCHandle Context, uint SyncHandle);

    private readonly object _syncGate = new();
    private readonly Dictionary<uint, SyncRegistration> _syncs = new();
    private readonly Encoding _pathEncoding;

    public NativeBassSoundBackend(Encoding? pathEncoding = null) =>
        _pathEncoding = pathEncoding ?? Encoding.Default;

    public bool IsAvailable => Bass.InitializeBassDLLOK;
    public uint GetVersion() => Bass.BASS_GetVersion?.Invoke() ?? 0;
    public int GetErrorCode() => Bass.BASS_ErrorGetCode?.Invoke() ?? Bass.BASS_ERROR_UNKNOWN;

    public bool Initialize(int device, uint frequency, uint flags, IntPtr window) =>
        Bass.BASS_Init?.Invoke(device, frequency, flags, window, IntPtr.Zero) ?? false;

    public bool Start() => Bass.BASS_Start?.Invoke() ?? false;
    public bool Stop() => Bass.BASS_Stop?.Invoke() ?? false;

    public uint LoadStream(string fileName, Encoding encoding)
    {
        var create = Bass.BASS_StreamCreateFile;
        if (create is null) return 0;

        // BASS 2.4 expects an ANSI, NUL-terminated path. Keep the legacy code
        // page injectable because Delphi's AnsiString encoding varies by build.
        var bytes = (encoding ?? _pathEncoding).GetBytes(fileName);
        var terminated = new byte[bytes.Length + 1];
        bytes.CopyTo(terminated, 0);
        var pin = GCHandle.Alloc(terminated, GCHandleType.Pinned);
        try
        {
            return create(false, pin.AddrOfPinnedObject(), 0, 0, 0);
        }
        finally
        {
            pin.Free();
        }
    }

    public bool FreeStream(uint handle) => Bass.BASS_StreamFree?.Invoke(handle) ?? false;
    public bool IsPlaying(uint handle) => Bass.BASS_ChannelIsActive?.Invoke(handle) == Bass.BASS_ACTIVE_PLAYING;
    public bool IsPaused(uint handle) => Bass.BASS_ChannelIsActive?.Invoke(handle) == Bass.BASS_ACTIVE_PAUSED;
    public bool Play(uint handle, bool restart) => Bass.BASS_ChannelPlay?.Invoke(handle, restart) ?? false;
    public bool Pause(uint handle) => Bass.BASS_ChannelPause?.Invoke(handle) ?? false;
    public bool StopChannel(uint handle) => Bass.BASS_ChannelStop?.Invoke(handle) ?? false;
    public bool SetPosition(uint handle, long position, uint mode) => Bass.BASS_ChannelSetPosition?.Invoke(handle, position, mode) ?? false;
    public bool SetFlags(uint handle, uint flags, uint mask) => Bass.BASS_ChannelFlags?.Invoke(handle, flags, mask) != uint.MaxValue;
    public bool SetVolume(uint handle, float volume) => Bass.BASS_ChannelSetAttribute?.Invoke(handle, Bass.BASS_ATTRIB_VOL, volume) ?? false;

    public void SetEndSync(uint handle, Action<uint>? callback)
    {
        var setSync = Bass.BASS_ChannelSetSync;
        if (setSync is null) return;

        lock (_syncGate)
        {
            if (_syncs.Remove(handle, out var old))
            {
                try { Bass.BASS_ChannelRemoveSync?.Invoke(handle, old.SyncHandle); }
                catch { /* Native stream may already be freed. */ }
                old.Context.Free();
            }

            if (callback is null) return;

            var context = GCHandle.Alloc(callback);
            Bass.SYNCPROC procedure = (_, channel, _, user) =>
            {
                try
                {
                    if (GCHandle.FromIntPtr(user).Target is Action<uint> action)
                        action(channel);
                }
                catch
                {
                    // Native callbacks must not propagate managed exceptions through BASS.
                }
            };

            uint syncHandle;
            try
            {
                syncHandle = setSync(handle, Bass.BASS_SYNC_END, 0, procedure, GCHandle.ToIntPtr(context));
            }
            catch
            {
                context.Free();
                throw;
            }

            if (syncHandle == 0)
                context.Free();
            else
                _syncs[handle] = new SyncRegistration(procedure, context, syncHandle);
        }
    }
}

public sealed class SoundData : IDisposable
{
    private readonly IBassSoundBackend _backend;
    private readonly Func<uint> _tickCount;
    private readonly Action<string>? _error;
    private bool _disposed;

    internal SoundData(IBassSoundBackend backend, Func<uint> tickCount, Action<string>? error,
        uint handle, string fileName, SoundType soundType)
    {
        _backend = backend;
        _tickCount = tickCount;
        _error = error;
        Handle = handle;
        FileName = fileName;
        Type = soundType;
        LastTick = tickCount();
    }

    public uint LastTick { get; internal set; }
    public uint Handle { get; }
    public string FileName { get; }
    public SoundType Type { get; }
    public bool Played { get; private set; }
    public bool StopBefore { get; set; }
    public int LoopCount { get; set; }

    public bool IsPlaying => Handle != 0 && _backend.IsPlaying(Handle);
    public bool IsPausing => Handle != 0 && _backend.IsPaused(Handle);
    internal void SetVolume(float volume) { if (!_disposed && Handle != 0) _backend.SetVolume(Handle, volume); }

    public bool Play()
    {
        if (_disposed) return false;
        LastTick = _tickCount();
        if (Handle == 0) return false;

        if (!Played)
        {
            if (LoopCount != 0) _backend.SetEndSync(Handle, LoopEnded);
            _backend.SetFlags(Handle, 0, Bass.BASS_MUSIC_LOOP);
        }

        var result = _backend.Play(Handle, restart: false);
        Played = true;
        return result;
    }

    public void Pause()
    {
        if (!_disposed && Handle != 0) _backend.Pause(Handle);
    }

    public void Stop()
    {
        if (_disposed || Handle == 0) return;
        Played = true;
        _backend.SetEndSync(Handle, null);
        _backend.StopChannel(Handle);
        _backend.SetPosition(Handle, 0, Bass.BASS_POS_BYTE);
    }

    private void LoopEnded(uint channel)
    {
        LastTick = _tickCount();
        if (LoopCount > 0) LoopCount--;
        if (LoopCount > 0 || LoopCount == -1)
            _backend.SetPosition(channel, 0, Bass.BASS_POS_BYTE);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _backend.SetEndSync(Handle, null); }
        catch (Exception ex) { _error?.Invoke("TSoundData.Destroy sync: " + ex.Message); }
        if (Handle != 0)
        {
            try { _backend.FreeStream(Handle); }
            catch (Exception ex) { _error?.Invoke("TSoundData.Destroy: " + ex.Message); }
        }
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// BASS sound/music list manager. Main engine messages and audio are separate:
/// provide a backend and tick source when constructing the manager.
/// </summary>
public sealed class BassSound : IDisposable
{
    public const int MaxSoundCount = 50;
    private const int BassVersion = 0x204;
    private readonly object _gate = new();
    private readonly List<SoundData> _sounds = new();
    private readonly List<SoundData> _music = new();
    private readonly List<SoundData> _free = new();
    private readonly SortedDictionary<string, int> _fileUseCounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly IBassSoundBackend _backend;
    private readonly Func<uint> _tickCount;
    private readonly System.Threading.Timer _timer;
    private readonly Encoding _legacyEncoding;
    private readonly Action<BassSound, string>? _onError;
    private int _soundCursor;
    private int _musicCursor;
    private bool _initialized;
    private bool _active;
    private bool _bassInitSucceeded;
    private bool _disposed;

    public BassSound(IBassSoundBackend backend, Func<uint>? tickCount = null, Encoding? legacyEncoding = null,
        Action<BassSound, string>? onError = null, bool autoInitializeBass = true)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _tickCount = tickCount ?? (() => unchecked((uint)Environment.TickCount64));
        _legacyEncoding = legacyEncoding ?? Encoding.Default;
        _onError = onError;
        _timer = new System.Threading.Timer(_ => ProcessTimerTick(), null, Timeout.Infinite, Timeout.Infinite);

        if (autoInitializeBass) InitializeBassBackend();
    }

    public static int SoundVolume { get; set; } = 100;
    public static uint LogonTick { get; set; }
    public bool Initialized { get { lock (_gate) return _initialized; } }
    public bool Active { get { lock (_gate) return _active; } set => SetActive(value); }
    public int SoundCount { get { lock (_gate) return _sounds.Count; } }
    public int MusicCount { get { lock (_gate) return _music.Count; } }
    public event Action<BassSound, string>? OnError;

    public void InitializeBassBackend()
    {
        if (!_backend.IsAvailable) return;
        uint version = _backend.GetVersion();
        if ((int)(version >> 16) != BassVersion)
        {
            ErrorEvent($"Error BASSVERSION - BASS errocode {_backend.GetErrorCode()}");
            return;
        }
        _bassInitSucceeded = _backend.Initialize(-1, 44100, 0, IntPtr.Zero);
        if (!_bassInitSucceeded)
            ErrorEvent($"Error initializing -1 sound - BASS errocode {_backend.GetErrorCode()}");
    }

    public void Initialize(IntPtr windowHandle)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            if (_initialized) return;
            if (_backend.IsAvailable && _bassInitSucceeded)
            {
                _backend.Start();
                _initialized = true;
            }
            SetTimerLocked(_initialized);
        }
    }

    public void FinalizeSounds()
    {
        lock (_gate)
        {
            SetTimerLocked(false);
            _initialized = false;
            DisposeList(_sounds, "TBassSound.Finalize Error Free sound 1");
            DisposeList(_music, "TBassSound.Finalize Error Free sound 2");
            DisposeList(_free, "TBassSound.Finalize Error Free sound 3");
            if (_backend.IsAvailable && _bassInitSucceeded)
                _backend.Stop();
            _soundCursor = _musicCursor = 0;
            _fileUseCounts.Clear();
        }
    }

    public void Lock() => Monitor.Enter(_gate);
    public void Unlock() => Monitor.Exit(_gate);

    public void Play(string fileName)
    {
        lock (_gate)
        {
            if (!_initialized || !_active || _disposed) return;
            int count = IncrementFileUse(fileName);
            int maxBurst = unchecked(_tickCount() - LogonTick) <= 2000 ? 3 : 0;
            if (maxBurst != 0 && count >= maxBurst) return;

            var sound = LoadFromFile(fileName);
            if (sound is null) return;
            sound.SetVolume(_active ? SoundVolume / 100f : 0f);
            sound.Play();
            _sounds.Add(sound);
        }
    }

    public void Stop(string fileName)
    {
        lock (_gate)
        {
            for (int i = 0; i < _sounds.Count; i++)
            {
                if (!StringComparer.OrdinalIgnoreCase.Equals(_sounds[i].FileName, fileName)) continue;
                var sound = _sounds[i];
                sound.Stop();
                DisposeSafe(sound, "TBassSound.Stop");
                _sounds.RemoveAt(i);
                return;
            }

            // Preserve the legacy implementation's behavior: when no SFX path
            // matched, it removed the first music entry without comparing names.
            if (_music.Count != 0)
            {
                var sound = _music[^1];
                sound.Stop();
                DisposeSafe(sound, "TBassSound.Stop music fallback");
                _music.RemoveAt(_music.Count - 1);
            }
        }
    }

    public void PlayMusic(string fileName, int loopCount = -1, bool stopBefore = false)
    {
        lock (_gate)
        {
            if (!_initialized || _disposed) return;
            if (stopBefore)
            {
                for (int i = _music.Count - 1; i >= 0; i--)
                {
                    var existing = _music[i];
                    if (existing.StopBefore == stopBefore)
                    {
                        existing.Stop();
                        existing.LoopCount = 0;
                    }
                }
            }

            foreach (var existing in _music)
            {
                if (!StringComparer.OrdinalIgnoreCase.Equals(existing.FileName, fileName) || existing.StopBefore != stopBefore) continue;
                existing.LoopCount = loopCount;
                existing.LastTick = _tickCount();
                existing.SetVolume(_active ? SoundVolume / 100f : 0f);
                if (!existing.IsPlaying) existing.Play();
                return;
            }

            var sound = LoadFromFile(fileName);
            if (sound is null) return;
            sound.StopBefore = stopBefore;
            sound.LoopCount = loopCount;
            _music.Add(sound);
            sound.SetVolume(_active ? SoundVolume / 100f : 0f);
            sound.Play();
        }
    }

    public void StopMusic(string fileName)
    {
        lock (_gate)
        {
            for (int i = 0; i < _music.Count; i++)
            {
                if (!StringComparer.OrdinalIgnoreCase.Equals(_music[i].FileName, fileName)) continue;
                var sound = _music[i];
                sound.Stop();
                DisposeSafe(sound, "TBassSound.StopMusic");
                _music.RemoveAt(i);
                return;
            }
        }
    }

    public void RepeatMusic(bool repeat)
    {
        lock (_gate)
        {
            if (!_initialized) return;
            foreach (var sound in _music)
            {
                sound.SetVolume(_active ? SoundVolume / 100f : 0f);
                if (repeat) sound.LoopCount = -1;
                else if (sound.LoopCount == -1) sound.LoopCount = 0;
            }
        }
    }

    public void Clear(int clearType = 0)
    {
        lock (_gate)
        {
            SetTimerLocked(false);
            _fileUseCounts.Clear();
            if (clearType is 0 or 1) ClearList(_sounds, true);
            if (clearType is 0 or 2) ClearList(_music, true);
            DisposeList(_free, "TBassSound.Clear");
            _soundCursor = _musicCursor = 0;
            SetTimerLocked(_initialized);
        }
    }

    public void ProcessTimerTick()
    {
        lock (_gate)
        {
            if (_disposed || !_initialized) return;
            try
            {
                while (_sounds.Count > MaxSoundCount)
                {
                    var oldest = _sounds[0];
                    if (oldest.IsPlaying) oldest.Stop();
                    DisposeSafe(oldest, "Unload Error Free sound");
                    DecrementFileUse(oldest.FileName);
                    _sounds.RemoveAt(0);
                }

                _soundCursor = Scan(_sounds, _soundCursor);
                _musicCursor = Scan(_music, _musicCursor);
                DisposeList(_free, "TBassSound.Run Error Free sound");
            }
            catch (Exception ex)
            {
                ErrorEvent("TBassSound.Run Error: " + ex.Message);
            }
        }
    }

    private int Scan(List<SoundData> list, int cursor)
    {
        int index = cursor;
        uint start = _tickCount();
        bool budgetReached = false;
        while (index < list.Count)
        {
            var sound = list[index];
            if (sound.IsPlaying)
            {
                sound.SetVolume(_active ? SoundVolume / 100f : 0f);
                sound.LastTick = _tickCount();
                index++;
                continue;
            }

            if (unchecked(_tickCount() - sound.LastTick) > 10_000)
            {
                _free.Add(sound);
                list.RemoveAt(index);
                DecrementFileUse(sound.FileName);
                continue;
            }

            index++;
            if (unchecked(_tickCount() - start) > 10 || !_active)
            {
                budgetReached = true;
                break;
            }
        }
        return budgetReached ? index : 0;
    }

    private SoundData? LoadFromFile(string fileName)
    {
        if (!_initialized) return null;
        var type = GetSoundTypeFromFilename(fileName);
        if (type == SoundType.NotSupported) return null;
        if (type == SoundType.Mod)
        {
            // The Delphi case leaves the MOD handle at zero because its loader
            // call is commented out, then reports the BASS error for any
            // recognized type whose handle is zero.
            ErrorEvent($"Unable to load sound {fileName} - BASS errocode {_backend.GetErrorCode()}");
            return null;
        }
        uint handle = _backend.LoadStream(fileName, _legacyEncoding);
        if (handle == 0)
        {
            ErrorEvent($"Unable to load sound {fileName} - BASS errocode {_backend.GetErrorCode()}");
            return null;
        }
        return new SoundData(_backend, _tickCount, ErrorEvent, handle, fileName, type);
    }

    public static SoundType GetSoundTypeFromFilename(string fileName)
    {
        if (!File.Exists(fileName)) return SoundType.NotSupported;
        return Path.GetExtension(fileName).ToUpperInvariant() switch
        {
            ".MOD" or ".XM" or ".S3M" or ".MTM" or ".UMX" or ".MO3" or ".IT" => SoundType.Mod,
            ".MP3" => SoundType.Mp3,
            ".OGG" => SoundType.Ogg,
            ".WAV" => SoundType.Wav,
            _ => SoundType.NotSupported
        };
    }

    private int IncrementFileUse(string fileName)
    {
        _fileUseCounts.TryGetValue(fileName, out int count);
        if (count >= int.MaxValue) count = 0;
        count++;
        _fileUseCounts[fileName] = count;
        return count;
    }

    private void DecrementFileUse(string fileName)
    {
        if (!_fileUseCounts.TryGetValue(fileName, out int count) || count <= 0) return;
        _fileUseCounts[fileName] = count - 1;
    }

    private void SetActive(bool value)
    {
        lock (_gate)
        {
            if (_active == value) return;
            _active = value;
            if (!_initialized) return;

            if (_active)
            {
                foreach (var sound in _music)
                    if (sound.LoopCount > 0 || sound.LoopCount == -1)
                        sound.SetVolume(SoundVolume / 100f);
                SetTimerLocked(_initialized);
                return;
            }

            SetTimerLocked(_initialized);
            foreach (var sound in _sounds)
            {
                if (sound.IsPlaying) sound.Stop();
                DisposeSafe(sound, "TBassSound.SetActive Error Free sound");
            }
            _sounds.Clear();
            foreach (var sound in _music)
                if (sound.IsPlaying) sound.SetVolume(0f);
            _soundCursor = _musicCursor = 0;
        }
    }

    private void ClearList(List<SoundData> list, bool stop)
    {
        foreach (var sound in list)
        {
            if (stop && sound.IsPlaying) sound.Stop();
            _free.Add(sound);
        }
        list.Clear();
    }

    private void DisposeList(List<SoundData> list, string message)
    {
        foreach (var sound in list) DisposeSafe(sound, message);
        list.Clear();
    }

    private void DisposeSafe(SoundData sound, string message)
    {
        try { sound.Dispose(); }
        catch (Exception ex) { ErrorEvent(message + ": " + ex.Message); }
    }

    private void SetTimerLocked(bool enabled)
    {
        _timer.Change(enabled ? 1000 : Timeout.Infinite, enabled ? 1000 : Timeout.Infinite);
    }

    private void ErrorEvent(string message)
    {
        try
        {
            OnError?.Invoke(this, message);
            _onError?.Invoke(this, message);
        }
        catch { /* Delphi event exceptions were handled at their surrounding timer/cleanup call sites. */ }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(BassSound));
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            SetTimerLocked(false);
            _disposed = true;
            DisposeList(_sounds, "UnLoad Error Free sound");
            DisposeList(_music, "UnLoad Error Free sound");
            DisposeList(_free, "UnLoad Error Free sound");
            _fileUseCounts.Clear();
            if (_backend.IsAvailable && _bassInitSucceeded) _backend.Stop();
            _initialized = false;
        }
        _timer.Dispose();
        GC.SuppressFinalize(this);
    }
}


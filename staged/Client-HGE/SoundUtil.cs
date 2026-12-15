using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge.Bass;
using GameOfGeeM2.CSharp.M2Engine;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Renderer/game-state boundary for the active behavior in Client-HGE/SoundUtil.pas.
/// The Delphi unit depends on MShare, ClMain, UpdateEngine and several global lists;
/// this adapter keeps those dependencies explicit while retaining dispatch decisions.
/// </summary>
public interface ISoundUtilHost
{
    BassSound SoundManager { get; }
    bool SoundEnabled { get; }
    bool BackgroundSoundEnabled { get; }
    bool RepeatBackgroundSound { get; }
    bool AutoUpdateEnabled { get; }
    bool AppExiting { get; }
    bool SoundInitialized { get; }
    string SelfFilePath { get; }
    string SelfResourcePath { get; }
    string? CurrentMapMusic { get; }
    IReadOnlyList<bool> SoundUpdateList { get; }
    bool IsBundledResource(string relativePath);
    void QueueWavUpdate(string path, int soundIndex);
    string ResolveAbsolutePath(string basePath, string relativePath);
    void SetMapSoundInitialized(bool value);
    void ResetSoundUpdateFlags(int count);
    void SetSoundUpdateFlag(int index, bool value);
    void SetSoundIndex(string name, int index);
}

public sealed record SoundListEntry(string Path, bool IsBundled);

/// <summary>
/// Managed, behavior-focused port of SoundUtil's request queue and dispatch helpers.
/// Delphi's thread and global TStringList storage are replaced with a locked queue;
/// the oldest requests are discarded when the source MAX_SOUND_COUNT bound is exceeded.
/// </summary>
public sealed class SoundUtil : IDisposable
{
    public const int MaxSoundCount = 50;
    public const int RecentRequestMilliseconds = 80;

    // Active BGM file constants from the Delphi interface section.
    public const string BgmIntro = @"wav\log-in-long2.wav";
    public const string BgmSelect = @"wav\sellect-loop2.wav";
    public const string BgmSelectOld = @"wav\main_theme.wav";
    public const string BgmField = @"wav\Field2.wav";
    public const string BgmGameOver = @"wav\Game-over2.wav";
    public const string BgmLava = @"wav\S6-1.wav";
    public const string SoundOpenBox = @"wav\Openbox.wav";
    public const string SoundHeroLogin = @"wav\HeroLogin.wav";
    public const string SoundHeroLogout = @"wav\HeroLogout.wav";
    public const int ClickDrug = 108;
    public const int EatDrug = 107;
    public const int ClickWeapon = 111;
    public const int ClickArmor = 112;
    public const int ClickRing = 113;
    public const int ClickArmRing = 114;
    public const int ClickNecklace = 115;
    public const int ClickHelmet = 116;
    public const int ClickGrobes = 117;
    public const int GenericItemClick = 118;

    private readonly object _gate = new();
    private readonly Queue<(int Index, uint Tick)> _pending = new();
    private readonly List<SoundListEntry?> _sounds = new();
    private readonly List<KeyValuePair<string, string>> _mapMusic = new();
    private readonly ISoundUtilHost _host;
    private int _disposed;

    public SoundUtil(ISoundUtilHost host) => _host = host ?? throw new ArgumentNullException(nameof(host));

    public IReadOnlyList<SoundListEntry?> SoundList
    {
        get { lock (_gate) return _sounds.ToArray(); }
    }

    public void ReplaceSoundList(IEnumerable<SoundListEntry?> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        lock (_gate)
        {
            _sounds.Clear();
            _sounds.AddRange(entries);
        }
        _host.SetMapSoundInitialized(true);
    }

    /// <summary>Loads the indexed sound.lst rows and appends the built-in sounds in Delphi order.</summary>
    public void LoadSoundList(string fileName, Encoding? legacyEncoding = null)
    {
        var indexed = new SortedDictionary<int, SoundListEntry>();
        bool initialized = File.Exists(fileName);
        if (initialized)
        {
            foreach (string raw in File.ReadAllLines(fileName, legacyEncoding ?? Encoding.Default))
            {
                if (raw.Length == 0 || raw[0] == ';') continue;
                var fields = SplitLegacy(raw, new[] { ':', ' ', '\t' });
                if (fields.Count < 2) continue;
                string path = fields[0].Trim();
                if (!int.TryParse(fields[1].Trim(), out int index) || index <= 0 || path.Length == 0) continue;
                // The Delphi loader accepts only monotonically increasing indexes and lets the
                // last accepted row determine the gap-fill extent.
                if (indexed.Count != 0 && index <= indexed.Keys.Last()) continue;
                indexed[index] = new SoundListEntry(path, _host.IsBundledResource(path));
            }
        }

        var loaded = new List<SoundListEntry?>();
        if (indexed.Count != 0)
        {
            for (int id = 0; id <= indexed.Keys.Last(); id++)
                loaded.Add(indexed.TryGetValue(id, out var entry) ? entry : null);
        }
        int builtInStart = loaded.Count;
        foreach (string path in BuiltInSounds)
            loaded.Add(new SoundListEntry(path, _host.IsBundledResource(path)));
        lock (_gate)
        {
            _sounds.Clear();
            _sounds.AddRange(loaded);
        }
        _host.ResetSoundUpdateFlags(loaded.Count);
        _host.SetMapSoundInitialized(initialized);
        for (int i = 0; i < BuiltInSoundNames.Length; i++)
            _host.SetSoundIndex(BuiltInSoundNames[i], builtInStart + i);
        if (!File.Exists(fileName) && _host.AutoUpdateEnabled)
            _host.QueueWavUpdate(_host.ResolveAbsolutePath(_host.SelfFilePath, "wav\\sound.lst"), -1);
    }

    public void LoadBackgroundMusicList(string fileName, Encoding? legacyEncoding = null)
    {
        if (!File.Exists(fileName)) return;
        foreach (string line in File.ReadAllLines(fileName, legacyEncoding ?? Encoding.Default))
        {
            if (line.Length == 0 || line[0] == ';') continue;
            var fields = SplitLegacy(line, new[] { ':', ' ', '\t' });
            if (fields.Count < 2) continue;
            string mapName = fields[0].Trim();
            string path = fields[1].Trim();
            if (mapName.Length == 0 || path.Length == 0) continue;
            lock (_mapMusic) _mapMusic.Add(new KeyValuePair<string, string>(mapName, path));
        }
    }

    public string? GetBackgroundMusic(string mapName)
    {
        lock (_mapMusic)
        {
            foreach (var entry in _mapMusic)
                if (string.Equals(entry.Key, mapName, StringComparison.CurrentCultureIgnoreCase)) return entry.Value;
            return null;
        }
    }

    public void QueueSound(int index)
    {
        if (Volatile.Read(ref _disposed) != 0 || !_host.SoundEnabled) return;
        lock (_gate)
        {
            if ((uint)index >= (uint)_sounds.Count || string.IsNullOrEmpty(_sounds[index]?.Path)) return;
            _pending.Enqueue((index, TickCount));
        }
    }

    /// <summary>Processes the request batch in the same swap-then-dispatch order as TPlaySound.Run.</summary>
    public int ProcessPendingSounds()
    {
        if (!_host.SoundEnabled || !_host.SoundInitialized || _host.AppExiting || Volatile.Read(ref _disposed) != 0)
        {
            if (!_host.SoundEnabled) _host.SoundManager.Clear();
            return 0;
        }

        (int Index, uint Tick)[] batch;
        lock (_gate)
        {
            batch = _pending.ToArray();
            _pending.Clear();
        }
        if (batch.Length > MaxSoundCount) batch = batch[^MaxSoundCount..];

        int played = 0;
        uint now = TickCount;
        var sounds = SoundList;
        foreach (var request in batch)
        {
            if (!_host.SoundEnabled || _host.AppExiting) break;
            if ((uint)request.Index >= (uint)sounds.Count || string.IsNullOrEmpty(sounds[request.Index]?.Path)) continue;
            if (unchecked(now - request.Tick) > RecentRequestMilliseconds) continue;
            var entry = sounds[request.Index]!;
            if (entry.IsBundled || _host.IsBundledResource(entry.Path))
            {
                try { _host.SoundManager.Play(_host.SelfResourcePath + entry.Path); played++; }
                catch { }
                continue;
            }

            string absolutePath = _host.ResolveAbsolutePath(_host.SelfFilePath, entry.Path);
            lock (_host.SoundManager)
            {
                if (File.Exists(absolutePath))
                {
                    try { _host.SoundManager.Play(absolutePath); played++; }
                    catch { }
                }
                else if (_host.AutoUpdateEnabled && (uint)request.Index < (uint)_host.SoundUpdateList.Count && _host.SoundUpdateList[request.Index])
                {
                    _host.QueueWavUpdate(absolutePath, request.Index);
                }
            }
        }
        return played;
    }

    public void PlaySound(string fileName)
    {
        if (!_host.SoundEnabled) return;
        string path = _host.ResolveAbsolutePath(_host.SelfFilePath + "Wav" + Path.DirectorySeparatorChar, fileName);
        PlayFileIfPresent(path, updateIndex: -1);
    }

    public void PlaySoundEx(string fileName)
    {
        if (!_host.SoundEnabled) return;
        PlayFileIfPresent(_host.ResolveAbsolutePath(_host.SelfFilePath, fileName), updateIndex: -1);
    }

    public void PlaySound(int index)
    {
        if (!_host.SoundEnabled) return;
        var sounds = SoundList;
        if ((uint)index >= (uint)sounds.Count || string.IsNullOrEmpty(sounds[index]?.Path)) return;
        var entry = sounds[index]!;
        string path = entry.IsBundled || _host.IsBundledResource(entry.Path)
            ? _host.SelfResourcePath + entry.Path
            : _host.SelfFilePath + entry.Path;
        if (File.Exists(path) || entry.IsBundled || _host.IsBundledResource(entry.Path))
        {
            lock (_host.SoundManager)
            {
                try { _host.SoundManager.Play(path); }
                catch { }
            }
        }
        else if (_host.AutoUpdateEnabled && (uint)index < (uint)_host.SoundUpdateList.Count && _host.SoundUpdateList[index])
        {
            _host.QueueWavUpdate(path, index);
        }
    }

    public void StopSound(string fileName)
    {
        if (!_host.SoundEnabled) return;
        string path = _host.ResolveAbsolutePath(_host.SelfFilePath, fileName);
        if (!File.Exists(path)) return;
        lock (_host.SoundManager)
        {
            try { _host.SoundManager.Stop(path); _host.SoundManager.StopMusic(path); }
            catch { }
        }
    }

    public void PlayMusic(string fileName, int loopCount = -1, bool stopBefore = false,
        bool alwaysPlay = false, bool playClose = false)
    {
        if (!_host.SoundEnabled && !alwaysPlay && !playClose) return;
        string path = _host.ResolveAbsolutePath(_host.SelfFilePath, fileName);
        if (File.Exists(path))
        {
            if (alwaysPlay) loopCount = -1;
            lock (_host.SoundManager)
            {
                try { _host.SoundManager.PlayMusic(path, _host.RepeatBackgroundSound ? loopCount : 0, stopBefore); }
                catch { }
            }
        }
        else if (_host.AutoUpdateEnabled) _host.QueueWavUpdate(path, -1);
    }

    public void PlayBgm(string fileName, bool forcePlay = false)
    {
        if (!_host.BackgroundSoundEnabled && !forcePlay) return;
        if (string.IsNullOrEmpty(fileName)) return;
        string path = _host.ResolveAbsolutePath(_host.SelfFilePath, fileName);
        if (File.Exists(path))
        {
            lock (_host.SoundManager)
            {
                try { _host.SoundManager.Clear(); _host.SoundManager.PlayMusic(path); }
                catch { }
            }
        }
        else if (_host.AutoUpdateEnabled) _host.QueueWavUpdate(path, -1);
    }

    public void PlayMapMusic(bool enabled)
    {
        string? path = _host.CurrentMapMusic;
        if (!enabled || string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            _host.SoundManager.Clear();
            return;
        }
        PlayMp3(path, enabled);
    }

    public void PlayMp3(string fileName, bool enabled)
    {
        if (!enabled) { _host.SoundManager.Clear(); return; }
        if (!_host.BackgroundSoundEnabled || string.IsNullOrEmpty(fileName)) return;
        if (!File.Exists(fileName)) { if (_host.AutoUpdateEnabled) _host.QueueWavUpdate(fileName, -1); return; }
        lock (_host.SoundManager)
        {
            try
            {
                _host.SoundManager.Clear();
                _host.SoundManager.PlayMusic(fileName, _host.RepeatBackgroundSound ? -1 : 0);
            }
            catch { }
        }
    }

    public void AddBackgroundMusic(string fileName)
    {
        if (!_host.BackgroundSoundEnabled || string.IsNullOrEmpty(fileName)) return;
        string path = _host.ResolveAbsolutePath(_host.SelfFilePath, fileName);
        if (!File.Exists(path)) { if (_host.AutoUpdateEnabled) _host.QueueWavUpdate(path, -1); return; }
        lock (_host.SoundManager) { try { _host.SoundManager.PlayMusic(path); } catch { } }
    }

    public void DeleteBackgroundMusic(string fileName)
    {
        if (!_host.BackgroundSoundEnabled || string.IsNullOrEmpty(fileName)) return;
        string path = _host.SelfFilePath + fileName;
        if (!File.Exists(path)) return;
        lock (_host.SoundManager) { try { _host.SoundManager.StopMusic(path); } catch { } }
    }

    public void Silence() { lock (_gate) _pending.Clear(); _host.SoundManager.Clear(); }

    public void ItemClickSound(TStdItem item)
    {
        int id = item.StdMode switch
        {
            0 => ClickDrug,
            31 => GenericItemClick,
            5 or 6 or 68 or 69 => ClickWeapon,
            10 or 11 or 66 or 67 => ClickArmor,
            22 or 23 or 81 or 82 => ClickRing,
            24 or 26 or 79 or 80 => ContainsChinese(item.Name, "手镯") || ContainsChinese(item.Name, "手套") ? ClickGrobes : ClickArmRing,
            19 or 20 or 21 or 75 or 76 or 77 => ClickNecklace,
            15 or 78 => ClickHelmet,
            _ => GenericItemClick
        };
        PlaySound(id);
    }

    public void ItemUseSound(TStdItem item)
    {
        switch (item.StdMode)
        {
            case 0: PlaySound(ClickDrug); break;
            case 1: PlaySound(EatDrug); break;
            case 2: PlaySound(item.Shape is >= 1 and <= 3 ? GenericItemClick : EatDrug); break;
        }
    }

    public void SaveSoundFile(Stream? stream, int index, string fileName)
    {
        lock (_host.SoundManager)
        {
            if (stream is not null && !File.Exists(fileName))
            {
                string? directory = Path.GetDirectoryName(fileName);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                try
                {
                    long old = stream.CanSeek ? stream.Position : 0;
                    if (stream.CanSeek) stream.Position = 0;
                    using var output = new FileStream(fileName, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                    stream.CopyTo(output);
                    if (stream.CanSeek) stream.Position = old;
                }
                catch { }
            }
        }

        if (string.Equals(Path.GetExtension(Path.GetFileName(fileName)), ".LST", StringComparison.OrdinalIgnoreCase))
            LoadSoundList(@".\wav\sound.lst");

        if ((uint)index < (uint)_host.SoundUpdateList.Count)
            _host.SetSoundUpdateFlag(index, false);
    }

    private void PlayFileIfPresent(string path, int updateIndex)
    {
        bool update = false;
        lock (_host.SoundManager)
        {
            if (File.Exists(path)) { try { _host.SoundManager.Play(path); } catch { } }
            else update = _host.AutoUpdateEnabled;
        }
        if (update) _host.QueueWavUpdate(path, updateIndex);
    }

    private static uint TickCount => unchecked((uint)Environment.TickCount64);
    private static bool ContainsChinese(byte[]? value, string query) =>
        value is not null && Encoding.Default.GetString(value).Contains(query, StringComparison.Ordinal);

    private static readonly string[] BuiltInSounds =
    [
        @"wav\Openbox.wav", @"wav\Flashbox.wav", @"wav\SelectBoxFlash.wav", @"wav\box2exchange.wav", @"wav\box2onceagain.wav",
        @"wav\HeroLogin.wav", @"wav\HeroLogout.wav", @"wav\powerup.wav",
        @"wav\newysound1.wav", @"wav\newysound3.wav", @"wav\newysound3.wav", @"wav\newysound-mix.wav",
        @"wav\M56-0.wav", @"wav\M56-3.wav", @"wav\M58-0.wav", @"wav\M58-3.wav", @"wav\hero-shield.wav",
        @"wav\cboZs1_start_m.wav", @"wav\cboZs1_start_w.wav", @"wav\cboZs2_start.wav", @"wav\cboZs3_start_m.wav", @"wav\cboZs3_start_w.wav", @"wav\cboZs4_start.wav",
        @"wav\cboFs1_start.wav", @"wav\cboFs1_target.wav", @"wav\cboFs2_start.wav", @"wav\cboFs2_target.wav", @"wav\cboFs3_start.wav", @"wav\cboFs3_target.wav", @"wav\cboFs4_start.wav", @"wav\cboFs4_target.wav",
        @"wav\cboDs1_start.wav", @"wav\cboDs1_target.wav", @"wav\cboDs2_start.wav", @"wav\cboDs2_target.wav", @"wav\cboDs3_start.wav", @"wav\cboDs3_target.wav", @"wav\cboDs4_start.wav", @"wav\cboDs4_target.wav",
        @"wav\xsls_death.wav", @"wav\xsws_pbec.wav", @"wav\旋风.wav", @"wav\S6-1.wav", @"wav\longsword-hit.wav", @"wav\spring.wav", @"wav\M42-2.wav", @"wav\005.wav", @"Wav\dare-win.wav"
    ];

    private static readonly string[] BuiltInSoundNames =
    [
        "s_Openbox", "s_Flashbox", "s_SelectBoxFlash", "s_box2exchange", "s_box2onceagain", "s_HeroLogOn", "s_HeroLogOut", "s_powerup",
        "s_newysound1", "s_newysound2", "s_newysound3", "s_newysound_mix", "s_hit_ZRJF_M", "s_hit_ZRJF_W", "s_hit_Lxhy_0", "s_hit_Lxhy_3", "s_hero_shield",
        "s_cboZs1_start_m", "s_cboZs1_start_w", "s_cboZs2_start", "s_cboZs3_start_m", "s_cboZs3_start_w", "s_cboZs4_start",
        "s_cboFs1_start", "s_cboFs1_target", "s_cboFs2_start", "s_cboFs2_target", "s_cboFs3_start", "s_cboFs3_target", "s_cboFs4_start", "s_cboFs4_target",
        "s_cboDs1_start", "s_cboDs1_target", "s_cboDs2_start", "s_cboDs2_target", "s_cboDs3_start", "s_cboDs3_target", "s_cboDs4_start", "s_cboDs4_target",
        "s_xsls_death", "s_xsws_pbec", "s_xf", "s_LAVA", "s_longswordhit_ground", "s_spring", "s_twnhit", "s_005", "s_dare_win"
    ];

    private static List<string> SplitLegacy(string line, char[] separators)
    {
        var result = new List<string>();
        int i = 0;
        while (i < line.Length)
        {
            while (i < line.Length && Array.IndexOf(separators, line[i]) >= 0) i++;
            if (i >= line.Length) break;
            int start = i;
            while (i < line.Length && Array.IndexOf(separators, line[i]) < 0) i++;
            result.Add(line[start..i]);
        }
        return result;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        lock (_gate) _pending.Clear();
        _host.SoundManager.Clear();
    }
}

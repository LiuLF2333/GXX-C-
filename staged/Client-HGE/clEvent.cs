#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Portable port of Client-HGE/clEvent.pas. The original unit delegates image caching,
/// HGE drawing, client configuration, and custom effect lookup to Delphi/VCL globals.
/// IClEventRuntime is the explicit seam for wiring those services into the C# client.
/// </summary>
public static class ClEventConstants
{
    public const int ZombieDigUpDustBase = 420;
    public const int StoneFragmentBase = 64;
    public const int HolyCurtainBase = 1390;
    public const int FireBurnBase = 1630;
    public const int SculptureFragment = 1349;
    public const int FireFlowerBase = 60;

    public const int DigOutZombie = 1, SafeRect = 2, PileStones = 3, HolyCurtain = 4;
    public const int Fire = 5, SculpturePiece = 6, FireLevel1 = 7, FireLevel2 = 8, FireLevel3 = 9;
    public const int IcePeak = 10, HolyCurtain2 = 11, FireDragon = 17, FireMon33_7 = 18, MapEffect = 100;
    public const int CustomSafePoint1 = 20, CustomSafePoint2 = 75, FireFlower1 = 79, FireFlower8 = 86;
    public const int Thunder = 110, Lava = 111, Deding = 112, Flashlight = 113, Lava2 = 114;
    public const int Door1 = 115, Door5 = 119, Thunder2 = 120, FireDragon2 = 121;
    public const int Springs1 = 122, Springs3 = 124, SpringsLight = 125;
    public const int CustomEffect = 255;

    public const int DirectionUp = 0, DirectionUpRight = 1, DirectionRight = 2, DirectionDownRight = 3;
    public const int DirectionDown = 4, DirectionDownLeft = 5, DirectionLeft = 6, DirectionUpLeft = 7;
}

public enum EventImageSet
{
    Monster, Effect, Magic, Magic2, Magic3, Magic7_16, Magic10, Dragon, Npc, Main2, SafePoint
}

/// <summary>Opaque texture handle owned by the renderer.</summary>
public interface IEventTexture
{
    object? ClientRect { get; }
}

public enum EventBlendMode { Normal, Blend }

public sealed record CustomAttackAnimation(
    int TargetDrawMode,
    int TargetDrawMode2,
    int TargetPlayTime,
    int FlyStartIndex,
    int FlyPlayCount,
    int ExplosionStartIndex,
    int ExplosionStartIndex2,
    int ExplosionPlayCount,
    bool ExplosionKeepPlay,
    int ExplosionKeepTime,
    int ExplosionFile,
    int ExplosionKeepLightRange,
    int TargetFile,
    int TargetStartIndex,
    int TargetStartIndex2,
    int TargetPlayCount,
    int TargetKeepLightRange);

public sealed record CustomMonsterEffectConfig(ushort MonsterAppearance, IReadOnlyList<CustomAttackAnimation> Attacks);
public sealed record CustomMagicAnimation(
    int TargetDrawMode, int TargetDrawMode2, int TargetPlayTime, int TargetFile,
    int TargetStartIndex, int TargetStartIndex2, int TargetPlayCount, int TargetKeepLightRange);
public sealed record CustomMagicEffectConfig(ushort MagicId, IReadOnlyList<CustomMagicAnimation> Levels);

/// <summary>
/// Adapter to the original game's texture lists, canvas, player state, timer, sound,
/// configuration, and custom-effect configuration. Delphi/VCL and HGE objects stay
/// outside this unit; an application integration supplies their equivalents.
/// </summary>
public interface IClEventRuntime
{
    uint TickCount { get; }
    bool CanvasActive { get; }
    bool CanvasInitialized { get; }
    bool HasPlayer { get; }
    bool PlayerDead { get; }
    bool DimFireEffectEnabled { get; }
    int EffectImageCount { get; }
    int FireworkSoundId { get; }
    IReadOnlyList<CustomMonsterEffectConfig> CustomMonsterConfigs { get; }
    IReadOnlyList<CustomMagicEffectConfig> CustomMagicConfigs { get; }

    IEventTexture? GetImage(EventImageSet set, int frame, ref int x, ref int y, bool gray = false, int collectionIndex = 0);
    IEventTexture? GetEffectImage(int fileIndex, int frame, ref int x, ref int y, bool gray = false);
    IEventTexture? GetMonsterAppearanceImage(ushort appearance, int frame, ref int x, ref int y, bool gray = false);
    void Draw(int x, int y, IEventTexture texture);
    void DrawBlend(int x, int y, IEventTexture texture);
    void DrawAlpha(int x, int y, IEventTexture texture, byte alpha);
    void DrawColorAlpha(int x, int y, object? sourceRect, IEventTexture texture, uint color, byte alpha, int blendMode);
    void PlaySound(int soundId);
    void LoadSurface(TClEvent evn);
    void ScheduleDeferredFree(TClEvent evn);
}

public class TClEvent : IDisposable
{
    private static IClEventRuntime? _runtime;
    private int _disposeState;

    public static IClEventRuntime Runtime
    {
        get => _runtime ?? throw new InvalidOperationException("Set TClEvent.Runtime before running or rendering client events.");
        set => _runtime = value ?? throw new ArgumentNullException(nameof(value));
    }

    protected static IClEventRuntime Services => Runtime;

    public int m_nX, m_nY, m_nDir, m_nPx, m_nPy, m_nEventType, m_nEventParam;
    public long m_nServerId;
    public IEventTexture? m_Dsurface;
    public bool m_boBlend;
    public uint m_dwFrameTime, m_dwFrameTickTime;
    public int m_dwCurfRame, m_nLight;
    public bool m_boVisible;
    public uint m_dwLoadSurfaceTime, m_dwGhostTick;
    public bool m_boKeepShow, m_boLoadSound;

    public TClEvent(long serverId, int x, int y, int eventType)
    {
        m_nServerId = serverId;
        m_nX = x;
        m_nY = y;
        m_nEventType = eventType;
        m_nEventParam = 0;
        m_boBlend = false;
        m_dwFrameTime = Runtime.TickCount;
        m_dwCurfRame = 0;
        m_nLight = 0;
        m_boVisible = true;
        m_dwFrameTickTime = 20;
        m_Dsurface = null;
        m_dwLoadSurfaceTime = 0;
        m_boKeepShow = false;
        m_boLoadSound = false;
    }

    public virtual void Initialize() { }

    /// <summary>
    /// Drops renderer-owned cached texture references while leaving this event
    /// reusable, matching Delphi TClEvent.Finalize.
    /// </summary>
    public virtual void ReleaseCachedSurfaces() => m_Dsurface = null;

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (Interlocked.Exchange(ref _disposeState, 1) != 0 || !disposing) return;
        ReleaseCachedSurfaces();
        m_boVisible = false;
    }

    protected static uint Elapsed(uint now, uint then) => unchecked(now - then);
    protected bool CanLoadSurface => m_boVisible && Runtime.CanvasActive && Runtime.CanvasInitialized && Runtime.HasPlayer;
    protected void RequestSurface() => Runtime.LoadSurface(this);

    protected IEventTexture? Image(EventImageSet set, int index, int collection = 0) =>
        Runtime.GetImage(set, index, ref m_nPx, ref m_nPy, Runtime.PlayerDead, collection);

    public virtual void LoadSurface()
    {
        if (!CanLoadSurface) return;
        m_dwLoadSurfaceTime = Runtime.TickCount;
        m_Dsurface = null;
        int frame = m_dwCurfRame;
        switch (m_nEventType)
        {
            case ClEventConstants.DigOutZombie:
                m_Dsurface = Image(EventImageSet.Monster, ClEventConstants.ZombieDigUpDustBase + m_nDir, 6); break;
            case ClEventConstants.PileStones:
                m_Dsurface = Image(EventImageSet.Effect, ClEventConstants.StoneFragmentBase + m_nEventParam - 1); break;
            case ClEventConstants.HolyCurtain:
                m_Dsurface = Image(EventImageSet.Magic, ClEventConstants.HolyCurtainBase + frame % 10); break;
            case ClEventConstants.SafeRect:
                int offset = m_nDir switch
                {
                    ClEventConstants.DirectionUp => 2050, ClEventConstants.DirectionUpRight => 2060,
                    ClEventConstants.DirectionRight => 2070, ClEventConstants.DirectionDownRight => 2080,
                    ClEventConstants.DirectionDown => 2090, ClEventConstants.DirectionDownLeft => 2100,
                    ClEventConstants.DirectionLeft => 2110, ClEventConstants.DirectionUpLeft => 2040, _ => -1
                };
                if (offset > 0)
                {
                    m_Dsurface = Image(EventImageSet.Magic10, offset);
                    m_nPx = m_nDir is ClEventConstants.DirectionDownLeft or ClEventConstants.DirectionUpLeft ? 6 : 0;
                    m_nPy = 0;
                }
                break;
            case ClEventConstants.Fire:
                m_Dsurface = Image(EventImageSet.Magic, ClEventConstants.FireBurnBase + (frame / 2) % 6); break;
            case >= ClEventConstants.FireLevel1 and <= ClEventConstants.FireLevel3:
                m_Dsurface = Image(EventImageSet.Magic7_16, 90 + (m_nEventType - ClEventConstants.FireLevel1) * 10 + (frame / 2) % 8); break;
            case ClEventConstants.SculpturePiece:
                m_Dsurface = Image(EventImageSet.Monster, ClEventConstants.SculptureFragment, 7); break;
            case >= ClEventConstants.FireFlower1 and <= ClEventConstants.FireFlower8:
                m_Dsurface = Image(EventImageSet.Magic3, ClEventConstants.FireFlowerBase + 20 * (m_nEventType - ClEventConstants.FireFlower1) + frame); break;
            case ClEventConstants.IcePeak:
                m_Dsurface = Image(EventImageSet.Monster, 2010 + 10 * m_nEventParam + 9, 27); break;
            case ClEventConstants.HolyCurtain2:
                m_Dsurface = Image(EventImageSet.Magic10, 970 + frame % 15); break;
            case ClEventConstants.Thunder: m_Dsurface = Image(EventImageSet.Dragon, 420 + frame); break;
            case ClEventConstants.Lava: m_Dsurface = Image(EventImageSet.Dragon, 470 + frame); break;
            case ClEventConstants.FireDragon: m_Dsurface = Image(EventImageSet.Dragon, 350 + frame); break;
            case ClEventConstants.FireMon33_7: m_Dsurface = Image(EventImageSet.Monster, 2670 + frame, 33); break;
            case ClEventConstants.Deding: m_Dsurface = Image(EventImageSet.Monster, 410 + frame, 14); break;
            case ClEventConstants.Flashlight: m_Dsurface = Image(EventImageSet.Magic3, 20 + frame); break;
            case ClEventConstants.Lava2: m_Dsurface = Image(EventImageSet.Dragon, 440 + frame); break;
            case ClEventConstants.FireDragon2: m_Dsurface = Image(EventImageSet.Dragon, 350 + frame); break;
            case >= ClEventConstants.Door1 and <= ClEventConstants.Door5:
                m_Dsurface = Image(EventImageSet.Npc, 4490 + (m_nEventType - ClEventConstants.Door1) * 10 + frame, 0); break;
            case ClEventConstants.Thunder2: m_Dsurface = Image(EventImageSet.Magic2, 10 + frame); break;
            case >= ClEventConstants.Springs1 and <= ClEventConstants.Springs3: m_Dsurface = Image(EventImageSet.Main2, 550 + frame); break;
            case ClEventConstants.SpringsLight: m_Dsurface = Image(EventImageSet.Main2, 670 + frame); break;
            case >= ClEventConstants.CustomSafePoint1 and <= ClEventConstants.CustomSafePoint2:
                m_Dsurface = Image(EventImageSet.SafePoint, (m_nEventType - ClEventConstants.CustomSafePoint1) * 10 + frame % 10); break;
        }
    }

    public virtual void DrawEvent(int x, int y)
    {
        if (!m_boVisible || m_Dsurface is null) return;
        int px = m_nPx, py = m_nPy;
        if (m_nEventType is >= ClEventConstants.Springs1 and <= ClEventConstants.Springs3)
        {
            var spring = Image(EventImageSet.Main2, 530 + m_nEventType - ClEventConstants.Springs1);
            if (spring is not null) DrawAt(x + m_nPx, y + m_nPy, spring, m_boBlend);
            px = 7; py = -50;
        }

        if (m_nEventType == ClEventConstants.Fire && Runtime.DimFireEffectEnabled)
        {
            if (m_boBlend) Runtime.DrawColorAlpha(x + px, y + py, m_Dsurface.ClientRect, m_Dsurface, 0x00FFFFFF, 96, 0x00010001);
            else Runtime.DrawAlpha(x + px, y + py, m_Dsurface, 96);
        }
        else DrawAt(x + px, y + py, m_Dsurface, m_boBlend);
    }

    private static void DrawAt(int x, int y, IEventTexture image, bool blend)
    {
        if (blend) Runtime.DrawBlend(x, y, image); else Runtime.Draw(x, y, image);
    }

    protected void RefreshIfDue(bool frameChanged = false, uint timeout = 2000)
    {
        if (Elapsed(Runtime.TickCount, m_dwLoadSurfaceTime) >= timeout || frameChanged) RequestSurface();
    }

    protected bool AdvanceFrame()
    {
        if (Elapsed(Runtime.TickCount, m_dwFrameTime) <= m_dwFrameTickTime) return false;
        m_dwFrameTime = Runtime.TickCount;
        m_dwCurfRame++;
        return true;
    }

    public virtual void Run()
    {
        if (!m_boVisible) return;
        int holy10 = m_dwCurfRame % 10, holy15 = m_dwCurfRame % 15;
        int fireFrame = m_nEventType is >= ClEventConstants.FireLevel1 and <= ClEventConstants.FireLevel3
            ? (m_dwCurfRame / 2) % 8 : m_nEventType == ClEventConstants.Fire ? (m_dwCurfRame / 2) % 6 : 0;
        AdvanceFrame();

        switch (m_nEventType)
        {
            case ClEventConstants.DigOutZombie: RefreshIfDue(); break;
            case ClEventConstants.PileStones:
                int oldParam = m_nEventParam;
                m_nEventParam = Math.Clamp(m_nEventParam, 1, 5);
                RefreshIfDue(oldParam != m_nEventParam); break;
            case ClEventConstants.HolyCurtain:
                m_boBlend = true; m_nLight = 1; RefreshIfDue(holy10 != m_dwCurfRame % 10); break;
            case ClEventConstants.SafeRect:
                m_boBlend = true; m_nLight = 1; RefreshIfDue(); break;
            case ClEventConstants.Fire:
                m_boBlend = true; m_nLight = 1; RefreshIfDue(fireFrame != (m_dwCurfRame / 2) % 6); break;
            case >= ClEventConstants.FireLevel1 and <= ClEventConstants.FireLevel3:
                m_boBlend = true; m_nLight = 2; RefreshIfDue(fireFrame != (m_dwCurfRame / 2) % 8); break;
            case ClEventConstants.SculpturePiece: RefreshIfDue(); break;
            case >= ClEventConstants.FireFlower1 and <= ClEventConstants.FireFlower8:
                if (m_dwCurfRame >= 20) { m_dwCurfRame = 0; m_boVisible = false; }
                else
                {
                    if (m_dwCurfRame == 0 && !m_boLoadSound) { Runtime.PlaySound(Runtime.FireworkSoundId); m_boLoadSound = true; }
                    RefreshIfDue(fireFrame != m_dwCurfRame);
                }
                m_boBlend = true; m_nLight = 1; break;
            case ClEventConstants.IcePeak:
                m_boBlend = false;
                if (Elapsed(Runtime.TickCount, m_dwLoadSurfaceTime) >= 2000 || m_Dsurface is null) RequestSurface();
                break;
            case ClEventConstants.HolyCurtain2:
                m_boBlend = true; m_nLight = 1; RefreshIfDue(holy15 != m_dwCurfRame % 15); break;
            case ClEventConstants.Thunder: RunExpiring(4, 1923, fireFrame != m_dwCurfRame); m_boBlend = true; m_nLight = 1; break;
            case ClEventConstants.Lava: RunExpiring(10, 11055, fireFrame != m_dwCurfRame); m_boBlend = true; m_nLight = 1; break;
            case ClEventConstants.FireDragon: RunExpiring(35, null, fireFrame != m_dwCurfRame, stopEvenWhenKept: true); m_boBlend = true; m_nLight = 1; break;
            case ClEventConstants.FireMon33_7:
                if (m_dwCurfRame >= 7) m_dwCurfRame = 1; else RefreshIfDue(fireFrame != m_dwCurfRame);
                m_boBlend = true; m_nLight = 1; break;
            case ClEventConstants.Deding: RunExpiring(6, null, fireFrame != m_dwCurfRame); break;
            case ClEventConstants.Flashlight:
                m_boBlend = true; m_nLight = 1; RunExpiring(10, null, fireFrame != m_dwCurfRame); break;
            case ClEventConstants.Lava2: RunExpiring(20, 10090, fireFrame != m_dwCurfRame, 1000, false); m_boBlend = true; m_nLight = 1; break;
            case ClEventConstants.FireDragon2: RunExpiring(35, 10090, fireFrame != m_dwCurfRame, 2000, false); m_boBlend = true; m_nLight = 1; break;
            case >= ClEventConstants.Door1 and <= ClEventConstants.Door5:
                m_boBlend = true; m_nLight = 1; RunExpiring(10, null, fireFrame != m_dwCurfRame); break;
            case ClEventConstants.Thunder2:
                m_boBlend = true; m_nLight = 1; RunExpiring(5, 1923, fireFrame != m_dwCurfRame, 2000, false); break;
            case >= ClEventConstants.Springs1 and <= ClEventConstants.Springs3:
                m_boBlend = true; m_nLight = 1; RunExpiring(12, null, fireFrame != m_dwCurfRame); break;
            case ClEventConstants.SpringsLight:
                m_boBlend = true; m_nLight = 1; RunExpiring(18, null, fireFrame != m_dwCurfRame, 2000, true); break;
            case >= ClEventConstants.CustomSafePoint1 and <= ClEventConstants.CustomSafePoint2:
                m_boBlend = m_nEventType <= 55; m_nLight = 1; RefreshIfDue(holy10 != m_dwCurfRame % 10); break;
        }
    }

    private void RunExpiring(int frameCount, int? soundId, bool frameChanged, uint timeout = 2000, bool stopEvenWhenKept = false)
    {
        if (m_dwCurfRame >= frameCount)
        {
            m_dwCurfRame = 0;
            if (stopEvenWhenKept || !m_boKeepShow) m_boVisible = false;
            return;
        }
        if (soundId.HasValue && m_dwCurfRame == 0 && !m_boLoadSound)
        {
            Runtime.PlaySound(soundId.Value);
            // The original resets this flag to False in several event branches, causing
            // the sound to replay on each first-frame cycle; retain that observed behavior.
            m_boLoadSound = soundId.Value is 10090 or 1923 && m_nEventType is ClEventConstants.Lava2 or ClEventConstants.FireDragon2 or ClEventConstants.Thunder2
                ? false : true;
        }
        RefreshIfDue(frameChanged, timeout);
    }
}

public sealed class TMapEffectEvent : TClEvent
{
    public int m_nFileIndex, m_nImageIndex, m_nImageCount, m_nLoopCount;
    private int _playCount;

    public TMapEffectEvent(long serverId, int x, int y, int fileIndex, int imageIndex, int imageCount, int speedTime, int loopCount, bool blend, int light)
        : base(serverId, x, y, ClEventConstants.MapEffect)
    {
        m_boBlend = blend; m_nFileIndex = fileIndex; m_nImageIndex = imageIndex; m_nImageCount = imageCount;
        m_dwFrameTickTime = unchecked((uint)speedTime); m_nLoopCount = loopCount; m_dwCurfRame = -1; m_nLight = light;
    }

    public override void LoadSurface()
    {
        if (!CanLoadSurface) return;
        m_dwLoadSurfaceTime = Runtime.TickCount;
        if (m_nFileIndex >= 0 && m_nFileIndex < Runtime.EffectImageCount)
            m_Dsurface = Runtime.GetEffectImage(m_nFileIndex, m_nImageIndex + m_dwCurfRame, ref m_nPx, ref m_nPy, Runtime.PlayerDead);
    }

    public override void Run()
    {
        if (!m_boVisible || m_nFileIndex < 0 || m_nFileIndex >= Runtime.EffectImageCount) return;
        int oldFrame = m_dwCurfRame;
        AdvanceFrame();
        if (m_dwCurfRame < 0 || m_dwCurfRame >= m_nImageCount) { m_dwCurfRame = 0; _playCount++; }
        if (_playCount > m_nLoopCount) { m_boVisible = false; return; }
        RefreshIfDue(oldFrame != m_dwCurfRame);
    }

    internal bool SameAnimation(TMapEffectEvent other) =>
        m_nEventType == other.m_nEventType && m_nEventParam == other.m_nEventParam && m_nX == other.m_nX && m_nY == other.m_nY &&
        m_nDir == other.m_nDir && m_nFileIndex == other.m_nFileIndex && m_nImageIndex == other.m_nImageIndex &&
        m_nImageCount == other.m_nImageCount && m_nLoopCount == other.m_nLoopCount;
}

public sealed class TCustomEffectEvent : TClEvent
{
    private int _fileIndex = -2, _imageIndex = -1, _imageIndex2 = -1, _imageCount;
    private readonly ushort _appearance;
    private bool _blend2;
    private int _px2, _py2;
    private IEventTexture? _surface2;

    public TCustomEffectEvent(long serverId, int x, int y, int eventType, ushort appearance, int attackIndex)
        : base(serverId, x, y, ClEventConstants.CustomEffect)
    {
        _appearance = appearance;
        foreach (var config in Runtime.CustomMonsterConfigs)
        {
            if (config.MonsterAppearance != appearance || attackIndex < 0 || attackIndex >= config.Attacks.Count) continue;
            var attack = config.Attacks[attackIndex];
            m_boBlend = attack.TargetDrawMode == 0; _blend2 = attack.TargetDrawMode2 == 0; m_dwFrameTickTime = unchecked((uint)attack.TargetPlayTime);
            bool useExplosion = attack.FlyStartIndex >= 0 && attack.FlyPlayCount > 0 && (attack.ExplosionStartIndex >= 0 || attack.ExplosionStartIndex2 >= 0) &&
                                attack.ExplosionPlayCount > 0 && attack.ExplosionKeepPlay && attack.ExplosionKeepTime > 0;
            if (useExplosion)
            {
                _fileIndex = attack.ExplosionFile; _imageIndex = attack.ExplosionStartIndex; _imageIndex2 = attack.ExplosionStartIndex2;
                _imageCount = attack.ExplosionPlayCount; m_nLight = attack.ExplosionKeepLightRange;
            }
            else
            {
                _fileIndex = attack.TargetFile; _imageIndex = attack.TargetStartIndex; _imageIndex2 = attack.TargetStartIndex2;
                _imageCount = attack.TargetPlayCount; m_nLight = attack.TargetKeepLightRange;
            }
            break;
        }
    }

    public override void LoadSurface()
    {
        if (!CanLoadSurface || _fileIndex == -2 || (_imageIndex == -1 && _imageIndex2 == -1) || _imageCount == 0) return;
        m_dwLoadSurfaceTime = Runtime.TickCount;
        if (_fileIndex >= 0 && _fileIndex < Runtime.EffectImageCount)
        {
            if (_imageIndex >= 0) m_Dsurface = Runtime.GetEffectImage(_fileIndex, _imageIndex + m_dwCurfRame, ref m_nPx, ref m_nPy, Runtime.PlayerDead);
            if (_imageIndex2 >= 0) _surface2 = Runtime.GetEffectImage(_fileIndex, _imageIndex2 + m_dwCurfRame, ref _px2, ref _py2, Runtime.PlayerDead);
        }
        else
        {
            if (_imageIndex >= 0) m_Dsurface = Runtime.GetMonsterAppearanceImage(_appearance, _imageIndex + m_dwCurfRame, ref m_nPx, ref m_nPy, Runtime.PlayerDead);
            if (_imageIndex2 >= 0) _surface2 = Runtime.GetMonsterAppearanceImage(_appearance, _imageIndex2 + m_dwCurfRame, ref _px2, ref _py2, Runtime.PlayerDead);
        }
    }

    public override void Run()
    {
        if (!m_boVisible || _fileIndex < -1 || (_fileIndex >= 0 && _fileIndex >= Runtime.EffectImageCount)) return;
        int oldFrame = m_dwCurfRame; AdvanceFrame();
        if (m_dwCurfRame < 0 || m_dwCurfRame >= _imageCount) m_dwCurfRame = 0;
        RefreshIfDue(oldFrame != m_dwCurfRame);
    }

    public override void DrawEvent(int x, int y)
    {
        if (!m_boVisible) return;
        base.DrawEvent(x, y);
        if (_surface2 is not null) { if (_blend2) Runtime.DrawBlend(x + _px2, y + _py2, _surface2); else Runtime.Draw(x + _px2, y + _py2, _surface2); }
    }

    public override void ReleaseCachedSurfaces()
    {
        base.ReleaseCachedSurfaces();
        _surface2 = null;
    }
}

public sealed class TCustomMagicEffectEvent : TClEvent
{
    private int _fileIndex = -2, _imageIndex = -1, _imageIndex2 = -1, _imageCount;
    private bool _blend2;
    private int _px2, _py2;
    private IEventTexture? _surface2;

    public TCustomMagicEffectEvent(long serverId, int x, int y, int eventType, ushort magicId, ushort newLevel)
        : base(serverId, x, y, ClEventConstants.CustomEffect + magicId)
    {
        int level = newLevel switch { 0 => 0, <= 3 => 1, <= 6 => 2, _ => 3 };
        foreach (var config in Runtime.CustomMagicConfigs)
        {
            if (config.MagicId != magicId || level >= config.Levels.Count) continue;
            var animation = config.Levels[level];
            m_boBlend = animation.TargetDrawMode == 0; _blend2 = animation.TargetDrawMode2 == 0;
            m_dwFrameTickTime = unchecked((uint)animation.TargetPlayTime); _fileIndex = animation.TargetFile;
            _imageIndex = animation.TargetStartIndex; _imageIndex2 = animation.TargetStartIndex2;
            _imageCount = animation.TargetPlayCount; m_nLight = animation.TargetKeepLightRange;
            break;
        }
    }

    public override void DrawEvent(int x, int y)
    {
        if (!m_boVisible) return;
        base.DrawEvent(x, y);
        if (_surface2 is not null) { if (_blend2) Runtime.DrawBlend(x + _px2, y + _py2, _surface2); else Runtime.Draw(x + _px2, y + _py2, _surface2); }
    }

    public override void LoadSurface()
    {
        if (!CanLoadSurface || _fileIndex < 0 || _fileIndex >= Runtime.EffectImageCount || (_imageIndex < 0 && _imageIndex2 < 0) || _imageCount == 0) return;
        m_dwLoadSurfaceTime = Runtime.TickCount;
        if (_imageIndex >= 0) m_Dsurface = Runtime.GetEffectImage(_fileIndex, _imageIndex + m_dwCurfRame, ref m_nPx, ref m_nPy, Runtime.PlayerDead);
        if (_imageIndex2 >= 0) _surface2 = Runtime.GetEffectImage(_fileIndex, _imageIndex2 + m_dwCurfRame, ref _px2, ref _py2, Runtime.PlayerDead);
    }

    public override void Run()
    {
        if (!m_boVisible || _fileIndex < -1 || (_fileIndex >= 0 && _fileIndex >= Runtime.EffectImageCount)) return;
        int oldFrame = m_dwCurfRame; AdvanceFrame();
        if (m_dwCurfRame < 0 || m_dwCurfRame >= _imageCount) m_dwCurfRame = 0;
        RefreshIfDue(oldFrame != m_dwCurfRame);
    }

    public override void ReleaseCachedSurfaces()
    {
        base.ReleaseCachedSurfaces();
        _surface2 = null;
    }
}

public sealed class TClEventManager : IDisposable
{
    private readonly object _gate = new();
    private readonly List<TClEvent> _events = new();
    private bool _disposed;
    public IReadOnlyList<TClEvent> EventList { get { lock (_gate) return _events.ToArray(); } }

    public void Initialize() { lock (_gate) { ThrowIfDisposed(); foreach (var evn in _events) evn.Initialize(); } }

    /// <summary>Reusable cache reset equivalent of Delphi TClEventManager.Finalize.</summary>
    public void ReleaseCachedSurfaces()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            foreach (var evn in _events) evn.ReleaseCachedSurfaces();
        }
    }

    public void ClearEvents()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            foreach (var evn in _events)
            {
                evn.m_dwGhostTick = TClEvent.Runtime.TickCount;
                TClEvent.Runtime.ScheduleDeferredFree(evn);
            }
            _events.Clear();
        }
    }

    public TClEvent AddEvent(TClEvent evn)
    {
        ArgumentNullException.ThrowIfNull(evn);
        lock (_gate)
        {
            ThrowIfDisposed();
            if (evn is TMapEffectEvent map)
            {
                var duplicate = _events.OfType<TMapEffectEvent>().FirstOrDefault(existing => existing.SameAnimation(map));
                if (duplicate is not null) { duplicate.m_dwCurfRame = 0; duplicate.m_boVisible = true; return duplicate; }
            }
            else
            {
                var duplicate = _events.FirstOrDefault(existing => existing.m_nEventType == evn.m_nEventType && existing.m_nEventParam == evn.m_nEventParam &&
                    existing.m_nX == evn.m_nX && existing.m_nY == evn.m_nY && existing.m_nDir == evn.m_nDir &&
                    existing.m_nEventType is not (>= ClEventConstants.FireFlower1 and <= ClEventConstants.FireFlower8));
                if (duplicate is not null) { duplicate.m_dwCurfRame = 0; duplicate.m_boVisible = true; return duplicate; }
            }
            _events.Add(evn);
            return evn;
        }
    }

    public void DelEvent(TClEvent evn) { lock (_gate) { ThrowIfDisposed(); if (_events.Contains(evn)) evn.m_boVisible = false; } }
    public void DelEventById(long serverId) { lock (_gate) { ThrowIfDisposed(); var evn = _events.FirstOrDefault(item => item.m_nServerId == serverId); if (evn is not null) evn.m_boVisible = false; } }
    public TClEvent? GetEvent(int x, int y, int eventType) { lock (_gate) { ThrowIfDisposed(); return _events.FirstOrDefault(e => e.m_nX == x && e.m_nY == y && e.m_nEventType == eventType); } }
    public void Execute() { lock (_gate) { ThrowIfDisposed(); foreach (var evn in _events.ToArray()) evn.Run(); } }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var evn in _events) evn.Dispose();
            _events.Clear();
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(TClEventManager));
    }
}

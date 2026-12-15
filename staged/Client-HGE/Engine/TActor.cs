// Shared client actor contracts and behavior slice from Client-HGE/Actor.pas.
//
// This file contains the common action/frame state machine, directional movement
// interpolation, sprite action records, default-frame selection, and lifetime state
// required by HerbActor and CustomActor. HGE texture loading, the map, sound, magic
// dispatch, and scene list remain explicit host services. Calls which require those
// services fail clearly until the client host is wired; they are not empty stubs.

using System;
using System.Collections.Generic;
using System.Threading;

namespace GameOfGeeM2.CSharp.ClientHge.Engine
{

public static class ClientActorConstants
{
    public const int UnitX = 48;
    public const int UnitY = 32;
    public const int StateStoneMode = 1;
    public const int Turn = 10, Walk = 11, Run = 13, Hit = 14, Struck = 15;
    public const int Rush = 6, RushKung = 7, Backstep = 9, HorseRun = 5;
    public const int Death = 16, NowDeath = 17, Skeleton = 33, DigUp = 20, DigDown = 21;
    public const int LightingEx = 18;
    public const int Attack01 = 8946, Attack02 = 8947, Attack03 = 8948;
    public const int Attack04 = 8949, Attack05 = 8950, Attack06 = 8951;
}

public enum TColorEffect { ceNone, ceGrayScale, ceGrayScale2, ceBright }
public enum TCustomDrawMode { mdmBlend, mdmNormal }
public enum TMagicType { mtNone, mtFly, mtTarget, mtExplosion }
public enum TDoorState { dsOpen, dsClose, dsBroken }
public static class ActorImageEffects { public const TColorEffect ceGrayScale = TColorEffect.ceGrayScale; public const TColorEffect ceBright = TColorEffect.ceBright; }

/// <summary>Delphi's packed action descriptor (start, frame, skip, ftime, usetick).</summary>
public readonly record struct TActionInfo(int start, ushort frame, ushort skip, ushort ftime, ushort usetick);

/// <summary>Action table projection used by the actor and specialized monster actors.</summary>
public sealed class TMonsterActionFrame
{
    public TActionInfo ActStand { get; init; }
    public TActionInfo ActWalk { get; init; }
    public TActionInfo ActRun { get; init; }
    public TActionInfo ActAttack { get; init; }
    public TActionInfo ActCritical { get; init; }
    public TActionInfo ActStruck { get; init; }
    public TActionInfo ActDie { get; init; }
    public TActionInfo ActDeath { get; init; }
    public TActionInfo ActAttack2 { get; init; }
}

public class TTexture
{
    public TTexture(int width = 0, int height = 0, object? nativeHandle = null)
    { Width = width; Height = height; NativeHandle = nativeHandle; }
    public int Width { get; }
    public int Height { get; }
    public object? NativeHandle { get; }
    public (int X, int Y, int Width, int Height) ClientRect => (0, 0, Width, Height);
}

public class TGameImages
{
    private readonly IActorImageLibrary _library;
    public TGameImages(IActorImageLibrary library) => _library = library;
    public TTexture? GetCachedImage(int index, ref int x, ref int y) => _library.GetCachedImage(index, TColorEffect.ceNone, ref x, ref y);
    public TTexture? GetCachedGrayImage(int index, ref int x, ref int y) => _library.GetCachedImage(index, TColorEffect.ceGrayScale, ref x, ref y);
    public TTexture? GetCachedBrightImage(int index, ref int x, ref int y) => _library.GetCachedImage(index, TColorEffect.ceBright, ref x, ref y);
}

public sealed class TActorImageSet
{
    public TActorImageSet(IReadOnlyList<TGameImages?> images, IReadOnlyList<TGameImages?>? indexes = null)
    { Images = images; Indexs = indexes ?? images; }
    public IReadOnlyList<TGameImages?> Images { get; }
    public IReadOnlyList<TGameImages?> Indexs { get; }
}

public sealed class TActorImageList
{
    private readonly List<object?> _objects = new();
    public int Count => _objects.Count;
    public IList<object?> Objects => _objects;
    public object? this[int index] => _objects[index];
}

public interface IActorImageLibrary
{
    TTexture? GetCachedImage(int index, TColorEffect colorEffect, ref int offsetX, ref int offsetY);
}

public interface IActorCanvas
{
    bool Active { get; }
    bool Initialized { get; }
    void Draw(int x, int y, TTexture texture);
    void Draw(int x, int y, (int X, int Y, int Width, int Height) source, TTexture texture);
    void DrawBlend(int x, int y, TTexture texture);
}

public interface IActorMap
{
    int CurrentUnitX { get; }
    int CurrentUnitY { get; }
    int m_nCurUnitX { get; }
    int m_nCurUnitY { get; }
    void MarkCanWalk(int x, int y, bool canWalk);
}

public interface IActorScene
{
    /// <summary>Current effects, exposed for compatibility checks that de-duplicate actor effects.</summary>
    IReadOnlyList<object> EffectList { get; }
    void NewMagic(TActor owner, int magicType, int effectNumber, int sourceX, int sourceY,
        int targetX, int targetY, long targetRecog, TMagicType type, bool useDirection,
        int delay, ref bool flies);
    void AddActorEffect(object effect);
    void SetActorDrawLevel(TActor actor, int level);
    TActor? FindActor(long recogId);
    void ScreenXYFromMapXY(int x, int y, out int screenX, out int screenY);
}

public interface IActorAudio
{
    void PlaySound(int soundId);
    void PlaySound(string? configuredSound);
    void PlaySoundGlobal(int soundId);
}

public interface IActorImageGroups
{
    TActorImageSet MonsterImages { get; }
    TActorImageSet NpcImages { get; }
    TGameImages DragonImages { get; }
    TActorImageList EffectImages { get; }
}

/// <summary>Host bindings for native client systems; game logic never silently drops calls.</summary>
public interface IClientActorRuntime
{
    uint TickCount { get; }
    IActorCanvas Canvas { get; }
    IActorMap Map { get; }
    IActorScene Scene { get; }
    IActorAudio Audio { get; }
    IActorImageGroups ImageGroups { get; }
    TMonsterActionFrame ResolveMonsterActions(int race, int appearance);
    TMonsterActionFrame? ResolveNpcActions(int appearance);
    int GetMonsterImageOffset(int appearance);
    int GetNpcImageOffset(int appearance);
    TTexture? LoadActorBody(TActor actor, int frame, TColorEffect effect, out int offsetX, out int offsetY);
    void SetMagicSound(TActor actor, int magicId);
    void SetActorSound(TActor actor);
    bool ShouldHideGhost(TActor actor);
    void RunFrameAction(TActor actor, int frame);
    void ActionChanged(TActor actor);
    void ActionEnded(TActor actor);
}

public struct TCustomMagicStatusEffect
{
    public int m_nStruck;
}

public struct TUseMagicInfo
{
    public int EffectNumber;
    public int targx;
    public int targy;
    public int ServerMagicCode;
}

/// <summary>
/// Actor state and action timing common to the recovered client hierarchy. Coordinates
/// are map tiles; Shift preserves the original frame-fraction/even-pixel interpolation.
/// </summary>
public class TActor : IDisposable
{
    private int _disposeState;
    public static IClientActorRuntime? Runtime { get; set; }
    protected static IClientActorRuntime RequireRuntime() => Runtime ??
        throw new InvalidOperationException("Bind IClientActorRuntime before invoking client actor services.");
    public static IActorCanvas GameCanvas => RequireRuntime().Canvas;
    public static IActorMap Map => RequireRuntime().Map;
    public static IActorScene PlayScene => RequireRuntime().Scene;
    public static IActorAudio g_PlaySound => RequireRuntime().Audio;
    public static TActorImageSet g_WMonImages => RequireRuntime().ImageGroups.MonsterImages;
    public static TActorImageSet g_WNpcImgImages => RequireRuntime().ImageGroups.NpcImages;
    public static TGameImages g_WDragonImg => RequireRuntime().ImageGroups.DragonImages;
    public static TActorImageList EffectImageList => RequireRuntime().ImageGroups.EffectImages;
    public static uint MyGetTickCount => TimeGetTime;

    public const int DR_UP = 0, DR_UPRIGHT = 1, DR_RIGHT = 2, DR_DOWNRIGHT = 3;
    public const int DR_DOWN = 4, DR_DOWNLEFT = 5, DR_LEFT = 6, DR_UPLEFT = 7;
    public const int SM_TURN = ClientActorConstants.Turn, SM_WALK = ClientActorConstants.Walk;
    public const int SM_RUN = ClientActorConstants.Run, SM_HIT = ClientActorConstants.Hit;
    public const int SM_STRUCK = ClientActorConstants.Struck, SM_RUSH = ClientActorConstants.Rush;
    public const int SM_RUSHKUNG = ClientActorConstants.RushKung, SM_BACKSTEP = ClientActorConstants.Backstep;
    public const int SM_HORSERUN = ClientActorConstants.HorseRun, SM_DEATH = ClientActorConstants.Death;
    public const int SM_NOWDEATH = ClientActorConstants.NowDeath, SM_SKELETON = ClientActorConstants.Skeleton;
    public const int SM_DIGUP = ClientActorConstants.DigUp, SM_DIGDOWN = ClientActorConstants.DigDown;
    public const int SM_LIGHTINGEX = ClientActorConstants.LightingEx;
    public const int SM_ATTACK01 = ClientActorConstants.Attack01, SM_ATTACK02 = ClientActorConstants.Attack02;
    public const int SM_ATTACK03 = ClientActorConstants.Attack03, SM_ATTACK04 = ClientActorConstants.Attack04;
    public const int SM_ATTACK05 = ClientActorConstants.Attack05, SM_ATTACK06 = ClientActorConstants.Attack06;
    public const int STATE_STONE_MODE = ClientActorConstants.StateStoneMode;
    protected const TColorEffect ceGrayScale = TColorEffect.ceGrayScale;
    protected const TColorEffect ceBright = TColorEffect.ceBright;
    protected const TColorEffect ceGrayScale2 = TColorEffect.ceGrayScale2;

    private readonly int[] _coordinate = new int[8];
    private readonly object _healthNumberLock = new();

    public long m_nRecogId;
    public byte m_btDir;
    public int m_nOldDir;
    public byte m_btSex, m_btRace, m_btHair;
    public ushort m_wDress, m_wWeapon, m_wWeaponSound, m_btHorse, m_btDoubleHumHorse;
    public bool m_boShowHorseWingsEffect, m_boShowFashion, m_boMagicShield, m_boPlayMoster;
    public byte m_btHorseEffectType, m_btHorseHumExpand, m_btHorseHair, m_btOldHair, m_btJob;
    public ushort m_btHorseHum, m_wEffect, m_wEffect_30, m_wAppearance, m_wShield;
    public int m_btReLevel, m_nChangeAppr, m_btDeathState;
    public int m_nWeaponEffectIndex, m_nDressEffectIndex, m_nShieldEffectIndex, m_nMedalEffectIndex, m_nDressAddEffectIndex;
    public ushort m_wDBWeaponEffectOffSet, m_wWeaponEffectOffSet, m_wDressEffectOffSet, m_wShieldEffectOffSet;
    public ushort m_wMedalEffectOffSet, m_wDressAddEffectOffSet, m_wDressAddEffectCount, m_wDressAddEffectTime;
    public byte m_bDressAddEffectOrder, m_btCboDressUseDiyImage, m_btCboWeaponUseDiyImage;
    public bool m_boEffectNormalDraw, m_boEffect_30NormalDraw, m_boDressEffNoSex, m_boDressEff_30NoSex;
    public bool m_boDressEffectNoBlend, m_boDressEffectNoSex, m_boWeaponEffectNoBlend, m_boWeaponEffectNoSex;
    public bool m_boShieldEffectNoBlend, m_boShieldEffectNoSex, m_boMedalEffectNoBlend, m_boMedalEffectNoSex;
    public bool m_boDressEffectDrawNoBlend, m_boWeaponEffectDrawNoBlend, m_boShieldEffectDrawNoBlend, m_boMedalEffectDrawNoBlend;
    public int m_nDressEffectX, m_nDressEffectY, m_nWeaponEffectX, m_nWeaponEffectY;
    public int m_nShieldEffectX, m_nShieldEffectY, m_nDBWeaponEffectX, m_nDBWeaponEffectY;
    public int m_nDressAddEffectX, m_nDressAddEffectY, m_nDressAddEffectCurIndex;
    public uint m_nDressAddEffectLastTick;
    public int m_nState, m_nCurrentAction;
    public bool m_boGhost, m_boDeath, m_boSkeleton, m_boFreeActor = true, m_boDelActor, m_boDelActionAfterFinished;
    public string m_sDescUserName = string.Empty, m_sUserName = string.Empty;
    public int m_nNameColor, m_nGold, m_nGameGold, m_nGamePoint, m_nGloryPoint;
    public bool m_boVisible = true, m_boHoldPlace = true;
    public bool m_boRunSound;
    public bool m_boChangeEff, m_boUseMagic, m_boHitEffect, m_boUseEffect;
    public bool m_boHitEndEffect, m_boMagicEndEffect, m_boGrouped, m_boWarMode, m_boCustomMagicNoAction;
    public bool m_boOpenHealth, m_noInstanceOpenHealth, m_boStruckShowNumber, m_boShowBigHPProgress, m_boSendQueryBigHPProgress;
    public bool m_boCanMove, m_boLoadSurface, m_boCreateEffect, m_boCanDraw, m_boShowHealthNumber;
    public bool m_boShowPhantom, m_boShowHair, m_boShopStall, m_boIsExploreItem;
    public bool m_boCobweb, m_boDuanJin, m_boToxicSmoke, m_boForeverFrozen, m_boDingShen, m_boTanHuan, m_boThunderPalsy;
    public bool m_boReverseFrame, m_boLockEndFrame, m_boShowHorseWingsEffect2;
    public int m_nShiftX, m_nShiftY, m_nPx, m_nHpx, m_nWpx, m_nSpx, m_nSpx_30;
    public int m_nPy, m_nHpy, m_nWpy, m_nSpy, m_nSpy_30;
    public int m_nDownDrawLevel, m_nTargetX, m_nTargetY, m_nHiterCode, m_nMagicNum, m_nEffectNum;
    public long m_nTargetRecog, m_nWaitForRecogId;
    public TMagicType m_MagicType;
    public string m_Saying = string.Empty, m_sNameText = string.Empty, m_sCurNameText = string.Empty;
    public int m_nCurrentEvent, m_nBodyOffset, m_nHairOffset, m_nHumWinOffset, m_nHumWinOffset_30, m_nWeaponOffset;
    public int m_nHitEffectNumber_Old, m_nHitEffectNumber, m_nHitEffectLevel_Old, m_nHitEffectLevel, m_nHitEffectLevel2;
    public uint m_dwWaitMagicRequest, m_dwGenAnicountTime, m_dwGenNewHitAnicountTime, m_dwGenNewMagAnicountTime;
    public int m_nGenAniCount, m_nGenNewHitAniCount, m_nGenNewMagAniCount, m_nCurEffFrame, m_nSpellFrame, m_nSpellSkipFrame;
    public TUseMagicInfo m_CurMagic;
    public uint m_dwOpenHealthStart, m_dwOpenHealthTime, m_dwCurrentActionTick, m_dwWarModeTime;
    public uint m_dwDeathTick, m_dwLastStruckTime, m_dwSendQueryUserNameTime, m_dwDeleteTime;
    public uint m_dwMoveTime, m_dwLoadSurfaceTime, m_dwLoadFengHaoSurfaceTime, m_dwStartTime, m_dwActionEndTime;
    public int m_dwFrameTime, m_dwEffectFrameTime, m_dwStruckFrameTime;
    public uint m_dwEffectStartTime, m_dwSmoothMoveTime;
    public int m_nEffectPx, m_nEffectPy, m_nEffect2Px, m_nEffect2Py;
    public uint m_dwDefFrameTime, m_dwStartHitTime, m_dwStartMagicTime;
    public int m_nMoveStepCount, m_nMoveSpeed, m_nAttackSpeed, m_nSpellSpeed, m_nChrLight, m_nMagLight, m_nRushDir;
    public int m_nXxI, m_nStartFrame, m_nEndFrame, m_nCurrentFrame, m_nEffectStart, m_nEffectFrame, m_nEffectEnd;
    public int m_nDefFrameCount, m_nMaxTick, m_nCurTick, m_nMoveStep, m_btStep = 1;
    public int m_nSkipTick, m_nWpord, m_nStartPosHitFrame, m_nStartHitFrame, m_nEndHitFrame, m_nCurrentHitFrame;
    public int m_nStartPosMagicFrame, m_nStartMagicFrame, m_nEndMagicFrame, m_nCurrentMagicFrame;
    public byte m_btHitDir, m_btMagicDir, m_btPhantomAlpha = 120;
    public int m_nHitEndX, m_nHitEndY, m_nMagicEndX, m_nMagicEndY, m_nStruckSound, m_nStruckWeaponSound;
    public int m_nMagicStruckSound, m_nRunSound, m_nFootStepSound, m_nAppearSound, m_nNormalSound;
    public int m_nAttackSound, m_nWeaponSound, m_nScreamSound, m_nDieSound, m_nDie2Sound;
    public int m_nMagicStartSound, m_nMagicFireSound, m_nMagicExplosionSound;
    public int m_nActiveFengHaoID, m_nActiveFengHaoColor, m_nShowNumberLableTimeTick, m_nCurUnitX, m_nCurUnitY;
    public int m_nOldEffigyOffset, m_nEffigyOffset;
    public int m_nCurrentDefFrame;
    public string m_sActiveFengHaoName = string.Empty, m_sNumberLableText = string.Empty, m_sCurNumberLableText = string.Empty;
    public string m_sCurShopNameText = string.Empty, m_sShopNameText = string.Empty, m_sSaying = string.Empty;
    public ushort m_dwActiveFengHaoLooks;
    public byte m_btActiveFengHaoReserved, m_btBodyColor, m_btPhantomAlpha2 = 120;
    public TColorEffect m_ColorEffect, m_OldColorEffect;
    public TCustomMagicStatusEffect m_CustomMagicStatusEffect;
    public TTexture? m_BodySurface, m_HorseSurface;
    public TTexture? m_WeaponEffectSurface, m_DBWeaponEffectSurface, m_DressEffectSurface;
    public TTexture? m_ShieldEffectSurface, m_MedalEffectSurface, m_DressAddEffectSurface, m_FengHaoEffectSurface;
    public TMonsterActionFrame? m_Action;
    public bool m_boSelfEffectRunning, m_boSelfEffectBlendDraw = true;
    public int m_nSelfEffectCurrentFrame, m_nSelfEffectEndFrame, m_nSelfEffectFrameTime;
    public uint m_dwSelfEffectLastTick;
    public readonly List<object> m_MsgList = new();
    public ActorMessage RealActionMsg = new(0, 0, 0, 0, 0, string.Empty, 0);
    public readonly List<HealthNumber> HealthNumbers = new();

    public TActor()
    {
        m_nCurrentAction = 0;
        m_nCurrentFrame = -1;
        m_nEffectFrame = -1;
        m_nChangeAppr = -1;
        m_nChrLight = 0;
        m_dwCurrentActionTick = TimeGetTime;
        m_dwDeathTick = TimeGetTime;
        m_dwMoveTime = TimeGetTime;
        m_dwSelfEffectLastTick = TimeGetTime;
        m_nMoveSpeed = m_nAttackSpeed = m_nSpellSpeed = 0;
        m_nStruckSound = -1;
    }

    public static uint TimeGetTime => Runtime?.TickCount ?? unchecked((uint)Environment.TickCount64);
    public static TMonsterActionFrame? GetRaceByPM(int race, ushort appearance) => Runtime?.ResolveMonsterActions(race, appearance);
    public static TMonsterActionFrame? GetRaceByPM(int race, int appearance) => GetRaceByPM(race, unchecked((ushort)appearance));
    public static int GetOffset(int appearance) => ClientSpriteOffsets.GetMonsterOffset(appearance);
    public static int GetNpcOffset(int appearance) => ClientSpriteOffsets.GetNpcOffset(appearance);

    public int m_nCurrX { get => _coordinate[0]; set => _coordinate[0] = value; }
    public int m_nCurrY { get => _coordinate[1]; set => _coordinate[1] = value; }
    public int m_nOldx { get => _coordinate[2]; set => _coordinate[2] = value; }
    public int m_nOldy { get => _coordinate[3]; set => _coordinate[3] = value; }
    public int m_nRx { get => _coordinate[4]; set => _coordinate[4] = value; }
    public int m_nRy { get => _coordinate[5]; set => _coordinate[5] = value; }
    public int m_nActBeforeX { get => _coordinate[6]; set => _coordinate[6] = value; }
    public int m_nActBeforeY { get => _coordinate[7]; set => _coordinate[7] = value; }

    public virtual void Initialize() { }

    /// <summary>
    /// Releases reusable actor presentation caches, matching Delphi TActor.Finalize.
    /// The renderer owns the texture objects themselves; this only drops actor references.
    /// It does not dispose the actor, so rendering may populate these caches again.
    /// </summary>
    protected virtual void FinalizeActorResources()
    {
        m_BodySurface = m_HorseSurface = null;
        m_WeaponEffectSurface = m_DBWeaponEffectSurface = m_DressEffectSurface = null;
        m_ShieldEffectSurface = m_MedalEffectSurface = m_DressAddEffectSurface = null;
        m_FengHaoEffectSurface = null;
        m_sNameText = m_sCurNameText = m_sNumberLableText = m_sCurNumberLableText = string.Empty;
        m_sCurShopNameText = string.Empty;
        foreach (var number in HealthNumbers) number.ClearSurfaces();
    }

    /// <summary>Reusable equivalent of the Delphi Finalize cache reset.</summary>
    public void FinalizeActor() => FinalizeActorResources();

    /// <summary>
    /// Deterministic object teardown. Managed message records and renderer-owned
    /// textures are released by dropping their references; no finalizer is needed.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (Interlocked.Exchange(ref _disposeState, 1) != 0 || !disposing) return;

        // Preserve the Delphi cache cleanup on object teardown, then release the
        // collections that correspond to TActor.Destroy's owned lists.
        FinalizeActorResources();
        m_MsgList.Clear();
        HealthNumbers.Clear();
    }

    /// <summary>Frame selection for ordinary race actors. Special rendering/actions stay in derived classes.</summary>
    public virtual void CalcActorFrame()
    {
        m_boUseMagic = false;
        m_nCurrentFrame = -1;
        m_nBodyOffset = GetOffset(m_wAppearance);
        var action = GetRaceByPM(m_btRace, m_wAppearance);
        if (action is null) return;
        TActionInfo selected = m_nCurrentAction switch
        {
            0 or SM_TURN => action.ActStand,
            SM_WALK or SM_RUSH or SM_RUSHKUNG or SM_BACKSTEP => action.ActWalk,
            SM_HIT or SM_LIGHTINGEX => action.ActAttack,
            SM_STRUCK => action.ActStruck,
            SM_DEATH or SM_NOWDEATH => action.ActDie,
            SM_SKELETON => action.ActDeath,
            _ => default
        };
        m_Action = action;
        if (selected.frame == 0) return;
        bool directional = m_nCurrentAction is not SM_SKELETON;
        int direction = directional ? m_btDir : 0;
        m_nStartFrame = selected.start + direction * (selected.frame + selected.skip);
        m_nEndFrame = m_nStartFrame + selected.frame - 1;
        m_dwFrameTime = selected.ftime;
        m_dwStartTime = TimeGetTime;
        m_dwCurrentActionTick = m_dwStartTime;
        if (m_nCurrentAction is SM_TURN or SM_WALK or SM_RUSH or SM_RUSHKUNG or SM_BACKSTEP or SM_HIT or SM_LIGHTINGEX or SM_STRUCK)
            Shift(m_btDir, 0, 0, 1);
        if (m_nCurrentAction is SM_WALK or SM_RUSH or SM_RUSHKUNG or SM_BACKSTEP)
        {
            m_nMaxTick = selected.usetick;
            m_nCurTick = 0;
            m_nMoveStep = m_nCurrentAction == SM_BACKSTEP ? Math.Max(m_btStep, 1) : 1;
            Shift(m_nCurrentAction == SM_BACKSTEP ? GetBack(m_btDir) : m_btDir,
                m_nMoveStep, 0, Math.Max(m_nEndFrame - m_nStartFrame + 1, 1));
        }
        if (m_nCurrentAction is SM_DEATH or SM_NOWDEATH) m_boDeath = true;
    }

    public virtual int GetDefaultFrame(bool weaponMode)
    {
        if (m_boDeath)
        {
            var actions = GetRaceByPM(m_btRace, m_wAppearance);
            if (actions is null) return 0;
            var death = actions.ActDie;
            return death.start + m_btDir * (death.frame + death.skip) + Math.Max(death.frame - 1, 0);
        }
        var actorActions = GetRaceByPM(m_btRace, m_wAppearance);
        if (actorActions is null) return 0;
        var aStand = actorActions.ActStand;
        m_nDefFrameCount = aStand.frame;
        int frame = m_nCurrentDefFrame < 0 || m_nCurrentDefFrame >= aStand.frame ? 0 : m_nCurrentDefFrame;
        return aStand.start + frame;
    }

    /// <summary>Interpolates tile movement exactly using the frame fraction and even-pixel correction.</summary>
    public void Shift(int dir, int step, int cur, int max)
    {
        if (max <= 0) { m_nShiftX = m_nShiftY = 0; m_nRx = m_nCurrX; m_nRy = m_nCurrY; return; }
        int unx = ClientActorConstants.UnitX * step, uny = ClientActorConstants.UnitY * step;
        cur = Math.Min(cur, max);
        m_nRx = m_nCurrX; m_nRy = m_nCurrY;
        static int Round(double v) => checked((int)Math.Round(v, MidpointRounding.ToEven));
        static int Even(int v) => v % 2 != 0 ? v + 1 : v;
        int bias = max >= 6 ? 2 : 0;
        int ss;
        switch (dir)
        {
            case DR_UP:
                ss = Round((double)(max - cur) / max) * step; m_nShiftX = 0; m_nRy = m_nCurrY + ss;
                m_nShiftY = Even(ss == step ? -Round((double)uny / max * cur) : Round((double)uny / max * (max - cur)));
                break;
            case DR_UPRIGHT:
                ss = Round((double)(max - cur + bias) / max) * step; m_nRx = m_nCurrX - ss; m_nRy = m_nCurrY + ss;
                m_nShiftX = Even(ss == step ? Round((double)unx / max * cur) : -Round((double)unx / max * (max - cur)));
                m_nShiftY = Even(ss == step ? -Round((double)uny / max * cur) : Round((double)uny / max * (max - cur)));
                break;
            case DR_RIGHT:
                ss = Round((double)(max - cur) / max) * step; m_nRx = m_nCurrX - ss;
                m_nShiftX = Even(ss == step ? Round((double)unx / max * cur) : -Round((double)unx / max * (max - cur))); m_nShiftY = 0;
                break;
            case DR_DOWNRIGHT:
                bias = step switch { 3 => 1, 4 => cur == 3 ? 0 : 1, 5 => cur == 4 ? 1 : 0, _ => bias };
                ss = Round((double)(max - cur - bias) / max) * step; m_nRx = m_nCurrX - ss; m_nRy = m_nCurrY - ss;
                m_nShiftX = Even(ss == step ? Round((double)unx / max * cur) : -Round((double)unx / max * (max - cur)));
                m_nShiftY = Even(ss == step ? Round((double)uny / max * cur) : -Round((double)uny / max * (max - cur)));
                break;
            case DR_DOWN:
                bias = max >= 6 ? 1 : 0; ss = Round((double)(max - cur - bias) / max) * step; m_nShiftX = 0; m_nRy = m_nCurrY - ss;
                m_nShiftY = Even(ss == step ? Round((double)uny / max * cur) : -Round((double)uny / max * (max - cur)));
                break;
            case DR_DOWNLEFT:
                ss = Round((double)(max - cur - bias) / max) * step; m_nRx = m_nCurrX + ss; m_nRy = m_nCurrY - ss;
                m_nShiftX = Even(ss == step ? -Round((double)unx / max * cur) : Round((double)unx / max * (max - cur)));
                m_nShiftY = Even(ss == step ? Round((double)uny / max * cur) : -Round((double)uny / max * (max - cur)));
                break;
            case DR_LEFT:
                ss = Round((double)(max - cur) / max) * step; m_nRx = m_nCurrX + ss;
                m_nShiftX = Even(ss == step ? -Round((double)unx / max * cur) : Round((double)unx / max * (max - cur))); m_nShiftY = 0;
                break;
            case DR_UPLEFT:
                bias = max >= 6 ? 2 : 0;
                if (step == 4) bias = cur == 3 ? 0 : 1; else if (step == 5) bias = cur == 4 ? 0 : 1;
                ss = Round((double)(max - cur + bias) / max) * step; m_nRx = m_nCurrX + ss; m_nRy = m_nCurrY + ss;
                m_nShiftX = Even(ss == step ? -Round((double)unx / max * cur) : Round((double)unx / max * (max - cur)));
                m_nShiftY = Even(ss == step ? -Round((double)uny / max * cur) : Round((double)uny / max * (max - cur)));
                break;
            default: throw new ArgumentOutOfRangeException(nameof(dir));
        }
    }

    public static int GetBack(int direction) => (direction + 4) & 7;

    public virtual void ActionEnded() => RequireRuntime().ActionEnded(this);
    public virtual void ActionChanged() => RequireRuntime().ActionChanged(this);

    public virtual void Run()
    {
        uint now = TimeGetTime;
        if (m_nCurrentAction != 0 && m_dwFrameTime > 0 && unchecked(now - m_dwStartTime) >= m_dwFrameTime)
        {
            m_dwStartTime = now;
            if (m_nCurrentFrame < m_nEndFrame) ++m_nCurrentFrame;
            else
            {
                RunFrameAction(m_nCurrentFrame);
                ActionEnded();
                if (!m_boDeath) m_nCurrentAction = 0;
            }
            if (m_nCurrentFrame >= 0) RunFrameAction(m_nCurrentFrame);
        }
    }

    public virtual void RunFrameAction(int frame) => RequireRuntime().RunFrameAction(this, frame);
    public virtual void RunSound() { }
    public virtual void RunActSound(int frame) { }
    public void SetSound() => RequireRuntime().SetActorSound(this);
    public void PlaySound(string? soundName) => RequireRuntime().Audio.PlaySound(soundName);
    public void PlaySoundGlobal(int soundId) => RequireRuntime().Audio.PlaySoundGlobal(soundId);
    public virtual int GetNextHitTime() => Math.Max(100, 100 - m_nAttackSpeed * 10);
    public virtual int CanWalk() => (m_nState & 0x10000) != 0 ? -1 : 1;
    public virtual int CanRun() => (m_nState & 0x10000) != 0 ? -1 : 1;
    public virtual bool IsIdle() => m_nCurrentAction == 0 && m_MsgList.Count == 0;
    public virtual bool ActionFinished() => m_nCurrentAction == 0 || m_nCurrentFrame >= m_nEndFrame - 1;
    public virtual bool Strucked() => m_MsgList.Exists(x => x is ActorMessage m && m.Ident == SM_STRUCK);
    public virtual bool CanCancelAction() => !m_boDeath && !m_boLockEndFrame;
    public virtual void CancelAction() { if (CanCancelAction()) m_nCurrentAction = 0; }
    public virtual bool DefaultMotion() => m_nCurrentAction == 0;
    public virtual int light() => m_nChrLight;
    public virtual int CharWidth() => Runtime?.ResolveMonsterActions(m_btRace, m_wAppearance)?.ActStand.frame ?? 0;
    public virtual int CharHeight() => 0;
    public virtual bool CheckSelect(int dx, int dy) => m_boVisible && !m_boGhost && Math.Abs(dx) <= ClientActorConstants.UnitX / 2 && Math.Abs(dy) <= ClientActorConstants.UnitY;
    public virtual void LoadSurface(object? sender) => m_BodySurface = RequireRuntime().LoadActorBody(this, GetDefaultFrame(false), m_ColorEffect, out m_nPx, out m_nPy);
    public virtual bool CheckLoadSurface() => m_boVisible && (m_BodySurface is null || m_dwLoadSurfaceTime == 0);
    public virtual bool CheckLoadUserName() => false;
    public virtual bool CheckLoadFengHaoSurface() => false;
    public virtual bool CheckLoadPlayEffect() => false;
    public virtual bool CheckLoadActorIcon() => false;
    public virtual bool CheckLoadHealthNumber() => false;
    public virtual bool CheckLoadNumberLable() => false;
    public virtual bool CheckLoadSay() => false;
    public virtual void DrawChr(int dx, int dy, bool blend, bool boFlag)
    { if (m_BodySurface is not null) RequireRuntime().Canvas.Draw(dx + m_nPx + m_nShiftX, dy + m_nPy + m_nShiftY, m_BodySurface); }
    public virtual void DrawEff(int dx, int dy) { }
    public virtual void FeatureChanged() => m_nBodyOffset = GetOffset(m_wAppearance);
    public virtual void SetMagicSound(int magicId) => RequireRuntime().SetMagicSound(this, magicId);
    public virtual void PlaySelfEffect(int messageIdent, int type) => throw new NotSupportedException("Self-effect decoding is not in the shared actor slice; bind the client effect pipeline.");
    public virtual void PlaySelfEffectCustom(int imageFileIndex, int imageIndex, int imageCount, int frameTime) => throw new NotSupportedException("Self-effect creation is not in the shared actor slice; bind the client effect pipeline.");
    public virtual void ShowName() { }
    public virtual void ShowShopName() { }
    public virtual void ShowNumberLable() { }
    public virtual void ShowIcons(bool isBackActor) { }
    public virtual void DrawPlayEffect(int x, int y, bool isBackActor) { }
    public virtual void DrawSelfEffect(int x, int y, bool isBackActor) { }
    public virtual void DrawLockTargetEffect(int frame, int x, int y) { }
    public virtual void DrawExploreItemEffect(int x, int y) { }
    public virtual void ShowHealthNumber() { }
    public virtual void ShowSay() { }
    public virtual void Say(string text) => m_sUserName = text;
    public virtual void LoadNameSurface() => throw new NotSupportedException("VCL text surface creation requires the host renderer.");
    public virtual void LoadActorIcons() => throw new NotSupportedException("Actor icon image tables require the host renderer.");
    public virtual void LoadHealthNumber() => throw new NotSupportedException("Health-number glyph resources require the host renderer.");
    public virtual void LoadPlayEffectSurface() => throw new NotSupportedException("Actor effect surfaces require the host renderer.");
    public virtual void LoadNumberLableSurface() => throw new NotSupportedException("Number-label surfaces require the host renderer.");
    public virtual void LoadSaySurface() => throw new NotSupportedException("Speech surfaces require the host renderer.");
    public virtual void LoadFengHaoSurface() => throw new NotSupportedException("Fenghao surfaces require the host renderer.");
    public virtual void CleanCharMapSetting(int x, int y) { }
    public virtual bool GetNearObjectHintInfo(ref int x, ref int y, out int friendFlag) { friendFlag = 0; return false; }

    // Pascal-spelling compatibility aliases used by specialized actor ports. Each alias
    // maps to a field declared in Actor.pas; it carries no separate state.
    public int ChangeAppr { get => m_nChangeAppr; set => m_nChangeAppr = value; }
    public int Race { get => m_btRace; set => m_btRace = unchecked((byte)value); }
    public int Appearance { get => m_wAppearance; set => m_wAppearance = unchecked((ushort)value); }
    public int State { get => m_nState; set => m_nState = value; }
    public int CurrentAction { get => m_nCurrentAction; set => m_nCurrentAction = value; }
    public int CurrentFrame { get => m_nCurrentFrame; set => m_nCurrentFrame = value; }
    public int CurrentDefFrame { get => m_nCurrentDefFrame; set => m_nCurrentDefFrame = value; }
    public int StartFrame { get => m_nStartFrame; set => m_nStartFrame = value; }
    public int EndFrame { get => m_nEndFrame; set => m_nEndFrame = value; }
    public int FrameTime { get => m_dwFrameTime; set => m_dwFrameTime = value; }
    public uint StartTime { get => m_dwStartTime; set => m_dwStartTime = value; }
    public int DefaultFrameCount { get => m_nDefFrameCount; set => m_nDefFrameCount = value; }
    public int MaxTick { get => m_nMaxTick; set => m_nMaxTick = value; }
    public int CurTick { get => m_nCurTick; set => m_nCurTick = value; }
    public int MoveStep { get => m_nMoveStep; set => m_nMoveStep = value; }
    public int Step { get => m_btStep; set => m_btStep = value; }
    public int Dir { get => m_btDir; set => m_btDir = unchecked((byte)value); }
    public int ChrLight { get => m_nChrLight; set => m_nChrLight = value; }
    public uint WarModeTime { get => m_dwWarModeTime; set => m_dwWarModeTime = value; }
    public int StruckFrameTime { get => m_dwStruckFrameTime; set => m_dwStruckFrameTime = value; }
    public int BodyOffset { get => m_nBodyOffset; set => m_nBodyOffset = value; }
    public TTexture? BodySurface { get => m_BodySurface; set => m_BodySurface = value; }
    public TColorEffect ColorEffect { get => m_ColorEffect; set => m_ColorEffect = value; }
    public int Px { get => m_nPx; set => m_nPx = value; }
    public int Py { get => m_nPy; set => m_nPy = value; }
    public int ShiftX { get => m_nShiftX; set => m_nShiftX = value; }
    public int ShiftY { get => m_nShiftY; set => m_nShiftY = value; }
    public bool ReverseFrame { get => m_boReverseFrame; set => m_boReverseFrame = value; }
    public bool Death { get => m_boDeath; set => m_boDeath = value; }
    public bool Skeleton { get => m_boSkeleton; set => m_boSkeleton = value; }
    public bool UseMagic { get => m_boUseMagic; set => m_boUseMagic = value; }
    public bool UseEffect { get => m_boUseEffect; set => m_boUseEffect = value; }
    public bool CreateEffect { get => m_boCreateEffect; set => m_boCreateEffect = value; }
    public int CurEffectFrame { get => m_nCurEffFrame; set => m_nCurEffFrame = value; }
    public int SpellFrame { get => m_nSpellFrame; set => m_nSpellFrame = value; }
    public int EffectStart { get => m_nEffectStart; set => m_nEffectStart = value; }
    public int EffectFrame { get => m_nEffectFrame; set => m_nEffectFrame = value; }
    public int EffectEnd { get => m_nEffectEnd; set => m_nEffectEnd = value; }
    public int EffectFrameTime { get => m_dwEffectFrameTime; set => m_dwEffectFrameTime = value; }
    public uint EffectStartTime { get => m_dwEffectStartTime; set => m_dwEffectStartTime = value; }
    public uint LoadSurfaceTime { get => m_dwLoadSurfaceTime; set => m_dwLoadSurfaceTime = value; }
    public bool LoadSurfacePending { get => m_boLoadSurface; set => m_boLoadSurface = value; }
    public int StruckWeaponSound { get => m_nStruckWeaponSound; set => m_nStruckWeaponSound = value; }
    public long TargetRecog { get => m_nTargetRecog; set => m_nTargetRecog = value; }
    public TUseMagicInfo CurMagic { get => m_CurMagic; set => m_CurMagic = value; }
    public TCustomMagicStatusEffect CustomMagicStatusEffect { get => m_CustomMagicStatusEffect; set => m_CustomMagicStatusEffect = value; }
    public string Saying { get => m_Saying; set => m_Saying = value; }
    public bool RunSoundEnabled { get => m_boRunSound; set => m_boRunSound = value; }
    public int CurrX { get => m_nCurrX; set => m_nCurrX = value; }
    public int CurrY { get => m_nCurrY; set => m_nCurrY = value; }
    public static TActorImageSet WMonImages => g_WMonImages;
    public static TActorImageList EffectImages => EffectImageList;
    public const int matStand = (int)TMonsterClientActionType.matStand, matWalk = (int)TMonsterClientActionType.matWalk;
    public const int matDefAttack = (int)TMonsterClientActionType.matDefAttack, matStruck = (int)TMonsterClientActionType.matStruck;
    public const int matDie = (int)TMonsterClientActionType.matDie, matStoneRevive = (int)TMonsterClientActionType.matStoneRevive;
    public const int matAttack1 = (int)TMonsterClientActionType.matAttack1, matAttack2 = (int)TMonsterClientActionType.matAttack2;
    public const int matAttack3 = (int)TMonsterClientActionType.matAttack3, matAttack4 = (int)TMonsterClientActionType.matAttack4;
    public const int matAttack5 = (int)TMonsterClientActionType.matAttack5, matAttack6 = (int)TMonsterClientActionType.matAttack6;
    public const int mstNormal = (int)TMonsterSoundType.mstNormal, mstDigUP = (int)TMonsterSoundType.mstDigUP;
    public const int mstAttack = (int)TMonsterSoundType.mstAttack, mstStruck = (int)TMonsterSoundType.mstStruck, mstDie = (int)TMonsterSoundType.mstDie;
    public const int mstAttack1 = (int)TMonsterSoundType.mstAttack1, mstAttack2 = (int)TMonsterSoundType.mstAttack2;
    public const int mstAttack3 = (int)TMonsterSoundType.mstAttack3, mstAttack4 = (int)TMonsterSoundType.mstAttack4;
    public const int mstAttack5 = (int)TMonsterSoundType.mstAttack5, mstAttack6 = (int)TMonsterSoundType.mstAttack6;
    public const TCustomDirCount mdcDir8 = TCustomDirCount.mdcDir8, mdcDir16 = TCustomDirCount.mdcDir16;
    public const TCustomDirCalcType mdctNone = TCustomDirCalcType.mdctNone, mdctNormal = TCustomDirCalcType.mdctNormal, mdctCenter = TCustomDirCalcType.mdctCenter;
    public const TCustomDrawOrder mdoPriorSelf = TCustomDrawOrder.mdoPriorSelf, mdoPriorMagic = TCustomDrawOrder.mdoPriorMagic;
    public const TMonsterDrawOrder2 mdoSelf_Eff1_Eff2 = TMonsterDrawOrder2.mdoSelf_Eff1_Eff2;
    public const TMonsterDrawOrder2 mdoEff1_Self_Eff2 = TMonsterDrawOrder2.mdoEff1_Self_Eff2;
    public const TMonsterDrawOrder2 mdoEff1_Eff2_Self = TMonsterDrawOrder2.mdoEff1_Eff2_Self;
    public const TCustomDrawMode mdmBlend = TCustomDrawMode.mdmBlend, mdmNormal = TCustomDrawMode.mdmNormal;
    public const TMagicType mtExplosion = TMagicType.mtExplosion;
}

public sealed record ActorMessage(int Ident, int X, int Y, int Direction, int State, string Text, int Sound);

/// <summary>Exactly mapped fixed legacy tile sprite offsets for common legacy file groups.</summary>
public static class ClientSpriteOffsets
{
    public static int GetNpcOffset(int appearance)
    {
        if (appearance >= 2000) appearance -= 2000;
        return appearance switch
        {
            >= 0 and <= 22 => appearance * 60,
            23 => 1380,
            24 or 25 => (appearance - 24) * 60 + 1470,
            27 or 32 => (appearance - 26) * 60 + 1590,
            >= 26 and <= 41 => (appearance - 26) * 60 + 1620,
            42 or 43 => 2580,
            >= 44 and <= 47 => 2640,
            _ => Math.Max(appearance, 0) * 60
        };
    }

    public static int GetMonsterOffset(int appearance)
    {
        if (appearance >= 1000) return (appearance % 10) * 360;
        int race = Math.DivRem(appearance, 10, out int position);
        int[]? table = race switch
        {
            0 => new[] { 0, 280 }, 1 => new[] { 0, 230 }, 2 or 3 or 7 or 8 or 9 or 10 or 11 or 12 or 14 or 15 or 16 => null,
            4 => position == 1 ? new[] { 600 } : null,
            5 => new[] { 0, 430 }, 6 => new[] { 0, 440 },
            13 => new[] { 0, 360, 440, 550 },
            17 => position == 2 ? new[] { 920 } : position == 3 ? new[] { 1280 } : new[] { 0, 350 },
            18 => new[] { 0, 520, 950, 1574, 1934, 2294, 2654, 3014 },
            19 => new[] { 0, 370, 810, 1250, 1630, 2010, 2390 },
            20 => new[] { 0, 360, 720, 1080, 1440, 1800, 2350, 3060 },
            21 => new[] { 0, 460, 820, 1180, 1540, 1900, 2440, 2570, 2700 },
            22 => new[] { 0, 430, 1290, 1810 },
            23 => new[] { 0, 340, 680, 1180, 1770, 2610, 2950, 3290, 3750, 4460 },
            24 => new[] { 0, 510, 1090 },
            25 => new[] { 0, 510, 1020, 1370, 1720, 2070, 2740, 3780, 3820, 4170 },
            26 => new[] { 0, 340, 680, 1190, 2100, 2440, 2540, 3570 },
            27 => new[] { 0, 350, 780, 1130, 1560, 1910 },
            28 => new[] { 0, 600 },
            29 => new[] { 0, 360, 720, 1070 },
            32 => new[] { 0, 440, 820, 1360, 2650, 2680, 2790, 2900, 3500, 3930 },
            33 => new[] { 20, 720, 1160, 1840, 2540, 2900, 3250, 3310 },
            34 => new[] { 0, 680, 1030 },
            36 => new[] { 0, 400, 960, 1360, 1440, 1840, 2240, 2840, 3320 },
            40 => new[] { 0, 352, 480 },
            49 or 50 or 51 or 52 or 53 => null,
            80 => new[] { 0, 80, 300, 301, 302, 320, 321, 322, 321 },
            90 => new[] { 80, 168, 184, 200, 1770, 1780, 1790 },
            95 => position == 3 ? new[] { 3008 } : null,
            _ => null
        };
        if (table is not null) return (uint)position < (uint)table.Length ? table[position] : 0;
        return race is 49 or 50 or 51 or 52 or 53 ? position * 360 : position * 360;
    }
}
}

namespace GameOfGeeM2.CSharp.ClientHge
{
    using GameOfGeeM2.CSharp.ClientHge.Engine;

    /// <summary>Shared managed name for the ordinary client TActor base.</summary>
    public class Actor : TActor { }
}

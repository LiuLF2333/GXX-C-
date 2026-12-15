using GameOfGeeM2.CSharp.ClientHge.Engine;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Custom monster flight effect behavior used by CustomActor. Rendering, map conversion,
/// audio, time and image loading are provided by the existing IMagicEffectRuntime adapter.
/// </summary>
public sealed class TCustomMonFlyEffect : TMagicEff
{
    private sealed record FireNode(int X, int Y, int FireNumber);

    private readonly TGameImages? _explosionImageLibrary;
    private readonly bool _fireGunMode;
    private readonly List<FireNode> _fireNodes;
    private bool _playedExplosionSound;
    private bool _notifiedExplosion;
    private bool _notifiedFinished;
    private bool _outOfOil;
    private uint _fireTick;

    public int MagExplosionBase2;
    public bool MagicBlend = true;
    public bool MagicBlend2 = true;
    public TGameImages? FlyEffImgLib;
    public int FlyEffStartIndex = -1;
    public TCustomDrawMode FlyDrawMode = TCustomDrawMode.mdmBlend;
    public TCustomDrawMode FlyEffDrawMode = TCustomDrawMode.mdmBlend;
    public int NextExplosionFrameTime;
    public bool ExplosionLockTarget;
    public byte FlyLightRange;
    public byte ExplosionLightRange;
    public long LockTarget;
    public int LockTargetX, LockTargetY;
    public Action<TCustomMonFlyEffect>? OnExplosion;
    public Action<TCustomMonFlyEffect>? OnFinished;

    public TCustomMonFlyEffect(int effectBase, int sourceX, int sourceY, int targetX, int targetY,
        TActor? target, int flyFrameCount, TGameImages? explosionImageLibrary,
        bool explosionLockTarget, bool isFireGunMode)
        : base(111, effectBase, sourceX, sourceY, targetX, targetY,
            TMagicEffectType.mtExploBujauk, recusion: true, anitime: 0)
    {
        frame = flyFrameCount;
        TargetActor = target;
        NextFrameTime = 50;
        MagicBlend = true;
        _explosionImageLibrary = explosionImageLibrary;
        ExplosionLockTarget = explosionLockTarget;

        FlyEffImgLib = null;
        FlyEffStartIndex = -1;
        FlyDrawMode = TCustomDrawMode.mdmBlend;
        FlyEffDrawMode = TCustomDrawMode.mdmBlend;
        FlyLightRange = ExplosionLightRange = 0;
        LockTarget = 0;
        LockTargetX = LockTargetY = 0;
        _fireGunMode = flyFrameCount > 2 && isFireGunMode;
        _fireNodes = _fireGunMode ? new List<FireNode>(new FireNode[flyFrameCount]) : new List<FireNode>();
        _fireTick = MagicEffectRuntime.Require().TickCount;
        _outOfOil = false;
        _playedExplosionSound = false;
        _notifiedExplosion = false;
        _notifiedFinished = false;
        if (_fireGunMode) TargetActor = null;
    }

    public override bool Shift() => base.Shift();

    public override bool Run()
    {
        if (_fireGunMode) return RunFireGunMode();

        bool result = base.Run();
        if (FixedEffect && !_playedExplosionSound)
        {
            _playedExplosionSound = true;
            if (MagOwner is TActor owner)
                MagicEffectRuntime.Require().PlaySound(owner.m_nMagicExplosionSound);
            else if (MagOwner is not null)
                throw new InvalidCastException("TCustomMonFlyEffect.MagOwner must be a client TActor.");
        }
        return result;
    }

    public override void DrawEff()
    {
        if (_fireGunMode)
        {
            DrawFireGunMode();
            return;
        }

        if (!m_boActive || (Math.Abs(FlyX - fireX) <= 1 && Math.Abs(FlyY - fireY) <= 1 && !FixedEffect)) return;
        IMagicEffectRuntime runtime = MagicEffectRuntime.Require();
        TActor? self = runtime.Self;
        int scrollX = self is null ? 0 : self.m_nRx * ClientActorConstants.UnitX + self.m_nShiftX - FireMyselfX;
        int scrollY = self is null ? 0 : self.m_nRy * ClientActorConstants.UnitY + self.m_nShiftY - FireMyselfY;

        if (!FixedEffect)
        {
            DrawFlightImages(runtime, scrollX, scrollY);
            return;
        }

        if (NextFrameTime != NextExplosionFrameTime) NextFrameTime = NextExplosionFrameTime;
        if (!_notifiedExplosion)
        {
            OnExplosion?.Invoke(this);
            _notifiedExplosion = true;
        }
        if ((_explosionImageLibrary is null || ExplosionFrame == 0 || curframe >= ExplosionFrame - 2) && !_notifiedFinished)
        {
            OnFinished?.Invoke(this);
            _notifiedFinished = true;
        }

        if (_explosionImageLibrary is null) return;
        if (MagExplosionBase >= 0)
        {
            TTexture? texture = GetImage(_explosionImageLibrary, MagExplosionBase + curframe, self, out int x, out int y);
            if (texture is not null)
            {
                Light = ExplosionLightRange;
                if (!ExplosionLockTarget) TargetActor = null;
                DrawAt(runtime.Canvas, FlyX + x - ClientActorConstants.UnitX / 2,
                    FlyY + y - ClientActorConstants.UnitY / 2, texture, MagicBlend);
            }
        }
        if (MagExplosionBase2 >= 0)
        {
            TTexture? texture = GetImage(_explosionImageLibrary, MagExplosionBase2 + curframe, self, out int x, out int y);
            if (texture is not null)
            {
                Light = ExplosionLightRange;
                if (!ExplosionLockTarget) TargetActor = null;
                DrawAt(runtime.Canvas, FlyX + x - ClientActorConstants.UnitX / 2,
                    FlyY + y - ClientActorConstants.UnitY / 2, texture, MagicBlend2);
            }
        }
    }

    private void DrawFlightImages(IMagicEffectRuntime runtime, int scrollX, int scrollY)
    {
        TActor? self = runtime.Self;
        if (FlyEffImgLib is not null && FlyEffStartIndex >= 0)
        {
            TTexture? extra = GetImage(FlyEffImgLib, FlyEffStartIndex + curframe, self, out int x, out int y);
            if (extra is not null)
                DrawAt(runtime.Canvas, FlyX + x - ClientActorConstants.UnitX / 2 - scrollX,
                    FlyY + y - ClientActorConstants.UnitY / 2 - scrollY, extra,
                    FlyEffDrawMode == TCustomDrawMode.mdmBlend);
        }

        if (ImgLib is null) return;
        TTexture? texture = GetImage(ImgLib, EffectBase + curframe, self, out int px, out int py);
        if (texture is null) return;
        Light = FlyLightRange;
        DrawAt(runtime.Canvas, FlyX + px - ClientActorConstants.UnitX / 2 - scrollX,
            FlyY + py - ClientActorConstants.UnitY / 2 - scrollY, texture,
            FlyDrawMode == TCustomDrawMode.mdmBlend);
    }

    private bool RunFireGunMode()
    {
        IMagicEffectRuntime runtime = MagicEffectRuntime.Require();
        bool result = true;
        bool requestSurface = false;
        if (Elapsed(runtime.TickCount, steptime) > unchecked((uint)NextFrameTime))
        {
            _ = Shift();
            requestSurface = true;
            steptime = runtime.TickCount;
            if (!_outOfOil)
            {
                if (MagOwner is TActor owner &&
                    (Math.Abs(rx - owner.m_nRx) >= 5 || Math.Abs(ry - owner.m_nRy) >= 5 ||
                     Elapsed(runtime.TickCount, _fireTick) > 800))
                    _outOfOil = true;
                ShiftFireNodes(addNewNode: true);
            }
            else
            {
                bool allGone = true;
                for (int i = _fireNodes.Count - 2; i >= 0; i--)
                {
                    if (_fireNodes[i].FireNumber > _fireNodes.Count) continue;
                    _fireNodes[i] = _fireNodes[i] with { FireNumber = _fireNodes[i].FireNumber + 1 };
                    _fireNodes[i + 1] = _fireNodes[i];
                    allGone = false;
                    requestSurface = false;
                }
                if (allGone) result = false;
            }
        }

        if (requestSurface) runtime.RequestSurfaceLoad(this, LoadSurface);
        return result;
    }

    private void ShiftFireNodes(bool addNewNode)
    {
        for (int i = _fireNodes.Count - 2; i >= 0; i--)
        {
            FireNode old = _fireNodes[i];
            _fireNodes[i] = old with { FireNumber = old.FireNumber + 1 };
            _fireNodes[i + 1] = _fireNodes[i];
        }
        if (addNewNode && _fireNodes.Count > 0) _fireNodes[0] = new FireNode(FlyX, FlyY, 1);
    }

    private void DrawFireGunMode()
    {
        if (!m_boActive || (Math.Abs(FlyX - fireX) <= 1 && Math.Abs(FlyY - fireY) <= 1)) return;
        if (FixedEffect && _explosionImageLibrary is not null && ExplosionFrame != 0) return;
        IMagicEffectRuntime runtime = MagicEffectRuntime.Require();
        TActor? self = runtime.Self;
        int previousX = -1, previousY = -1, previous2X = -1, previous2Y = -1;
        for (int i = 0; i < _fireNodes.Count; i++)
        {
            FireNode node = _fireNodes[i];
            if (node.FireNumber <= 0 || node.FireNumber > _fireNodes.Count || node.FireNumber < i + 1) continue;
            int scrollX = self is null ? 0 : self.m_nRx * ClientActorConstants.UnitX + self.m_nShiftX - FireMyselfX;
            int scrollY = self is null ? 0 : self.m_nRy * ClientActorConstants.UnitY + self.m_nShiftY - FireMyselfY;
            if (FlyEffImgLib is not null && FlyEffStartIndex >= 0)
            {
                TTexture? texture = GetImage(FlyEffImgLib, FlyEffStartIndex + node.FireNumber - 1, self, out int x, out int y);
                int drawX = node.X + x - ClientActorConstants.UnitX / 2 - scrollX;
                int drawY = node.Y + y - ClientActorConstants.UnitY / 2 - scrollY;
                if (texture is not null && (drawX != previousX || drawY != previousY))
                {
                    DrawAt(runtime.Canvas, drawX, drawY, texture, FlyEffDrawMode == TCustomDrawMode.mdmBlend);
                    previousX = drawX; previousY = drawY;
                }
            }
            if (ImgLib is not null)
            {
                TTexture? texture = GetImage(ImgLib, EffectBase + node.FireNumber - 1, self, out int x, out int y);
                int drawX = node.X + x - ClientActorConstants.UnitX / 2 - scrollX;
                int drawY = node.Y + y - ClientActorConstants.UnitY / 2 - scrollY;
                if (texture is not null && (drawX != previous2X || drawY != previous2Y))
                {
                    DrawAt(runtime.Canvas, drawX, drawY, texture, FlyDrawMode == TCustomDrawMode.mdmBlend);
                    previous2X = drawX; previous2Y = drawY;
                }
            }
        }
    }

    private static TTexture? GetImage(TGameImages images, int index, TActor? self, out int x, out int y)
    {
        x = y = 0;
        return self?.m_boDeath == true
            ? images.GetCachedGrayImage(index, ref x, ref y)
            : images.GetCachedImage(index, ref x, ref y);
    }

    private static void DrawAt(IActorCanvas canvas, int x, int y, TTexture texture, bool blend)
    {
        if (blend) canvas.DrawBlend(x, y, texture);
        else canvas.Draw(x, y, texture.ClientRect, texture);
    }
}

/// <summary>Two-layer fixed or actor-locked target effect used by CustomActor.</summary>
public sealed class TCustomMonTargetEffect : TMagicEff
{
    private bool _notifiedFinished;

    public int MagExplosionBase2;
    public TCustomDrawMode DrawMode;
    public TCustomDrawMode DrawMode2;
    public long LockTarget;
    public int LockX, LockY;
    public Action<TCustomMonTargetEffect>? OnFinished;

    public TCustomMonTargetEffect(int effectBase, int effectBase2, int effectFrame, int mapX, int mapY)
        : this(effectBase, effectBase2, effectFrame, ResolveScreenPosition(mapX, mapY))
    {
    }

    private TCustomMonTargetEffect(int effectBase, int effectBase2, int effectFrame,
        (int X, int Y) screenPosition)
        : base(111, effectBase, screenPosition.X, screenPosition.Y,
            screenPosition.X, screenPosition.Y, TMagicEffectType.mtExplosion,
            recusion: false, anitime: 0)
    {
        targetx = fireX;
        targety = fireY;
        MagExplosionBase2 = effectBase2;
        TargetActor = null;
        MagExplosionBase = effectBase;
        ExplosionFrame = effectFrame;
        NextFrameTime = 100;
        LockTarget = 0;
        LockX = LockY = 0;
    }

    public TCustomMonTargetEffect(int effectBase, int effectBase2, int effectFrame, TActor target)
        : base(111, effectBase,
            RequireTarget(target).m_nCurrX, RequireTarget(target).m_nCurrY,
            RequireTarget(target).m_nCurrX, RequireTarget(target).m_nCurrY,
            TMagicEffectType.mtExplosion, recusion: false, anitime: 0)
    {
        MagExplosionBase2 = effectBase2;
        TargetActor = target;
        MagExplosionBase = effectBase;
        ExplosionFrame = effectFrame;
        NextFrameTime = 100;
        LockTarget = 0;
        LockX = LockY = 0;
        _ = Shift(); // Delphi performs one initial Shift to avoid a first-frame offset.
    }

    public override bool Shift() => base.Shift();

    public override void DrawEff()
    {
        if (!m_boActive || (Math.Abs(FlyX - fireX) <= 15 && Math.Abs(FlyY - fireY) <= 15 && !FixedEffect)) return;
        IMagicEffectRuntime runtime = MagicEffectRuntime.Require();
        TActor? self = runtime.Self;
        int scrollX = self is null ? 0 : self.m_nRx * ClientActorConstants.UnitX + self.m_nShiftX - FireMyselfX;
        int scrollY = self is null ? 0 : self.m_nRy * ClientActorConstants.UnitY + self.m_nShiftY - FireMyselfY;

        if (!FixedEffect)
        {
            TTexture? texture = GetImage(EffectBase + FLYBASE + Dir16 * 10 + curframe, self, out int x, out int y);
            if (texture is not null)
                DrawAt(runtime.Canvas, FlyX + x - ClientActorConstants.UnitX / 2 - scrollX,
                    FlyY + y - ClientActorConstants.UnitY / 2 - scrollY, texture,
                    DrawMode == TCustomDrawMode.mdmBlend);
            return;
        }

        if (MagExplosionBase >= 0)
        {
            TTexture? texture = GetImage(MagExplosionBase + curframe, self, out int x, out int y);
            NotifyFinishedIfReady();
            if (MagicId == 66 && curframe < 20) { y -= 225; x += 25; }
            if (texture is not null)
                DrawAt(runtime.Canvas, FlyX + x - ClientActorConstants.UnitX / 2,
                    FlyY + y - ClientActorConstants.UnitY / 2, texture,
                    DrawMode == TCustomDrawMode.mdmBlend);
        }
        if (MagExplosionBase2 >= 0)
        {
            TTexture? texture = GetImage(MagExplosionBase2 + curframe, self, out int x, out int y);
            NotifyFinishedIfReady();
            if (MagicId == 66 && curframe < 20) { y -= 225; x += 25; }
            if (texture is not null)
                DrawAt(runtime.Canvas, FlyX + x - ClientActorConstants.UnitX / 2,
                    FlyY + y - ClientActorConstants.UnitY / 2, texture,
                    DrawMode2 == TCustomDrawMode.mdmBlend);
        }
    }

    private void NotifyFinishedIfReady()
    {
        if (curframe < ExplosionFrame - 2 || _notifiedFinished) return;
        OnFinished?.Invoke(this);
        _notifiedFinished = true;
    }

    private TTexture? GetImage(int image, TActor? self, out int x, out int y)
    {
        x = y = 0;
        if (ImgLib is null) return null;
        return self?.m_boDeath == true
            ? ImgLib.GetCachedGrayImage(image, ref x, ref y)
            : ImgLib.GetCachedImage(image, ref x, ref y);
    }

    private static void DrawAt(IActorCanvas canvas, int x, int y, TTexture texture, bool blend)
    {
        if (blend) canvas.DrawBlend(x, y, texture);
        else canvas.Draw(x, y, texture);
    }

    private static (int X, int Y) ResolveScreenPosition(int mapX, int mapY)
    {
        MagicEffectRuntime.Require().ScreenXYFromMapCell(mapX, mapY, out int screenX, out int screenY);
        return (screenX, screenY);
    }

    private static TActor RequireTarget(TActor? target) => target ?? throw new ArgumentNullException(nameof(target));
}

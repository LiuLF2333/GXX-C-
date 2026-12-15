// Staged .NET 10 port of Client-HGE/CustomActor.pas.
//
// This unit's behavior is tightly coupled to the original game runtime. The C#
// equivalents for Actor, client monster config records, image caches, PlayScene,
// magic effects, sound playback and HGE rendering must be integrated before this
// file can be built. Names below intentionally follow the source symbols so the
// behavior can be compared line by line during that integration.

using System;
using System.Collections.Generic;
using System.Globalization;
using GameOfGeeM2.CSharp.ClientHge.Engine;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Monster actor with configurable action frames and per-action effects.</summary>
/// <remarks>
/// Ported from Delphi's TCustomActor. Rendering and effect creation still require
/// the game-engine contracts listed in the source unit's uses clauses.
/// </remarks>
public class CustomActor : Actor
{
    private static readonly Random SharedRandom = new();
    private int _effectPx, _effectPy;
    private TTexture? _bodyEffectSurface;
    private int _effect2Px, _effect2Py;
    private TTexture? _bodyEffect2Surface;
    private int _curSelfEffectFrame;
    private uint _curSelfEffectFrameTick;
    private TClientCustomMonsterConfig _config;
    private TMonsterClientAction? _clientAction;

    public int OldChrLight;

    public TClientCustomMonsterConfig Config
    {
        get => _config;
        set => _config = value;
    }

    public CustomActor(TClientCustomMonsterConfig monsterConfig) : base()
    {
        _config = monsterConfig;
        BodySurface = null;
        _bodyEffectSurface = null;
        _bodyEffect2Surface = null;
        ChrLight = 1;
        CreateEffect = false;
    }

    public override void CalcActorFrame()
    {
        if (ChangeAppr >= 0 && Race != 156)
        {
            if (CurrentAction is SM_ATTACK01 or SM_ATTACK02 or SM_ATTACK03 or
                SM_ATTACK04 or SM_ATTACK05 or SM_ATTACK06)
                CurrentAction = SM_HIT;
            base.CalcActorFrame();
            return;
        }

        UseMagic = false;
        CurrentFrame = -1;
        BodyOffset = 0;
        ChrLight = OldChrLight;
        TMonsterClientAction? action = null;
        int tempDir;
        int x, y, dirCount;

        switch (CurrentAction)
        {
            case 0:
            case SM_TURN:
                if ((State & STATE_STONE_MODE) != 0)
                {
                    action = _config.Actions[matStoneRevive];
                    tempDir = action.CalcDir ? Dir : 0;
                    StartFrame = action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount);
                    EndFrame = StartFrame;
                    FrameTime = action.PlayTime;
                    StartTime = TimeGetTime;
                    DefaultFrameCount = action.PlayCount;
                }
                else
                {
                    action = _config.Actions[matStand];
                    tempDir = action.CalcDir ? Dir : 0;
                    StartFrame = action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount);
                    EndFrame = StartFrame + action.PlayCount - 1;
                    FrameTime = action.PlayTime;
                    StartTime = TimeGetTime;
                    DefaultFrameCount = action.PlayCount;
                }
                Shift(Dir, 0, 0, 1);
                break;

            case SM_WALK:
            case SM_RUSH:
            case SM_RUSHKUNG:
            case SM_BACKSTEP:
                action = _config.Actions[matWalk];
                tempDir = action.CalcDir ? Dir : 0;
                StartFrame = action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount);
                EndFrame = StartFrame + action.PlayCount - 1;
                FrameTime = action.PlayTime;
                StartTime = TimeGetTime;
                MaxTick = 0;
                CurTick = 0;
                MoveStep = 1;
                if (CurrentAction == SM_BACKSTEP)
                {
                    MoveStep = Step;
                    Shift(GetBack(Dir), MoveStep, 0, EndFrame - StartFrame + 1);
                }
                else
                    Shift(Dir, MoveStep, 0, EndFrame - StartFrame + 1);
                break;

            case SM_DIGUP:
                action = _config.Actions[matStoneRevive];
                tempDir = action.CalcDir ? Dir : 0;
                StartFrame = action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount);
                EndFrame = StartFrame + action.PlayCount - 1;
                FrameTime = action.PlayTime;
                StartTime = TimeGetTime;
                MaxTick = 0;
                CurTick = 0;
                DefaultFrameCount = action.PlayCount;
                State = 0;
                Shift(Dir, 0, 0, 1);
                break;

            case SM_LIGHTINGEX:
                // The source implementation is intentionally commented out.
                break;

            case SM_HIT:
                action = _config.Actions[matDefAttack];
                tempDir = action.CalcDir ? Dir : 0;
                StartFrame = action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount);
                EndFrame = StartFrame + action.PlayCount - 1;
                FrameTime = action.PlayTime;
                StartTime = TimeGetTime;
                WarModeTime = TimeGetTime;
                Shift(Dir, 0, 0, 1);
                break;

            case SM_STRUCK:
                action = _config.Actions[matStruck];
                tempDir = action.CalcDir ? Dir : 0;
                StartFrame = action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount);
                EndFrame = StartFrame + action.PlayCount - 1;
                FrameTime = StruckFrameTime;
                StartTime = TimeGetTime;
                Shift(Dir, 0, 0, 1);
                m_CustomMagicStatusEffect.m_nStruck = 0;
                break;

            case SM_DEATH:
                action = _config.Actions[matDie];
                tempDir = action.CalcDir ? Dir : 0;
                StartFrame = action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount) + action.PlayCount - 1;
                EndFrame = StartFrame;
                FrameTime = action.PlayTime;
                StartTime = TimeGetTime;
                break;

            case SM_NOWDEATH:
                action = _config.Actions[matDie];
                tempDir = action.CalcDir ? Dir : 0;
                StartFrame = action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount);
                EndFrame = StartFrame + action.PlayCount - 1;
                FrameTime = action.PlayTime;
                StartTime = TimeGetTime;
                break;

            case SM_SKELETON:
                break;

            case SM_ATTACK01:
            case SM_ATTACK02:
            case SM_ATTACK03:
            case SM_ATTACK04:
            case SM_ATTACK05:
            case SM_ATTACK06:
                int attackIndex = CurrentAction - SM_ATTACK01;
                action = _config.Actions[matAttack1 + attackIndex];
                TClientAttackConfig attackConfig = _config.AttackConfigs[attackIndex];
                if (attackConfig.Self_LightRange > 0)
                    ChrLight = attackConfig.Self_LightRange;

                tempDir = action.CalcDir ? Dir : 0;
                StartFrame = action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount);
                EndFrame = StartFrame + action.PlayCount - 1;
                FrameTime = action.PlayTime;
                StartTime = TimeGetTime;
                UseMagic = true;
                SpellFrame = action.PlayCount;

                if (attackConfig.Self_StartIndex >= 0 && attackConfig.Self_PlayCount > 0 &&
                    attackConfig.Self_DirCalcType == mdctCenter)
                {
                    PlayScene.ScreenXYFromMapXY(CurrX, CurrY, out x, out y);
                    dirCount = attackConfig.Self_DirCount == mdcDir8 ? 8 : 16;
                    for (int i = 0; i < dirCount; i++)
                    {
                        var effect = new TMagicEff(111, 0, x, y, x, y, mtExplosion, true, 0)
                        {
                            MagExplosionBase = attackConfig.Self_StartIndex + i * (attackConfig.Self_PlayCount + attackConfig.Self_EmptyCount),
                            TargetActor = null,
                            NextFrameTime = attackConfig.Self_PlayTime,
                            ExplosionFrame = attackConfig.Self_PlayCount
                        };
                        if (i == 1)
                            effect.Light = attackConfig.Self_LightRange;
                        effect.ImgLib = attackConfig.Self_File >= 0 && attackConfig.Self_File < EffectImageList.Count
                            ? (TGameImages)EffectImageList.Objects[attackConfig.Self_File]!
                            : WMonImages.Images[Appearance];
                        PlayScene.AddActorEffect(effect);
                    }
                }
                CurEffectFrame = 0;
                _curSelfEffectFrame = 0;
                Shift(Dir, 0, 0, 1);
                break;
        }

        _clientAction = action;
    }

    public override void LoadSurface(object? sender)
    {
        if (ChangeAppr >= 0 && Race != 156)
        {
            base.LoadSurface(sender);
            return;
        }
        if (!GameCanvas.Active || !GameCanvas.Initialized)
            return;

        LoadSurfaceTime = MyGetTickCount;
        LoadSurfacePending = false;
        BodySurface = null;
        _bodyEffectSurface = null;
        _bodyEffect2Surface = null;

        // The Delphi condition combines plugin, client setting and checked-dialog state.
        // The host evaluates those live globals together behind this explicit seam.
        if (RequireRuntime().ShouldHideGhost(this) && Death && !(Appearance >= 900 && Appearance <= 906))
        {
            FinalizeActor();
        }
        else
        {
            TGameImages? body = null, effect1 = null, effect2 = null;
            int bodyOffset = 0, effectOffset = 0, effect2Offset = 0;
            TMonsterClientAction? action = _clientAction;

            if (action != null && action.StartIndex >= 0 && action.PlayCount > 0)
            {
                body = action.ActionFile >= 0 && action.ActionFile < EffectImageList.Count
                    ? (TGameImages)EffectImageList.Objects[action.ActionFile]!
                    : WMonImages.Images[Appearance];
                bodyOffset = CurrentFrame;

                if (action.EffectIndex >= 0)
                {
                    effect1 = action.EffectFile >= 0 && action.EffectFile < EffectImageList.Count
                        ? (TGameImages)EffectImageList.Objects[action.EffectFile]!
                        : WMonImages.Images[Appearance];
                    if (action.CalcDir)
                    {
                        int offset = (CurrentFrame - action.StartIndex) % (action.PlayCount + action.EmptyCount);
                        effectOffset = action.EffectIndex +
                            (action.ActionType == (TMonsterClientActionType)matDie && _config.BaseConfig.DieNoCalcDir
                                ? offset : Dir * (action.PlayCount + action.EmptyCount) + offset);
                    }
                    else
                        effectOffset = action.EffectIndex + CurrentFrame - action.StartIndex;
                }

                if (action.EffectIndex2 >= 0)
                {
                    effect2 = action.EffectFile2 >= 0 && action.EffectFile2 < EffectImageList.Count
                        ? (TGameImages)EffectImageList.Objects[action.EffectFile2]!
                        : WMonImages.Images[Appearance];
                    if (action.CalcDir)
                    {
                        int offset = (CurrentFrame - action.StartIndex) % (action.PlayCount + action.EmptyCount);
                        effect2Offset = action.EffectIndex2 +
                            (action.ActionType == (TMonsterClientActionType)matDie && _config.BaseConfig.DieNoCalcDir
                                ? offset : Dir * (action.PlayCount + action.EmptyCount) + offset);
                    }
                    else
                        effect2Offset = action.EffectIndex2 + CurrentFrame - action.StartIndex;
                }
            }

            if (body != null && !ReverseFrame)
            {
                int px = Px, py = Py;
                BodySurface = GetCachedSurface(body, bodyOffset, ColorEffect, applyGrayScale2: true, ref px, ref py);
                Px = px; Py = py;
            }
            if (effect1 != null && !ReverseFrame)
                _bodyEffectSurface = GetCachedSurface(effect1, effectOffset, ColorEffect, applyGrayScale2: false, ref _effectPx, ref _effectPy);
            if (effect2 != null && !ReverseFrame)
                _bodyEffect2Surface = GetCachedSurface(effect2, effect2Offset, ColorEffect, applyGrayScale2: false, ref _effect2Px, ref _effect2Py);
        }
        ActionChanged();
    }

    public override int GetDefaultFrame(bool weaponMode)
    {
        if (ChangeAppr >= 0 && Race != 156)
            return base.GetDefaultFrame(weaponMode);
        ChrLight = OldChrLight;
        int tempDir;
        TMonsterClientAction action;

        if (Death)
        {
            action = _config.Actions[matDie];
            if (Skeleton)
            {
                _clientAction = action;
                return action.StartIndex;
            }
            tempDir = action.CalcDir ? Dir : 0;
            _clientAction = action;
            return action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount) + action.PlayCount - 1;
        }
        if ((State & STATE_STONE_MODE) != 0)
        {
            action = _config.Actions[matStoneRevive];
            tempDir = action.CalcDir ? Dir : 0;
            _clientAction = action;
            return action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount);
        }

        action = _config.Actions[matStand];
        int frame = CurrentDefFrame < 0 || CurrentDefFrame >= action.PlayCount ? 0 : CurrentDefFrame;
        tempDir = action.CalcDir ? Dir : 0;
        _clientAction = action;
        return action.StartIndex + tempDir * (action.PlayCount + action.EmptyCount) + frame;
    }

    public override void DrawChr(int dx, int dy, bool blend, bool boFlag)
    {
        if (ChangeAppr >= 0 && Race != 156)
        {
            base.DrawChr(dx, dy, blend, boFlag);
            return;
        }

        // The original has a local DrawSelfMagicEffect routine. Its frame selection,
        // direction math, image lookup and ordering are preserved below as a call to
        // the engine integration seam; actual HGE draw calls live in HGECanvas.
        DrawSelfMagicEffect(dx, dy, beforeDraw: true);
        TMonsterDrawOrder2 order = _config.BaseConfig.DrawOrder;
        if (order == mdoSelf_Eff1_Eff2)
        {
            base.DrawChr(dx, dy, blend, boFlag);
            DrawBodyEffect(_bodyEffectSurface, _effectPx, _effectPy, _config.BaseConfig.DrawMode, dx, dy);
            DrawBodyEffect(_bodyEffect2Surface, _effect2Px, _effect2Py, _config.BaseConfig.DrawMode2, dx, dy);
        }
        else if (order == mdoEff1_Self_Eff2)
        {
            DrawBodyEffect(_bodyEffectSurface, _effectPx, _effectPy, _config.BaseConfig.DrawMode, dx, dy);
            base.DrawChr(dx, dy, blend, boFlag);
            DrawBodyEffect(_bodyEffect2Surface, _effect2Px, _effect2Py, _config.BaseConfig.DrawMode2, dx, dy);
        }
        else
        {
            DrawBodyEffect(_bodyEffectSurface, _effectPx, _effectPy, _config.BaseConfig.DrawMode, dx, dy);
            DrawBodyEffect(_bodyEffect2Surface, _effect2Px, _effect2Py, _config.BaseConfig.DrawMode2, dx, dy);
            base.DrawChr(dx, dy, blend, boFlag);
        }
        DrawSelfMagicEffect(dx, dy, beforeDraw: false);
    }

    private void DrawBodyEffect(TTexture? surface, int px, int py, TCustomDrawMode drawMode, int dx, int dy)
    {
        if (surface == null) return;
        int x = dx + px + ShiftX, y = dy + py + ShiftY;
        if (drawMode == mdmBlend) GameCanvas.DrawBlend(x, y, surface);
        else GameCanvas.Draw(x, y, surface);
    }

    private static TTexture? GetCachedSurface(TGameImages images, int frame, TColorEffect effect,
        bool applyGrayScale2, ref int x, ref int y) => effect switch
    {
        ceGrayScale => images.GetCachedGrayImage(frame, ref x, ref y),
        ceGrayScale2 when applyGrayScale2 => images.GetCachedGrayImage(frame, ref x, ref y),
        ceBright => images.GetCachedBrightImage(frame, ref x, ref y),
        _ => images.GetCachedImage(frame, ref x, ref y)
    };

    private void DrawSelfMagicEffect(int dx, int dy, bool beforeDraw)
    {
        if (!UseMagic || CurMagic.EffectNumber == 0) return;
        int index = -CurMagic.EffectNumber - SM_ATTACK01;
        if (index < 0 || index >= 6) return;
        TClientAttackConfig config = _config.AttackConfigs[index];
        if (CurEffectFrame == 0)
        {
            _curSelfEffectFrame = 0;
            _curSelfEffectFrameTick = TimeGetTime;
        }
        else if (MyGetTickCount - _curSelfEffectFrameTick >= config.Self_PlayTime)
        {
            if (_curSelfEffectFrame <= config.Self_PlayCount) _curSelfEffectFrame++;
            _curSelfEffectFrameTick = TimeGetTime;
        }

        bool correctOrder = (config.Self_DrawOrder == mdoPriorMagic && beforeDraw) ||
                            (config.Self_DrawOrder == mdoPriorSelf && !beforeDraw);
        if (!correctOrder || config.Self_DirCalcType == mdctCenter ||
            config.Self_StartIndex < 0 || config.Self_PlayCount <= 0 ||
            _curSelfEffectFrame < 0 || _curSelfEffectFrame >= config.Self_PlayCount)
            return;

        TGameImages? images = config.Self_File >= 0 && config.Self_File < EffectImageList.Count
            ? (TGameImages)EffectImageList.Objects[config.Self_File]!
            : WMonImages.Images[Appearance];
        if (images is null) return;
        int frame = config.Self_StartIndex;
        if (config.Self_DirCalcType == mdctNormal)
        {
            int direction = CurMagic.targx == -1 && CurMagic.targy == -1 ? Dir :
                config.Self_DirCount == mdcDir8
                    ? ClFunc.GetNextDirection(CurrX, CurrY, CurMagic.targx, CurMagic.targy)
                    : ClFunc.GetFlyDirection16(CurrX, CurrY, CurMagic.targx, CurMagic.targy);
            frame += direction * (config.Self_PlayCount + config.Self_EmptyCount);
        }
        int px = 0, py = 0;
        TTexture? surface = images.GetCachedImage(frame + _curSelfEffectFrame, ref px, ref py);
        if (surface == null) return;
        int x = dx + px + ShiftX, y = dy + py + ShiftY;
        if (config.Self_DrawMode == mdmBlend) GameCanvas.DrawBlend(x, y, surface);
        else GameCanvas.Draw(x, y, surface);
    }

    public override void Run()
    {
        if (ChangeAppr >= 0 && Race != 156)
        {
            base.Run();
            return;
        }

        if (UseEffect)
        {
            if (TimeGetTime - EffectStartTime > EffectFrameTime)
            {
                EffectStartTime = TimeGetTime;
                if (EffectFrame < EffectEnd) EffectFrame++;
                else UseEffect = false;
            }
        }

        base.Run();
        if (UseMagic)
        {
            // Full projectile/target effect construction is coupled to PlayScene's
            // mutable effect list and TCustomMon{Fly,Target}Effect constructors.
            // Implemented by the runtime adapter once those effect types are ported.
            RunConfiguredMagicEffects();
        }
    }

    public override void RunActSound(int frame)
    {
        if (!RunSoundEnabled) return;
        if (ChangeAppr >= 0 && Race != 156)
        {
            base.RunActSound(frame);
            return;
        }

        string? sound = CurrentAction switch
        {
            SM_TURN when frame == 1 && SharedRandom.Next(8) == 1 => _config.BaseConfig.Sounds[mstNormal],
            SM_HIT when frame == 3 => _config.BaseConfig.Sounds[mstAttack],
            SM_ATTACK01 when frame == 3 => _config.BaseConfig.Sounds[mstAttack1],
            SM_ATTACK02 when frame == 3 => _config.BaseConfig.Sounds[mstAttack2],
            SM_ATTACK03 when frame == 3 => _config.BaseConfig.Sounds[mstAttack3],
            SM_ATTACK04 when frame == 3 => _config.BaseConfig.Sounds[mstAttack4],
            SM_ATTACK05 when frame == 3 => _config.BaseConfig.Sounds[mstAttack5],
            SM_ATTACK06 when frame == 3 => _config.BaseConfig.Sounds[mstAttack6],
            SM_NOWDEATH when frame == 2 => _config.BaseConfig.Sounds[mstDie],
            _ => null
        };
        if (sound != null)
        {
            PlaySound(sound);
            RunSoundEnabled = false;
        }
    }

    public override void RunSound()
    {
        if (ChangeAppr >= 0 && Race != 156)
        {
            base.RunSound();
            return;
        }
        RunSoundEnabled = true;
        SetSound();
        if (CurrentAction == SM_STRUCK)
        {
            PlaySound(_config.BaseConfig.Sounds[mstStruck]);
            if (StruckWeaponSound >= 0) PlaySoundGlobal(StruckWeaponSound);
        }
        else if (CurrentAction == SM_DIGUP)
            PlaySound(_config.BaseConfig.Sounds[mstDigUP]);
    }

    private void RunConfiguredMagicEffects()
    {
        if (CurEffectFrame != SpellFrame - 1)
        {
            // The Delphi base actor advances the magic frames; clear this latch after
            // the casting frame so the next use of the same attack can create effects.
            CreateEffect = false;
            return;
        }
        if (CreateEffect) return;
        CreateEffect = true;

        int attackIndex = -CurMagic.EffectNumber - SM_ATTACK01;
        if (attackIndex < 0 || attackIndex >= 6) return;
        TClientAttackConfig config = _config.AttackConfigs[attackIndex];

        // No flight animation: Delphi intentionally uses OR here. A partially
        // configured record therefore stays on the target-only path; the later
        // `else if (Fly_StartIndex >= 0) or (Fly_PlayCount > 0)` is retained in
        // the source but is unreachable for those malformed records.
        if (config.Fly_StartIndex < 0 || config.Fly_PlayCount <= 0)
        {
            bool playTarget = (config.Target_StartIndex >= 0 || config.Target_StartIndex2 >= 0) &&
                              config.Target_PlayCount > 0 &&
                              (!config.Target_KeepPlay || config.Target_KeepTime == 0);
            if (playTarget)
            {
                TGameImages? targetImages = config.Target_File >= 0 && config.Target_File < EffectImageList.Count
                    ? (TGameImages)EffectImageList.Objects[config.Target_File]!
                    : WMonImages.Images[Appearance];
                TActor? target = PlayScene.FindActor(TargetRecog);
                if (target != null)
                {
                    bool found = false;
                    int targetX = 0, targetY = 0;
                    if (!config.Target_LockDraw)
                        PlayScene.ScreenXYFromMapXY(target.CurrX, target.CurrY, out targetX, out targetY);

                    foreach (object existingObject in PlayScene.EffectList)
                    {
                        if (existingObject is not TCustomMonTargetEffect effect) continue;
                        bool same = effect.EffectBase == config.Target_StartIndex &&
                                    effect.MagExplosionBase2 == config.Target_StartIndex2 &&
                                    effect.ExplosionFrame == config.Target_PlayCount &&
                                    effect.DrawMode == config.Target_DrawMode &&
                                    effect.DrawMode2 == config.Target_DrawMode2 &&
                                    ReferenceEquals(effect.ImgLib, targetImages) &&
                                    effect.Light == config.Target_LightRange &&
                                    effect.NextFrameTime == config.Target_PlayTime &&
                                    ReferenceEquals(effect.MagOwner, this);
                        if (config.Target_LockDraw)
                            same = same && ReferenceEquals(effect.TargetActor, target);
                        else
                            same = same && effect.TargetX == targetX && effect.TargetY == targetY;
                        if (same) { found = true; break; }
                    }

                    if (!found)
                        AddTargetEffect(config, targetImages, target, assignOwner: true);
                }
                foreach (long targetId in ParseDelimitedInt64(Saying))
                {
                    if (targetId == 0) continue;
                    TActor? extraTarget = PlayScene.FindActor(targetId);
                    if (extraTarget != null)
                        AddTargetEffect(config, targetImages, extraTarget, assignOwner: false);
                }
            }
            return;
        }

        TActor? flyTarget = PlayScene.FindActor(TargetRecog);
        if (flyTarget == null) return;

        PlayScene.ScreenXYFromMapXY(CurrX, CurrY, out int currentX, out int currentY);
        PlayScene.ScreenXYFromMapXY(CurMagic.targx, CurMagic.targy, out int targetScreenX, out int targetScreenY);
        int flyDir = 0;
        if (config.Fly_CalcDir)
            flyDir = config.Fly_DirCount == mdcDir8
                ? ClFunc.GetFlyDirection(currentX, currentY, targetScreenX, targetScreenY)
                : ClFunc.GetFlyDirection16(currentX, currentY, targetScreenX, targetScreenY);

        TGameImages? explosionImages = null;
        if ((config.Explosion_StartIndex >= 0 || config.Explosion_StartIndex2 >= 0) && config.Explosion_PlayCount > 0)
            explosionImages = config.Explosion_File >= 0 && config.Explosion_File < EffectImageList.Count
                ? (TGameImages)EffectImageList.Objects[config.Explosion_File]!
                : WMonImages.Images[Appearance];

        TGameImages? flyImages = null;
        if (config.Fly_StartIndex >= 0)
            flyImages = config.Fly_File >= 0 && config.Fly_File < EffectImageList.Count
                ? (TGameImages)EffectImageList.Objects[config.Fly_File]!
                : WMonImages.Images[Appearance];

        TGameImages? flyEffectImages = null;
        if (config.FlyEff_StartIndex >= 0)
        {
            // Keep the original bounds check against Fly_File for compatibility.
            flyEffectImages = config.FlyEff_File >= 0 && config.Fly_File < EffectImageList.Count
                ? (TGameImages)EffectImageList.Objects[config.FlyEff_File]!
                : WMonImages.Images[Appearance];
        }

        var flyEffect = new TCustomMonFlyEffect(
            config.Fly_StartIndex + flyDir * (config.Fly_PlayCount + config.Fly_EmptyCount),
            currentX, currentY, targetScreenX, targetScreenY, flyTarget,
            config.Fly_PlayCount, explosionImages, config.Explosion_LockDraw, false)
        {
            FlyDrawMode = config.Fly_DrawMode,
            FlyLightRange = config.Fly_LightRange,
            ExplosionLightRange = config.Explosion_LightRange,
            ImgLib = flyImages,
            Light = 1,
            NextFrameTime = config.Fly_PlayTime,
            NextExplosionFrameTime = config.Explosion_PlayTime,
            FlyEffImgLib = flyEffectImages,
            FlyEffStartIndex = config.FlyEff_StartIndex + flyDir * (config.Fly_PlayCount + config.Fly_EmptyCount),
            FlyEffDrawMode = config.FlyEff_DrawMode,
            MagicBlend = config.Explosion_DrawMode == mdmBlend,
            MagicBlend2 = config.Explosion_DrawMode2 == mdmBlend
        };

        if (config.Explosion_KeepPlay && config.Explosion_KeepTime > 0)
        {
            flyEffect.MagExplosionBase = -1;
            flyEffect.MagExplosionBase2 = -1;
            flyEffect.ExplosionFrame = 0;
        }
        else
        {
            flyEffect.MagExplosionBase = config.Explosion_StartIndex;
            flyEffect.MagExplosionBase2 = config.Explosion_StartIndex2;
            flyEffect.ExplosionFrame = config.Explosion_PlayCount;
        }

        flyEffect.TargetRx = CurMagic.targx;
        flyEffect.TargetRy = CurMagic.targy;
        if (flyEffect.TargetActor is TActor resolvedTarget)
        {
            flyEffect.TargetRx = resolvedTarget.CurrX;
            flyEffect.TargetRy = resolvedTarget.CurrY;
        }
        flyEffect.MagOwner = this;
        // The original conditionally locks this list in multi-thread rendering builds.
        PlayScene.AddActorEffect(flyEffect);
    }

    private void AddTargetEffect(TClientAttackConfig config, TGameImages? images, TActor target, bool assignOwner)
    {
        TCustomMonTargetEffect effect = config.Target_LockDraw
            ? new TCustomMonTargetEffect(config.Target_StartIndex, config.Target_StartIndex2,
                config.Target_PlayCount, target)
            : new TCustomMonTargetEffect(config.Target_StartIndex, config.Target_StartIndex2,
                config.Target_PlayCount, target.CurrX, target.CurrY);
        effect.DrawMode = config.Target_DrawMode;
        effect.DrawMode2 = config.Target_DrawMode2;
        effect.ImgLib = images;
        effect.Light = config.Target_LightRange;
        effect.NextFrameTime = config.Target_PlayTime;
        if (assignOwner)
            effect.MagOwner = this;
        PlayScene.AddActorEffect(effect);
    }

    private static IEnumerable<long> ParseDelimitedInt64(string value)
    {
        // TStringList.DelimitedText uses double quotes to protect commas and doubled
        // quotes to escape a quote. Match that parsing rule before StrToInt64Def.
        var fields = new List<string>();
        var field = new System.Text.StringBuilder();
        bool quoted = false;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c == '"')
            {
                if (quoted && i + 1 < value.Length && value[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else quoted = !quoted;
            }
            else if (c == ',' && !quoted)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else field.Append(c);
        }
        fields.Add(field.ToString());
        foreach (string item in fields)
            yield return ParseDelphiInt64Def(item, 0);
    }

    private static long ParseDelphiInt64Def(string value, long fallback)
    {
        string text = TrimDelphiWhitespace(value);
        if (text.Length == 0) return fallback;

        // SysUtils.StrToInt64Def accepts Delphi's dollar-prefixed hexadecimal form.
        // Preserve the underlying 64-bit bit pattern for values above Int64.MaxValue.
        if (text[0] == '$')
        {
            return ulong.TryParse(text.AsSpan(1), NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out ulong hexadecimal)
                ? unchecked((long)hexadecimal)
                : fallback;
        }

        // The input has already received SysUtils.Trim semantics. Do not allow the
        // broader Unicode whitespace accepted by .NET's integer parser to consume NBSP.
        return long.TryParse(text, NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out long parsed) ? parsed : fallback;
    }

    private static string TrimDelphiWhitespace(string value)
    {
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= ' ') start++;
        while (end >= start && value[end] <= ' ') end--;
        return start == 0 && end == value.Length - 1
            ? value
            : value.Substring(start, end - start + 1);
    }
}

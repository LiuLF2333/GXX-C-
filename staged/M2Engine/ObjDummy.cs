using System;
using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// C# port of the first-party Delphi TDummyObject behavior.
///
/// Integration note: this gameplay unit depends on the M2Engine runtime types and globals
/// (TPlayObject/TBaseObject, map environments, item/magic/event types, plugin/NPC
/// managers and protocol constants). Those are being migrated separately; this file keeps
/// their original contract visible and deliberately does not replace engine calls with stubs.
/// </summary>
public partial class TDummyObject : TPlayObject
{
    /// <summary>Last successful direction selected by TAnimalObject's near-run heuristic.</summary>
    public byte m_btLastDir;
    public bool m_boStart;
    public bool m_boInitialized;
    public IList m_NotCanPickItemList = new ArrayList();
    public uint m_dwStartPickItemTick;
    public uint m_dwAskTick;
    public int m_nAutoGotoX;
    public int m_nAutoGotoY;
    public bool m_boAutoUseMagic;
    public ushort m_wAutoUseMagicID;
    public uint m_dwAutoUseMagicTime;
    public uint m_dwAutoUseMagicTick;
    public DummyObjectConfiguration Configuration { get; private set; }
    public IDummyInventoryRuntime InventoryRuntime { get; private set; }
    public IDummyMapRuntime MapRuntime { get; private set; }
    public IDummyNpcRuntime NpcRuntime { get; private set; }
    public IDummyPluginRuntime PluginRuntime { get; private set; }

    // TBaseObject may be outside a map; a live dummy operation requires the
    // environment installed by its constructor or the current M2 map host.
    private TDummyMapEnvironment RequiredMapEnvironment => m_PEnvir
        ?? throw new InvalidOperationException("TDummyObject requires a live map environment.");

    public TDummyObject(string characterName, IObjectRuntime objectRuntime, IPlayObjectRuntime playRuntime,
        DummyObjectConfiguration configuration, IDummyInventoryRuntime inventoryRuntime, IDummyMapRuntime mapRuntime,
        IDummyNpcRuntime npcRuntime, IDummyPluginRuntime pluginRuntime)
        : base(characterName, objectRuntime, playRuntime)
    {
        InitializeDummyState(configuration, inventoryRuntime, mapRuntime, npcRuntime, pluginRuntime);
    }

    /// <summary>
    /// Creates a dummy with its engine-owned combat operations bound up front.
    /// The legacy constructor remains available for hosts that bind later via
    /// <see cref="TPlayObject.BindPlayCombatRuntime"/>.
    /// </summary>
    public TDummyObject(string characterName, IObjectRuntime objectRuntime, IPlayObjectRuntime playRuntime,
        DummyObjectConfiguration configuration, IDummyInventoryRuntime inventoryRuntime, IDummyMapRuntime mapRuntime,
        IDummyNpcRuntime npcRuntime, IDummyPluginRuntime pluginRuntime, IPlayCombatRuntime combatRuntime)
        : base(characterName, objectRuntime, playRuntime, combatRuntime)
    {
        InitializeDummyState(configuration, inventoryRuntime, mapRuntime, npcRuntime, pluginRuntime);
    }

    [MemberNotNull(nameof(Configuration), nameof(InventoryRuntime), nameof(MapRuntime), nameof(NpcRuntime), nameof(PluginRuntime))]
    private void InitializeDummyState(DummyObjectConfiguration configuration, IDummyInventoryRuntime inventoryRuntime,
        IDummyMapRuntime mapRuntime, IDummyNpcRuntime npcRuntime, IDummyPluginRuntime pluginRuntime)
    {
        Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        InventoryRuntime = inventoryRuntime ?? throw new ArgumentNullException(nameof(inventoryRuntime));
        MapRuntime = mapRuntime ?? throw new ArgumentNullException(nameof(mapRuntime));
        NpcRuntime = npcRuntime ?? throw new ArgumentNullException(nameof(npcRuntime));
        PluginRuntime = pluginRuntime ?? throw new ArgumentNullException(nameof(pluginRuntime));
        m_PEnvir = new TDummyMapEnvironment(MapRuntime);
        m_nSocket = 0;
        m_nGSocketIdx = -1;
        m_nGateIdx = -1;
        m_boInitialized = false;
        m_boDummyObject = true;
        m_nSoftVersionDate = CLIENT_VERSION_NUMBER;
        m_boLoginNoticeOK = true;
        m_boStart = false;
        m_dwAskTick = Runtime.TickCount;
        m_nAutoGotoX = -1;
        m_nAutoGotoY = -1;
        m_boAutoUseMagic = false;
        m_wAutoUseMagicID = 0;
        m_dwAutoUseMagicTime = 0;
        m_dwAutoUseMagicTick = Runtime.TickCount;
    }

    public override void OnSpaceMove()
    {
        m_nAutoGotoX = -1;
        m_nAutoGotoY = -1;
    }

    public override bool StartPickUpItem(bool IsPickPlayDropItem, bool IsPickPlayScatterItem,
        uint PickScatterToPickTime, bool MoveToItem = true)
    {
        bool result = false;
        if (m_boDeath || m_boGhost || !InventoryRuntime.IsEnoughBag(this))
        {
            m_SelItemObject = null;
            m_PickUpItemFailList.Clear();
            return false;
        }

        if (m_SelItemObject != null && CheckItemExists(m_SelItemObject) != m_SelItemObject)
            m_SelItemObject = null;
        if (m_SelItemObject != null && m_SelItemObject.IsGhost)
            m_SelItemObject = null;

        if (m_SelItemObject != null)
        {
            ItemObject selectedItem = m_SelItemObject;
            switch (DummyPickupTargetPolicy.Select(MoveToItem,
                m_nCurrX == selectedItem.MapX && m_nCurrY == selectedItem.MapY))
            {
                case DummyPickupTargetAction.MoveToItem:
                    // Delphi only moves toward a selected item when MoveToItem is
                    // requested. A false value skips this branch and reselects below.
                    int walkTime = DummyWalkTime();
                    TBaseObject? blockingObject = RequiredMapEnvironment.GetMovingObjectEx(this,
                        selectedItem.MapX, selectedItem.MapY, true);
                    if (blockingObject != null)
                    {
                        m_SelItemObject = null;
                        SetTargetCreat(blockingObject);
                        m_boTarget = true;
                        m_PickUpItemFailList.Clear();
                    }
                    else if (Elapsed(Runtime.TickCount, m_dwMoveTimeTick) > (uint)walkTime)
                    {
                        if (!GotoNextOne(selectedItem.MapX, selectedItem.MapY, true))
                            m_SelItemObject = null;
                        else
                            return true;
                    }
                    break;
                case DummyPickupTargetAction.PickUp:
                    if (DoPickUpItem(m_nCurrX, m_nCurrY, m_SelItemObject, false, false))
                    {
                        m_SelItemObject = null;
                        return true;
                    }
                    m_PickUpItemFailList.Add(m_SelItemObject);
                    m_SelItemObject = null;
                    break;
                case DummyPickupTargetAction.Reselect:
                    break;
            }
        }

        m_SelItemObject = FindPriorityPickUpItem(IsPickPlayDropItem,
            IsPickPlayScatterItem, PickScatterToPickTime);
        result = m_SelItemObject != null;
        if (!result)
        {
            m_SelItemObject = FindPickUpItem(IsPickPlayDropItem,
                IsPickPlayScatterItem, PickScatterToPickTime);
            result = m_SelItemObject != null;
        }
        return result;
    }

    public void Start()
    {
        if (m_boStart) return;
        m_boStart = true;
        m_nScriptGotoCount = 0;
        NpcRuntime.GotoLabel(this, "@DummyStart", false);
    }

    public void Stop()
    {
        if (!m_boStart) return;
        m_boStart = false;
        m_nAutoGotoX = m_nAutoGotoY = -1;
        m_nScriptGotoCount = 0;
        NpcRuntime.GotoLabel(this, "@DummyStop", false);
    }

    public override string Ask()
    {
        if (m_SayList.Count == 0) return string.Empty;
        m_SayList.CustomSort(ObjLongWordSort_2);
        m_SayList.Objects[0] = (object)Runtime.TickCount;
        return m_SayList.Strings[0];
    }

    public override void Initialize()
    {
        if (m_boInitialized) return;
        m_boInitialized = true;
        for (int i = 0; i < m_MagicList.Count; i++)
        {
            pTUserMagic userMagic = (pTUserMagic)m_MagicList.Items[i];
            if (userMagic.MagicInfo is { } magicInfo &&
                userMagic.btLevel > magicInfo.TrainLevel.Length - 1)
                userMagic.btLevel = 0;
        }
        // The managed base owns these same map/status/luck operations. Keep its
        // existing runtime rather than introducing a second environment binding.
        base.Initialize();
    }

    public override bool IsProperTarget(TBaseObject? BaseObject)
    {
        if (BaseObject is null || !base.IsProperTarget(BaseObject)) return false;
        if (BaseObject == this) return false;
        if (BaseObject.m_btRaceServer == RC_PLAYOBJECT && BaseObject.InSafeZone) return false;
        if (BaseObject.m_Master == this || BaseObject.Master == this) return false;
        if (BaseObject.m_btRaceServer >= RC_NPC && BaseObject.m_btRaceServer <= RC_ANIMAL) return false;
        if (BaseObject.m_btRaceServer == RC_ARCHERGUARD && BaseObject.m_LastHiter != this) return false;
        if (m_btAttatckMode != HAM_GUILD && (BaseObject.m_btRaceServer == 110 || BaseObject.m_btRaceServer == 111))
            return false;
        return true;
    }

    private static byte NextDirClockwise(byte dir) => dir switch
    {
        DR_UP => DR_UPRIGHT, DR_UPRIGHT => DR_RIGHT, DR_RIGHT => DR_DOWNRIGHT,
        DR_DOWNRIGHT => DR_DOWN, DR_DOWN => DR_DOWNLEFT, DR_DOWNLEFT => DR_LEFT,
        DR_LEFT => DR_UPLEFT, DR_UPLEFT => DR_UP, _ => DR_UP
    };

    private static byte NextDirAntiClockwise(byte dir) => dir switch
    {
        DR_UP => DR_UPLEFT, DR_UPRIGHT => DR_UP, DR_RIGHT => DR_UPRIGHT,
        DR_DOWNRIGHT => DR_RIGHT, DR_DOWN => DR_DOWNRIGHT, DR_DOWNLEFT => DR_DOWN,
        DR_LEFT => DR_DOWNLEFT, DR_UPLEFT => DR_LEFT, _ => DR_UP
    };

    /// <summary>Ports TSmartObject.GotoNextOne's direct-step and near-route behavior.</summary>
    public bool GotoNextOne(int targetX, int targetY, bool run)
    {
        if (targetX == m_nCurrX && targetY == m_nCurrY) return true;

        bool result = false;
        if (Math.Abs(targetX - m_nCurrX) <= 2 && Math.Abs(targetY - m_nCurrY) <= 2)
        {
            if (Math.Abs(targetX - m_nCurrX) <= 1 && Math.Abs(targetY - m_nCurrY) <= 1)
                result = WalkToNext(targetX, targetY);
            else
                result = run ? RunToNext(targetX, targetY) : WalkToNext(targetX, targetY);
        }

        if (!result)
        {
            if (run)
            {
                if (GotoNearRuntoXY(targetX, targetY, out int stepX, out int stepY))
                {
                    if ((targetX != stepX || targetY != stepY) &&
                        GotoNearRuntoXY(stepX, stepY, targetX, targetY, out int nextX, out int nextY))
                    {
                        byte firstDirection = GetNextDirection(m_nCurrX, m_nCurrY, stepX, stepY);
                        byte nextDirection = GetNextDirection(stepX, stepY, nextX, nextY);
                        if (M2ShareHelpers.GetDifferenceDirection(firstDirection) == nextDirection)
                        {
                            m_dwMoveTimeTick = Runtime.TickCount;
                            return false;
                        }
                    }

                    result = Math.Abs(m_nCurrX - stepX) > 1 || Math.Abs(m_nCurrY - stepY) > 1
                        ? RunToNext(stepX, stepY)
                        : WalkToNext(stepX, stepY);
                }
            }
            else if (GotoNearGotoXY(targetX, targetY, out int stepX, out int stepY))
            {
                result = WalkToNext(stepX, stepY);
            }
        }

        LastRunPosAttackCount = 0;
        return result;
    }

    /// <summary>Ports the one-source-coordinate overload in TAnimalObject.</summary>
    public bool GotoNearRuntoXY(int destinationX, int destinationY, out int targetX, out int targetY)
        => GotoNearRuntoXY(m_nCurrX, m_nCurrY, destinationX, destinationY, out targetX, out targetY);

    /// <summary>Ports the explicit-source overload used by route reversal detection.</summary>
    public bool GotoNearRuntoXY(int sourceX, int sourceY, int destinationX, int destinationY,
        out int targetX, out int targetY)
        => DummyPathMovementPolicy.TryFindRunPoint(sourceX, sourceY, destinationX, destinationY,
            ref m_btLastDir,
            (fromX, fromY, toX, toY) => Runtime.CanRun(this, fromX, fromY, toX, toY),
            out targetX, out targetY);

    /// <summary>Ports TAnimalObject.GotoNearGotoXY using the active map runtime's adjacent-cell test.</summary>
    public bool GotoNearGotoXY(int destinationX, int destinationY, out int targetX, out int targetY)
        => DummyPathMovementPolicy.TryFindWalkPoint(m_nCurrX, m_nCurrY, destinationX, destinationY,
            (fromX, fromY, toX, toY) => Runtime.CanWalk(this, toX, toY, allowOccupied: false),
            out targetX, out targetY);

    // The old path-array walker is commented out in the Delphi source; preserve that behavior.
    public bool GotoPath() => false;

    public override bool WalkToNext(int nX, int nY)
    {
        bool result = base.WalkToNext(nX, nY);
        m_dwMoveTimeTick = Runtime.TickCount;
        return result;
    }

    public override bool RunToNext(int nX, int nY)
    {
        bool result = (m_boDuanJin || m_boCobwebWindingStatus)
            ? WalkToNext(nX, nY)
            : base.RunToNext(nX, nY);
        m_dwMoveTimeTick = Runtime.TickCount;
        return result;
    }

    private int DummyWalkTime() => m_btJob switch
    {
        0 => Configuration.WarriorWalkTime,
        1 => Configuration.WizardWalkTime,
        2 => Configuration.TaoistWalkTime,
        _ => DummyObjectConfiguration.DefaultWarriorWalkTime
    };

    public override void Wondering()
    {
        bool GetPoint(int index, out int x, out int y)
        {
            x = m_nCurrX;
            y = m_nCurrY;
            int[] checkSteps = { 2, 4, 6 };
            if (index < 0 || index >= checkSteps.Length) index = 0;
            int range = checkSteps[index];
            for (int i = range; i >= range - 1; --i)
            {
                if (RequiredMapEnvironment.GetNextPosition(m_nCurrX, m_nCurrY, m_btDirection, i, out int mx, out int my)
                    && CanMove(mx, my, false))
                { x = mx; y = my; return true; }
            }

            bool clockwise = Random.Shared.Next(2) == 0;
            byte dir = m_btDirection;
            for (int count = 0; count < 8; count++)
            {
                dir = clockwise ? NextDirClockwise(dir) : NextDirAntiClockwise(dir);
                for (int i = range; i >= range - 1; --i)
                {
                    if (RequiredMapEnvironment.GetNextPosition(m_nCurrX, m_nCurrY, dir, i, out int mx, out int my)
                        && CanMove(mx, my, false))
                    { x = mx; y = my; return true; }
                }
            }
            return false;
        }

        if (!(m_boStart && m_TargetCret == null && !m_boGhost && !m_boDeath && !m_boFixedHideMode
              && !m_boStoneMode && !m_boShopStall && CanMove())) return;
        if (m_boAutoPickUpItem && StartPickUpItem(true, true, 0))
        {
            m_nMoveIndex = -1;
            Array.Resize(ref m_MovePath, 0);
            return;
        }
        if (Elapsed(Runtime.TickCount, m_dwMoveTimeTick) <= (uint)DummyWalkTime()) return;

        for (int index = 0; index < 3; index++)
        {
            if (!GetPoint(index, out int x, out int y)) continue;
            if (Math.Abs(x - m_nCurrX) > 2 || Math.Abs(y - m_nCurrY) > 2)
            {
                SetTargetXY(x, y);
                RunToTargetXY();
                m_dwMoveTimeTick = Runtime.TickCount;
                return;
            }
        }
    }

    public override void Run()
    {
        if (m_OPEnvir != m_PEnvir)
        {
            m_OPEnvir = m_PEnvir;
            m_nMoveIndex = -1;
            Array.Resize(ref m_MovePath, 0);
            m_nMoveSameCount = 0;
            m_nOLastDir = m_nLastDir = -1;
            m_nAutoGotoX = m_nAutoGotoY = -1;
        }

        ClearAutoGotoTargetIfReached();

        int walkTime = DummyWalkTime();
        if (m_nAutoGotoX >= 0 && ActiveForMovement() && Elapsed(Runtime.TickCount, m_dwMoveTimeTick) > (uint)walkTime)
        {
            int newX, newY;
            if (Random.Shared.Next(10) == 0 ||
                (Math.Abs(m_nAutoGotoX - m_nCurrX) <= 1 && Math.Abs(m_nAutoGotoY - m_nCurrY) <= 1))
            {
                if (GotoNearGotoXY(m_nAutoGotoX, m_nAutoGotoY, out newX, out newY))
                {
                    WalkTo(GetNextDirection(m_nCurrX, m_nCurrY, newX, newY), false);
                    m_dwMoveTimeTick = Runtime.TickCount;
                }
            }
            else if (GotoNearRuntoXY(m_nAutoGotoX, m_nAutoGotoY, out newX, out newY))
            {
                byte dir1 = GetNextDirection(m_nCurrX, m_nCurrY, newX, newY);
                if ((m_nAutoGotoX != newX || m_nAutoGotoY != newY) &&
                    GotoNearRuntoXY(newX, newY, m_nAutoGotoX, m_nAutoGotoY, out int tempX, out int tempY))
                {
                    byte dir2 = GetNextDirection(newX, newY, tempX, tempY);
                    if (M2ShareHelpers.GetDifferenceDirection(dir1) == dir2)
                    { m_dwMoveTimeTick = Runtime.TickCount; return; }
                }
                if (Math.Abs(m_nCurrX - newX) > 1 || Math.Abs(m_nCurrY - newY) > 1)
                    RunTo(dir1, false);
                else
                    WalkTo(dir1, false);
                m_dwMoveTimeTick = Runtime.TickCount;
            }
        }

        if (m_boStart && ActiveForMovement())
        {
            bool pluginHandled = false;
            PluginRuntime.HookRunBegin(this, ref pluginHandled);
            if (pluginHandled) { base.Run(); return; }

            if (m_TargetCret != null && (m_TargetCret.m_boDeath || m_TargetCret.m_boGhost)) DelTargetCreat();
            if (!IsProperTarget(m_TargetCret)) DelTargetCreat();
            if (m_TargetCret != null && !m_boStart) DelTargetCreat();

            bool inSafe = InSafeZone;
            if (m_TargetCret != null && inSafe && m_TargetCret.m_btRaceServer == RC_PLAYOBJECT) DelTargetCreat();
            if (m_TargetCret != null && inSafe && m_TargetCret.Master != null &&
                m_TargetCret.Master.m_btRaceServer == RC_PLAYOBJECT) DelTargetCreat();

            if (m_TargetCret == null) SearchTarget();
            else if (Elapsed(Runtime.TickCount, m_dwSearchTargetTick) > 1000 &&
                     (m_TargetCret == null || Elapsed(Runtime.TickCount, m_dwStruckTick) > 5000))
            {
                // This is the nonempty-target branch. Keep that invariant
                // explicit without inventing a replacement target.
                TBaseObject currentTarget = m_TargetCret
                    ?? throw new InvalidOperationException("Timed dummy target search requires a current target.");
                bool keepPlayerTarget = currentTarget.m_btRaceServer == RC_PLAYOBJECT &&
                    currentTarget.m_LastHiter == this && m_PEnvir?.IsSameMap(currentTarget.m_PEnvir) == true &&
                    Math.Abs(currentTarget.m_nCurrX - m_nCurrX) <= m_nViewRange &&
                    Math.Abs(currentTarget.m_nCurrY - m_nCurrY) <= m_nViewRange;
                if (!keepPlayerTarget) SearchTarget();
                if (m_TargetCret != null && m_TargetCret.Master != null && m_PEnvir?.IsSameMap(m_TargetCret.Master.m_PEnvir) == true &&
                    Math.Abs(m_TargetCret.Master.m_nCurrX - m_nCurrX) <= m_nViewRange &&
                    Math.Abs(m_TargetCret.Master.m_nCurrY - m_nCurrY) <= m_nViewRange)
                    SetTargetCreat(m_TargetCret.Master);
            }

            if (m_TargetCret != null)
            {
                int selectMagic = SelectMagic();
                if (m_MovePath.Length > 0)
                {
                    if (Elapsed(Runtime.TickCount, m_dwMoveTimeTick) > (uint)walkTime)
                    {
                        if (!(m_btJob == 2 && Math.Abs(m_nCurrX - m_TargetCret.m_nCurrX) <= Configuration.MagicAttackRange &&
                              Math.Abs(m_nCurrY - m_TargetCret.m_nCurrY) <= Configuration.MagicAttackRange &&
                              Random.Shared.Next(4) != 0) && GotoNext())
                        { base.Run(); m_dwMoveTimeTick = Runtime.TickCount; return; }
                    }
                    else { base.Run(); return; }
                }

                if (m_boAutoPickUpItem && StartPickUpItem(true, true, 0))
                {
                    m_nMoveIndex = -1;
                    Array.Resize(ref m_MovePath, 0);
                    m_nAutoGotoX = m_nAutoGotoY = -1;
                    base.Run();
                    return;
                }

                if (m_nRunAttackRate > 0 && Random.Shared.Next(m_nRunAttackRate) == 0 &&
                    Elapsed(Runtime.TickCount, m_dwMoveTimeTick) > (uint)walkTime)
                {
                    int range = m_btJob == 0 ? 1 : 5;
                    if (Math.Abs(m_nCurrX - m_TargetCret.m_nCurrX) <= range &&
                        Math.Abs(m_nCurrY - m_TargetCret.m_nCurrY) <= range)
                    {
                        byte dir = GetNextDirection(m_TargetCret.m_nCurrX, m_TargetCret.m_nCurrY, m_nCurrX, m_nCurrY);
                        dir = (byte)((dir + (Random.Shared.Next(2) == 0 ? 1 : 7)) % 8);
                        RequiredMapEnvironment.GetNextPosition(m_TargetCret.m_nCurrX, m_TargetCret.m_nCurrY, dir, range, out int x, out int y);
                        if ((x != m_nCurrX || y != m_nCurrY) && RequiredMapEnvironment.CanWalk(x, y, false))
                        {
                            SetTargetXY(x, y);
                            if (range == 1) GotoTargetXY(); else RunToTargetXY();
                            m_dwMoveTimeTick = Runtime.TickCount;
                            return;
                        }
                    }
                }
                AttackFlow attackFlow = TryAttackTarget(selectMagic, walkTime);
                if (attackFlow == AttackFlow.ImmediateExit) return;
                if (attackFlow == AttackFlow.BaseAndExit) { base.Run(); return; }
            }
            else if (m_boAutoUseMagic && m_wAutoUseMagicID > 0 &&
                     Elapsed(Runtime.TickCount, m_dwAutoUseMagicTick) >= m_dwAutoUseMagicTime * 1000u)
            {
                if (CanAutoUseMagic())
                {
                    m_TargetCret = this;
                    StartAttack(m_wAutoUseMagicID);
                    m_TargetCret = null;
                    if (m_wAutoUseMagicID < m_SkillUseTick.Length) m_SkillUseTick[m_wAutoUseMagicID] = Runtime.TickCount;
                    m_dwAutoUseMagicTick = Runtime.TickCount;
                }
            }
        }
        else if (!m_boGhost && !m_boDeath && !m_boFixedHideMode && !m_boStoneMode && !m_boShopStall &&
                 m_boAutoUseMagic && m_wAutoUseMagicID > 0 &&
                 Elapsed(Runtime.TickCount, m_dwAutoUseMagicTick) >= m_dwAutoUseMagicTime * 1000u && CanAutoUseMagic())
        {
            m_TargetCret = this;
            StartAttack(m_wAutoUseMagicID);
            m_TargetCret = null;
            if (m_wAutoUseMagicID < m_SkillUseTick.Length) m_SkillUseTick[m_wAutoUseMagicID] = Runtime.TickCount;
            m_dwAutoUseMagicTick = Runtime.TickCount;
        }

        PluginRuntime.HookRunEnd(this);
        Wondering();
        base.Run();
    }

    private bool ActiveForMovement() => !m_boGhost && !m_boDeath && !m_boFixedHideMode &&
        !m_boStoneMode && !m_boShopStall && CanMove();

    private enum AttackFlow
    {
        Continue,
        ImmediateExit,
        BaseAndExit
    }

    private AttackFlow TryAttackTarget(int selectMagic, int walkTime)
    {
        if (m_TargetCret == null) return AttackFlow.Continue;
        if (m_btJob < 0 || m_btJob > 2) return AttackFlow.Continue;
        int attackTime = m_btJob switch
        {
            0 => Configuration.WarriorAttackTime,
            1 => Configuration.WizardAttackTime,
            _ => Configuration.TaoistAttackTime
        };
        attackTime = Math.Max(0, attackTime - Configuration.AttackSpeedDecreaseInterval * m_nHitSpeed);
        if (TickDiff(m_dwHitTick, Runtime.TickCount) <= (uint)attackTime) return AttackFlow.Continue;
        m_dwHitTick = Runtime.TickCount;

        if (m_btJob == 0)
        {
            if (TryHeroJointAttack()) return AttackFlow.ImmediateExit;
            if (selectMagic != -1 && ActThink(selectMagic)) return AttackFlow.BaseAndExit;
        }
        else
        {
            // Mage and Taoist execute ActThink before movement and hero cooperation.
            if (ActThink(selectMagic)) return AttackFlow.BaseAndExit;

            if (m_MovePath.Length == 0 && Elapsed(Runtime.TickCount, m_dwMoveTimeTick) > (uint)walkTime)
            {
                if (Math.Abs(m_nCurrX - m_TargetCret.m_nCurrX) > Configuration.MagicAttackRange ||
                    Math.Abs(m_nCurrY - m_TargetCret.m_nCurrY) > Configuration.MagicAttackRange)
                {
                    byte dir = GetNextDirection(m_TargetCret.m_nCurrX, m_TargetCret.m_nCurrY, m_nCurrX, m_nCurrY);
                    RequiredMapEnvironment.GetNextPosition(m_TargetCret.m_nCurrX, m_TargetCret.m_nCurrY, dir,
                        Configuration.MagicAttackRange - 1, out int x, out int y);
                    if ((x != m_nCurrX || y != m_nCurrY) && RequiredMapEnvironment.CanWalk(x, y, false))
                    {
                        SetTargetXY(x, y);
                        RunToTargetXY();
                        m_dwMoveTimeTick = Runtime.TickCount;
                        return AttackFlow.ImmediateExit;
                    }
                }
                else if (m_btJob == 1 && m_TargetCret.m_btRaceServer != RC_PLAYOBJECT &&
                         Random.Shared.Next(20) == 0 && TryMoveToOwnedFire())
                {
                    return AttackFlow.ImmediateExit;
                }
            }

            if (TryHeroJointAttack()) return AttackFlow.ImmediateExit;
        }

        // ActThink and hero-joint callbacks can clear or replace the target;
        // Delphi re-checks m_TargetCret at each job's StartAttack call site.
        if (m_TargetCret != null && StartAttack(selectMagic))
        {
            if (selectMagic >= 0 && selectMagic < m_SkillUseTick.Length)
                m_SkillUseTick[selectMagic] = Runtime.TickCount;
        }
        return AttackFlow.Continue;
    }

    private new bool TryHeroJointAttack() => base.TryHeroJointAttack();

    private bool TryMoveToOwnedFire()
    {
        TBaseObject target = m_TargetCret
            ?? throw new InvalidOperationException("Dummy fire positioning requires a current target.");
        for (int count = 0; count <= 7; count++)
        {
            byte dir = (byte)((GetNextDirection(target.m_nCurrX, target.m_nCurrY,
                m_nCurrX, m_nCurrY) + count) % 8);
            for (int range = 3; range <= 6; range++)
            {
                RequiredMapEnvironment.GetNextPosition(target.m_nCurrX, target.m_nCurrY, dir, range, out int x, out int y);
                TGameEvent? gameEvent = RequiredMapEnvironment.GetEvent(x, y);
                if (gameEvent == null || gameEvent.m_nEventType != ET_FIRE || gameEvent.m_OwnBaseObject != this) continue;
                if ((x == m_nCurrX && y == m_nCurrY) || !RequiredMapEnvironment.CanWalk(x, y, false)) continue;
                SetTargetXY(x, y);
                if (Math.Abs(x - m_nCurrX) > 2 || Math.Abs(y - m_nCurrY) > 2) RunToTargetXY();
                else GotoTargetXY();
                m_dwMoveTimeTick = Runtime.TickCount;
                return true;
            }
        }
        return false;
    }

    public override bool Walk(int nIdent)
    {
        if (nIdent == RM_RUN)
        {
            m_nScriptGotoCount = 0;
            NpcRuntime.GotoLabel(this, "@Run", false);
        }
        else if (nIdent == RM_WALK)
        {
            m_nScriptGotoCount = 0;
            NpcRuntime.GotoLabel(this, "@Walk", false);
        }
        bool result = base.Walk(nIdent);
        m_dwMoveTimeTick = Runtime.TickCount;
        return result;
    }

    private bool CanAutoUseMagic()
    {
        if (!AllowUseMagic(m_wAutoUseMagicID)) return false;
        uint now = Runtime.TickCount;
        ushort id = m_wAutoUseMagicID;
        if (id == 75)
        {
            if (m_MagicSuperShiledSkill != null && Elapsed(now, m_dwLastSuperShiledTimeTick) >= GetMagicCD(SKILL_75))
            { m_dwLastSuperShiledTimeTick = now; OpenSuperShiled(); }
            return false;
        }
        if (id == SKILL_56)
        {
            if (Elapsed(now, m_SkillUseTick[SKILL_56]) >= GetMagicCD(SKILL_56))
            { AllowSWordHitSkill(); return true; }
            return false;
        }
        if (id == 26)
        {
            if (Elapsed(now, m_SkillUseTick[26]) >= GetMagicCD(SKILL_FIRESWORD))
            { if (!m_boFireHitSkill) AllowFireHitSkill(); return true; }
            return false;
        }
        if (id == 42)
        {
            if (Elapsed(now, m_SkillUseTick[42]) >= GetMagicCD(SKILL_42))
            { if (!m_bo42Skill) Allow42HitSkill(); return true; }
            return false;
        }
        if (id == 66)
        {
            if (Elapsed(now, m_SkillUseTick[66]) >= GetMagicCD(SKILL_66))
            { if (!m_bo66Skill) Allow66HitSkill(null); return true; }
            return false;
        }
        if (id == 113)
        {
            if (Elapsed(now, m_SkillUseTick[113]) >= GetMagicCD(SKILL_113))
            { if (!m_bo113Skill) Allow113HitSkill(); return true; }
            return false;
        }
        if (id == 115)
        {
            if (Elapsed(now, m_SkillUseTick[115]) > GetMagicCD(SKILL_115))
            { if (!m_bo115Skill) Allow115HitSkill(); return true; }
            return false;
        }
        if (id == SKILL_MOOTEBO) return Elapsed(now, m_SkillUseTick[SKILL_MOOTEBO]) > 10_000;
        if (id == SKILL_114) return Elapsed(now, m_SkillUseTick[SKILL_114]) > GetMagicCD(SKILL_114);
        if (id == 40)
        { if (!m_boCrsHitkill) SkillCrsOnOff(true); return true; }
        if (id == 39) return Elapsed(now, m_SkillUseTick[39]) > GetMagicCD(SKILL_GROUPDEDING);
        if (id == 25)
        { if (!m_boUseHalfMoon) HalfMoonOnOff(true); return true; }
        if (id >= CUSTOM_MAGIC_START_ID && id <= CUSTOM_MAGIC_START_ID + CUSTOM_MAGIC_COUNT) return true;
        return true;
    }

    private static uint Elapsed(uint now, uint then) => unchecked(now - then);


    // ObjDummy.Run clears an auto-navigation target as soon as the dummy reaches it.
    private void ClearAutoGotoTargetIfReached()
    {
        if (m_nAutoGotoX >= 0 && m_nAutoGotoX == m_nCurrX && m_nAutoGotoY == m_nCurrY)
        {
            m_nAutoGotoX = -1;
            m_nAutoGotoY = -1;
        }
    }

    // M2Share.tick_diff returns a LongWord/Cardinal. Preserve its wrap behavior
    // without reinterpreting elapsed values above Int32.MaxValue as negative.
    private static uint TickDiff(uint then, uint now) =>
        now >= then ? now - then : uint.MaxValue - then + now;
}

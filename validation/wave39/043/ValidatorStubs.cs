using System;
using System.Collections;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine
{
    public interface IPlayObjectRuntime
    {
    }

    public readonly record struct SmartMovePoint(int X, int Y);

    public sealed class DelphiStringList
    {
        public IList Objects { get; } = new ArrayList();
        public List<string> Strings { get; } = new();
        public int Count => Strings.Count;

        public void CustomSort(Func<DelphiStringList, int, int, int> compare)
        {
            ArgumentNullException.ThrowIfNull(compare);
        }
    }

    public sealed class DummyObjectList
    {
        private readonly List<object> _items = new();

        public DummyObjectList()
        {
            Items = new DummyObjectItems(_items);
        }

        public DummyObjectItems Items { get; }
        public int Count => _items.Count;
    }

    public sealed class DummyObjectItems
    {
        private readonly List<object> _items;

        internal DummyObjectItems(List<object> items)
        {
            _items = items;
        }

        public object this[int index]
        {
            get => _items[index];
            set => _items[index] = value;
        }
    }

    public sealed class ItemObject
    {
        public bool IsGhost { get; set; }
        public int MapX { get; set; }
        public int MapY { get; set; }
        public uint CanPickUpTick { get; set; }
        public object? DroppedBy { get; set; }
        public bool IsDeathDrop { get; set; }
    }

    public sealed class TGameEvent
    {
        public int m_nEventType;
        public TBaseObject? m_OwnBaseObject;
    }

    public static class M2ShareHelpers
    {
        public static int GetDifferenceDirection(byte direction) => direction switch
        {
            0 => 4, 1 => 5, 2 => 6, 3 => 7, 4 => 0, 5 => 1, 6 => 2, 7 => 3, _ => 4
        };

        public static byte GetNextDirection(int sourceX, int sourceY, int destinationX, int destinationY)
        {
            int x = Math.Sign((long)destinationX - sourceX);
            int y = Math.Sign((long)destinationY - sourceY);
            if (Math.Abs((long)sourceY - destinationY) > 2 &&
                sourceX >= destinationX - 1L && sourceX <= destinationX + 1L)
                x = 0;
            if (Math.Abs((long)sourceX - destinationX) > 2 &&
                sourceY > destinationY - 1L && sourceY <= destinationY + 1L)
                y = 0;

            return (x, y) switch
            {
                (0, -1) => 0, (1, -1) => 1, (1, 0) => 2, (1, 1) => 3,
                (0, 1) => 4, (-1, 1) => 5, (-1, 0) => 6, (-1, -1) => 7,
                _ => 4
            };
        }
    }

    public partial class TBaseObject
    {
        public interface IObjectRuntime
        {
            uint TickCount { get; set; }
            bool CanRun(TBaseObject actor, int sourceX, int sourceY, int destinationX, int destinationY);
            bool CanWalk(TBaseObject actor, int x, int y, bool allowOccupied);
        }

        public const byte RacePlayer = 0;
        public const byte RaceHero = 1;

        protected IObjectRuntime Runtime { get; }

        public int X { get; set; }
        public int Y { get; set; }
        public byte Direction { get; set; }
        public byte Race { get; set; }
        public TBaseObject? DirectMaster { get; set; }
        public int AttackMode { get; set; }
        public uint MoveTimeTick { get; set; }
        public short HitSpeed { get; set; }

        public TBaseObject? Master
        {
            get => DirectMaster;
            set => DirectMaster = value;
        }

        public bool InSafeZone { get; set; }
        public SmartMovePoint[] m_MovePath = Array.Empty<SmartMovePoint>();
        public DummyObjectList m_MagicList { get; } = new();
        public DelphiStringList m_SayList { get; } = new();
        public int m_nMoveIndex;
        public int m_nScriptGotoCount;
        public bool m_boDuanJin;
        public bool m_boCobwebWindingStatus;
        public int LastRunPosAttackCount;

        public TBaseObject(IObjectRuntime runtime)
        {
            Runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        }

        public virtual void OnSpaceMove()
        {
        }

        public virtual bool StartPickUpItem(bool isPickPlayDropItem, bool isPickPlayScatterItem,
            uint pickScatterToPickTime, bool moveToItem = true) => false;

        public virtual string Ask() => string.Empty;

        public virtual void Initialize()
        {
        }

        public virtual bool IsProperTarget(TBaseObject? baseObject) => baseObject is not null;

        public virtual bool WalkToNext(int nX, int nY) => false;

        public virtual bool RunToNext(int nX, int nY) => false;

        public virtual void Wondering()
        {
        }

        public virtual void Run()
        {
        }

        public virtual bool Walk(int nIdent) => false;

        public bool GotoNext() => false;

        public bool WalkTo(byte direction, bool run) => false;

        public bool RunTo(byte direction, bool run) => false;

        public void SetTargetCreat(TBaseObject target)
        {
            ArgumentNullException.ThrowIfNull(target);
            m_TargetCret = target;
        }

        public void DelTargetCreat()
        {
            m_TargetCret = null;
        }

        public void SetTargetXY(int x, int y)
        {
        }

        public bool GotoTargetXY() => false;

        public bool RunToTargetXY() => false;

        public bool CanMove() => true;

        public bool CanMove(int x, int y, bool allowOccupied) => true;

        public byte GetNextDirection(int fromX, int fromY, int toX, int toY) =>
            M2ShareHelpers.GetNextDirection(fromX, fromY, toX, toY);

        protected int ObjLongWordSort_2(DelphiStringList list, int index1, int index2) => 0;
    }

    public partial class TPlayObject : TBaseObject
    {
        public TPlayObject(string characterName, IObjectRuntime objectRuntime, IPlayObjectRuntime runtime)
            : base(objectRuntime)
        {
            ArgumentNullException.ThrowIfNull(characterName);
            PlayRuntime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        }

        public IPlayObjectRuntime PlayRuntime { get; }
        public bool IsGhost { get; set; }
    }

    namespace RecoveredSlices
    {
        public sealed class MapSceneAdapter
        {
            public bool TryGetNextPosition(int sourceX, int sourceY, int direction, int distance,
                out int x, out int y)
            {
                x = sourceX;
                y = sourceY;
                return false;
            }

            public object? GetMovingObject(TBaseObject seeker, int x, int y, bool excludeDead) => null;

            public object? GetEvent(int x, int y) => null;

            public bool CanWalk(int x, int y, bool allowOccupied) => false;
        }
    }
}

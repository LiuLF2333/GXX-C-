namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>One actor location and the relationship marker rendered by the caller.</summary>
// Delphi returns a PNearActorHintInfo into its dynamic array. Keep this record mutable so
// a Span returned by GetHintInfo can preserve caller writes through that pointer-like API.
public record struct NearActorHintInfo(int X, int Y, int FriendFlag);

/// <summary>Supplies the legacy 32-bit millisecond tick counter.</summary>
public interface INearActorHintClock
{
    uint TickCount { get; }
}

/// <summary>
/// Managed port of TNearActorHintEffectMgr. It stores hint coordinates and advances the
/// animation frame at 150 ms intervals. The original unit does not render, query the map,
/// or access the canvas; those responsibilities remain with its caller.
/// </summary>
public sealed class NearActorHintEffectManager
{
    public const uint FrameTickCount = 150;
    private const int InitialCapacity = 200;
    private const int CapacityGrowth = 50;

    private readonly INearActorHintClock _clock;
    private NearActorHintInfo[] _items = new NearActorHintInfo[InitialCapacity];
    private int _infoCount;
    private uint _hintEffectFrameCount;
    private uint _lastHintEffectTick;
    private uint _hintEffectFrameIndex;

    public NearActorHintEffectManager(INearActorHintClock clock)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public int InfoCount => _infoCount;
    public int LatestInfoIndex => _infoCount - 1;
    public int FrameIndex => unchecked((int)_hintEffectFrameIndex);

    /// <remarks>
    /// Delphi's source property uses a 32-bit DWORD here. ClearHint resets this to six, while
    /// construction leaves it at zero, which makes the first completed frame wrap immediately.
    /// </remarks>
    public uint FrameCount
    {
        get => _hintEffectFrameCount;
        set => _hintEffectFrameCount = value;
    }

    public void AddActorHint(int x, int y, int friendFlag)
    {
        if (_items.Length < _infoCount + 1)
            Array.Resize(ref _items, checked(_infoCount + CapacityGrowth));

        _items[_infoCount++] = new NearActorHintInfo(x, y, friendFlag);
    }

    public void DeleteLatestHint()
    {
        if (_infoCount > 0) _infoCount--;
    }

    /// <summary>Clears active hints and sets the source's six-frame animation interval.</summary>
    public void ClearHint()
    {
        _infoCount = 0;
        _hintEffectFrameCount = 6;
    }

    /// <summary>
    /// Advances at most one frame per call, matching the Delphi timer: elapsed intervals are
    /// not accumulated. Unsigned subtraction preserves DWORD tick-wrap behavior.
    /// </summary>
    public void FrameDrive()
    {
        uint currentTick = _clock.TickCount;
        if (_lastHintEffectTick == 0)
        {
            _lastHintEffectTick = currentTick;
            _hintEffectFrameIndex = 0;
            return;
        }

        if (unchecked(currentTick - _lastHintEffectTick) < FrameTickCount) return;

        _lastHintEffectTick = currentTick;
        _hintEffectFrameIndex++;
        if (_hintEffectFrameIndex >= _hintEffectFrameCount)
            _hintEffectFrameIndex = 0;
    }

    /// <summary>
    /// A negative index selects the latest active hint; an out-of-range nonnegative index
    /// and an empty collection return an empty span. The returned span aliases the active
    /// record, matching Delphi's PNearActorHintInfo. Use it immediately: a later AddActorHint
    /// may grow the backing array and invalidate the logical association with this manager.
    /// </summary>
    public Span<NearActorHintInfo> GetHintInfo(int index)
    {
        if (_infoCount == 0) return Span<NearActorHintInfo>.Empty;
        if (index < 0) index = _infoCount - 1;
        if (index >= _infoCount) return Span<NearActorHintInfo>.Empty;
        return _items.AsSpan(index, 1);
    }

    /// <summary>Updates an active entry when the caller needs Delphi pointer-like mutation.</summary>
    public bool TrySetHintInfo(int index, NearActorHintInfo value)
    {
        if (index < 0) index = _infoCount - 1;
        if ((uint)index >= (uint)_infoCount) return false;
        _items[index] = value;
        return true;
    }
}

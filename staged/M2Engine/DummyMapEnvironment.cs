namespace GameOfGeeM2.CSharp.M2Engine;

public interface IDummyMapRuntime
{
    bool GetNextPosition(int sourceX, int sourceY, int direction, int distance, out int x, out int y);
    TBaseObject? GetMovingObjectEx(TBaseObject seeker, int x, int y, bool excludeDead);
    TGameEvent? GetEvent(int x, int y);
    TBaseObject? SearchTarget(TDummyObject dummy);
    bool CanWalk(int x, int y, bool allowOccupied);
}

/// <summary>
/// Binds the dummy-object map contract to the decoded Delphi map and the live M2
/// scene.  <see cref="MapSceneAdapter"/> owns terrain/bounds and performs the
/// same edge checks as <c>TEnvirnoment.GetNextPosition</c>; the supplied target
/// callback owns mutable actor lists and the server's target rules.
/// </summary>
/// <remarks>
/// The adapter deliberately requires all live callbacks.  A missing callback
/// would turn a map lookup into an accidental empty world and hide an invalid
/// host binding.  Callback results are checked at this boundary so a host that
/// returns an unrelated object fails immediately instead of corrupting combat
/// state later.
/// </remarks>
public sealed class DummyMapRuntimeAdapter : IDummyMapRuntime
{
    private readonly RecoveredSlices.MapSceneAdapter _scene;
    private readonly Func<TDummyObject, TBaseObject?> _searchTarget;

    public DummyMapRuntimeAdapter(
        RecoveredSlices.MapSceneAdapter scene,
        Func<TDummyObject, TBaseObject?> searchTarget)
    {
        _scene = scene ?? throw new ArgumentNullException(nameof(scene));
        _searchTarget = searchTarget ?? throw new ArgumentNullException(nameof(searchTarget));
    }

    public bool GetNextPosition(int sourceX, int sourceY, int direction, int distance,
        out int x, out int y)
        => _scene.TryGetNextPosition(sourceX, sourceY, direction, distance, out x, out y);

    public TBaseObject? GetMovingObjectEx(TBaseObject seeker, int x, int y, bool excludeDead)
    {
        ArgumentNullException.ThrowIfNull(seeker);
        object? result = _scene.GetMovingObject(seeker, x, y, excludeDead);
        return result switch
        {
            null => null,
            TBaseObject actor => actor,
            _ => throw new InvalidOperationException(
                $"Map moving-object callback returned {result.GetType().FullName}; expected {nameof(TBaseObject)}.")
        };
    }

    public TGameEvent? GetEvent(int x, int y)
    {
        object? result = _scene.GetEvent(x, y);
        return result switch
        {
            null => null,
            TGameEvent gameEvent => gameEvent,
            _ => throw new InvalidOperationException(
                $"Map event callback returned {result.GetType().FullName}; expected {nameof(TGameEvent)}.")
        };
    }

    public TBaseObject? SearchTarget(TDummyObject dummy)
    {
        ArgumentNullException.ThrowIfNull(dummy);
        return _searchTarget(dummy);
    }

    public bool CanWalk(int x, int y, bool allowOccupied)
        => _scene.CanWalk(x, y, allowOccupied);
}

public sealed class TDummyMapEnvironment
{
    private readonly IDummyMapRuntime _runtime;
    public TDummyMapEnvironment(IDummyMapRuntime runtime) => _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    /// <summary>
    /// Wrappers are cheap and may be created per actor.  Map checks must compare
    /// the underlying map runtime, not wrapper references, to preserve Delphi's
    /// shared-environment identity semantics.
    /// </summary>
    public bool IsSameMap(TDummyMapEnvironment? other) => other is not null && ReferenceEquals(_runtime, other._runtime);
    public bool GetNextPosition(int sourceX, int sourceY, int direction, int distance, out int x, out int y) => _runtime.GetNextPosition(sourceX, sourceY, direction, distance, out x, out y);
    public TBaseObject? GetMovingObjectEx(TBaseObject seeker, int x, int y, bool excludeDead) => _runtime.GetMovingObjectEx(seeker, x, y, excludeDead);
    public TGameEvent? GetEvent(int x, int y) => _runtime.GetEvent(x, y);
    public bool CanWalk(int x, int y, bool allowOccupied) => _runtime.CanWalk(x, y, allowOccupied);
    public TBaseObject? SearchTarget(TDummyObject dummy) => _runtime.SearchTarget(dummy);
}

public partial class TBaseObject
{
    public TDummyMapEnvironment? m_PEnvir { get; set; }
}

public partial class TDummyObject
{
    public TDummyMapEnvironment? m_OPEnvir;
    private void SearchTarget()
    {
        // A live map is allowed to return no target.  The previous null
        // coalescing expression treated that normal result as a missing map
        // environment and threw from the dummy's idle/search loop.  Keep the
        // environment guard separate so a valid "no target" search remains a
        // no-op.  TAnimalObject.SearchTarget only calls SetTargetCreat when it
        // finds a candidate; timed re-searches therefore retain their current
        // target when the visible list has no replacement.
        TDummyMapEnvironment environment = m_PEnvir
            ?? throw new InvalidOperationException("TDummyObject requires a live map target provider.");
        TBaseObject? candidate = environment.SearchTarget(this);
        if (candidate is not null)
            SetTargetCreat(candidate);
    }
}

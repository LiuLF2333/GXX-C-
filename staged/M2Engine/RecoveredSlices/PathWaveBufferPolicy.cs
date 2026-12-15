namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public readonly record struct PathWaveCell(int X, int Y, int Cost, int Direction);

/// <summary>
/// Standalone equivalent of PathFind.pas's TWave cursor. The main path map uses
/// an internal buffer, while this policy preserves the helper's observable growth,
/// minimum-cost, and cursor semantics for callers that keep a wave between passes.
/// </summary>
public sealed class PathWaveBufferPolicy
{
    private readonly List<PathWaveCell> _data = new();
    private int _position;

    public int Position => _position;
    public int Count => _data.Count;
    public int Capacity { get; private set; }
    public int MinCost { get; private set; } = int.MaxValue;
    public PathWaveCell Item => _data[_position];

    public void Add(int x, int y, int cost, int direction)
    {
        if (_data.Count >= Capacity)
            Capacity = checked(Capacity + 30);
        _data.Add(new PathWaveCell(x, y, cost, direction));
        if (cost < MinCost)
            MinCost = cost;
    }

    public void Clear()
    {
        _position = 0;
        _data.Clear();
        Capacity = 0;
        MinCost = int.MaxValue;
    }

    public bool Start()
    {
        _position = 0;
        return _data.Count > 0;
    }

    public bool Next()
    {
        _position++;
        return _position < _data.Count;
    }
}

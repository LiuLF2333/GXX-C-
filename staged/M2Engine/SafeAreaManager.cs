namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Base safe-area model. The Delphi unit does not synchronize its manager or areas;
/// callers must finish loading/Recall before publishing the manager to worker threads.
/// Map names are keys only; map lookup and recall/teleport behavior belongs to the host.
/// </summary>
public abstract class TSafeArea
{
    public string MapName { get; set; } = string.Empty;

    protected abstract bool DoInSafeArea(int nX, int nY);
    protected abstract int DoGetCenterX();
    protected abstract int DoGetCenterY();
    protected abstract void DoRecall();

    public bool InSafeArea(int nX, int nY) => DoInSafeArea(nX, nY);
    public int GetCenterX() => DoGetCenterX();
    public int GetCenterY() => DoGetCenterY();
    public void Recall() => DoRecall();
}

public class TRangeSafeArea : TSafeArea
{
    private int _areaLeft;
    private int _areaTop;
    private int _areaRight;
    private int _areaBottom;

    public int CenterX { get; set; }
    public int CenterY { get; set; }
    public int Range { get; set; }
    public int ShowType { get; set; }
    public bool IsDisableSay { get; set; }
    public bool IsPKZone { get; set; }
    public bool IsPKFire { get; set; }

    protected override int DoGetCenterX() => CenterX;
    protected override int DoGetCenterY() => CenterY;

    protected override bool DoInSafeArea(int nX, int nY) =>
        nX >= _areaLeft && nX <= _areaRight && nY >= _areaTop && nY <= _areaBottom;

    protected override void DoRecall()
    {
        unchecked
        {
            _areaLeft = CenterX - Range;
            _areaTop = CenterY - Range;
            _areaRight = CenterX + Range;
            _areaBottom = CenterY + Range;
        }
    }
}

/// <summary>One X coordinate in an allotype safe-area row.</summary>
public sealed class TAllotypePoint
{
    public int PointX { get; set; }
    public int ShowType { get; set; }
    public int Dir { get; set; }
}

public sealed class TAllotypeRow
{
    private readonly List<TAllotypePoint> _points = new();

    public int Count => _points.Count;
    public int PointY { get; internal set; }
    public TAllotypePoint this[int index] => _points[index];

    public void Add(int pointX, int showType, int dir)
    {
        int index = Search(pointX, out bool found);
        if (found)
        {
            _points[index].ShowType = showType;
            _points[index].Dir = dir;
            return;
        }

        _points.Insert(index, new TAllotypePoint { PointX = pointX, ShowType = showType, Dir = dir });
    }

    public void Clear() => _points.Clear();

    /// <summary>
    /// Matches the original row rule: any X between the first and last point is
    /// considered inside, even when no point exists at that exact X.
    /// </summary>
    public bool PointInRow(int pointX) =>
        _points.Count != 0 && pointX >= _points[0].PointX && pointX <= _points[^1].PointX;

    private int Search(int pointX, out bool found)
    {
        int low = 0;
        int high = _points.Count - 1;
        int insertion = 0;
        found = false;
        while (low <= high)
        {
            int mid = (low + high) >> 1;
            int comparison = unchecked(_points[mid].PointX - pointX);
            if (comparison < 0)
            {
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
                if (comparison == 0)
                {
                    found = true;
                    low = mid;
                }
            }
        }

        insertion = low;
        return insertion;
    }
}

public class TAllotypeSafeArea : TSafeArea
{
    private readonly List<TAllotypeRow> _rows = new();
    private int _centerX;
    private int _centerY;
    private int _areaLeft;
    private int _areaTop;
    private int _areaRight;
    private int _areaBottom;

    public int ID { get; set; }
    public int Count => _rows.Count;
    public TAllotypeRow this[int index] => _rows[index];

    public void Add(int pointX, int pointY, int showType, int dir)
    {
        int index = Search(pointY, out bool found);
        if (found)
        {
            _rows[index].Add(pointX, showType, dir);
            return;
        }

        var row = new TAllotypeRow { PointY = pointY };
        row.Add(pointX, showType, dir);
        _rows.Insert(index, row);
    }

    public TAllotypeRow? GetRow(int pointY)
    {
        int index = Search(pointY, out bool found);
        return found ? _rows[index] : null;
    }

    public void Clear() => _rows.Clear();

    protected override int DoGetCenterX() => _centerX;
    protected override int DoGetCenterY() => _centerY;

    protected override bool DoInSafeArea(int nX, int nY)
    {
        if (nX < _areaLeft || nX > _areaRight || nY < _areaTop || nY > _areaBottom)
            return false;

        TAllotypeRow? row = GetRow(nY);
        return row is not null && row.PointInRow(nX);
    }

    protected override void DoRecall()
    {
        // Delphi leaves the previous center and bounds unchanged for an empty set.
        if (_rows.Count == 0)
            return;

        TAllotypeRow centerRow = _rows[_rows.Count >> 1];
        _centerY = centerRow.PointY;
        if (centerRow.Count == 1)
        {
            _centerX = centerRow[0].PointX;
        }
        else if (centerRow.Count >= 2)
        {
            unchecked
            {
                int sum = unchecked(centerRow[0].PointX + centerRow[centerRow.Count - 1].PointX);
                // Delphi Integer.Shr is logical. Convert through UInt32 to match
                // negative/overflow edge cases rather than C#'s sign-extending >>.
                _centerX = unchecked((int)((uint)sum >> 1));
            }
        }

        _areaLeft = int.MaxValue;
        _areaTop = int.MaxValue;
        _areaRight = -1;
        _areaBottom = -1;
        foreach (TAllotypeRow row in _rows)
        {
            if (row.PointY < _areaTop) _areaTop = row.PointY;
            if (row.PointY > _areaBottom) _areaBottom = row.PointY;
            for (int i = 0; i < row.Count; i++)
            {
                int x = row[i].PointX;
                if (x < _areaLeft) _areaLeft = x;
                if (x > _areaRight) _areaRight = x;
            }
        }
    }

    private int Search(int pointY, out bool found)
    {
        int low = 0;
        int high = _rows.Count - 1;
        found = false;
        while (low <= high)
        {
            int mid = (low + high) >> 1;
            int comparison = unchecked(_rows[mid].PointY - pointY);
            if (comparison < 0)
            {
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
                if (comparison == 0)
                {
                    found = true;
                    low = mid;
                }
            }
        }

        return low;
    }
}

public sealed class TSafeAreaManager : IDisposable
{
    private readonly List<TSafeArea> _areas = new();
    private bool _disposed;

    public int Count => _areas.Count;
    public TSafeArea? this[int index] => (uint)index < (uint)_areas.Count ? _areas[index] : null;

    public void Add(TSafeArea safeArea)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(safeArea);
        _areas.Add(safeArea);
    }

    public void Recall()
    {
        foreach (TSafeArea safeArea in _areas)
            safeArea.Recall();
    }

    public void Clear()
    {
        foreach (TSafeArea safeArea in _areas)
            (safeArea as IDisposable)?.Dispose();
        _areas.Clear();
    }

    public TSafeArea? MapSafeArea(string mapName) =>
        _areas.FirstOrDefault(area => DelphiSameText(area.MapName, mapName));

    public bool PointInSafeArea(string mapName, int nX, int nY)
    {
        foreach (TSafeArea safeArea in _areas)
        {
            if (DelphiSameText(safeArea.MapName, mapName) && safeArea.InSafeArea(nX, nY))
                return true;
        }

        return false;
    }

    public TAllotypeSafeArea? GetAllotypeSafeArea(string mapName, int id) =>
        _areas.OfType<TAllotypeSafeArea>().FirstOrDefault(area =>
            DelphiSameText(area.MapName, mapName) && area.ID == id);

    // System.SysUtils.SameText uses CompareText's ordinal UTF-16 comparison,
    // which folds ASCII a-z only. OrdinalIgnoreCase also folds Unicode pairs.
    private static bool DelphiSameText(string? left, string? right)
    {
        left ??= string.Empty;
        right ??= string.Empty;
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
        {
            char a = left[i], b = right[i];
            if (a is >= 'a' and <= 'z') a = (char)(a - ('a' - 'A'));
            if (b is >= 'a' and <= 'z') b = (char)(b - ('a' - 'A'));
            if (a != b) return false;
        }
        return true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        Clear();
        _disposed = true;
    }
}

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// The route fields read by TMapManager.GetGate. The destination map object and
/// other gate state are intentionally not part of this lookup policy.
/// </summary>
public sealed record MapGateRoute(
    string Name,
    int SourceX,
    int SourceY,
    int DestinationX,
    int DestinationY);

/// <summary>Ordered view of TMapManager.m_GateList; entries are returned in list order.</summary>
public interface IMapGateTable
{
    int Count { get; }
    MapGateRoute GetAt(int index);
}

/// <summary>
/// Exact lookup policy from M2Engine/Envir.pas TMapManager.GetGate.
/// It scans the shared gate list from index zero and returns the first matching
/// object. A source X other than -1 selects source-coordinate matching and makes
/// destination coordinates irrelevant; source X == -1 selects destination
/// matching and makes source Y irrelevant. Gate-name equality is ordinal and
/// case-sensitive, as with Delphi string equality.
/// </summary>
public static class MapGateLookupPolicy
{
    public static MapGateRoute? GetGate(
        IMapGateTable gateTable,
        string name,
        int sourceX,
        int sourceY,
        int destinationX,
        int destinationY)
    {
        ArgumentNullException.ThrowIfNull(gateTable);
        ArgumentNullException.ThrowIfNull(name);

        for (int index = 0; index < gateTable.Count; index++)
        {
            MapGateRoute gate = gateTable.GetAt(index);
            if (gate.Name != name)
                continue;

            if (sourceX != -1)
            {
                if (gate.SourceX == sourceX && gate.SourceY == sourceY)
                    return gate;
            }
            else if (gate.DestinationX == destinationX && gate.DestinationY == destinationY)
            {
                return gate;
            }
        }

        return null;
    }
}

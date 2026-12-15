namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Fields read by the two TMapManager.GetMapGateInfo overloads.</summary>
public sealed record MapRouteEntry(
    string Name,
    string SourceMapName,
    int SourceX,
    int SourceY,
    string DestinationMapName,
    int DestinationX,
    int DestinationY,
    bool IsCenter);

/// <summary>Ordered adapter for TMapManager.m_GateList.</summary>
public interface IMapRouteTable
{
    int Count { get; }
    MapRouteEntry GetAt(int index);
}

/// <summary>Coordinates and map name written to Delphi var outputs.</summary>
public readonly record struct MapRouteInfo(
    string DestinationMapName,
    int SourceX,
    int SourceY,
    int DestinationX,
    int DestinationY)
{
    public static MapRouteInfo Empty { get; } = new(string.Empty, -1, -1, -1, -1);
}

public readonly record struct MapRouteEndpointInfo(string MapName, int X, int Y)
{
    public static MapRouteEndpointInfo Empty { get; } = new(string.Empty, -1, -1);
}

/// <summary>
/// Policy port for M2Engine/Envir.pas TMapManager.GetMapGateInfo. It deliberately
/// keeps the center-first pass separate from fallback: a later center route wins
/// over an earlier non-center route. If no center exists, the first matching route
/// in m_GateList order supplies the result. Delphi string equality is ordinal and
/// case-sensitive here. Table errors are not caught, matching the original loop.
/// </summary>
public static class MapRoutePolicy
{
    /// <summary>
    /// Equivalent to GetMapGateInfo(name, sourceMap, out destinationMap and both
    /// endpoint coordinates). No match returns empty destination map and -1 for all
    /// coordinates, as the Delphi procedure initializes before scanning.
    /// </summary>
    public static MapRouteInfo GetMapGateInfoBySourceMap(IMapRouteTable routes, string name, string sourceMapName)
    {
        string destinationMapName = string.Empty;
        int sourceX = -1, sourceY = -1, destinationX = -1, destinationY = -1;
        GetMapGateInfoBySourceMap(routes, name, sourceMapName, ref destinationMapName,
            ref sourceX, ref sourceY, ref destinationX, ref destinationY);
        return new(destinationMapName, sourceX, sourceY, destinationX, destinationY);
    }

    /// <summary>
    /// Ref-output form preserving the original initialization before table access,
    /// including when the map-table adapter throws while scanning.
    /// </summary>
    public static void GetMapGateInfoBySourceMap(IMapRouteTable routes, string name, string sourceMapName,
        ref string destinationMapName, ref int sourceX, ref int sourceY, ref int destinationX, ref int destinationY)
    {
        sourceX = -1;
        sourceY = -1;
        destinationX = -1;
        destinationY = -1;
        destinationMapName = string.Empty;
        ArgumentNullException.ThrowIfNull(routes);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(sourceMapName);

        int upperBound = routes.Count - 1;
        for (int i = 0; i <= upperBound; i++)
        {
            MapRouteEntry route = routes.GetAt(i);
            if (route.Name == name && route.SourceMapName == sourceMapName && route.IsCenter)
            {
                AssignEndpoints(route, ref destinationMapName, ref sourceX, ref sourceY, ref destinationX, ref destinationY);
                return;
            }
        }

        upperBound = routes.Count - 1;
        for (int i = 0; i <= upperBound; i++)
        {
            MapRouteEntry route = routes.GetAt(i);
            if (route.Name == name && route.SourceMapName == sourceMapName)
            {
                AssignEndpoints(route, ref destinationMapName, ref sourceX, ref sourceY, ref destinationX, ref destinationY);
                return;
            }
        }
    }

    /// <summary>
    /// Equivalent to GetMapGateInfo(name, boIsSource, out mapName, x, y). First
    /// looks for the first center route with this name, then falls back to the first
    /// route with this name. Source/destination outputs are selected only after the
    /// matching route is chosen, preserving Delphi's two-pass side-effect order.
    /// </summary>
    public static MapRouteEndpointInfo GetMapGateInfoByName(IMapRouteTable routes, string name, bool isSource)
    {
        string mapName = string.Empty;
        int x = -1, y = -1;
        GetMapGateInfoByName(routes, name, isSource, ref mapName, ref x, ref y);
        return new(mapName, x, y);
    }

    /// <summary>Ref-output form matching the map-name and X/Y var parameters.</summary>
    public static void GetMapGateInfoByName(IMapRouteTable routes, string name, bool isSource,
        ref string mapName, ref int x, ref int y)
    {
        x = -1;
        y = -1;
        mapName = string.Empty;
        ArgumentNullException.ThrowIfNull(routes);
        ArgumentNullException.ThrowIfNull(name);

        int upperBound = routes.Count - 1;
        for (int i = 0; i <= upperBound; i++)
        {
            MapRouteEntry route = routes.GetAt(i);
            if (route.Name == name && route.IsCenter)
            {
                AssignEndpoint(route, isSource, ref mapName, ref x, ref y);
                return;
            }
        }

        upperBound = routes.Count - 1;
        for (int i = 0; i <= upperBound; i++)
        {
            MapRouteEntry route = routes.GetAt(i);
            if (route.Name == name)
            {
                AssignEndpoint(route, isSource, ref mapName, ref x, ref y);
                return;
            }
        }
    }

    private static void AssignEndpoints(MapRouteEntry route, ref string destinationMapName,
        ref int sourceX, ref int sourceY, ref int destinationX, ref int destinationY)
    {
        destinationMapName = route.DestinationMapName;
        sourceX = route.SourceX;
        sourceY = route.SourceY;
        destinationX = route.DestinationX;
        destinationY = route.DestinationY;
    }

    private static void AssignEndpoint(MapRouteEntry route, bool isSource,
        ref string mapName, ref int x, ref int y)
    {
        mapName = isSource ? route.SourceMapName : route.DestinationMapName;
        x = isSource ? route.SourceX : route.DestinationX;
        y = isSource ? route.SourceY : route.DestinationY;
    }
}

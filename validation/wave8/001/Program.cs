using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Equal(ActorRect expected, ActorRect actual, string scenario)
{
    if (expected != actual)
        throw new InvalidOperationException($"{scenario}: expected {expected}, got {actual}");
}

Equal(
    new ActorRect(0, 0, 100, 80),
    PointRectPolicy.OffsetAndClip(-15, -20, new ActorRect(-5, -4, 120, 100), 100, 80),
    "clips each edge to the visible surface");

Equal(
    new ActorRect(0, 0, 0, 0),
    PointRectPolicy.OffsetAndClip(0, 0, new ActorRect(-50, -40, -1, -2), 100, 80),
    "clips a rectangle wholly above and left");

Equal(
    new ActorRect(200, 90, 100, 80),
    PointRectPolicy.OffsetAndClip(0, 0, new ActorRect(200, 90, 120, 81), 100, 80),
    "preserves left and top beyond surface while clipping only right and bottom");

Equal(
    new ActorRect(0, 0, 0, 0),
    PointRectPolicy.OffsetAndClip(1, 1, new ActorRect(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue), 100, 80),
    "wraps signed coordinate arithmetic before clipping");

Console.WriteLine("PointRectPolicy checks passed.");

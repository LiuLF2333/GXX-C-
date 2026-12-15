using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(byte expected, int sx, int sy, int dx, int dy)
{
    byte actual = PathFindDirectionPolicy.GetNextDirection(sx, sy, dx, dy);
    if (actual != expected) throw new InvalidOperationException($"{sx},{sy}->{dx},{dy}: {actual} != {expected}");
}

Check(0, 4, 4, 4, 3); Check(1, 4, 4, 5, 3); Check(2, 4, 4, 5, 4); Check(3, 4, 4, 5, 5);
Check(4, 4, 4, 4, 5); Check(5, 4, 4, 3, 5); Check(6, 4, 4, 3, 4); Check(7, 4, 4, 3, 3);
// Long vertical displacement within a one-cell horizontal corridor forces flagX=0.
Check(4, 10, 0, 10, 4); Check(0, 10, 4, 10, 0);
// Long horizontal displacement within the destination's one-cell vertical band forces flagY=0.
Check(2, 0, 10, 4, 10); Check(6, 4, 10, 0, 10);
// Coincident points retain Delphi's default DR_DOWN result.
Check(4, 7, 7, 7, 7);
Console.WriteLine("PathFind direction checks passed.");

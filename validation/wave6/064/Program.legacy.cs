using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var wave = new PathWaveBufferPolicy();
Check(!wave.Start() && wave.Count == 0 && wave.MinCost == int.MaxValue,
    "new wave starts empty with High(Integer) minimum");
wave.Add(1, 2, 7, 3);
Check(wave.Count == 1 && wave.Capacity == 30 && wave.MinCost == 7 && wave.Item == new PathWaveCell(1, 2, 7, 3),
    "first add allocates a thirty-cell chunk and becomes item");
for (int i = 1; i < 30; i++) wave.Add(i, i + 1, i == 5 ? -4 : 20, i & 7);
Check(wave.Count == 30 && wave.Capacity == 30 && wave.MinCost == -4,
    "minimum cost is retained while the first capacity chunk fills");
wave.Add(99, 100, 9, 6);
Check(wave.Count == 31 && wave.Capacity == 60 && wave.MinCost == -4,
    "the next add grows capacity by exactly thirty");
Check(wave.Start() && wave.Position == 0 && wave.Item == new PathWaveCell(1, 2, 7, 3),
    "Start resets the cursor to the first item");
int visited = 1;
while (wave.Next()) visited++;
Check(visited == 31 && wave.Position == 31 && !wave.Next(),
    "Next increments before testing the count and remains false at the end");
wave.Clear();
Check(wave.Count == 0 && wave.Position == 0 && wave.Capacity == 0 && wave.MinCost == int.MaxValue && !wave.Start(),
    "Clear resets data, cursor, capacity and minimum");

Console.WriteLine("PathWaveBufferPolicy checks passed.");

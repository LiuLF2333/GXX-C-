using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjAxeMon.pas"));
Check(Regex.IsMatch(source,
    @"if\s*\(MyGetTickCount\s*-\s*m_dwSearchEnemyTick\)\s*>=\s*3000\s*then\s*begin\s*m_dwSearchEnemyTick\s*:=\s*MyGetTickCount\(\)",
    RegexOptions.IgnoreCase | RegexOptions.Singleline),
    "Delphi samples tick at interval check and again when storing search tick");

var state = new AxeMonsterBehavior.SearchState(10, 10, 1000);
var samples = new Queue<uint>([4000, 4007]);
int reads = 0;
var result = AxeMonsterBehavior.SearchTarget(state, Array.Empty<AxeMonsterBehavior.VisibleActor?>(),
    () => { reads++; return samples.Dequeue(); }, _ => true);
Check(result.Searched && result.LastSearchTick == 4007 && reads == 2,
    "search pass stores its second timer sample");

samples = new Queue<uint>([3999]);
reads = 0;
result = AxeMonsterBehavior.SearchTarget(state, Array.Empty<AxeMonsterBehavior.VisibleActor?>(),
    () => { reads++; return samples.Dequeue(); }, _ => true);
Check(!result.Searched && result.LastSearchTick == 1000 && reads == 1,
    "search before interval makes only the condition timer read");

Console.WriteLine("ObjAxeMon timer sampling checks passed.");

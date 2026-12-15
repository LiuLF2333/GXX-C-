using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var q = new Queue();
var renderer = new Renderer();
DrawScreenSysMessagePolicy.Add(q, "one", 1, 2, uint.MaxValue - 100, c => c * 10);
DrawScreenSysMessagePolicy.Add(q, "two", 3, 4, 25, c => c * 10);
Check(q.Items.Count == 2 && q.Items[0].Message.Foreground == 10 && q.Items[0].Message.Background == 20,
    "Add converts colors and stores tick");

DrawScreenSysMessagePolicy.Draw(q, renderer, false, 4000, 5, 100, false);
Check(renderer.Events.Count == 0 && q.UnlockCount == 2, "missing local player skips draw while unlock remains balanced");

DrawScreenSysMessagePolicy.Draw(q, renderer, true, 2898, 5, 100, true);
Check(renderer.Events.SequenceEqual(new[] { "5,100:one", "5,84:two" }), "draws all messages at 16-pixel upward intervals");
Check(q.Items.Count == 2, "age below 3000 after uint tick wrap remains queued");

DrawScreenSysMessagePolicy.Draw(q, renderer, true, 2899, 5, 100, false);
Check(q.Items.Count == 1 && q.Items[0].Message.Text == "two", "first record expires at the inclusive 3000ms boundary after painting");
Check(q.Events.TakeLast(2).SequenceEqual(new[] { "release:one", "delete:0" }), "expired item releases before deletion");

for (var i = 0; i < 10; i++)
    DrawScreenSysMessagePolicy.Add(q, $"n{i}", 0, 0, (uint)i, c => c);
Check(q.Items.Count == 10 && q.Items[0].Message.Text == "n0", "queue holds ten items");
DrawScreenSysMessagePolicy.Add(q, "n10", 0, 0, 10, c => c);
Check(q.Items.Count == 10 && q.Items[0].Message.Text == "n1" && q.Items[^1].Message.Text == "n10",
    "overflow drops exactly the oldest item");
Check(q.Events.Contains("release:n0") && q.Events.Contains("delete:0"), "Add releases then deletes oldest");

var failing = new Renderer { Throw = true };
int unlocksBefore = q.UnlockCount;
try { DrawScreenSysMessagePolicy.Draw(q, failing, true, 11, 0, 0, false); }
catch (InvalidOperationException) { }
Check(q.UnlockCount == unlocksBefore + 1, "render exception propagates and finally unlocks");

DrawScreenSysMessagePolicy.Clear(q);
Check(q.Items.Count == 0 && q.LockCount == q.UnlockCount, "Clear executes under balanced queue lock");
Console.WriteLine("DrawScreenWave6_104 checks passed.");

sealed class Entry(string key, DrawScreenSysMessage message)
{
    public string Key { get; } = key;
    public DrawScreenSysMessage Message { get; } = message;
}

sealed class Queue : IDrawScreenSysMessageQueue
{
    public List<Entry> Items { get; } = [];
    public List<string> Events { get; } = [];
    public int LockCount { get; private set; }
    public int UnlockCount { get; private set; }
    public int Count => Items.Count;
    public DrawScreenSysMessage GetAt(int index) => Items[index].Message;
    public void Lock() => LockCount++;
    public void Unlock() => UnlockCount++;
    public void ReleaseRecord(DrawScreenSysMessage message) => Events.Add($"release:{message.Text}");
    public void DeleteAt(int index) { Events.Add($"delete:{index}"); Items.RemoveAt(index); }
    public void Append(string text, DrawScreenSysMessage message) => Items.Add(new Entry(text, message));
    public void Clear() { Events.Add("clear"); Items.Clear(); }
}

sealed class Renderer : IDrawScreenSysMessageRenderer
{
    public List<string> Events { get; } = [];
    public bool Throw { get; init; }
    public void Draw(int x, int y, string text, int foreground, int background)
    {
        Events.Add($"{x},{y}:{text}");
        if (Throw) throw new InvalidOperationException("renderer failure");
    }
}

using GameOfGeeM2.CSharp.M2Engine.Forms;

var host = new FakeHost();
var controller = new ViewKernelInfoController(host);
var initial = controller.Initialize();
Check(host.ResetCalls == 1, "configured thread records reset once");
Check(initial.ThreadHeaders.SequenceEqual(["序号", "描述", "句柄", "线程ID", "运行时间", "CPU占用"]), "thread headers");
Check(initial.MemoryHeaders.SequenceEqual(["名称", "数量", "大小"]), "memory headers");
Check(initial.MemoryNames.SequenceEqual(["UserItem", "MapItem", "BaseObject", "MapEvent"]), "memory row labels");
Check(initial.ClearedMemoryCountRows.SequenceEqual([2, 3, 4]), "source clears only memory count rows 2..4");

var display = controller.Refresh();
Check(display.Values["EditLoadHumanDBCount"] == "17", "database counter format");
Check(display.Values["EditWinLotteryLevel6"] == "6", "lottery levels");
Check(display.Values["EditGlobalVal10"] == "109", "global variables");
Check(display.ThreadRows.Count == 3, "thread row count includes header");
Check(display.ThreadRows[1].SequenceEqual(["0", "DB worker", "42", "4294967295", "2/1/4", "30/30"]), "thread row values and max cpu update");
Check(host.MaxCpuUpdates.SequenceEqual([(0, 30)]), "only raises host maximum cpu usage");
Check(display.ThreadRows[2][4] == "0/0/0", "second worker row");

Console.WriteLine("ViewKernelInfo compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"Failed: {message}");
}

sealed class FakeHost : IViewKernelInfoHost
{
    public int ResetCalls { get; private set; }
    public List<(int Index, int Value)> MaxCpuUpdates { get; } = [];

    public void ResetConfiguredThreadMetrics() => ResetCalls++;

    public KernelConfigurationSnapshot ReadConfiguration() => new(
        17, 2, 11, -3, 200, 202, 7, 9,
        [1, 2, 3, 4, 5, 6],
        [100, 101, 102, 103, 104, 105, 106, 107, 108, 109]);

    public IReadOnlyList<KernelThreadSnapshot> ReadThreads() =>
    [
        new("DB worker", 42, uint.MaxValue, 2, 1, 4, 30, 20),
        new("idle", 43, 9, 0, 0, 0, 0, 0)
    ];

    public void SetThreadMaxCpuUsage(int index, int value) => MaxCpuUpdates.Add((index, value));
}

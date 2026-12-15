using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

const int RecordSize = 24;
nint firstData = Marshal.AllocHGlobal(RecordSize);
nint secondData = Marshal.AllocHGlobal(RecordSize);
try
{
    byte[] firstBefore = Enumerable.Range(0, RecordSize).Select(i => (byte)(i + 1)).ToArray();
    byte[] secondBefore = Enumerable.Range(0, RecordSize).Select(i => (byte)(0x80 + i)).ToArray();
    Marshal.Copy(firstBefore, 0, firstData, RecordSize);
    Marshal.Copy(secondBefore, 0, secondData, RecordSize);
    var host = new TestNodeHost(new Dictionary<nint, nint>
    {
        [101] = firstData,
        [202] = secondData
    });

    TfrmGUI_vstItemHintFreeNode.Handle(host, 202);
    Require(host.LookupCount == 1 && host.LastNode == 202, "handler must resolve the freed node's data");

    byte[] firstAfter = new byte[RecordSize];
    byte[] secondAfter = new byte[RecordSize];
    Marshal.Copy(firstData, firstAfter, 0, RecordSize);
    Marshal.Copy(secondData, secondAfter, 0, RecordSize);
    Require(firstAfter.SequenceEqual(firstBefore), "unrelated node record must remain unchanged");
    for (int i = 0; i < RecordSize; i++)
    {
        byte expected = i == TfrmGUI_vstItemHintFreeNode.FlagOffset ? (byte)0 : secondBefore[i];
        Require(secondAfter[i] == expected, $"only record byte {TfrmGUI_vstItemHintFreeNode.FlagOffset} is cleared (offset {i})");
    }
    Require(secondBefore[TfrmGUI_vstItemHintFreeNode.FlagOffset] != 0 &&
            secondAfter[TfrmGUI_vstItemHintFreeNode.FlagOffset] == 0,
        "the node's pre-text flag is cleared before record release");

    TfrmGUI_vstItemHintFreeNode.Handle(host, 101);
    Marshal.Copy(firstData, firstAfter, 0, RecordSize);
    Require(firstAfter[TfrmGUI_vstItemHintFreeNode.FlagOffset] == 0,
        "callback can clear the flag for another node independently");
    Require(host.LookupCount == 2, "each free callback performs exactly one lookup");
}
finally
{
    Marshal.FreeHGlobal(firstData);
    Marshal.FreeHGlobal(secondData);
}

Console.WriteLine("TfrmGUI.vstItemHintFreeNode byte-clear and node-isolation checks passed.");

sealed class TestNodeHost(IReadOnlyDictionary<nint, nint> nodeData) : IItemHintNodeDataHost
{
    public int LookupCount { get; private set; }
    public nint LastNode { get; private set; }

    public nint GetNodeDataPointer(nint node)
    {
        LookupCount++;
        LastNode = node;
        return nodeData[node];
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GameOfGeeM2.CSharp.DBServer;

namespace GameOfGeeM2.CSharp.DBServer;

public sealed class RunGateInfo
{
    public bool Enabled { get; set; }
    public string IP { get; set; } = string.Empty;
    public ushort Port { get; set; }
    public ushort DBPort { get; set; }
    public int Level { get; set; }
    public uint LastResponseTick { get; set; }
    public bool IsConnect { get; set; }
}

internal static class Program
{
    private static void Main()
    {
        AddAndBounds();
        ShortStringByteLimit();
        SortAndSharedRows();
        SingleRowSortPreservesPriorView();
        ClearAndDispose();
        Console.WriteLine("RunGateList checks passed.");
    }

    private static void AddAndBounds()
    {
        uint[] ticks = { uint.MaxValue, 0x12345678 };
        int tickCalls = 0;
        using var list = new TRunGateList(() => ticks[tickCalls++], Encoding.Latin1);
        Check(list.Count == 0, "new list is empty");
        Check(list.Items(-1) is null && list.Items(0) is null, "item bounds return null");
        Check(list.SortItems(-1) is null && list.SortItems(0) is null, "sort bounds return null");

        RunGateInfo row = list.Add(true, "gate.example", 7000, 7100, -4);
        Check(ReferenceEquals(list.Items(0), row), "Add returns the row stored in Items");
        Check(list.Count == 1 && tickCalls == 1, "Add appends once and reads the clock once");
        Check(row.Enabled && row.Port == 7000 && row.DBPort == 7100 && row.Level == -4,
            "Add copies all explicit fields");
        Check(row.LastResponseTick == uint.MaxValue && !row.IsConnect,
            "Add preserves unsigned tick and zero-initialized connection state");
        Check(list.Items(1) is null, "upper item bound returns null");
    }

    private static void ShortStringByteLimit()
    {
        string truncated = RunGateInfoShortString.TruncateIp("1234567890123éZ", Encoding.UTF8);
        Check(truncated == "1234567890123é", "15-byte short string keeps complete encoded characters");
        Check(Encoding.UTF8.GetByteCount(truncated) == 15, "short string is limited by encoded bytes");
        Check(RunGateInfoShortString.TruncateIp(null, Encoding.Latin1) == string.Empty,
            "null input maps to an empty managed string");
    }

    private static void SortAndSharedRows()
    {
        uint tick = 10;
        using var list = new TRunGateList(() => tick++, Encoding.Latin1);
        RunGateInfo a = list.Add(true, "a", 1, 2, 9);
        RunGateInfo b = list.Add(true, "b", 1, 2, 9);
        RunGateInfo c = list.Add(true, "c", 1, 2, 5);
        RunGateInfo d = list.Add(true, "d", 1, 2, 9);

        list.DoSort();
        string[] names = list.SnapshotSortedItems().Select(x => x.IP).ToArray();
        Check(names.SequenceEqual(new[] { "d", "b", "a", "c" }),
            "quicksort orders descending and preserves Delphi's exchange partition for ties");
        Check(ReferenceEquals(list.SortItems(0), d) && ReferenceEquals(list.SortItems(3), c),
            "sorted view contains the same mutable row objects");
        d.Level = -100;
        Check(ReferenceEquals(list.SortItems(0), d) && list.SortItems(0)!.Level == -100,
            "sort view shares rows and is not automatically resorted after mutation");
        Check(list.Items(0) is not null && ReferenceEquals(list.Items(2), c),
            "sorting does not reorder the source list");
        Check(list.SnapshotItems().Select(x => x.IP).SequenceEqual(new[] { "a", "b", "c", "d" }),
            "source list remains in insertion order");
    }

    private static void SingleRowSortPreservesPriorView()
    {
        var backing = new List<RunGateInfo>
        {
            new() { IP = "first", Level = 2 },
            new() { IP = "second", Level = 1 }
        };
        using var list = new TRunGateList(() => 0, Encoding.Latin1, backing);
        list.DoSort();
        Check(list.SnapshotSortedItems().Count == 2, "initial sort snapshot has both rows");
        backing.RemoveAt(1);
        list.DoSort();
        Check(list.Count == 1 && list.SnapshotSortedItems().Count == 2,
            "DoSort with zero or one source row leaves the prior sorted view untouched");
    }

    private static void ClearAndDispose()
    {
        var backing = new List<RunGateInfo>();
        var list = new TRunGateList(() => 42, Encoding.Latin1, backing);
        RunGateInfo detached = list.Add(false, "gone", 1, 2, 3);
        list.DoSort();
        list.Clear();
        Check(list.Count == 0 && backing.Count == 0 && list.SortItems(0) is null,
            "Clear removes source rows and sorted references");
        Check(detached.IP == "gone", "managed references remain ordinary objects after Clear");
        list.Add(true, "dispose", 1, 2, 0);
        list.Dispose();
        Check(backing.Count == 0, "Dispose clears optional shared backing storage");
        Throws<ObjectDisposedException>(() => list.Add(true, "x", 1, 2, 0), "Add after disposal");
    }

    private static void Throws<TException>(Action action, string message) where TException : Exception
    {
        try { action(); }
        catch (TException) { return; }
        throw new InvalidOperationException(message + ": expected " + typeof(TException).Name);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

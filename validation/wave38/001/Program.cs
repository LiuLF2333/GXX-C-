using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static string Normalize(string source) =>
    string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

static void CheckSourceAnchors()
{
    string basePath = AppContext.BaseDirectory;
    string delphi = Normalize(File.ReadAllText(Path.Combine(basePath, "JClasses.pas")));
    string managed = Normalize(File.ReadAllText(Path.Combine(basePath, "JClasses.cs")));

    Check(delphi.Contains("if FCapacity > 64 then Delta := FCapacity div 4 else if FCapacity > 8 then Delta := 16 else Delta := 4;", StringComparison.Ordinal),
        "Delphi source keeps the three capacity-growth bands");
    Check(managed.Contains("int delta = capacity > 64 ? capacity / 4 : capacity > 8 ? 16 : 4;", StringComparison.Ordinal),
        "C# source keeps the three capacity-growth bands");
    Check(delphi.Contains("for I := FCount - 1 downto NewCount do Delete(I);", StringComparison.Ordinal),
        "Delphi shrinks Count by deleting from the end");
    Check(managed.Contains("while (Count > newCount) Delete(Count - 1);", StringComparison.Ordinal),
        "C# shrinks Count by deleting from the end");
    Check(delphi.Contains("FList^[I] := nil; Delete(I); Notify(Result, lnExtracted);", StringComparison.Ordinal),
        "Delphi Extract suppresses Delete notification and then reports extraction");
    Check(managed.Contains("_items[index] = 0; _items.RemoveAt(index); Notify(item, TListNotification.lnExtracted);", StringComparison.Ordinal),
        "C# Extract suppresses Delete notification and then reports extraction");
    Check(delphi.Contains("if CurIndex <> NewIndex then begin", StringComparison.Ordinal),
        "Delphi Move skips validation when the indexes are equal");
    Check(managed.Contains("if (currentIndex == newIndex) return;", StringComparison.Ordinal),
        "C# Move skips validation when the indexes are equal");
    Check(delphi.Contains("if ListB <> nil then begin LSource := ListB; Assign(ListA); end", StringComparison.Ordinal),
        "Delphi ListB overload first copies ListA");
    Check(managed.Contains("if (listB is not null) { source = listB; Assign(listA); }", StringComparison.Ordinal),
        "C# ListB overload first copies ListA");
}

static void CheckGrowthBands()
{
    using var list = new CList();
    int[] counts = [4, 5, 9, 13, 29, 45, 61, 77];
    int[] capacities = [4, 8, 12, 28, 44, 60, 76, 95];
    int next = 0;

    for (int count = 1; count <= counts[^1]; count++)
    {
        list.Add(count);
        if (count != counts[next]) continue;
        Check(list.Capacity == capacities[next], $"capacity after {count} items is {capacities[next]}");
        next++;
    }
}

static void CheckCountAndCapacityNotifications()
{
    using var list = new RecordingList();
    list.Capacity = 8;
    list.Count = 4;
    Check(list.SequenceEqual(new nint[] { 0, 0, 0, 0 }), "increasing Count fills new entries with nil");
    Check(list.Notifications.Count == 0, "increasing Count does not notify for nil entries");

    list[1] = 11;
    list[3] = 33;
    list[3] = 33;
    Check(list.Notifications.SequenceEqual(new[]
    {
        ((nint)11, TListNotification.lnAdded),
        ((nint)33, TListNotification.lnAdded)
    }), "assigning the same pointer does not notify twice");

    list.Notifications.Clear();
    list.Count = 1;
    Check(list.Notifications.SequenceEqual(new[]
    {
        ((nint)33, TListNotification.lnDeleted),
        ((nint)11, TListNotification.lnDeleted)
    }), "decreasing Count deletes and notifies from the last index down");
    Check(list.Count == 1 && list.Capacity == 8, "decreasing Count preserves capacity");

    list.Count = 4;
    Check(list.Notifications.Count == 2 && list.Skip(1).All(item => item == 0),
        "increasing Count after shrink appends nil entries without notifications");
    list.Clear();
    Check(list.Count == 0 && list.Capacity == 0, "Clear resets both Count and Capacity");
}

static void CheckNilExtractAndMoveNoOps()
{
    using var list = new RecordingList();
    list.Add(0);
    list.Add(17);
    list.Notifications.Clear();

    Check(list.Extract(0) == 0 && list.Count == 1 && list[0] == 17,
        "Extract removes the first nil item");
    Check(list.Notifications.SequenceEqual(new[] { ((nint)0, TListNotification.lnExtracted) }),
        "Extract reports nil with lnExtracted after suppressing lnDeleted");

    list.Notifications.Clear();
    list.Move(0, 0);
    list.Move(-2, -2);
    Check(list.Count == 1 && list[0] == 17 && list.Notifications.Count == 0,
        "Move with equal indexes is a no-op even for equal invalid indexes");

    list.Move(0, 0);
    try
    {
        list.Move(-1, 0);
        throw new InvalidOperationException("Move must reject an invalid current index when indexes differ");
    }
    catch (EListError)
    {
    }
}

CheckSourceAnchors();
CheckGrowthBands();
CheckCountAndCapacityNotifications();
CheckNilExtractAndMoveNoOps();
Console.WriteLine("Wave38/001 JClasses source-anchored boundary checks passed.");

sealed class RecordingList : CList
{
    public List<(nint Item, TListNotification Action)> Notifications { get; } = new();

    protected override void Notify(nint item, TListNotification action) => Notifications.Add((item, action));
}

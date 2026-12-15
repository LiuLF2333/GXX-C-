using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new Host();
Check(!Wave6ItemSetAbilityValueChangePolicy.Change(false, -1, "AddRate", 9, host), "closed form exits");
Check(host.Events.Count == 0, "closed form has no effects");

Check(!Wave6ItemSetAbilityValueChangePolicy.Change(true, -1, "AddRate", 9, host), "unselected item type is rejected");
Check(host.Events.SequenceEqual(new[] { "focus", "warning:请选择一个装备类型！:提示信息" }),
    "missing selection focuses before showing exact warning");
Check(host.Values.Count == 0 && host.ModifiedCount == 0, "rejected change has no config write or dirty mark");

host.Events.Clear();
Check(Wave6ItemSetAbilityValueChangePolicy.Change(true, 24, "AddValueMaxLimit2", int.MaxValue, host),
    "selected type accepts signed integer endpoint");
Check(host.Values.Single() == (24, "AddValueMaxLimit2", int.MaxValue), "writes selected config array slot");
Check(host.Events.SequenceEqual(new[] { "write:24:AddValueMaxLimit2:2147483647", "modified" }),
    "config write precedes modification marker");

host.Events.Clear();
Check(Wave6ItemSetAbilityValueChangePolicy.Change(true, 0, "AddRate", int.MinValue, host),
    "zero index and Int32 minimum are accepted");
Check(host.Values[^1] == (0, "AddRate", int.MinValue), "preserves lower integer boundary and array index");

var failure = new Host { OnWrite = () => throw new InvalidOperationException("config write") };
try
{
    Wave6ItemSetAbilityValueChangePolicy.Change(true, 3, "AddValueRate", 4, failure);
    throw new InvalidOperationException("expected write exception");
}
catch (InvalidOperationException ex) when (ex.Message == "config write")
{
    Check(failure.ModifiedCount == 0, "write exception prevents subsequent dirty marking");
}

Console.WriteLine("Wave6 ItemSet ability value change checks passed.");

sealed class Host : IItemSetAbilityValueChangeHost
{
    public List<string> Events { get; } = [];
    public List<(int Index, string Kind, int Value)> Values { get; } = [];
    public int ModifiedCount { get; private set; }
    public Action? OnWrite { get; init; }
    public void FocusItemTypeSelector() => Events.Add("focus");
    public void ShowNoItemTypeWarning(string message, string caption) => Events.Add($"warning:{message}:{caption}");
    public void WriteAbilityValue(int itemTypeIndex, string valueKind, int value)
    {
        Events.Add($"write:{itemTypeIndex}:{valueKind}:{value}");
        OnWrite?.Invoke();
        Values.Add((itemTypeIndex, valueKind, value));
    }
    public void MarkItemSetModified()
    {
        ModifiedCount++;
        Events.Add("modified");
    }
}

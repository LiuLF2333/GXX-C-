using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new Host();
TFrmMain_chkAutoGetServerListClick.Handle(new object(), host);
Check(host.Values.SequenceEqual(new[] { true }), "first click unconditionally sets the shared dirty flag");
TFrmMain_chkAutoGetServerListClick.Handle(null, host);
Check(host.Values.SequenceEqual(new[] { true, true }), "subsequent click assigns true again rather than toggling");

host.Dirty = true;
TFrmMain_chkAutoGetServerListClick.Handle(null, host);
Check(host.Dirty && host.Values.Count == 3, "already-dirty state remains true");

try
{
    TFrmMain_chkAutoGetServerListClick.Handle(null, null!);
    throw new InvalidOperationException("null host should fail");
}
catch (ArgumentNullException) { }

Console.WriteLine("MGL fragment 075 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Host : ITFrmMainChkAutoGetServerListClickHost
{
    public bool Dirty { get; set; }
    public List<bool> Values { get; } = new();

    public void SetResourcesChanged(bool changed)
    {
        Values.Add(changed);
        Dirty = changed;
    }
}

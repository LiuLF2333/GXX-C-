using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

sealed class RecordingHost : ITFrmMainChkMonsterConfigClickHost
{
    public bool ResourcesChanged { get; set; }
    public List<string> Calls { get; } = new();
    public void SetResourcesChanged(bool changed)
    {
        Calls.Add($"flag:{changed}");
        ResourcesChanged = changed;
    }
}

static class Program
{
    static void Main()
    {
        var host = new RecordingHost();
        TFrmMain_chkMonsterConfigClick.Handle(null, host);
        if (!host.ResourcesChanged || !host.Calls.SequenceEqual(new[] { "flag:True" }))
            throw new Exception("unchecked-to-changed transition must be one unconditional true assignment");

        host.Calls.Clear();
        TFrmMain_chkMonsterConfigClick.Handle(new object(), host);
        if (!host.ResourcesChanged || !host.Calls.SequenceEqual(new[] { "flag:True" }))
            throw new Exception("already-changed state and sender must not alter the handler effect");

        bool threw = false;
        try { TFrmMain_chkMonsterConfigClick.Handle(null, null!); }
        catch (ArgumentNullException) { threw = true; }
        if (!threw) throw new Exception("missing host must be rejected");

        Console.WriteLine("chkMonsterConfigClick checks passed");
    }
}

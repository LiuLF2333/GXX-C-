using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new GhostHost { CurrentX = 23, CurrentY = 41 };
CopyMonsterGhostPolicy.MakeGhost(host);
Check(host.Events.SequenceEqual(new[] { "logout:23,41", "base-ghost" }),
    "the hero logout effect is sent at the current coordinates before the inherited ghost transition");

var throwingHost = new GhostHost { ThrowOnSend = true };
bool propagated = false;
try { CopyMonsterGhostPolicy.MakeGhost(throwingHost); }
catch (InvalidOperationException ex) when (ex.Message == "send failed") { propagated = true; }
Check(propagated, "message callback exceptions propagate");
Check(throwingHost.Events.SequenceEqual(new[] { "logout:0,0" }),
    "a failed logout send prevents the inherited ghost transition");

bool nullRejected = false;
try { CopyMonsterGhostPolicy.MakeGhost(null!); }
catch (ArgumentNullException ex) when (ex.ParamName == "host") { nullRejected = true; }
Check(nullRejected, "missing host is rejected explicitly");

Console.WriteLine("CopyMonsterGhostPolicy checks passed.");

sealed class GhostHost : ICopyMonsterGhostHost
{
    public int CurrentX { get; init; }
    public int CurrentY { get; init; }
    public bool ThrowOnSend { get; init; }
    public List<string> Events { get; } = [];

    public void SendHeroLogoutEffect()
    {
        Events.Add($"logout:{CurrentX},{CurrentY}");
        if (ThrowOnSend) throw new InvalidOperationException("send failed");
    }

    public void MakeBaseGhost() => Events.Add("base-ghost");
}

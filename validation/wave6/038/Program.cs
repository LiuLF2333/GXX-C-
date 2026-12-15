using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var host = new Host();
if (!MagicResurrectionPolicy.MagReturn(137, host)) throw new InvalidOperationException("MagReturn succeeds unconditionally.");
if (!host.Events.SequenceEqual(["revive", "hp:137", "message:20064:0:0:0:0:"]))
    throw new InvalidOperationException($"Effects must preserve source order and payload: {string.Join(",", host.Events)}");

var negativeMaxHpHost = new Host();
MagicResurrectionPolicy.MagReturn(-1, negativeMaxHpHost);
if (!negativeMaxHpHost.Events.SequenceEqual(["revive", "hp:-1", "message:20064:0:0:0:0:"]))
    throw new InvalidOperationException("The policy must pass MaxHP through unchanged without inventing a clamp.");

var failedRevive = new Host { ThrowOnRevive = true };
try { MagicResurrectionPolicy.MagReturn(10, failedRevive); throw new InvalidOperationException("Expected host exception."); }
catch (ApplicationException ex) when (ex.Message == "revive") { }
if (failedRevive.Events.Count != 1) throw new InvalidOperationException("Revive exception must short-circuit health and messaging.");

Console.WriteLine("Wave6 Magic.MagReturn checks passed.");

sealed class Host : IMagicResurrectionHost
{
    public List<string> Events { get; } = [];
    public bool ThrowOnRevive { get; init; }
    public void ReviveTarget() { Events.Add("revive"); if (ThrowOnRevive) throw new ApplicationException("revive"); }
    public void SetTargetHitPoints(int hitPoints) => Events.Add($"hp:{hitPoints}");
    public void SendAbilityUpdate(int messageCode, int param1, int param2, int param3, int param4, string text) =>
        Events.Add($"message:{messageCode}:{param1}:{param2}:{param3}:{param4}:{text}");
}

using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var ordinary = Wave9_082_FireDragonCoordinatePolicy.Parse("10,20");
Check(ordinary == (10, 20), "GetValidStr3 writes the first token to Dest (X) and returns the remainder (Y)");

var tabSeparated = Wave9_082_FireDragonCoordinatePolicy.Parse("-4\t17");
Check(tabSeparated == (-4, 17), "tab is also a Delphi coordinate delimiter");

var repeated = Wave9_082_FireDragonCoordinatePolicy.Parse("10,,20");
Check(repeated == (10, 0), "only the first delimiter splits; a leading delimiter in the remainder defaults Y to zero");

var leadingDelimiter = Wave9_082_FireDragonCoordinatePolicy.Parse(",10");
Check(leadingDelimiter == (10, 0), "GetValidStr3 discards leading delimiters before its token");

var noDelimiter = Wave9_082_FireDragonCoordinatePolicy.Parse("12");
Check(noDelimiter == (12, 0), "no delimiter leaves Dest equal to the source and the function result empty");

var malformed = Wave9_082_FireDragonCoordinatePolicy.Parse("x,20");
Check(malformed == (0, 20), "Delphi Str_ToInt defaults malformed fields to zero");

var leadingRepeated = Wave9_082_FireDragonCoordinatePolicy.Parse(",,10,,20");
Check(leadingRepeated == (10, 0), "leading delimiters are skipped and a delimiter remainder is parsed as a whole");

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FireDragon.pas"));
string staged = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FireDragon.cs"));
Check(delphi.Contains("nX := Str_ToInt(s2C, 0)", StringComparison.Ordinal) &&
      delphi.Contains("nY := Str_ToInt(s30, 0)", StringComparison.Ordinal) &&
      delphi.Contains("s30 := GetValidStr3(Str1, s2C, [',', #9])", StringComparison.Ordinal),
    "source assigns GetValidStr3's Dest token to X and its return remainder to Y");
Check(staged.Contains("Wave9_082_FireDragonCoordinatePolicy.Parse(coordinate)", StringComparison.Ordinal),
    "shared FireDragon guard delegates coordinate parsing to the Delphi-compatible policy");

VerifyAttackTargetApi(
    "legacy FireDragonGuard",
    host => new FireDragonGuard(host),
    "FireDragon.cs");
VerifyAttackTargetApi(
    "source-specific TFireDragonGuard",
    host => new TFireDragonGuard(host),
    "ObjFireDragon.cs");

Console.WriteLine("Wave9/082 FireDragon coordinate checks passed.");

static void VerifyAttackTargetApi(
    string label,
    Func<RecordingHost, FireDragonActor> createGuard,
    string sourceFile)
{
    var host = new RecordingHost();
    var guard = createGuard(host);
    switch (guard)
    {
        case FireDragonGuard legacy:
            legacy.AttackCoordinates = "10,20|30\t40|,5|x,20";
            break;
        case TFireDragonGuard sourceSpecific:
            sourceSpecific.AttackCoordinates = "10,20|30\t40|,5|x,20";
            break;
        default:
            throw new InvalidOperationException($"Unexpected guard type for {label}");
    }

    Check(guard.AttackTarget(), $"{label} AttackTarget succeeds when the cooldown has elapsed");
    Check(host.FireBurnCoordinates.SequenceEqual(new[] { (10, 20), (30, 40), (5, 0), (0, 20) }),
        $"{label} AttackTarget forwards Delphi-mapped coordinates to the fire-burn API");

    string stagedSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, sourceFile));
    Check(stagedSource.Contains("Wave9_082_FireDragonCoordinatePolicy.Parse(coordinate)", StringComparison.Ordinal),
        $"{label} production implementation uses the recovered coordinate policy");
}

sealed class RecordingHost : IObjFireDragonHost
{
    public List<(int X, int Y)> FireBurnCoordinates { get; } = new();

    public uint GetTickCount() => 100_000;
    public int NextRandom(int exclusiveUpperBound) => 0;
    public int GetNextDirection(int fromX, int fromY, int toX, int toY) => 0;
    public bool IsProperTarget(IFireDragonActor attacker, IFireDragonTarget target) => true;
    public IReadOnlyList<IFireDragonVisibleActor?> GetVisibleActors(IFireDragonActor owner) => Array.Empty<IFireDragonVisibleActor?>();
    public IReadOnlyList<IFireDragonTarget?> GetMonsterObjects() => Array.Empty<IFireDragonTarget?>();
    public IReadOnlyList<IFireDragonTarget?> GetMapBaseObjects(IFireDragonActor owner, int x, int y, int range) => Array.Empty<IFireDragonTarget?>();
    public void SetTarget(IFireDragonActor owner, IFireDragonTarget target) { }
    public void SendMessage(IFireDragonTarget recipient, IFireDragonActor source, int message, int p1, int p2, int p3, int p4, string text) { }
    public void SendReferenceMessage(IFireDragonActor source, int message, int p1, int p2, int p3, object? reference, string text, int delay = 0) { }
    public void SendAttackMessage(IFireDragonActor owner, int message, int direction, int x, int y) { }
    public void SendDelayMessage(IFireDragonActor owner, int message, int power, int packedPosition, int attackType, IFireDragonTarget target, string text, int delay) { }
    public void AddFireBurnEvent(IFireDragonActor owner, int x, int y, int eventType, int duration, int damage) => FireBurnCoordinates.Add((x, y));
    public void SearchTarget(FireDragonMonster monster) { }
    public void SearchTarget(IFireDragonActor owner) { }
    public void ClearVisibleActors(IFireDragonActor owner) { }
    public void RunBase(IFireDragonActor actor) { }
    public void RecalculateBaseAbility(IFireDragonActor actor) { }
    public void LogException(string message) => throw new InvalidOperationException(message);
    public void SendTargetReferenceMessage(IFireDragonTarget recipient, int message, int p1, int p2, int p3, object? reference, string text, int delay = 0) { }
    public void SendTargetMessage(IFireDragonTarget recipient, int message, int p1, int p2, int p3, int p4, string text, int delay = 0) { }
}

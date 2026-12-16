using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "UsrEngn.pas"));
string config = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
Check(pas.Contains("abs(PlayObject.m_nCurrX - nX) < nRange", StringComparison.Ordinal) &&
      pas.Contains("abs(PlayObject.m_nCurrY - nY) < nRange", StringComparison.Ordinal),
    "Delphi uses signed 32-bit coordinate subtraction and Abs in both dimensions");
Check(config.Contains("-$Q-", StringComparison.Ordinal),
    "the M2Server source disables integer overflow checking");

using var engine = new UserEngine(new Host());
Check(engine.AddPlayObject(new TestPlayer("MinX", int.MinValue, 0)), "register Int32.MinValue X player");
Check(engine.AddPlayObject(new TestPlayer("MinY", 0, int.MinValue)), "register Int32.MinValue Y player");
Check(engine.AddPlayObject(new TestPlayer("WrappedX", int.MaxValue, 0)), "register subtraction-wrap player");

Check(engine.GetMapOfRangeHumanCount("MapA", 0, 0, 1) == 2,
    "unchecked Delphi Abs(Int32.MinValue) stays negative and satisfies a positive strict range");
Check(engine.GetMapOfRangeHumanCount("MapA", -1, 0, 1) == 1,
    "unchecked coordinate subtraction wraps to Int32.MinValue before Abs");
Check(engine.GetMapOfRangeHumanCount("MapA", 0, 0, 0) == 0 &&
      engine.GetMapOfRangeHumanCount("MapA", 0, 0, -1) == 0,
    "zero and negative strict ranges match no players");
Check(engine.GetMapOfRangeHumanCount("OtherMap", 0, 0, 1) == 0,
    "the map filter is preserved at the arithmetic edge");

Console.WriteLine("UsrEngn range arithmetic Delphi parity checks passed.");

sealed class Host : IUserEngineHost
{
    public bool CheckHumanInSaveList(string account, string characterName) => false;
    public IPlayerObject? CreateDummy(DummyLogon dummy) => null;
    public string GetHomeMap(IPlayerObject player, out int x, out int y) { x = 0; y = 0; return string.Empty; }
}

sealed class TestPlayer(string characterName, int x, int y) : IPlayerObject
{
    public string CharacterName { get; } = characterName;
    public string Account => "account";
    public string MapName => "MapA";
    public int X { get; } = x;
    public int Y { get; } = y;
    public bool IsGhost => false;
    public bool IsOffline => false;
    public bool IsDummy => false;
    public bool IsPasswordLocked => false;
    public bool IsObserverMode => false;
    public bool IsAdminMode => false;
    public string HomeMap { get; set; } = string.Empty;
    public int HomeX { get; set; }
    public int HomeY { get; set; }
}

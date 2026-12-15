using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var runtime = new FakeRuntime { Tick = 1234 };
var hero = new HeroCombatFlagActor { Race = HeroCombatRace.Hero, PkPoints = 0 };
var attacker = new HeroCombatFlagActor { Race = HeroCombatRace.Player, PkPoints = 0 };
Assert(HeroCombatFlags.SetPkFlag(hero, attacker, runtime), "first legal human attacker should be flagged");
Assert(attacker.PkTick == 1234 && attacker.PkFlag, "tick and flag mutation");
Assert(runtime.Events.SequenceEqual(["tick", "color"]), "tick/flag/color ordering");
Assert(runtime.ColorObservedFlag && runtime.ColorObservedTick == 1234, "flag/tick are visible to color refresh");

runtime.Reset(5678);
Assert(HeroCombatFlags.SetPkFlag(hero, attacker, runtime), "repeat call still enters policy block");
Assert(attacker.PkTick == 5678 && attacker.PkFlag, "repeat call refreshes attacker's PK tick");
Assert(runtime.Events.SequenceEqual(["tick"]), "already-flagged attacker does not refresh name color again");

var noFlagHero = new HeroCombatFlagActor { Race = HeroCombatRace.Hero, PkFlag = true };
var untouchedAttacker = new HeroCombatFlagActor { Race = HeroCombatRace.Player, PkTick = 42 };
runtime.Reset(99);
Assert(!HeroCombatFlags.SetPkFlag(noFlagHero, untouchedAttacker, runtime), "PK-flagged receiver blocks policy");
Assert(untouchedAttacker.PkTick == 42 && !untouchedAttacker.PkFlag && runtime.Events.Count == 0, "receiver guard is a no-op");

foreach (string zone in new[] { "fight", "fight3", "fight4" })
{
    var zonedHero = new HeroCombatFlagActor { Race = HeroCombatRace.Hero };
    if (zone == "fight") zonedHero.InFightZone = true;
    if (zone == "fight3") zonedHero.InFight3Zone = true;
    if (zone == "fight4") zonedHero.InFight4Zone = true;
    var zoneAttacker = new HeroCombatFlagActor { Race = HeroCombatRace.Player };
    runtime.Reset(9);
    Assert(!HeroCombatFlags.SetPkFlag(zonedHero, zoneAttacker, runtime), $"{zone} suppresses PK flag");
    Assert(zoneAttacker.PkTick == 0 && !zoneAttacker.PkFlag && runtime.Events.Count == 0, $"{zone} leaves attacker untouched");
}

foreach (var pair in new[]
{
    (HeroCombatRace.Player, 200), (HeroCombatRace.Hero, 200), (HeroCombatRace.PlayMonster, 200)
})
{
    var attackerAtPkLevelTwo = new HeroCombatFlagActor { Race = pair.Item1, PkPoints = pair.Item2 };
    runtime.Reset(10);
    Assert(!HeroCombatFlags.SetPkFlag(hero, attackerAtPkLevelTwo, runtime), $"{pair.Item1} PK level >= 2 blocks");
    Assert(!attackerAtPkLevelTwo.PkFlag && runtime.Events.Count == 0, "PK-level no-op");
}

var otherRaceWithHighPoints = new HeroCombatFlagActor { Race = HeroCombatRace.Other, PkPoints = 900 };
runtime.Reset(11);
Assert(HeroCombatFlags.SetPkFlag(hero, otherRaceWithHighPoints, runtime), "non-smart attacker races use PK level zero");
Assert(otherRaceWithHighPoints.PkFlag, "other race receives flag");

var alreadyHighPkHero = new HeroCombatFlagActor { Race = HeroCombatRace.Hero, PkPoints = 200 };
var lowAttacker = new HeroCombatFlagActor { Race = HeroCombatRace.Player };
runtime.Reset(12);
Assert(!HeroCombatFlags.SetPkFlag(alreadyHighPkHero, lowAttacker, runtime), "hero PK level >= 2 blocks");
Assert(runtime.Events.Count == 0 && lowAttacker.PkTick == 0, "hero PK guard has no side effects");

var humanMonster = new HeroCombatFlagActor { Race = HeroCombatRace.HumanMonster };
var playerAttacker = new HeroCombatFlagActor { Race = HeroCombatRace.Player };
runtime.Reset(13);
Assert(!HeroCombatFlags.SetPkFlag(humanMonster, playerAttacker, runtime), "human-form monster never flags an attacker");
Assert(runtime.Events.Count == 0 && !playerAttacker.PkFlag, "human-monster suppression no-op");

Console.WriteLine("Hero combat PK flag policy checks passed");

static void Assert(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class FakeRuntime : IHeroCombatFlagRuntime
{
    public uint Tick { get; set; }
    public List<string> Events { get; } = [];
    public bool ColorObservedFlag { get; private set; }
    public uint ColorObservedTick { get; private set; }

    public uint GetTickCount()
    {
        Events.Add("tick");
        return Tick;
    }

    public void RefreshNameColor(HeroCombatFlagActor actor)
    {
        Events.Add("color");
        ColorObservedFlag = actor.PkFlag;
        ColorObservedTick = actor.PkTick;
    }

    public void Reset(uint tick)
    {
        Tick = tick;
        Events.Clear();
        ColorObservedFlag = false;
        ColorObservedTick = 0;
    }
}

using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
static void Check(bool c, string m) { if (!c) throw new Exception(m); }
var s=new MonsterInitializationState { DuplicateTileMode=true, Unknown554=true, ThinkTick=99, ViewRange=99, RunTime=99, SearchTime=99, SearchTick=99, RaceServer=0 };
var h=new Host(); MonsterInitializationPolicy.Initialize(s,h);
Check(h.Events.SequenceEqual(new[]{"inherited","tick","random:2000","tick"}), "inherited/tick/random/tick ordering");
Check(s.ThinkTick==10 && s.SearchTick==20 && s.SearchTime==3500 && s.ViewRange==5 && s.RunTime==250 && s.RaceServer==80 && !s.DuplicateTileMode && !s.Unknown554,"exact constructor defaults and returned values");
Console.WriteLine("MonsterInitializationPolicy checks passed.");
sealed class Host:IMonsterInitializationHost { public List<string> Events=[]; int tick; public void InitializeAnimalObject()=>Events.Add("inherited"); public uint MyGetTickCount(){Events.Add("tick");return (uint)(++tick*10);} public int Random(int n){Events.Add($"random:{n}");return 500;} }

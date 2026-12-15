using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
static void Check(bool c,string m){if(!c)throw new Exception(m);}
var h=new Host(0); WealthAnimalDamagePolicy.Apply(0,false,false,h); Check(h.Events.Count==0,"zero damage no effects"); WealthAnimalDamagePolicy.Apply(5,true,false,h); Check(h.Events.Count==0,"dead target short-circuit");
WealthAnimalDamagePolicy.Apply(8,false,true,h); Check(h.Events.SequenceEqual(new[]{"damage:8"}),"already-crazy only damages; no random");
h=new Host(0); WealthAnimalDamagePolicy.Apply(9,false,false,h); Check(h.Events.SequenceEqual(new[]{"damage:9","random:100","crazy:100","broadcast:"+WealthAnimalDamagePolicy.CrazyModeMessage}),"damage then proc/open/broadcast");
h=new Host(1); WealthAnimalDamagePolicy.Apply(9,false,false,h); Check(h.Events.SequenceEqual(new[]{"damage:9","random:100"}),"nonzero roll has no mode change"); Console.WriteLine("WealthAnimalDamagePolicy checks passed.");
sealed class Host(int roll):IWealthAnimalDamageHost { public List<string> Events=[]; public void DamageHealth(int d)=>Events.Add($"damage:{d}"); public int Random(int n){Events.Add($"random:{n}");return roll;} public void OpenCrazyMode(int s)=>Events.Add($"crazy:{s}"); public void Broadcast(string m)=>Events.Add("broadcast:"+m); }

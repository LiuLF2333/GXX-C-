using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
static void Check(bool c,string m){if(!c)throw new Exception(m);}
var lookup=new Lookup(); int w=HeroEquippedWeightPolicy.GetUserItemWeight(2,new[]{10,11,12,13},new[]{20,21,22},new[]{30,31},1,2,0,1,lookup);
Check(lookup.Calls.SequenceEqual(new[]{10,13,20,22,30,31}),"excluded slots and lookup order actual="+string.Join(",",lookup.Calls)); Check(w==1+4+6+7+8+9,"weight sum");
lookup=new Lookup(); w=HeroEquippedWeightPolicy.GetUserItemWeight(-1,new[]{1,2,3},Array.Empty<int>(),Array.Empty<int>(),0,-1,0,-1,lookup); Check(lookup.Calls.SequenceEqual(new[]{1,2,3}),"exclude=-1 includes all equipped slots including weapon/offhand");
lookup=new Lookup{Values={ [1]=40000,[2]=40000,[3]=5 }}; w=HeroEquippedWeightPolicy.GetUserItemWeight(-1,Array.Empty<int>(),new[]{1,2,3},Array.Empty<int>(),0,2,0,-1,lookup); Check(w==65535,"jewelry total clamps to UInt16 max"); Console.WriteLine("HeroEquippedWeightPolicy checks passed.");
sealed class Lookup:IHeroEquippedItemWeightLookup { public List<int> Calls=[]; public Dictionary<int,int> Values=new(){{10,1},{13,4},{20,6},{22,7},{30,8},{31,9}}; public int? GetStandardItemWeight(int i){Calls.Add(i);return Values.TryGetValue(i,out var v)?v:0;} }


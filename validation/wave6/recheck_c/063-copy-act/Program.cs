using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
static void Check(bool c,string m){if(!c)throw new Exception(m);}
int calls=0; bool result=CopyMonsterActThinkPolicy.ActThink(0,new CopyMonsterTargetState{RaceServer=1,InSafeZone=true},()=>{calls++;return false;}); Check(result&&calls==0,"player master and safe player target short circuit inherited think");
result=CopyMonsterActThinkPolicy.ActThink(2,new CopyMonsterTargetState{RaceServer=1,InSafeZone=true},()=>{calls++;return true;}); Check(result&&calls==1,"other master delegates inherited think");
result=CopyMonsterActThinkPolicy.ActThink(0,new CopyMonsterTargetState{RaceServer=1,InSafeZone=false},()=>{calls++;return false;}); Check(!result&&calls==2,"not safe delegates inherited think"); bool threw=false; try{CopyMonsterActThinkPolicy.ActThink(1,null,()=>true);}catch(NullReferenceException){threw=true;} Check(threw,"nil target dereference propagates for player/hero master");
Console.WriteLine("CopyMonsterActThinkPolicy checks passed.");

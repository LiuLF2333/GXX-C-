using GameOfGeeM2.CSharp.M2Engine;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Require(NpcCommon.NpcProcessCommand.Count == 68, "process-command registration count");
Require(NpcCommon.CmdConditionList.Count == 277, "condition registration count");
Require(NpcCommon.CmdActionList.Count == 726, "action registration count");
Require(NpcCommon.NpcVarNameList.Count == 740, "variable registration count");

Require(NpcCommon.CheckLableNpcProcessCommand("@RECLAIMITEM"), "process commands are case-insensitive");
Require(!NpcCommon.CheckLableNpcProcessCommand("@unknown"), "unknown process command");
Require(NpcCommon.TryGetProcessCommandCode("@@BuHero", out var processCode) && processCode == 6,
    "historical duplicate process-label mapping");
Require(NpcCommon.TryGetConditionCode("checkmobilebind", out var conditionCode) && conditionCode == 240,
    "condition lookup");
Require(NpcCommon.TryGetActionCode("sum", out var actionCode) && actionCode == NpcCommon.nNA_DEC,
    "SUM is intentionally mapped to DEC in the Delphi registration table");
Require(NpcCommon.TryGetVariableCode("$h.combatpower", out var variableCode) && variableCode == 1208,
    "variable lookup");
Require(!NpcCommon.TryGetVariableCode(null, out _), "null input is rejected");
Require(NpcCommon.nNC_CheckShieldStateOpen == 270 && NpcCommon.nNVN_PlayerBuyMoneyTypeValue == 2019,
    "sparse/extended constants retain their Delphi values");

Console.WriteLine("NpcCommon constants and registry checks passed.");

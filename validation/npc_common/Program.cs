using GameOfGeeM2.CSharp.M2Engine;

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static void RequireCount<T>(IReadOnlyList<T> entries, int expected, string name) =>
    Require(entries.Count == expected, $"{name}: expected {expected}, got {entries.Count}");

RequireCount(NpcCommon.NpcProcessCommand, 68, nameof(NpcCommon.NpcProcessCommand));
RequireCount(NpcCommon.CmdConditionList, 277, nameof(NpcCommon.CmdConditionList));
RequireCount(NpcCommon.CmdActionList, 726, nameof(NpcCommon.CmdActionList));
RequireCount(NpcCommon.NpcVarNameList, 740, nameof(NpcCommon.NpcVarNameList));

Require(NpcCommon.CheckLableNpcProcessCommand("@@CreateHero"), "Process labels are case-insensitive.");
Require(NpcCommon.TryGetProcessCommandCode("@@createhero", out var processCode) && processCode == NpcCommon.nNF_CreateHero,
    "Process label code lookup should match its declared value.");
Require(NpcCommon.TryGetConditionCode("checkstatevalue", out var conditionCode) && conditionCode == 275,
    "The trailing condition aliases should resolve to their source codes.");
Require(NpcCommon.TryGetActionCode("kick", out var actionCode) && actionCode == NpcCommon.nNA_KICK,
    "Duplicate action names should retain the first source code.");
Require(NpcCommon.TryGetVariableCode("$h.curitemmakeindex", out var variableCode) &&
        variableCode == NpcCommon.nNVN_H_CurrentItemMakeIndex,
    "Variable lookup should be case-insensitive and resolve the declared code.");

Require(!NpcCommon.TryGetConditionCode("CHECKITEMBIND", out _),
    "CHECKITEMBIND is retired in the Delphi source and must stay out of the active table.");
Require(!NpcCommon.TryGetActionCode("GOQUEST", out _) && !NpcCommon.TryGetActionCode("ENDQUEST", out _) &&
        !NpcCommon.TryGetActionCode("SETITEMBIND", out _),
    "Retired actions must stay out of the active table.");
Require(!NpcCommon.TryGetActionCode(null, out var nullCode) && nullCode == 0,
    "Null lookups should fail with the default out value.");
Require(!NpcCommon.TryGetVariableCode("$NOT_A_NPC_VARIABLE", out _), "Unknown variable names should fail lookup.");

try
{
    ((IList<NpcCommonEntry>)NpcCommon.CmdConditionList).Add(new("SHOULDNOTBEADDED", -1));
    throw new InvalidOperationException("Registry views must be read-only.");
}
catch (NotSupportedException)
{
    // The public view is a read-only wrapper over the private registry.
}

Console.WriteLine("NpcCommon registry checks passed.");

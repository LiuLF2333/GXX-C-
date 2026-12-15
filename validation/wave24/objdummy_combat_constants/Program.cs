using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException("FAILED: " + message);
}

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
var constantsDir = Path.Combine(root, "staged/M2Engine/RecoveredSlices");
var newConstants = File.ReadAllText(Path.Combine(constantsDir, "ObjDummyCombatConstants.cs"));
var sharedConstants = File.ReadAllText(Path.Combine(constantsDir, "M2GameplayConstants.cs"));
var skills = File.ReadAllText(Path.Combine(root, "staged/M2Engine/M2Share.cs"));
var common = File.ReadAllText(Path.Combine(root, "../Common/Grobal2.pas"));
var m2Share = File.ReadAllText(Path.Combine(root, "../M2Engine/M2Share.pas"));
var objDummy = File.ReadAllText(Path.Combine(root, "../M2Engine/ObjDummy.pas"));

static void HasConstant(string source, string name, int value, string label)
{
    var pattern = $@"public const (?:int|byte|ushort) {Regex.Escape(name)}\s*=\s*{value}\s*;";
    Check(Regex.IsMatch(source, pattern), $"{label}: {name} = {value}");
}

// The three role ordinals drive ObjDummy's walk/attack cadence switch.
HasConstant(newConstants, "JOB_WARR", 0, "shared C# job ordinal");
HasConstant(newConstants, "JOB_WIZARD", 1, "shared C# job ordinal");
HasConstant(newConstants, "JOB_TAOS", 2, "shared C# job ordinal");
Check(common.Contains("JOB_WARR = 0", StringComparison.Ordinal) &&
      common.Contains("JOB_WIZARD = 1", StringComparison.Ordinal) &&
      common.Contains("JOB_TAOS = 2", StringComparison.Ordinal), "Delphi job source anchors");
Check(objDummy.Contains("case m_btJob of", StringComparison.Ordinal) &&
      objDummy.Contains("case m_btJob of", StringComparison.Ordinal), "Delphi ObjDummy role switch anchors");

// Attack-mode ordinals are shared even though this slice currently checks HAM_GUILD.
var attackModes = new (string Name, int Value)[]
{
    ("HAM_ALL", 0), ("HAM_PEACE", 1), ("HAM_DEAR", 2), ("HAM_MASTER", 3),
    ("HAM_GROUP", 4), ("HAM_GUILD", 5), ("HAM_PKATTACK", 6), ("HAM_NATION", 7)
};
foreach (var (name, value) in attackModes)
{
    HasConstant(newConstants + sharedConstants, name, value, "shared C# attack mode");
    Check(common.Contains($"{name} = {value}", StringComparison.Ordinal), $"Delphi attack mode {name} anchor");
}
Check(objDummy.Contains("m_btAttatckMode <> HAM_GUILD", StringComparison.Ordinal), "Delphi ObjDummy guild-mode condition");

// Compile and reflect the actual shared declarations so this catches duplicate or malformed constants.
var expectedShared = new Dictionary<string, int>
{
    [nameof(TBaseObject.JOB_WARR)] = 0,
    [nameof(TBaseObject.JOB_WIZARD)] = 1,
    [nameof(TBaseObject.JOB_TAOS)] = 2,
    [nameof(TBaseObject.HAM_ALL)] = 0,
    [nameof(TBaseObject.HAM_PEACE)] = 1,
    [nameof(TBaseObject.HAM_DEAR)] = 2,
    [nameof(TBaseObject.HAM_MASTER)] = 3,
    [nameof(TBaseObject.HAM_GROUP)] = 4,
    [nameof(TBaseObject.HAM_GUILD)] = 5,
    [nameof(TBaseObject.HAM_PKATTACK)] = 6,
    [nameof(TBaseObject.HAM_NATION)] = 7,
};
foreach (var (name, value) in expectedShared)
{
    var field = typeof(TBaseObject).GetField(name, BindingFlags.Public | BindingFlags.Static);
    Check(field is not null && Convert.ToInt32(field.GetRawConstantValue()) == value,
        $"compiled shared constant {name} = {value}");
}

// Race, direction, custom skill range, and combat skill ids already existed in shared constants.
var sharedGameplay = new (string Name, int Value)[]
{
    ("RC_PLAYOBJECT", 0), ("RC_NPC", 10), ("RC_ANIMAL", 50), ("RC_ARCHERGUARD", 112),
    ("DR_UP", 0), ("DR_UPRIGHT", 1), ("DR_RIGHT", 2), ("DR_DOWNRIGHT", 3),
    ("DR_DOWN", 4), ("DR_DOWNLEFT", 5), ("DR_LEFT", 6), ("DR_UPLEFT", 7),
    ("CUSTOM_MAGIC_START_ID", 1000), ("CUSTOM_MAGIC_COUNT", 300)
};
foreach (var (name, value) in sharedGameplay)
    HasConstant(sharedConstants, name, value, "existing shared C# gameplay constant");

var combatSkills = new (string Name, int Value)[]
{
    ("SKILL_FIRESWORD", 26), ("SKILL_MOOTEBO", 27), ("SKILL_GROUPDEDING", 39),
    ("SKILL_42", 42), ("SKILL_56", 56), ("SKILL_66", 66), ("SKILL_75", 75),
    ("SKILL_113", 113), ("SKILL_114", 114), ("SKILL_115", 115)
};
foreach (var (name, value) in combatSkills)
{
    HasConstant(sharedConstants, name, value, "existing shared C# TBaseObject skill");
    HasConstant(skills, name, value, "existing shared C# skill id");
    Check(Regex.IsMatch(m2Share, $@"\b{Regex.Escape(name)}:\s*Word\s*=\s*{value}\s*;"), $"Delphi skill value {name}");
    Check(objDummy.Contains(name, StringComparison.Ordinal) ||
          Regex.IsMatch(objDummy, $@"\b{value}\b"), $"Delphi ObjDummy uses skill id {name}");
}

Console.WriteLine("Wave24 ObjDummy combat constant checks passed.");

namespace GameOfGeeM2.CSharp.M2Engine
{
    public partial class TBaseObject { }
}

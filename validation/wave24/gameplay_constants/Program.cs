using System.Reflection;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var expected = new Dictionary<string, int>
{
    [nameof(TBaseObject.CLIENT_VERSION_NUMBER)] = 120040918,
    [nameof(TBaseObject.CUSTOM_MAGIC_START_ID)] = 1000,
    [nameof(TBaseObject.CUSTOM_MAGIC_COUNT)] = 300,
    [nameof(TBaseObject.DR_UP)] = 0,
    [nameof(TBaseObject.DR_DOWN)] = 4,
    [nameof(TBaseObject.DR_UPLEFT)] = 7,
    [nameof(TBaseObject.HAM_GUILD)] = 5,
    [nameof(TBaseObject.RC_PLAYOBJECT)] = 0,
    [nameof(TBaseObject.RC_NPC)] = 10,
    [nameof(TBaseObject.RC_ANIMAL)] = 50,
    [nameof(TBaseObject.RC_ARCHERGUARD)] = 112,
    [nameof(TBaseObject.RM_WALK)] = 20002,
    [nameof(TBaseObject.RM_RUN)] = 20004,
    [nameof(TBaseObject.SKILL_FIRESWORD)] = 26,
    [nameof(TBaseObject.SKILL_MOOTEBO)] = 27,
    [nameof(TBaseObject.SKILL_GROUPDEDING)] = 39,
    [nameof(TBaseObject.SKILL_42)] = 42,
    [nameof(TBaseObject.SKILL_56)] = 56,
    [nameof(TBaseObject.SKILL_66)] = 66,
    [nameof(TBaseObject.SKILL_75)] = 75,
    [nameof(TBaseObject.SKILL_113)] = 113,
    [nameof(TBaseObject.SKILL_114)] = 114,
    [nameof(TBaseObject.SKILL_115)] = 115,
    [nameof(TBaseObject.ET_FIRE)] = 5,
};

foreach (var pair in expected)
{
    var field = typeof(TBaseObject).GetField(pair.Key, BindingFlags.Public | BindingFlags.Static);
    Check(field is not null && Convert.ToInt32(field.GetRawConstantValue()) == pair.Value,
        $"{pair.Key} keeps the Delphi ordinal");
}

string grobal2 = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Grobal2.pas"));
string m2Share = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Share.pas"));
Check(grobal2.Contains("CLIENT_VERSION_NUMBER = 120040918", StringComparison.Ordinal), "Delphi client version anchor");
Check(grobal2.Contains("CUSTOM_MAGIC_START_ID = 1000", StringComparison.Ordinal), "Delphi custom magic start anchor");
Check(grobal2.Contains("DR_UP = 0", StringComparison.Ordinal) && grobal2.Contains("HAM_GUILD = 5", StringComparison.Ordinal), "Delphi direction and attack mode anchors");
Check(grobal2.Contains("RC_ARCHERGUARD = 112", StringComparison.Ordinal) && grobal2.Contains("RM_WALK = 20002", StringComparison.Ordinal), "Delphi race and movement anchors");
Check(m2Share.Contains("SKILL_FIRESWORD: Word = 26", StringComparison.Ordinal) && m2Share.Contains("SKILL_115: Word = 115", StringComparison.Ordinal), "Delphi skill ordinals");
Console.WriteLine("Wave24 M2 gameplay constants checks passed.");

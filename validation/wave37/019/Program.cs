using System.Runtime.InteropServices;
using System.Reflection;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Definition.pas"));
string cfg = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
Check(cfg.Contains("-$Z1", StringComparison.OrdinalIgnoreCase), "M2Server selects one-byte Delphi enums");

var sourceConstants = Regex.Matches(pas, @"(?m)^\s*(?<name>(?:POISON|STATE)_[A-Z0-9_]+)\s*=\s*(?<value>\d+)\b")
    .Cast<Match>()
    .ToDictionary(match => match.Groups["name"].Value, match => int.Parse(match.Groups["value"].Value));
var stagedConstants = typeof(M2DefinitionConstants)
    .GetFields(BindingFlags.Public | BindingFlags.Static)
    .Where(field => (field.Attributes & FieldAttributes.Literal) != 0)
    .ToDictionary(field => field.Name, field => (int)field.GetRawConstantValue()!);
Check(sourceConstants.Count != 0 && sourceConstants.Count == stagedConstants.Count &&
      sourceConstants.All(pair => stagedConstants.TryGetValue(pair.Key, out int value) && value == pair.Value),
    "all represented poison/state constants match their Delphi values");

static void CheckEnum<TEnum>(string sourceDeclaration, params string[] expectedMembers)
    where TEnum : struct, Enum
{
    Type type = typeof(TEnum);
    Check(Enum.GetUnderlyingType(type) == typeof(byte), $"{type.Name} uses one-byte storage");
    string[] actualMembers = Enum.GetNames(type);
    Check(actualMembers.SequenceEqual(expectedMembers), $"{type.Name} declaration order and names");
    Check(Marshal.SizeOf(Enum.GetUnderlyingType(type)) == 1, $"{type.Name} marshalled width");

    string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Definition.pas"));
    Check(pascal.Contains(sourceDeclaration, StringComparison.Ordinal), $"Delphi source declaration for {type.Name}");
    for (int ordinal = 0; ordinal < expectedMembers.Length; ordinal++)
        Check(Convert.ToInt32(Enum.Parse(type, expectedMembers[ordinal])) == ordinal,
            $"{type.Name}.{expectedMembers[ordinal]} ordinal {ordinal}");
}

CheckEnum<TUseItemFrom>("TUseItemFrom = (uitHumBag, uitHeroBag, uitPetBag)", "uitHumBag", "uitHeroBag", "uitPetBag");
CheckEnum<TGamePetAddMagicResultType>("TGamePetAddMagicResultType = (gpr_OK, gpr_Fail, gpr_Break)", "gpr_OK", "gpr_Fail", "gpr_Break");
CheckEnum<TFilterItemType>("TFilterItemType = (i_All, i_Other, i_HPMPDurg, i_Dress, i_Weapon, i_Jewelry, i_Decoration, i_Decorate)", "i_All", "i_Other", "i_HPMPDurg", "i_Dress", "i_Weapon", "i_Jewelry", "i_Decoration", "i_Decorate");
CheckEnum<TObjGame>("TObjGame = (Obj_None, Obj_Actor, Obj_Item, Obj_Event, Obj_Gate, Obj_Switch, Obj_MapEvent, Obj_Door, Obj_Roon, Obj_MapEffect)", "Obj_None", "Obj_Actor", "Obj_Item", "Obj_Event", "Obj_Gate", "Obj_Switch", "Obj_MapEvent", "Obj_Door", "Obj_Roon", "Obj_MapEffect");
string objectSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjGame.pas"));
Check(objectSource.Contains("m_ObjGame: TObjGame;", StringComparison.Ordinal),
    "ObjGame stores and consumes the shared TObjGame ordinal");
CheckEnum<TMsgColor>("TMsgColor = (c_Red, c_Green, c_Blue, c_White)", "c_Red", "c_Green", "c_Blue", "c_White");
CheckEnum<TMsgType>("TMsgType = (t_Notice, t_Hint, t_System, t_Say, t_Mon, t_GM, t_Cust, t_Castle, t_Char)", "t_Notice", "t_Hint", "t_System", "t_Say", "t_Mon", "t_GM", "t_Cust", "t_Castle", "t_Char");
CheckEnum<TMsgFrom>("TMsgFrom = (mfOther, mfDropItem, mfSendCenterMsg, mfSendMsg)", "mfOther", "mfDropItem", "mfSendCenterMsg", "mfSendMsg");
CheckEnum<TVarType>("TVarType = (vNone, vInteger, vString)", "vNone", "vInteger", "vString");
CheckEnum<TVarAttr>("TVarAttr = (aNone, aFixVar, aDynamic, aConst)", "aNone", "aFixVar", "aDynamic", "aConst");
CheckEnum<TMonStatus>("TMonStatus = (s_KillHuman, s_UnderFire, s_Die, s_MonGen)", "s_KillHuman", "s_UnderFire", "s_Die", "s_MonGen");
CheckEnum<TMapNotifyEvent>("TMapNotifyEvent = (meDropItem, mePickUpItem, meMine, meWalk, meRun, meScatterItem, meHorseWalk, meHorseRun, meDoMine)", "meDropItem", "mePickUpItem", "meMine", "meWalk", "meRun", "meScatterItem", "meHorseWalk", "meHorseRun", "meDoMine");
CheckEnum<TCompareType>("TCompareType = (ctFail, ctLess", "ctFail", "ctLess", "ctEqual", "ctGreater", "ctLessEqual", "ctGreaterEqual", "ctNotEqual");

Check(Marshal.SizeOf<TVarInfo>() == 2 && Marshal.SizeOf<TQuestInfo>() == 8 &&
      Marshal.SizeOf<TCustomMagicStatus>() == 12 && Marshal.SizeOf<TProtectHPInfo>() == 20,
    "existing explicitly represented record widths remain unchanged");

Console.WriteLine("M2Definition enum-width and source-order checks passed.");

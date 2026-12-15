using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void EqualEvents(Host host, IReadOnlyList<string> expected, string name) =>
    Check(host.Events.SequenceEqual(expected), $"{name}: ordered writes and side effects differ.\nExpected: {string.Join("\n", expected)}\nActual: {string.Join("\n", host.Events)}");

var auxHost = new Host();
var aux = new ConfigClientAuxiliarySave2Settings(
    MonStruckShowNumber: true, HumStruckShowNumber: false, CloseBookProtect: true, CloseLogoutProtect: false,
    BagRightkey: true, GetExpMsgAddChatBoardMsg: false,
    NewAbilShowStateDlg: [true, false, true],
    AddItemMsgFColor: 1, AddItemMsgBColor: 2, GetExpMsgFColor: 3, GetExpMsgBColor: 4, UpLevelMsgFColor: 5, UpLevelMsgBColor: 6,
    AddItemMsgX: 11, AddItemMsgY: 12, GetExpMsgX: 13, GetExpMsgY: 14, UpLevelMsgX: 15, UpLevelMsgY: 16,
    HeroAddItemMsgFColor: 21, HeroAddItemMsgBColor: 22, HeroGetExpMsgFColor: 23, HeroGetExpMsgBColor: 24, HeroUpLevelMsgFColor: 25, HeroUpLevelMsgBColor: 26,
    HeroAddItemMsgX: 31, HeroAddItemMsgY: 32, HeroGetExpMsgX: 33, HeroGetExpMsgY: 34, HeroUpLevelMsgX: 35, HeroUpLevelMsgY: 36,
    AddItemMsgXRightToLeft: true, AddItemMsgYBottomToTop: false, GetExpMsgXRightToLeft: true, GetExpMsgYBottomToTop: false,
    UpLevelMsgXRightToLeft: true, UpLevelMsgYBottomToTop: false, HeroAddItemMsgXRightToLeft: true, HeroAddItemMsgYBottomToTop: false,
    HeroGetExpMsgXRightToLeft: true, HeroGetExpMsgYBottomToTop: false, HeroUpLevelMsgXRightToLeft: true, HeroUpLevelMsgYBottomToTop: false,
    ShowBagGameGoldSeparator: true, ShowBagGameInfo: false, ShowHeroShortKey: true, ShowHeroShortKeyX: 41, ShowHeroShortKeyY: 42, TitleFileIndex: 7);

ConfigClientRemainingSave.SaveGameAuxiliary2(auxHost, aux);
var auxExpected = new List<string>
{
    "B:Setup:MonStruckShowNumber:True", "B:Setup:HumStruckShowNumber:False", "B:Setup:CloseBookProtect:True",
    "B:Setup:CloseLogoutProtect:False", "B:Setup:BagRightkey:True", "B:Setup:GetExpMsgAddChatBoardMsg:False",
    "B:Setup:NewAbilShowStateDlg0:True", "B:Setup:NewAbilShowStateDlg1:False", "B:Setup:NewAbilShowStateDlg2:True"
};
AddIntegerEvents(auxExpected,
    ("AddItemMsgFColor",1),("AddItemMsgBColor",2),("GetExpMsgFColor",3),("GetExpMsgBColor",4),("UpLevelMsgFColor",5),("UpLevelMsgBColor",6),
    ("AddItemMsgX",11),("AddItemMsgY",12),("GetExpMsgX",13),("GetExpMsgY",14),("UpLevelMsgX",15),("UpLevelMsgY",16),
    ("HeroAddItemMsgFColor",21),("HeroAddItemMsgBColor",22),("HeroGetExpMsgFColor",23),("HeroGetExpMsgBColor",24),("HeroUpLevelMsgFColor",25),("HeroUpLevelMsgBColor",26),
    ("HeroAddItemMsgX",31),("HeroAddItemMsgY",32),("HeroGetExpMsgX",33),("HeroGetExpMsgY",34),("HeroUpLevelMsgX",35),("HeroUpLevelMsgY",36));
AddBooleanEvents(auxExpected,
    ("AddItemMsgXRightToLeft",true),("AddItemMsgYBottomToTop",false),("GetExpMsgXRightToLeft",true),("GetExpMsgYBottomToTop",false),
    ("UpLevelMsgXRightToLeft",true),("UpLevelMsgYBottomToTop",false),("HeroAddItemMsgXRightToLeft",true),("HeroAddItemMsgYBottomToTop",false),
    ("HeroGetExpMsgXRightToLeft",true),("HeroGetExpMsgYBottomToTop",false),("HeroUpLevelMsgXRightToLeft",true),("HeroUpLevelMsgYBottomToTop",false),
    ("ShowBagGameGoldSeparator",true),("ShowBagGameInfo",false),("ShowHeroShortKey",true));
AddIntegerEvents(auxExpected,("ShowHeroShortKeyX",41),("ShowHeroShortKeyY",42),("TitleFileIndex",7));
auxExpected.AddRange(["SEND", "CLEAR"]);
EqualEvents(auxHost, auxExpected, "GameAuxiliarySave2");

var emptyAuxHost = new Host();
ConfigClientRemainingSave.SaveGameAuxiliary2(emptyAuxHost, aux with { NewAbilShowStateDlg = [] });
Check(!emptyAuxHost.Events.Any(e => e.Contains("NewAbilShowStateDlg", StringComparison.Ordinal)), "empty Delphi dynamic array yields no writes");
Check(emptyAuxHost.Events[^2..].SequenceEqual(["SEND", "CLEAR"]), "GameAuxiliarySave2 always sends then resets");

// The drug/restore save page was already ported in ConfigClientDrugRestore.cs.
// Differential checks use that canonical implementation rather than duplicate it.
var drug = new ConfigClientDrugRestoreSettings
{
    PerSpell = 1, PerHealth = 2, IncHealthSpellTime = 3,
    HealthFillTime = 4, HealthFillTimeHumanWarrior = 5, HealthFillTimeHumanTaoistAndWizard = 6,
    HealthFillTimeHeroWarrior = 7, HealthFillTimeHeroTaoistAndWizard = 8,
    SpellFillTime = 9, SpellFillTimeHumanWarrior = 10, SpellFillTimeHumanTaoistAndWizard = 11,
    SpellFillTimeHeroWarrior = 12, SpellFillTimeHeroTaoistAndWizard = 13,
    HealthBaseNum = 14, SpellBaseNum = 15,
    HealthBaseNumHumanWarrior = 16, HealthBaseNumHumanTaoistAndWizard = 17,
    HealthBaseNumHeroWarrior = 18, HealthBaseNumHeroTaoistAndWizard = 19,
    SpellBaseNumHumanWarrior = 20, SpellBaseNumHumanTaoistAndWizard = 21,
    SpellBaseNumHeroWarrior = 22, SpellBaseNumHeroTaoistAndWizard = 23,
    UseItemIntervalTime = 0x80000001, UseAttackItemIntervalTime = 0xFFFFFFFF,
    UseOrdinaryTimeHumanWarrior = 24, UseSpecialTimeHumanWarrior = 25,
    UseOrdinaryTimeHumanTaoistAndWizard = 26, UseSpecialTimeHumanTaoistAndWizard = 27,
    UseOrdinaryTimeHeroWarrior = 28, UseSpecialTimeHeroWarrior = 29,
    UseOrdinaryTimeHeroTaoistAndWizard = 30, UseSpecialTimeHeroTaoistAndWizard = 31,
    IncHealingLimite = 32, PerHealing = 33, PerHealingTime = 34, BigPerHealing = 35, BigPerHealingTime = 36
};
var drugExpected = new List<string>();
AddIntegerEvents(drugExpected,
    ("PerSpell",1),("PerHealth",2),("IncHealthSpellTime",3),("HealthFillTime",4),
    ("HealthFillTime_Human_Warrior",5),("HealthFillTime_Human_TaoistAndWizard",6),("HealthFillTime_Hero_Warrior",7),("HealthFillTime_Hero_TaoistAndWizard",8),
    ("SpellFillTime",9),("SpellFillTime_Human_Warrior",10),("SpellFillTime_Human_TaoistAndWizard",11),("SpellFillTime_Hero_Warrior",12),("SpellFillTime_Hero_TaoistAndWizard",13),
    ("HealthBaseNum",14),("SpellBaseNum",15),("HealthBaseNum_Human_Warrior",16),("HealthBaseNum_Human_TaoistAndWizard",17),
    ("HealthBaseNum_Hero_Warrior",18),("HealthBaseNum_Hero_TaoistAndWizard",19),("SpellBaseNum_Human_Warrior",20),("SpellBaseNum_Human_TaoistAndWizard",21),
    ("SpellBaseNum_Hero_Warrior",22),("SpellBaseNum_Hero_TaoistAndWizard",23),("UseItemIntervalTime",unchecked((int)0x80000001u)),("UseAttackItemIntervalTime",-1),
    ("UseOrdinaryTime_Human_Warrior",24),("UseSpecialTime_Human_Warrior",25),("UseOrdinaryTime_Human_TaoistAndWizard",26),("UseSpecialTime_Human_TaoistAndWizard",27),
    ("UseOrdinaryTime_Hero_Warrior",28),("UseSpecialTime_Hero_Warrior",29),("UseOrdinaryTime_Hero_TaoistAndWizard",30),("UseSpecialTime_Hero_TaoistAndWizard",31),
    ("IncHealingLimite",32),("PerHealing",33),("PerHealingTime",34),("BigPerHealing",35),("BigPerHealingTime",36));
var drugActual = ConfigClientDrugRestorePage.GetPersistenceEntries(drug).Select(e => $"I:Setup:{e.Key}:{e.Value}").ToArray();
Check(drugActual.SequenceEqual(drugExpected), "canonical drug/restore mapping differs from Delphi's 38 writes");
var drugHost = new DrugHost(drug);
var drugPage = new ConfigClientDrugRestorePage(drugHost);
drugPage.Open();
drugPage.Save();
Check(drugHost.Events.SequenceEqual(drugExpected.Concat(["CLEAR"])), "canonical drug save skips send without dirty network fields");

var option = new ConfigClientOption2Settings(
    true,false,2,true,false,0xFFFFFFFF, 1,2,3,4,5,6,7,
    true,false,true, 11,12,13,14,15,16,21,22,23,24,25,26,
    true,false,true,false,true, 31,32,33,34,35,true,
    41,42,43,44,45,46,47,48,49,50,true, 51,52,53,true,false);
var optionPendingHost = new Host(initialPending: true);
ConfigClientRemainingSave.SaveOption2(optionPendingHost, option);
var optionExpected = new List<string>
{
    "B:Setup:UseFindPath:True", "B:Setup:MinMapCloseRadar:False", "I:Setup:MinMapUseOld:2",
    "B:Setup:MinMapUseFindPath:True", "B:Setup:LoginShowMinMap:False", "I:Setup:MinMapFlagFlash:-1"
};
AddIntegerEvents(optionExpected,("MinMapColorSelf",1),("MinMapColorOther",2),("MinMapColorNPC",3),("MinMapColorGuard",4),("MinMapColorMonster",5),("MinMapColorHero",6),("MinMapColorBoss",7));
AddBooleanEvents(optionExpected,("HideItemNameNum",true),("KeyTabGetActor",false),("ShowMagicShieldHP",true));
AddIntegerEvents(optionExpected,("HumHPBarOffsetX",11),("HumHPBarOffsetY",12),("NpcHPBarOffsetX",13),("NpcHPBarOffsetY",14),("MonHPBarOffsetX",15),("MonHPBarOffsetY",16),
    ("HumNameOffsetX",21),("HumNameOffsetY",22),("NpcNameOffsetX",23),("NpcNameOffsetY",24),("MonNameOffsetX",25),("MonNameOffsetY",26));
AddBooleanEvents(optionExpected,("HealthNumberText",true),("BlastHitShowHealthNum",false),("PoisoningHideHealthNum",true),("HPStoneHideHealthNum",false),("MPStoneHideHealthNum",true));
AddIntegerEvents(optionExpected,("HealthNumberOffsetX",31),("HealthNumberOffsetY",32),("HealthNumberMoveSpeed",33),("NewLeftGroupInfoOffsetX",34),("NewLeftGroupInfoOffsetY",35));
optionExpected.Add("B:Setup:MagicSetDir:True");
AddIntegerEvents(optionExpected,("BetterItemX",41),("BetterItemY",42),("SmallInfoX",43),("SmallInfoY",44),("JoyStickX",45),("JoyStickY",46),("JoyStickMaxX",47),("JoyStickMaxY",48),("SkillCtrX",49),("SkillCtrY",50));
optionExpected.Add("B:Setup:ShowExSkillIcon:True");
AddIntegerEvents(optionExpected,("MapScale",51),("GuiScale",52),("MultiViewRange",53));
AddBooleanEvents(optionExpected,("ShowMulitDlg",true),("ShowBetterItem",false));
optionExpected.AddRange(["READ-SEND-PENDING", "SEND", "WRITE-SEND-PENDING:False", "CLEAR"]);
EqualEvents(optionPendingHost, optionExpected, "Option2 ordered mapping and conditional send");

var optionNoSendHost = new Host();
ConfigClientRemainingSave.SaveOption2(optionNoSendHost, option);
Check(!optionNoSendHost.Events.Contains("SEND"), "Option2 skips network send when not pending");
Check(optionNoSendHost.Events[^2..].SequenceEqual(["READ-SEND-PENDING", "CLEAR"]), "Option2 reads flag after writes and clears buttons last");

Console.WriteLine("ConfigClient remaining save mappings passed: auxiliary-2 and option-2; canonical drug/restore differential verified.");

static void AddIntegerEvents(List<string> events, params (string Key, int Value)[] entries)
{
    foreach (var (key, value) in entries) events.Add($"I:Setup:{key}:{value}");
}

static void AddBooleanEvents(List<string> events, params (string Key, bool Value)[] entries)
{
    foreach (var (key, value) in entries) events.Add($"B:Setup:{key}:{value}");
}

sealed class Host : IConfigClientRemainingSaveHost
{
    private bool _serverConfigPending;
    public Host(bool initialPending = false) => _serverConfigPending = initialPending;
    public List<string> Events { get; } = new();
    public bool ServerConfigPending
    {
        get { Events.Add("READ-SEND-PENDING"); return _serverConfigPending; }
        set { Events.Add($"WRITE-SEND-PENDING:{value}"); _serverConfigPending = value; }
    }
    public void WriteBool(string section, string key, bool value) => Events.Add($"B:{section}:{key}:{value}");
    public void WriteInteger(string section, string key, int value) => Events.Add($"I:{section}:{key}:{value}");
    public void SendServerConfig() => Events.Add("SEND");
    public void ClearConfigSaveButtons() => Events.Add("CLEAR");
}

sealed class DrugHost(ConfigClientDrugRestoreSettings settings) : IConfigClientDrugRestoreHost
{
    public List<string> Events { get; } = new();
    public ConfigClientDrugRestoreSettings ReadLiveSettings() => settings;
    public void SetLiveInteger(string configField, int value) => throw new InvalidOperationException("Not expected in save-only check.");
    public void SetLiveUInt32(string configField, uint value) => throw new InvalidOperationException("Not expected in save-only check.");
    public void WriteInteger(string section, string key, int value) => Events.Add($"I:{section}:{key}:{value}");
    public void SendServerConfig() => Events.Add("SEND");
    public void ClearConfigSaveButtons() => Events.Add("CLEAR");
}

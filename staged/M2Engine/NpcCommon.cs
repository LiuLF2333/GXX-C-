// Complete NpcCommon constant and command/name registry port.
// Gameplay handlers remain in NpcActionCmd/NpcConditionCmd and are intentionally out of scope.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GameOfGeeM2.CSharp.M2Engine;

public readonly record struct NpcCommonEntry(string Name, int Code);

public static class NpcCommon
{
    // Delphi script codes and values are exposed as constants for unit compatibility.
    public const int nNF_ReclaimItem = 1;
    public const string sNF_ReclaimItem = "@ReclaimItem";
    public const int nNF_PlayDrink = 2;
    public const string sNF_PlayDrink = "@PlayDrink";
    public const int nNF_PlayMakeWine = 3;
    public const string sNF_PlayMakeWine = "@PlayMakeWine";
    public const int nNF_BuHero = 4;
    public const string sNF_BuHero = "@BuHero";
    public const int nNF_CreateHero = 5;
    public const string sNF_CreateHero = "@@CreateHero";
    public const int nNF_CreateDeputy = 6;
    public const string sNF_CreateDeputy = "@@BuHero";
    public const int nNF_UpgradeNew = 7;
    public const string sNF_UpgradeNew = "@upgradenew";
    public const int nNF_SendMsg = 8;
    public const string sNF_SendMsg = "@@sendmsg";
    public const int nNF_SuperRepair = 9;
    public const string sNF_SuperRepair = "@s_repair";
    public const int nNF_SuperRepairOK = 10;
    public const string sNF_SuperRepairOK = "~@s_repair";
    public const int nNF_SuperRepairFail = 11;
    public const string sNF_SuperRepairFail = "@fail_s_repair";
    public const int nNF_Repair = 12;
    public const string sNF_Repair = "@repair";
    public const int nNF_RepairOK = 13;
    public const string sNF_RepairOK = "~@repair";
    public const int nNF_Buy = 14;
    public const string sNF_Buy = "@buy";
    public const int nNF_Sell = 15;
    public const string sNF_Sell = "@sell";
    public const int nNF_Trading = 16;
    public const string sNF_Trading = "@trading";
    public const int nNF_MakedUrg = 17;
    public const string sNF_MakedUrg = "@makedrug";
    public const int nNF_Prices = 18;
    public const string sNF_Prices = "@prices";
    public const int nNF_Storage = 19;
    public const string sNF_Storage = "@storage";
    public const int nNF_Storage2 = 20;
    public const string sNF_Storage2 = "@storage2";
    public const int nNF_Storage3 = 21;
    public const string sNF_Storage3 = "@storage3";
    public const int nNF_Storage4 = 22;
    public const string sNF_Storage4 = "@storage4";
    public const int nNF_Getback = 23;
    public const string sNF_Getback = "@getback";
    public const int nNF_Getback2 = 24;
    public const string sNF_Getback2 = "@getback2";
    public const int nNF_Getback3 = 25;
    public const string sNF_Getback3 = "@getback3";
    public const int nNF_Getback4 = 26;
    public const string sNF_Getback4 = "@getback4";
    public const int nNF_BigStorage = 27;
    public const string sNF_BigStorage = "@bigstorage";
    public const int nNF_BigGetback = 28;
    public const string sNF_BigGetback = "@biggetback";
    public const int nNF_GetPreviousPage = 29;
    public const string sNF_GetPreviousPage = "@getpreviouspage";
    public const int nNF_GetNextPage = 30;
    public const string sNF_GetNextPage = "@getnextpage";
    public const int nNF_ArmRemoveStone = 31;
    public const string sNF_ArmRemoveStone = "@armremovestone";
    public const int nNF_UpgradeNow = 32;
    public const string sNF_UpgradeNow = "@upgradenow";
    public const int nNF_Upgradeing = 33;
    public const string sNF_Upgradeing = "~@upgradenow_ing";
    public const int nNF_UpgradeOK = 34;
    public const string sNF_UpgradeOK = "~@upgradenow_ok";
    public const int nNF_UpgradeFail = 35;
    public const string sNF_UpgradeFail = "~@upgradenow_fail";
    public const int nNF_GetBackupgNow = 36;
    public const string sNF_GetBackupgNow = "@getbackupgnow";
    public const int nNF_GetBackupgOK = 37;
    public const string sNF_GetBackupgOK = "~@getbackupgnow_ok";
    public const int nNF_GetBackupgFail = 38;
    public const string sNF_GetBackupgFail = "~@getbackupgnow_fail";
    public const int nNF_GetBackupgFull = 39;
    public const string sNF_GetBackupgFull = "~@getbackupgnow_bagfull";
    public const int nNF_GetBackupging = 40;
    public const string sNF_GetBackupging = "~@getbackupgnow_ing";
    public const int nNF_Exit = 41;
    public const string sNF_Exit = "@exit";
    public const int nNF_Back = 42;
    public const string sNF_Back = "@back";
    public const int nNF_Main = 43;
    public const string sNF_Main = "@main";
    public const int nNF_FailMain = 44;
    public const string sNF_FailMain = "~@main";
    public const int nNF_GetMaster = 45;
    public const string sNF_GetMaster = "@@getmaster";
    public const int nNF_GetMarry = 46;
    public const string sNF_GetMarry = "@@getmarry";
    public const int nNF_UseItemName = 47;
    public const string sNF_UseItemName = "@@useitemname";
    public const int nNF_Rmst = 48;
    public const string sNF_Rmst = "@@rmst";
    public const int nNF_OfflineMsg = 49;
    public const string sNF_OfflineMsg = "@@offlinemsg";
    public const int nNF_StartDealGold = 50;
    public const string sNF_StartDealGold = "@startdealgold";
    public const int nNF_DealGold = 51;
    public const string sNF_DealGold = "@@dealgold";
    public const int nNF_InputInteger = 52;
    public const string sNF_InputInteger = "@@InputInteger";
    public const int nNF_InputString = 53;
    public const string sNF_InputString = "@@InputString";
    public const int nNF_BuildGuildNow = 54;
    public const string sNF_BuildGuildNow = "@@buildguildnow";
    public const int nNF_GuildWar = 55;
    public const string sNF_GuildWar = "@@guildwar";
    public const int nNF_Donate = 56;
    public const string sNF_Donate = "@@donate";
    public const int nNF_RequestCastleWar = 57;
    public const string sNF_RequestCastleWar = "@requestcastlewarnow";
    public const int nNF_CastleName = 58;
    public const string sNF_CastleName = "@@castlename";
    public const int nNF_WithDrawal = 59;
    public const string sNF_WithDrawal = "@@withdrawal";
    public const int nNF_Receipts = 60;
    public const string sNF_Receipts = "@@receipts";
    public const int nNF_OpenMainDoor = 61;
    public const string sNF_OpenMainDoor = "@openmaindoor";
    public const int nNF_CloseMainDoor = 62;
    public const string sNF_CloseMainDoor = "@closemaindoor";
    public const int nNF_RepairDoorNow = 63;
    public const string sNF_RepairDoorNow = "@repairdoornow";
    public const int nNF_RepairWallNow1 = 64;
    public const string sNF_RepairWallNow1 = "@repairwallnow1";
    public const int nNF_RepairWallNow2 = 65;
    public const string sNF_RepairWallNow2 = "@repairwallnow2";
    public const int nNF_RepairWallNow3 = 66;
    public const string sNF_RepairWallNow3 = "@repairwallnow3";
    public const int nNF_HirearcherNow = 67;
    public const string sNF_HirearcherNow = "@hirearchernow";
    public const int nNF_HireguardNow = 68;
    public const string sNF_HireguardNow = "@hireguardnow";
    public const int nNC_CHECK = 1;
    public const int nNC_RANDOM = 2;
    public const int nNC_RANDOMEX = 3;
    public const int nNC_GENDER = 4;
    public const int nNC_DAYTIME = 5;
    public const int nNC_CHECKLEVEL = 6;
    public const int nNC_CHECKJOB = 7;
    public const int nNC_CHECKBBCOUNT = 8;
    public const int nNC_CHECKITEM = 9;
    public const int nNC_CHECKITEMW = 10;
    public const int nNC_CHECKGOLD = 11;
    public const int nNC_ISTAKEITEM = 12;
    public const int nNC_CHECKDURA = 13;
    public const int nNC_CHECKDURAEVA = 14;
    public const int nNC_DAYOFWEEK = 15;
    public const int nNC_HOUR = 16;
    public const int nNC_MIN = 17;
    public const int nNC_CHECKPKPOINT = 18;
    public const int nNC_CHECKMONMAP = 19;
    public const int nNC_CHECKHUM = 20;
    public const int nNC_CHECKBAGGAGE = 21;
    public const int nNC_EQUAL = 22;
    public const int nNC_LARGE = 23;
    public const int nNC_SMALL = 24;
    public const int nNC_CHECKNAMELIST = 25;
    public const int nNC_ISGUILDMASTER = 26;
    public const int nNC_ISCASTLEGUILD = 27;
    public const int nNC_ISATTACKGUILD = 28;
    public const int nNC_ISDEFENSEGUILD = 29;
    public const int nNC_HASGUILD = 30;
    public const int nNC_CHECKCASTLEDOOR = 31;
    public const int nNC_CHECKPOS = 32;
    public const int nNC_ISATTACKALLYGUILD = 33;
    public const int nNC_ISDEFENSEALLYGUILD = 34;
    public const int nNC_ISSYSOP = 35;
    public const int nNC_ISADMIN = 36;
    public const int nNC_CHECKGROUPCOUNT = 37;
    public const int nNC_CHECKACCOUNTLIST = 38;
    public const int nNC_CHECKIPLIST = 39;
    public const int nNC_CHECKCREDITPOINT = 40;
    public const int nNC_CHECKPOSEDIR = 41;
    public const int nNC_CHECKPOSELEVEL = 42;
    public const int nNC_CHECKPOSEGENDER = 43;
    public const int nNC_CHECKLEVELEX = 44;
    public const int nNC_CHECKBONUSPOINT = 45;
    public const int nNC_CHECKMARRY = 46;
    public const int nNC_CHECKPOSEMARRY = 47;
    public const int nNC_CHECKMARRYCOUNT = 48;
    public const int nNC_CHECKMASTER = 49;
    public const int nNC_HAVEMASTER = 50;
    public const int nNC_CHECKPOSEMASTER = 51;
    public const int nNC_POSEHAVEMASTER = 52;
    public const int nNC_CHECKISMASTER = 53;
    public const int nNC_CHECKPOSEISMASTER = 54;
    public const int nNC_CHECKNAMEIPLIST = 55;
    public const int nNC_CHECKACCOUNTIPLIST = 56;
    public const int nNC_CHECKSLAVECOUNT = 57;
    public const int nNC_CHECKCASTLEMASTER = 58;
    public const int nNC_ISNEWHUMAN = 59;
    public const int nNC_CHECKMEMBERTYPE = 60;
    public const int nNC_CHECKMEMBERLEVEL = 61;
    public const int nNC_CHECKGAMEGOLD = 62;
    public const int nNC_CHECKGAMEPOINT = 63;
    public const int nNC_CHECKNAMELISTPOSITION = 64;
    public const int nNC_CHECKGUILDLIST = 65;
    public const int nNC_CHECKRENEWLEVEL = 66;
    public const int nNC_CHECKSLAVELEVEL = 67;
    public const int nNC_CHECKSLAVENAME = 68;
    public const int nNC_CHECKOFGUILD = 69;
    public const int nNC_CHECKPAYMENT = 70;
    public const int nNC_CHECKUSEITEM = 71;
    public const int nNC_CHECKBAGSIZE = 72;
    public const int nNC_CHECKLISTCOUNT = 73;
    public const int nNC_CHECKDC = 74;
    public const int nNC_CHECKMC = 75;
    public const int nNC_CHECKSC = 76;
    public const int nNC_CHECKHP = 77;
    public const int nNC_CHECKMP = 78;
    public const int nNC_CHECKITEMTYPE = 79;
    public const int nNC_CHECKEXP = 80;
    public const int nNC_CHECKCASTLEGOLD = 81;
    public const int nNC_PASSWORDERRORCOUNT = 82;
    public const int nNC_ISLOCKPASSWORD = 83;
    public const int nNC_ISLOCKSTORAGE = 84;
    public const int nNC_CHECKBUILDPOINT = 85;
    public const int nNC_CHECKAURAEPOINT = 86;
    public const int nNC_CHECKSTABILITYPOINT = 87;
    public const int nNC_CHECKFLOURISHPOINT = 88;
    public const int nNC_CHECKCONTRIBUTION = 89;
    public const int nNC_CHECKRANGEMONCOUNT = 90;
    public const int nNC_CHECKITEMADDVALUE = 91;
    public const int nNC_CHECKINMAPRANGE = 92;
    public const int nNC_CASTLECHANGEDAY = 93;
    public const int nNC_CASTLEWARDAY = 94;
    public const int nNC_ONLINELONGMIN = 95;
    public const int nNC_CHECKGUILDCHIEFITEMCOUNT = 96;
    public const int nNC_CHECKNAMEDATELIST = 97;
    public const int nNC_CHECKMAPHUMANCOUNT = 98;
    public const int nNC_CHECKMAPMONCOUNT = 99;
    public const int nNC_CHECKVAR = 100;
    public const int nNC_CHECKSERVERNAME = 101;
    public const int nNC_CHECKMAPNAME = 102;
    public const int nNC_INSAFEZONE = 103;
    public const int nNC_CHECKSKILL = 104;
    public const int nNC_CHECKUSERDATE = 105;
    public const int nNC_CHECKCONTAINSTEXT = 106;
    public const int nNC_COMPARETEXT = 107;
    public const int nNC_CHECKTEXTLIST = 108;
    public const int nNC_ISGROUPMASTER = 109;
    public const int nNC_CHECKCONTAINSTEXTLIST = 110;
    public const int nNC_CHECKONLINE = 111;
    public const int nNC_CHECKTEXTLENGTH = 112;
    public const int nNC_ISDUPMODE = 113;
    public const int nNC_CHECKGAMEDIAMOND = 114;
    public const int nNC_CHECKGAMEGIRD = 115;
    public const int nNC_CHECKGAMEGLORY = 116;
    public const int nNC_CHECKSTRINGLENGTH = 117;
    public const int nNC_HAVHERO = 118;
    public const int nNC_CHECKONLINEPLAYCOUNT = 119;
    public const int nNC_CHECKRANGEMONCOUNTEX = 120;
    public const int nNC_CHECKMAPMOVE = 121;
    public const int nNC_CHECKNAMEDATETIMELIST = 122;
    public const int nNC_KILLERRACE = 123;
    public const int nNC_CHECKCASTLEWARAREA = 124;
    public const int nNC_CHECKUNDERWAR = 125;
    public const int nNC_CHECKCURRRTARGETRACE = 126;
    public const int nNC_CHECKMAPSAMEMONCOUNT = 127;
    public const int nNC_CHECKMYSHOP = 128;
    public const int nNC_CHECKSHOPNAME = 129;
    public const int nNC_CHECKSLAVEINRANGE = 130;
    public const int nNC_CHECKRANGEHUMCOUNT = 131;
    public const int nNC_CHECKHUMINRANGE = 132;
    public const int nNC_CHECKGUILDMEMBERMAXLIMITCOUNT = 133;
    public const int nNC_CHECKNEWITEMVALUE = 134;
    public const int nNC_CHECKSHOPSTALLSTATUS = 135;
    public const int nNC_CHECKHEROLOYAL = 136;
    public const int nNC_ISDUMMY = 137;
    public const int nNC_CHECKDUMMYCOUNT = 138;
    public const int nNC_MAPHUMISSAMEGUILD = 139;
    public const int nNC_CHECKKILLMONNAME = 140;
    public const int nNC_CHECKHITMONNAME = 141;
    public const int nNC_CHECKOFFLINE = 142;
    public const int nNC_CHECKITEMNAMECOLOR = 143;
    public const int nNC_KILLBYHUM = 144;
    public const int nNC_CHECKRANDOMNO = 145;
    public const int nNC_CHECKFOUNDRYITEM = 146;
    public const int nNC_CHECKGUILDMEMBERCOUNT = 147;
    public const int nNC_CHECKUPGRADEITEMNAME = 148;
    public const int nNC_CHECKLUCKPOINT = 149;
    public const int nNC_CHECKMINE = 150;
    public const int nNC_CHECKHEROCOUNT = 151;
    public const int nNC_CHECKMAGICNAME = 152;
    public const int nNC_CHECKKILLMOBNAME = 153;
    public const int nNC_CHECKKILLSLAVENAME = 154;
    public const int nNC_CHECKGUILDMEMBER = 155;
    public const int nNC_CHECKNATIONCREDIT = 156;
    public const int nNC_CHECKGAMEGOLDEX = 157;
    public const int nNC_CHECKPULSELEVEL = 158;
    public const int nNC_CHECKHUMANPULSE = 159;
    public const int nNC_CHECKOPENPULSELEVEL = 160;
    public const int nNC_CHECKHEROAUTOPRACTICE = 161;
    public const int nNC_CHECKDEPUTYHERO = 162;
    public const int nNC_CHECKHEROINSTORAGE = 163;
    public const int nNC_CHECKREADSKILLNG = 164;
    public const int nNC_CHECKNGLEVEL = 165;
    public const int nNC_CHECKOPENLASTSKILL = 166;
    public const int nNC_CHECKHEROJOB = 167;
    public const int nNC_CHECKHEROONLINE = 168;
    public const int nNC_CHECKINWARAREA = 169;
    public const int nNC_CHECKITEMSTATE = 171;
    public const int nNC_CHECKPKPOINTEX = 172;
    public const int nNC_ISNEWSERVER = 173;
    public const int nNC_CHECKSUCKDAMAGE = 174;
    public const int nNC_CHECKMAPDUMMYCOUNT = 175;
    public const int nNC_CHECKGUILDMASTER = 176;
    public const int nNC_CHECKRECALL = 177;
    public const int nNC_CHECKTAKEOFFITEM = 178;
    public const int nNC_ISHIGH = 179;
    public const int nNC_CHECKHUMBAG = 180;
    public const int nNC_CHECKHAVEHERO = 181;
    public const int nNC_CHECKHEROLEVEL = 182;
    public const int nNC_CHECKHEROPKPOINT = 183;
    public const int nNC_CHECKHEROSUCKDAMAGE = 184;
    public const int nNC_CHECKITEMUPGRADECOUNT = 185;
    public const int nNC_CHECKATTACKMODE = 186;
    public const int nNC_DAYOFMONTH = 187;
    public const int nNC_CHECKITEMDURA = 188;
    public const int nNC_MONTHOFYEAR = 189;
    public const int nNC_CHECKNUMOFKICK = 190;
    public const int nNC_CHECKNATION = 191;
    public const int nNC_CHECKNATIONHUMCOUNT = 192;
    public const int nNC_CHECKITEMADDVALUEEX = 193;
    public const int nNC_CHECKGROUPMEMBERCOUNT = 194;
    public const int nNC_CHECKTRANPOINT = 195;
    public const int nNC_CHECKMAPQUEST = 196;
    public const int nNC_CHECKSTATIONTIME = 197;
    public const int nNC_CHECKKIMNEEDLE = 198;
    public const int nNC_CHECKHPPER = 199;
    public const int nNC_CHECKMPPER = 200;
    public const int nNC_CHECKDEARONLINE = 201;
    public const int nNC_CHECKDEARONMAP = 202;
    public const int nNC_CHECKREPAIRALLGOLD = 203;
    public const int nNC_CHECKOPENGODBLESS = 204;
    public const int nNC_CHECKSHOWGODBLESS = 205;
    public const int nNC_CHECKFENGHAO = 206;
    public const int nNC_CHECKFENGHAOCOUNT = 207;
    public const int nNC_CHECKCLIENTWIDTH = 208;
    public const int nNC_CHECKCLIENTHEIGHT = 209;
    public const int nNC_CHECKNEWFENGHAOVALUE = 210;
    public const int nNC_CHECKKILLBYHUM = 211;
    public const int nNC_CHECKMASTERONLINE = 212;
    public const int nNC_CHECKMASTERONMAP = 213;
    public const int nNC_CHECKISPRENTICE = 214;
    public const int nNC_CHECKPOSEISPRENTICE = 215;
    public const int nNC_CHECKFLUTECOUNT = 216;
    public const int nNC_CHECKITEMSTONECOUNT = 217;
    public const int nNC_CHECKNPCSETIMAGE = 218;
    public const int nNC_CHECKUPGRADECOUNT = 219;
    public const int nNC_CHECKITEMS = 220;
    public const int nNC_CHECKITEMWLOOKS = 221;
    public const int nNC_CHECKBOXITEMCOUNT = 222;
    public const int nNC_CHECKONHORSE = 223;
    public const int nNC_CHECKITEMHASSTONE = 224;
    public const int nNC_CHECKActiveFengHao = 225;
    public const int nNC_CHECKCUSTOMITEMPROGRESSBAR = 226;
    public const int nNC_CHECKCUSTOMITEMPROGRESSBARVALUE = 227;
    public const int nNC_CHECKCUSTOMITEMVALUE = 228;
    public const int nNC_CHECKCUSTOMITEMBINDTYPE = 229;
    public const int nNC_CHECKBAGITEMCOUNTEX = 230;
    public const int nNC_CHECKTAKEONITEM = 231;
    public const int nNC_CheckStoneCount = 232;
    public const int nNC_CheckItemFluteIndexHasStone = 233;
    public const int nNC_IsNationKing = 234;
    public const int nNC_CheckNationNameExists = 235;
    public const int nNC_CanVerifyCode = 236;
    public const int nNC_CheckVerifyCode = 237;
    public const int nNC_CheckMirrorMap = 238;
    public const int nNC_CheckMobileNumber = 239;
    public const int nNC_CheckMobileBind = 240;
    public const int nNC_CheckStorageOpen = 241;
    public const int nNC_CheckScriptParam = 242;
    public const int nNC_CheckCanMoveEctype = 243;
    public const int nNC_CheckPoseHavePrentice = 244;
    public const int nNC_CheckSelfRankNo = 245;
    public const int nNC_CheckMapMonInfo = 246;
    public const int nNC_CheckCallGamePet = 247;
    public const int nNC_CheckGamePetLevel = 248;
    public const int nNC_CheckGamePetSkillMagic = 249;
    public const int nNC_CheckShowFashion = 250;
    public const int nNC_CheckIsSellPlayer = 251;
    public const int nNC_CheckIsSellPlayDelegator = 252;
    public const int nNC_GetStringPosEx = 253;
    public const int nNC_CheckCacheContainsTextList = 254;
    public const int nNC_CheckCurrentItem = 255;
    public const int nNC_CheckGroupLeader = 256;
    public const int nNC_CheckStopM2MakeMon = 257;
    public const int nNC_CheckAngryValue = 258;
    public const int nNC_ISSYNCKILLMONBURSTRATE = 259;
    public const int nNC_CHECKBAGITEMS = 260;
    public const int nNC_CACHECHECKBAGITEMS = 261;
    public const int nNC_FindNpcPoint = 262;
    public const int nNC_FindMonPoint = 263;
    public const int nNC_CHECKGROUPITEM = 264;
    public const int nNC_ISMOBILE = 265;
    public const int nNC_CHECKMONEY = 266;
    public const int nNC_CHECKBINDMONEY = 267;
    public const int nNC_CHECKCURRTARGETSLAVE = 268;
    public const int nNC_CHECKSELFSTATUS = 269;
    public const int nNC_CheckShieldStateOpen = 270;
    public const int nNC_CheckFullBead = 271;
    public const int nNC_CHECKCACHETEXTLIST = 272;
    public const int nNA_CheckVarInList = 273;
    public const int nNA_CheckListAllDigit = 274;
    public const int nNA_CheckStateValue = 275;
    public const int nNA_SET = 1;
    public const int nNA_TAKE = 2;
    public const int nNA_GIVE = 3;
    public const int nNA_TAKEW = 4;
    public const int nNA_CLOSE = 5;
    public const int nNA_RESET = 6;
    public const int nNA_BREAK = 7;
    public const int nNA_TIMERECALL = 8;
    public const int nNA_PARAM1 = 9;
    public const int nNA_PARAM2 = 10;
    public const int nNA_PARAM3 = 11;
    public const int nNA_PARAM4 = 12;
    public const int nNA_EXEACTION = 13;
    public const int nNA_MAPMOVE = 14;
    public const int nNA_MAP = 15;
    public const int nNA_TAKECHECKITEM = 16;
    public const int nNA_MONGEN = 17;
    public const int nNA_MONCLEAR = 18;
    public const int nNA_MOV = 19;
    public const int nNA_INC = 20;
    public const int nNA_DEC = 21;
    public const int nNA_DIV = 22;
    public const int nNA_MUL = 23;
    public const int nNA_PERCENT = 24;
    public const int nNA_BREAKTIMERECALL = 25;
    public const int nNA_SENDMSG = 26;
    public const int nNA_CHANGEMODE = 27;
    public const int nNA_PKPOINT = 28;
    public const int nNA_RECALLMOB = 29;
    public const int nNA_MOVR = 31;
    public const int nNA_EXCHANGEMAP = 32;
    public const int nNA_RECALLMAP = 33;
    public const int nNA_ADDBATCH = 34;
    public const int nNA_BATCHDELAY = 35;
    public const int nNA_BATCHMOVE = 36;
    public const int nNA_PLAYDICE = 37;
    public const int nNA_ADDNAMELIST = 38;
    public const int nNA_DELNAMELIST = 39;
    public const int nNA_ADDGUILDLIST = 40;
    public const int nNA_DELGUILDLIST = 41;
    public const int nNA_ADDACCOUNTLIST = 42;
    public const int nNA_DELACCOUNTLIST = 43;
    public const int nNA_ADDIPLIST = 44;
    public const int nNA_DELIPLIST = 45;
    public const int nNA_GOTO = 48;
    public const int nNA_HAIRCOLOR = 49;
    public const int nNA_WEARCOLOR = 50;
    public const int nNA_HAIRSTYLE = 51;
    public const int nNA_MONRECALL = 52;
    public const int nNA_HAIRRNDCOL = 53;
    public const int nNA_RANDSETDAILYQUEST = 54;
    public const int nNA_RECALLGROUPMEMBERS = 55;
    public const int nNA_MAPTING = 56;
    public const int nNA_DELAYGOTO = 57;
    public const int nNA_MONADDITEM = 58;
    public const int nNA_CLEARITEMMAP = 59;
    public const int nNA_CHANGEGENDER = 60;
    public const int nNA_CREATENPC = 61;
    public const int nNA_CLEARDELAYGOTO = 62;
    public const int nNA_GROUPMOVE = 63;
    public const int nNA_CLEARNAMELIST = 64;
    public const int nNA_KILLSLAVE = 65;
    public const int nNA_CHANGELEVEL = 66;
    public const int nNA_MARRY = 67;
    public const int nNA_UNMARRY = 68;
    public const int nNA_GETMARRY = 69;
    public const int nNA_GETMASTER = 70;
    public const int nNA_CLEARSKILL = 71;
    public const int nNA_DELNOJOBSKILL = 72;
    public const int nNA_DELSKILL = 73;
    public const int nNA_ADDSKILL = 74;
    public const int nNA_SKILLLEVEL = 75;
    public const int nNA_CHANGEPKPOINT = 76;
    public const int nNA_CHANGEEXP = 77;
    public const int nNA_CHANGEJOB = 78;
    public const int nNA_MISSION = 79;
    public const int nNA_MOBPLACE = 80;
    public const int nNA_SETMEMBERTYPE = 81;
    public const int nNA_SETMEMBERLEVEL = 82;
    public const int nNA_GAMEGOLD = 83;
    public const int nNA_AUTOADDGAMEGOLD = 84;
    public const int nNA_AUTOSUBGAMEGOLD = 85;
    public const int nNA_CHANGENAMECOLOR = 86;
    public const int nNA_CLEARPASSWORD = 87;
    public const int nNA_RENEWLEVEL = 88;
    public const int nNA_KILLMONEXPRATE = 89;
    public const int nNA_POWERRATE = 90;
    public const int nNA_CHANGEPERMISSION = 91;
    public const int nNA_KILL = 92;
    public const int nNA_KICK = 93;
    public const int nNA_BONUSPOINT = 94;
    public const int nNA_RESTRENEWLEVEL = 95;
    public const int nNA_DELMARRY = 96;
    public const int nNA_DELMASTER = 97;
    public const int nNA_MASTER = 98;
    public const int nNA_UNMASTER = 99;
    public const int nNA_CREDITPOINT = 100;
    public const int nNA_CLEARNEEDITEMS = 101;
    public const int nNA_CLEARMAEKITEMS = 102;
    public const int nNA_SETSENDMSGFLAG = 103;
    public const int nNA_UPGRADEITEM = 104;
    public const int nNA_UPGRADEITEMEX = 105;
    public const int nNA_MONGENEX = 106;
    public const int nNA_CLEARMAPMON = 107;
    public const int nNA_SETMAPMODE = 108;
    public const int nNA_GAMEPOINT = 109;
    public const int nNA_PKZONE = 110;
    public const int nNA_RESTBONUSPOINT = 111;
    public const int nNA_TAKECASTLEGOLD = 112;
    public const int nNA_HUMANHP = 113;
    public const int nNA_HUMANMP = 114;
    public const int nNA_BUILDPOINT = 115;
    public const int nNA_AURAEPOINT = 116;
    public const int nNA_STABILITYPOINT = 117;
    public const int nNA_FLOURISHPOINT = 118;
    public const int nNA_OPENMAGICBOX = 119;
    public const int nNA_SETRANKLEVELNAME = 120;
    public const int nNA_GMEXECUTE = 121;
    public const int nNA_GUILDCHIEFITEMCOUNT = 122;
    public const int nNA_ADDNAMEDATELIST = 123;
    public const int nNA_DELNAMEDATELIST = 124;
    public const int nNA_MOBFIREBURN = 125;
    public const int nNA_MESSAGEBOX = 126;
    public const int nNA_SETSCRIPTFLAG = 127;
    public const int nNA_SETAUTOGETEXP = 128;
    public const int nNA_VAR = 129;
    public const int nNA_LOADVAR = 130;
    public const int nNA_SAVEVAR = 131;
    public const int nNA_CALCVAR = 132;
    public const int nNA_OFFLINE = 133;
    public const int nNA_KICKOFFLINE = 134;
    public const int nNA_STARTTAKEGOLD = 135;
    public const int nNA_ANSIREPLACETEXT = 136;
    public const int nNA_ENCODETEXT = 137;
    public const int nNA_DECODETEXT = 138;
    public const int nNA_ADDTEXTLIST = 139;
    public const int nNA_DELTEXTLIST = 140;
    public const int nNA_GROUPMAPMOVE = 141;
    public const int nNA_RECALLHUMAN = 142;
    public const int nNA_REGOTO = 143;
    public const int nNA_GUILDMOVE = 144;
    public const int nNA_GUILDMAPMOVE = 145;
    public const int nNA_RANDOMMOVE = 146;
    public const int nNA_USEBONUSPOINT = 147;
    public const int nNA_GAMEDIAMOND = 148;
    public const int nNA_GAMEGIRD = 149;
    public const int nNA_GAMEGLORY = 150;
    public const int nNA_TAKEONITEM = 151;
    public const int nNA_TAKEOFFITEM = 152;
    public const int nNA_AUTOGOTOXY = 153;
    public const int nNA_CLICKNPCLABEL = 154;
    public const int nNA_CREATEHERO = 155;
    public const int nNA_DELETEHERO = 156;
    public const int nNA_OPENMISSIONDLG = 157;
    public const int nNA_GETRANDOMLINETEXT = 158;
    public const int nNA_CREATEFILE = 159;
    public const int nNA_RECALLMOBEX = 160;
    public const int nNA_CHANGERANGEMONPOS = 161;
    public const int nNA_SETSCTIMER = 162;
    public const int nNA_KILLSCTIMER = 163;
    public const int nNA_SENDMOVEMSG = 164;
    public const int nNA_SENDCENTERMSG = 165;
    public const int nNA_SENDDELAYMSG = 166;
    public const int nNA_QUERYYBDEAL = 167;
    public const int nNA_QUERYYBSELL = 168;
    public const int nNA_OPENYBDEAL = 169;
    public const int nNA_ADDNAMEDATETIMELIST = 170;
    public const int nNA_SENDTOPCHATBOARDMSG = 171;
    public const int nNA_TAGMAPMOVE = 172;
    public const int nNA_TAGMAPINFO = 173;
    public const int nNA_CLEARREMEMBER = 174;
    public const int nNA_PLAYEFFECT = 175;
    public const int nNA_SCREENEFFECT = 176;
    public const int nNA_MAPEFFECT = 177;
    public const int nNA_PLAYSOUND = 178;
    public const int nNA_OPENMERCHANTBIGDLG = 179;
    public const int nNA_CLOSEMERCHANTBIGDLG = 180;
    public const int nNA_CHANGESPEED = 181;
    public const int nNA_ACTREPAIRALL = 182;
    public const int nNA_GOHOME = 183;
    public const int nNA_ADDTOCASTLEWARLIST = 184;
    public const int nNA_ADDGUILDMEMBER = 185;
    public const int nNA_REALIVE = 186;
    public const int nNA_THROWITEM = 187;
    public const int nNA_CREATEMYSHOP = 188;
    public const int nNA_GUILDNOTICEMSG = 189;
    public const int nNA_HCALL = 190;
    public const int nNA_CHANGEGUILDMEMBERMAXLIMITCOUNT = 191;
    public const int nNA_OPENUPGRADEDLG = 192;
    public const int nNA_TAKEDLGITEM = 193;
    public const int nNA_RECLAIMITEM = 194;
    public const int nNA_SETNEWITEMVALUE = 195;
    public const int nNA_SETITEMEFFECT = 196;
    public const int nNA_SETBODYCOLOR = 197;
    public const int nNA_MAKEPOSION = 198;
    public const int nNA_SHOPSTALL = 199;
    public const int nNA_SETICON = 200;
    public const int nNA_WEBBROWSER = 201;
    public const int nNA_CHANGEHUMABILITY = 202;
    public const int nNA_SETSTRINGBLANK = 203;
    public const int nNA_GETITEMADDVALUE = 204;
    public const int nNA_CHANGEITEMADDVALUE = 205;
    public const int nNA_CHANGEMODEEX = 206;
    public const int nNA_MOVEMAPPLAY = 207;
    public const int nNA_CHANGEHEROLOYAL = 208;
    public const int nNA_MAGICDISABLED = 209;
    public const int nNA_GETRANDOMLINETEXTEX = 210;
    public const int nNA_GETPOSENAME = 211;
    public const int nNA_CHANGEATTATCKMODE = 212;
    public const int nNA_GETDUMMYNAME = 213;
    public const int nNA_RECALLHERO = 214;
    public const int nNA_SETDUMMYHERONAME = 215;
    public const int nNA_SETDUMMYCONFIGFILENAME = 216;
    public const int nNA_LOADDUMMYCONFIGFILE = 217;
    public const int nNA_DUMMYSTART = 218;
    public const int nNA_DUMMYSTOP = 219;
    public const int nNA_DUMMYLOGON = 220;
    public const int nNA_SETWEATHEREFFECT = 221;
    public const int nNA_ADDMAPGATE = 222;
    public const int nNA_DELMAPGATE = 223;
    public const int nNA_GETMAPGATE = 224;
    public const int nNA_RECALLSELF = 225;
    public const int nNA_SENDTOPMSG = 226;
    public const int nNA_CHANGESLAVELEVEL = 227;
    public const int nNA_SETHUMATTACKMODE = 228;
    public const int nNA_GETLISTSTRING = 229;
    public const int nNA_GETUSERITEMNAME = 230;
    public const int nNA_GETCALLMOB = 231;
    public const int nNA_KILLCALLMOB = 232;
    public const int nNA_ADDATTACKSABUKALL = 233;
    public const int nNA_CHANGEITEMNAMECOLOR = 234;
    public const int nNA_SETRANDOMNO = 235;
    public const int nNA_GIVEFOUNDRYITEM = 236;
    public const int nNA_SHOWFOUNDRYITEM = 237;
    public const int nNA_CHALLENGMAPMOVE = 238;
    public const int nNA_GETCHALLENGEBAKITEM = 239;
    public const int nNA_DELNPC = 240;
    public const int nNA_PLAYMUSIC = 241;
    public const int nNA_OPENUPGRADEDIALOG = 242;
    public const int nNA_SETUPGRADEFAIL = 243;
    public const int nNA_CLEARSTONEUPGRADE = 244;
    public const int nNA_TAKEMINE = 245;
    public const int nNA_SETSUCKDAMAGE = 246;
    public const int nNA_SETHEROSUCKDAMAGE = 247;
    public const int nNA_GETSTRINGPOS = 248;
    public const int nNA_CHANGEITEMNAME = 249;
    public const int nNA_THROUGHHUM = 250;
    public const int nNA_CREATEGROUPFAIL = 251;
    public const int nNA_CHANGEHEARMSGCOLOR = 252;
    public const int nNA_ADDGUILDMEMBERCOUNT = 253;
    public const int nNA_GOTONOW = 254;
    public const int nNA_CHANGESLAVENAMECOLOR = 255;
    public const int nNA_ADDFUNITEMDURA = 256;
    public const int nNA_GIVEMINE = 257;
    public const int nNA_GAMEGOLDEX = 258;
    public const int nNA_GETOPPOSITEHUMNAME = 259;
    public const int nNA_OPENDRAGONBOX = 260;
    public const int nNA_SAVEHERO = 261;
    public const int nNA_GETHERO = 262;
    public const int nNA_CLOSEDRINK = 263;
    public const int nNA_PLAYDRINKMSG = 264;
    public const int nNA_OPENPLAYDRINK = 265;
    public const int nNA_ASSESSMENTHERO = 266;
    public const int nNA_OPENHEROAUTOPRACTICE = 267;
    public const int nNA_STOPHEROAUTOPRACTICE = 268;
    public const int nNA_OPENPULSE = 269;
    public const int nNA_CHANGEPULSELEVEL = 270;
    public const int nNA_READSKILLNG = 271;
    public const int nNA_CHANGENGLEVEL = 272;
    public const int nNA_CHANGENGEXP = 273;
    public const int nNA_OPENLASTSKILL = 274;
    public const int nNA_CHANGEHEROLEVEL = 275;
    public const int nNA_CHANGEHEROPKPOINT = 276;
    public const int nNA_GIVESTATEITEM = 278;
    public const int nNA_SETITEMSTATE = 279;
    public const int nNA_DELETESKILLNG = 280;
    public const int nNA_SORTVARTOLIST = 281;
    public const int nNA_SORTHUMVARTOLIST = 282;
    public const int nNA_SORTHUMVARTOLISTEX = 283;
    public const int nNA_SETSHOPNAME = 284;
    public const int nNA_FORBIDMYSHOP = 285;
    public const int nNA_ADDMAPROUTE = 286;
    public const int nNA_SETMAPROUTE = 287;
    public const int nNA_DELMAPROUTE = 288;
    public const int nNA_GETMAPROUTEINFO = 289;
    public const int nNA_CHANGEMAPDESC = 290;
    public const int nNA_CHANGEITEMDURA = 291;
    public const int nNA_CHANGEDRESSEFFECT = 292;
    public const int nNA_CHANGEGUILDMASTER = 293;
    public const int nNA_ADDGUILD = 294;
    public const int nNA_CLEARHEROALLSKILL = 295;
    public const int nNA_TAKEEX = 296;
    public const int nNA_RANDOMKILLMON = 297;
    public const int nNA_SETSHOPITEMPRICERATE = 298;
    public const int nNA_SETITEMSLIGHT = 299;
    public const int nNA_TAKEHERO = 300;
    public const int nNA_ADDTEXTLISTEX = 301;
    public const int nNA_MOVEMONTOPOS = 302;
    public const int nNA_FORCEDIRECTORIES = 303;
    public const int nNA_OPENITEMBOXEX = 304;
    public const int nNA_GETUSERNAME = 305;
    public const int nNA_GOTOLABEL = 306;
    public const int nNA_JOINNATION = 307;
    public const int nNA_ADDBUTTON = 308;
    public const int nNA_DELBUTTON = 309;
    public const int nNA_CHANGENATIONCREDIT = 310;
    public const int nNA_SHOWPHANTOM = 311;
    public const int nNA_SETCLIENTBUFF = 312;
    public const int nNA_CLOSECLIENTBUFF = 313;
    public const int nNA_CHANGEITEMUPGRADECOUNT = 314;
    public const int nNA_CHANGEHEROJOB = 315;
    public const int nNA_CHANGETRANPOINT = 316;
    public const int nNA_SUPERMOVEMSG = 317;
    public const int nNA_SENDNEWLINEMSG = 318;
    public const int nNA_OPENBOOKS = 319;
    public const int nNA_CREATEECTYPE = 320;
    public const int nNA_MOVEECTYPE = 322;
    public const int nNA_MOVEGROUPECTYPE = 323;
    public const int nNA_MOBECTYPEMON = 324;
    public const int nNA_CLEARECTYPEMON = 325;
    public const int nNA_SETMAPQUEST = 326;
    public const int nNA_TAKEKIMNEEDLE = 327;
    public const int nNA_SCENESHAKE = 328;
    public const int nNA_CHANGESTATE = 329;
    public const int nNA_ACTIVATIONCASKET = 330;
    public const int nNA_CLOSESNDACASKET = 331;
    public const int nNA_SETSNDACASKET = 332;
    public const int nNA_SHOWPROGRESSBARDLG = 333;
    public const int nNA_TAKEBAGITEM = 334;
    public const int nNA_ADDHPPER = 335;
    public const int nNA_ADDMPPER = 336;
    public const int nNA_GETPLAYINFO = 337;
    public const int nNA_SETPLAYINFO = 338;
    public const int nNA_SETUPGRADEITEM = 339;
    public const int nNA_RETURNBOXITEM = 340;
    public const int nNA_DELBOXITEM = 341;
    public const int nNA_UNALLOWITEMINTOBOX = 342;
    public const int nNA_PLAYMAGICBALLEFFECT = 343;
    public const int nNA_REFRESHBAG = 344;
    public const int nNA_GIVEBOXITEM = 345;
    public const int nNA_SETMONCOLOR = 346;
    public const int nNA_CHANGEBMZ = 347;
    public const int nNA_GETNEWITEMVALUE = 348;
    public const int nNA_SETNEWITEMVALUEEX = 349;
    public const int nNA_HIGHLEVELKILLMONFIXEXP = 350;
    public const int nNA_SETOFFLINEPLAY = 351;
    public const int nNA_SHOWGODBLESS = 352;
    public const int nNA_OPENGODBLESS = 353;
    public const int nNA_CLOSEGODBLESS = 354;
    public const int nNA_STOPPLAYEFFECT = 355;
    public const int nNA_CLEARPLAYEFFECT = 356;
    public const int nNA_HEROLOGINOUT = 357;
    public const int nNA_GOLDCOUNT = 358;
    public const int nNA_GIVEFENGHAO = 359;
    public const int nNA_RECYCFENGHAO = 360;
    public const int nNA_UPGRADEFENGHAO = 361;
    public const int nNA_SETNEWFENGHAOVALUE = 362;
    public const int nNA_CLEARALLPULSE = 363;
    public const int nNA_OPENGAMESHOP = 364;
    public const int nNA_DELGUILDMEMBER = 365;
    public const int nNA_CREATGROUP = 367;
    public const int nNA_GETGROUPCOUNT = 368;
    public const int nNA_GETMASTERCOUNT = 369;
    public const int nNA_GETMASTERLIST = 370;
    public const int nNA_SETFLUTECOUNT = 371;
    public const int nNA_SETNPCIMAGE = 372;
    public const int nNA_SETNPCIMAGETIME = 373;
    public const int nNA_OPENSTORAGEVIEW = 374;
    public const int nNA_CLOSEBIGDIALOGBOX = 375;
    public const int nNA_STARTAUTOPLAYGAME = 376;
    public const int nNA_STOPAUTOPLAYGAME = 377;
    public const int nNA_OPENGAMESHOPDLG = 378;
    public const int nNA_ITEMFLUTESTONE = 379;
    public const int nNA_ITEMFLUTESTONEEX = 380;
    public const int nNA_CHANGEHUMABILITYEX = 381;
    public const int nNA_PLAYSOUNDEXT = 382;
    public const int nNA_DETOXIFCATION = 383;
    public const int nNA_REFRESHMISSPAGE = 384;
    public const int nNA_OPENUSERSHOP = 385;
    public const int nNA_CHANGEHUMNAME = 386;
    public const int nNA_CHANGEHUMNAMEFILE = 387;
    public const int nNA_STOPSCREENEFFECT = 388;
    public const int nNA_FILTERGLOBALMSG = 389;
    public const int nNA_SETCUSTOMITEMPROGRESSBAR = 390;
    public const int nNA_GETCUSTOMITEMPROGRESSBAR = 391;
    public const int nNA_SETCUSTOMITEMPROGRESSBARVALUE = 392;
    public const int nNA_GETCUSTOMITEMPROGRESSBARVALUE = 393;
    public const int nNA_SETCUSTOMITEMTEXT = 394;
    public const int nNA_GETCUSTOMITEMTEXT = 395;
    public const int nNA_SETCUSTOMITEMTEXTCOLOR = 396;
    public const int nNA_GETCUSTOMITEMTEXTCOLOR = 397;
    public const int nNA_SETCUSTOMITEMVALUE = 398;
    public const int nNA_GETCUSTOMITEMVALUE = 399;
    public const int nNA_SETCUSTOMITEMABIL = 400;
    public const int nNA_GETCUSTOMITEMABIL = 401;
    public const int nNA_LOCKUPDATEABIL = 402;
    public const int nNA_UPDATEABIL = 403;
    public const int nNA_LOCKUPDATEITEM = 404;
    public const int nNA_UPDATEITEM = 405;
    public const int nNA_GIVEONITEM = 406;
    public const int nNA_LINKPICKUPITEM = 407;
    public const int nNA_LINKGIVEITEM = 408;
    public const int nNA_CLOSEITEMFLUTE = 409;
    public const int nNA_KILLMONBURSTRATE = 410;
    public const int nNA_GETHUMVAR = 411;
    public const int nNA_SETHUMVAR = 412;
    public const int nNA_EXTRACTSTRING = 413;
    public const int nNA_CLEARSCREENEFFECT = 414;
    public const int nNA_EXITGAME = 415;
    public const int nNA_GETDBITEMFIELDVALUE = 416;
    public const int nNA_LOOPGOTO = 417;
    public const int nNA_CLEARLINKITEM = 418;
    public const int nNA_GETALLCUSTOMITEMVALUE = 419;
    public const int nNA_GETITEMSTONEINFO = 420;
    public const int nNA_READCONFIGFILEITEM = 421;
    public const int nNA_WRITECONFIGFILEITEM = 422;
    public const int nNA_SETSLAVEATTACKHUMPOWERRATE = 423;
    public const int nNA_OPENHUMDLG = 424;
    public const int nNA_OPENHERODLG = 425;
    public const int nNA_ADDNUMBERBUTTON = 426;
    public const int nNA_DELNUMBERBUTTON = 427;
    public const int nNA_CHANGEHERONAME = 428;
    public const int nNA_DELCONFIGFILEITEM = 429;
    public const int nNA_DELCONFIGFILESECTION = 430;
    public const int nNA_PARAM5 = 431;
    public const int nNA_PARAM6 = 432;
    public const int nNA_PARAM7 = 433;
    public const int nNA_PARAM8 = 434;
    public const int nNA_PARAM9 = 435;
    public const int nNA_SETBIGSTORAGECOUNT = 436;
    public const int nNA_GETBIGSTORAGECOUNT = 437;
    public const int nNA_GIVEGAMEPET = 438;
    public const int nNA_CLEARGAMEPETMAGIC = 439;
    public const int nNA_GAMEPETCHANGEEXP = 440;
    public const int nNA_SETINSURANCECOUNT = 441;
    public const int nNA_GETINSURANCECOUNT = 442;
    public const int nNA_SETITEMLOOKS = 443;
    public const int nNA_SETITEMSHAPE = 444;
    public const int nNA_CREATEHEROEX = 445;
    public const int nNA_RECTMAPEFFECT = 446;
    public const int nNA_GETITEMFROM = 447;
    public const int nNA_SETITEMFROM = 448;
    public const int nNA_ITEMADDSTONE = 449;
    public const int nNA_ITEMDELSTONE = 450;
    public const int nNA_CLEARVARP = 451;
    public const int nNA_ADDHUMNEWVALUE = 452;
    public const int nNA_EXITNATION = 453;
    public const int nNA_SETNATIONKING = 454;
    public const int nNA_SETNATIONNAME = 455;
    public const int nNA_SETNATIONVALUE = 456;
    public const int nNA_AUTOUSEMAGIC = 457;
    public const int nNA_STOPAUTOUSEMAGIC = 458;
    public const int nNA_VERIFYCODE = 459;
    public const int nNA_STOPCOLLECT = 460;
    public const int nNA_GETNPCNAME = 461;
    public const int nNA_RELEASEMAGIC = 462;
    public const int nNA_READCACHECONFIGFILEITEM = 463;
    public const int nNA_WRITECACHECONFIGFILEITEM = 464;
    public const int nNA_DELCACHECONFIGFILEITEM = 465;
    public const int nNA_DELCACHECONFIGFILESECTION = 466;
    public const int nNA_ADDMIRRORMAP = 467;
    public const int nNA_DELMIRRORMAP = 468;
    public const int nNA_GETMIRRORMAPNAME = 469;
    public const int nNA_GETMIRRORMAPTIME = 470;
    public const int nNA_SETMIRRORMAPTIME = 471;
    public const int nNA_DELMAPEFFECT = 472;
    public const int nNA_PLAYMUSICEX = 473;
    public const int nNA_CHANGESLAVEAPPR = 474;
    public const int nNA_CHANGESLAVEABILITY = 475;
    public const int nNA_RECALCSLAVEABILITY = 476;
    public const int nNA_REPAIRALL = 477;
    public const int nNA_SETNEXTDAMAGE = 478;
    public const int nNA_RANGEHARM = 479;
    public const int nNA_RANGEHARMEX = 480;
    public const int nNA_CANCELHEROFORCEPEACEMODE = 481;
    public const int nNA_DECADDANGRYVALUETIME = 482;
    public const int nNA_SETBLASTHITRATE = 483;
    public const int nNA_OPENURL = 484;
    public const int nNA_SHOWCLIENTBUFF = 485;
    public const int nNA_SETMOBILENUMBER = 486;
    public const int nNA_SETMOBILEBIND = 487;
    public const int nNA_SENDMOBILEVERIFYCODE = 488;
    public const int nNA_OPENSTORATGE = 489;
    public const int nNA_DOTAUNT = 490;
    public const int nNA_DELETEGROUPMENBER = 491;
    public const int nNA_EXITGROUP = 492;
    public const int nNA_GIVEIDX = 493;
    public const int nNA_GETDBIDXITEMFIELDVALUE = 494;
    public const int nNA_OPENAUCTIONVIEW = 495;
    public const int nNA_LOADMONITEMS = 496;
    public const int nNA_RESETMONITEMS = 497;
    public const int nNA_RESETALLMONITEMS = 498;
    public const int nNA_GETDBMONSTERFIELDVALUE = 499;
    public const int nNA_MOVEMONTO = 500;
    public const int nNA_RECALLMOBEX2 = 501;
    public const int nNA_SETGUARDIANLEVELINFO = 502;
    public const int nNA_SETGUARDIANLEVELBATCHINFO = 503;
    public const int nNA_STARTGUARDIANLEVEL = 504;
    public const int nNA_SETREBORN = 505;
    public const int nNA_SENDMOVEHINTMSG = 506;
    public const int nNA_GETRANKNAMEBYNO = 507;
    public const int nNA_GETRANKNOBYNAME = 508;
    public const int nNA_ENDLOOP = 509;
    public const int nNA_GETITEMSTONECOUNT = 510;
    public const int nNA_GETSTONECOUNT = 511;
    public const int nNA_SHOWCUSTOMBUTTON = 512;
    public const int nNA_CALCPERCENT = 513;
    public const int nNA_TEXTREPLACE = 514;
    public const int nNA_ITEMOFFSTONE = 515;
    public const int nNA_TEXTSPLIT = 516;
    public const int nNA_TEXTLENGTH = 517;
    public const int nNA_GETBAGITEMCOUNT = 518;
    public const int nNA_WRITELINE = 519;
    public const int nNA_INSERTLINE = 520;
    public const int nNA_GETMAPHUMANCOUNT = 521;
    public const int nNA_GETMAPMONCOUNT = 522;
    public const int nNA_CLEARVAR = 523;
    public const int nNA_CONVERTSKILL = 524;
    public const int nNA_KILLMAPMON = 525;
    public const int nNA_ADDDLG = 526;
    public const int nNA_ADDDLGEX = 527;
    public const int nNA_DELDLG = 528;
    public const int nNA_TAKEBAGITEMEX = 529;
    public const int nNA_GETUPGRADECOUNT = 530;
    public const int nNA_SETSKILLPOWER = 531;
    public const int nNA_GETSKILLPOWER = 532;
    public const int nNA_OPENGAMEPETDLG = 533;
    public const int nNA_SETGAMEPETATTACKHUMPOWERRATE = 534;
    public const int nNA_EXTBAGPAGECOUNT = 535;
    public const int nNA_EXTBAGOPENITEMCOUNT = 536;
    public const int nNA_OPENCLIENTDLG = 537;
    public const int nNA_ADDARRBUTTON = 538;
    public const int nNA_DELARRBUTTON = 539;
    public const int nNA_CHANGEGAMEPETLEVEL = 540;
    public const int nNA_CHANGEGAMEPETABILITY = 541;
    public const int nNA_RECALCGAMEPETABILITY = 542;
    public const int nNA_GETGAMEPETABILITY = 543;
    public const int nNA_CHANGEGAMEPETNAME = 544;
    public const int nNA_GAMEPETTOBAG = 545;
    public const int nNA_RETAKEGAMEPET = 546;
    public const int nNA_GETGAMEPETLISTCOUNT = 547;
    public const int nNA_GETRECALGAMEPETINDEX = 548;
    public const int nNA_CHANGEGAMEPETEGGABIL = 549;
    public const int nNA_GETGAMEPETEGGABIL = 550;
    public const int nNA_RECALLGAMEPET = 551;
    public const int nNA_OPENGAMEPETBAG = 552;
    public const int nNA_SETGAMEPETENABLEPICK = 553;
    public const int nNA_DELETEGAMEPET = 554;
    public const int nNA_GAMEPETSETATTACKOPTION = 555;
    public const int nNA_SETARRBUFF = 557;
    public const int nNA_CLOSEARRBUFF = 558;
    public const int nNA_SHOWARRBUFF = 559;
    public const int nNA_SETCUSTOMITEMVALUEEX = 560;
    public const int nNA_GETCUSTOMITEMVALUEEX = 561;
    public const int nNA_GETITEMFIELDVALUE = 562;
    public const int nNA_SCATTERMONITEMS = 563;
    public const int nNA_SHOWFASHION = 564;
    public const int nNA_ADDGAMEPETMAGIC = 565;
    public const int nNA_DELGAMEPETMAGIC = 566;
    public const int nNA_ADDMAXWEIGHT = 567;
    public const int nNA_CHANGENGPOINT = 568;
    public const int nNA_CHANGEMONABILITY = 569;
    public const int nNA_RECALCMONABILITY = 570;
    public const int nNA_SETSKILLDECCD = 571;
    public const int nNA_GETSKILLDECCD = 572;
    public const int nNA_GETSKILLCD = 573;
    public const int nNA_SETSKILLITEMVALUE = 574;
    public const int nNA_GETSKILLITEMVALUE = 575;
    public const int nNA_GETMAGICINFO = 576;
    public const int nNA_GETALLCUSTOMITEMVALUEBYTEXTLINE = 577;
    public const int nNA_OPENADDSELLPLAYERDLG = 578;
    public const int nNA_BREAKADDSELLPLAYER = 579;
    public const int nNA_GETSELLPLAYERCOUNT = 580;
    public const int nNA_DELSELLPLAYER = 581;
    public const int nNA_OPENDELSELLPLAYERDLG = 582;
    public const int nNA_OPENSELLPLAYERSHOPDLG = 583;
    public const int nNA_OPENAUTODROPITEMTOBAG = 584;
    public const int nNA_CLOSEAUTODROPITEMTOBAG = 585;
    public const int nNA_OPENAUTOPICKITEM = 586;
    public const int nNA_CLOSEAUTOPICKITEM = 587;
    public const int nNA_FORCEPICKITEM = 588;
    public const int nNA_RELEASEMAGICEX = 589;
    public const int nNA_BREAKGAMEPETTRAININGMAGIC = 590;
    public const int nNA_GETGAMEPETMAGICCOUNT = 591;
    public const int nNA_GETGAMEPETMAGICINFO = 592;
    public const int nNA_GIVEGAMEPETMAGIC = 593;
    public const int nNA_GIVEGAMEPETEX = 594;
    public const int nNA_CHANGEGAMEPETAPPR = 595;
    public const int nNA_LINKBAGITEM = 596;
    public const int nNA_DELLINKITEM = 597;
    public const int nNA_GETGAMEPETABILITYEX = 598;
    public const int nNA_GETCACHERANDOMLINETEXT = 599;
    public const int nNA_SELFMAPEFFECT = 600;
    public const int nNA_SETGUILDMASTER = 601;
    public const int nNA_SETSECRETMODE = 602;
    public const int nNA_DELTEXTLISTLINE = 603;
    public const int nNA_SETITEMFIELDVALUE = 604;
    public const int nNA_CHANGEAPPR = 605;
    public const int nNA_GETSKILLKEY = 606;
    public const int nNA_SETSKILLKEY = 607;
    public const int nNA_SETITEMADDBYTE = 608;
    public const int nNA_SETITEMADDINT = 609;
    public const int nNA_SETITEMADDTEXT = 610;
    public const int nNA_GETITEMADDBYTE = 611;
    public const int nNA_GETITEMADDINT = 612;
    public const int nNA_GETITEMADDTEXT = 613;
    public const int nNA_STRUCKDAMAGEABSORB = 614;
    public const int nNA_PROTECTHP = 615;
    public const int nNA_ENABLEUSECLIENTPICKITEMS = 616;
    public const int nNA_SETSLAVEBODYCOLOR = 617;
    public const int nNA_CHANGEMAPMONNAME = 618;
    public const int nNA_CHANGEMAPMONAPPR = 619;
    public const int nNA_GETMAPHUMCLONECOUNT = 620;
    public const int nNA_STOPDROPITEM = 621;
    public const int nNA_MONDROPITEMS = 622;
    public const int nNA_MONDROPITEMSEX = 623;
    public const int nNA_CHANGEDAMAGEVALUE = 624;
    public const int nNA_GETMULTIRANDOMTEXT = 625;
    public const int nNA_GETMULTIRANDOMNUMBER = 626;
    public const int nNA_STOPMAGIC = 627;
    public const int nNA_GETMAPHUMCOUNT = 628;
    public const int nNA_ADDHPPEREX = 629;
    public const int nNA_ADDMPPEREX = 630;
    public const int nNA_MOVEMAPMONTOPOS = 631;
    public const int nNA_GETOBJECTABILITYEX = 632;
    public const int nNA_PREVIEWMONDROPITEM = 633;
    public const int nNA_CHANGEACCOUNTINFO = 634;
    public const int nNA_SETSLAVEATTACKHUMPOWERRATEEX = 635;
    public const int nNA_GETSLAVEATTACKHUMPOWERRATE = 636;
    public const int nNA_SETGAMEPETATTACKHUMPOWERRATEEX = 637;
    public const int nNA_GETGAMEPETATTACKHUMPOWERRATE = 638;
    public const int nNA_GETRANKLEVELBYNO = 639;
    public const int nNA_GETRANKLEVELBYNAME = 640;
    public const int nNA_STOPM2MAKEMON = 641;
    public const int nNA_CHANGEMAPMONNAMEEX = 642;
    public const int nNA_STOPTELEPORT = 643;
    public const int nNA_SETTHROWITEMFROM = 644;
    public const int nNA_PREVIEWMONDROPITEMREFRESH = 645;
    public const int nNA_CLEARSKILLCD = 646;
    public const int nNA_STOPHUMANJOINGUILD = 647;
    public const int nNA_HUMANDROPUSEITEM = 648;
    public const int nNA_WHILE = 649;
    public const int nNA_ENDWHILE = 650;
    public const int nNA_SETANGRYVALUE = 651;
    public const int nNA_UPORDOWNHORSE = 652;
    public const int nNA_COPYFILE = 653;
    public const int nNA_STOPSOUND = 654;
    public const int nNA_GETGUILDMEMBERCOUNT = 655;
    public const int nNA_FORMULATION = 656;
    public const int nNA_SETSAYITEM = 657;
    public const int nNA_GETITEMCOUNT = 658;
    public const int nNA_SYNCKILLMONBURSTRATE = 659;
    public const int nNA_HIDEMODEEX = 660;
    public const int nNA_STOPTAKEOFF = 661;
    public const int nNA_STOPSHOPITEM = 662;
    public const int nNA_BAGITEMTOSTORAGE = 663;
    public const int nNA_BAGITEMTOSTORAGEIDX = 664;
    public const int nNA_EXCHANGELINETEXT = 665;
    public const int nNA_CACHEEXCHANGELINETEXT = 666;
    public const int nNA_STOPTAKEON = 667;
    public const int nNA_ADDITEMTOHEROM2SHOP = 668;
    public const int nNA_TAKEPOSW = 669;
    public const int nNA_CLICKNPC = 670;
    public const int nNA_CLICKNPCLOCAL = 671;
    public const int nNA_CHANGEGETBEADEXP = 672;
    public const int nNA_CLONECOMMONFILE = 673;
    public const int nNA_PUSHCOMMONFILE = 674;
    public const int nNA_CHANGECOMMONFILE = 675;
    public const int nNA_GUIDE = 676;
    public const int nNA_EXTRACTSTRINGEX = 677;
    public const int nNA_GETTEXTLINECOUNT = 678;
    public const int nNA_MONEY = 679;
    public const int nNA_CHANGEBINDMONEY = 680;
    public const int nNA_GETINTERVAL = 681;
    public const int nNA_REDDOT = 682;
    public const int nNA_OPENDLG = 683;
    public const int nNA_CHANGEDATETIME = 684;
    public const int nNA_GIVEBOXITEMEX = 685;
    public const int nNA_CHANGESLAVEABILITYEX = 686;
    public const int nNA_CHANGEGAMEPETABILITYEX = 687;
    public const int nNA_CHANGEHUMABILITYPERCENTAGE = 688;
    public const int nNA_PRINTUSETIME = 689;
    public const int nNA_GUILDWAR = 690;
    public const int nNA_GetSlavePosition = 691;
    public const int nNA_StopExitGuild = 692;
    public const int nNA_GiveFullBead = 693;
    public const int nNA_TakeFullBead = 694;
    public const int nNA_ClearStorageItem = 695;
    public const int nNA_StopUseBead = 696;
    public const int nNA_GetAllDBItemFieldValue = 697;
    public const int nNA_GetDBMagicFieldValue = 698;
    public const int nNA_GetDBMagicIDFieldValue = 699;
    public const int nNA_StopAuctionBuy = 700;
    public const int nNA_SetSpaceMotaebo = 701;
    public const int nNA_RandomSplit = 702;
    public const int nNA_TextLengthW = 703;
    public const int nNA_TextCopy = 704;
    public const int nNA_TextCopyW = 705;
    public const int nNA_TextPos = 706;
    public const int nNA_TextPosW = 707;
    public const int nNA_SetUserItemSettled = 708;
    public const int nNA_StopBuyUser = 709;
    public const int nNA_GetBagInfo = 710;
    public const int nNA_RETURN = 711;
    public const int nNA_GetListVarIndex = 712;
    public const int nNA_GetListVarCount = 713;
    public const int nNA_GetListMaxVar = 714;
    public const int nNA_GetListMinVar = 715;
    public const int nNA_GetAllFengHao = 716;
    public const int nNA_GetBagItemFieldValue = 717;
    public const int nNA_RunLuaScript = 999;
    public const int nNVN_ServerName = 1;
    public const int nNVN_ServerIP = 2;
    public const int nNVN_Website = 3;
    public const int nNVN_BBSSite = 4;
    public const int nNVN_ClientDownload = 5;
    public const int nNVN_QQ = 6;
    public const int nNVN_ConfigPhone = 7;
    public const int nNVN_BankAccount0 = 8;
    public const int nNVN_BankAccount1 = 9;
    public const int nNVN_BankAccount2 = 10;
    public const int nNVN_BankAccount3 = 11;
    public const int nNVN_BankAccount4 = 12;
    public const int nNVN_BankAccount5 = 13;
    public const int nNVN_BankAccount6 = 14;
    public const int nNVN_BankAccount7 = 15;
    public const int nNVN_BankAccount8 = 16;
    public const int nNVN_BankAccount9 = 17;
    public const int nNVN_GameGoldName = 18;
    public const int nNVN_GamePointName = 19;
    public const int nNVN_UserCount = 20;
    public const int nNVN_LiUserCount = 21;
    public const int nNVN_DummyCount = 22;
    public const int nNVN_OnUserCount = 23;
    public const int nNVN_MacRunTime = 24;
    public const int nNVN_RunDateTime = 25;
    public const int nNVN_ServerRunTime = 26;
    public const int nNVN_StatServerTime = 27;
    public const int nNVN_DateTime = 28;
    public const int nNVN_Year = 29;
    public const int nNVN_Month = 30;
    public const int nNVN_Day = 31;
    public const int nNVN_Hour = 32;
    public const int nNVN_Minute = 33;
    public const int nNVN_Second = 34;
    public const int nNVN_HighLevelInfo = 35;
    public const int nNVN_HighPKInfo = 36;
    public const int nNVN_HighDCInfo = 37;
    public const int nNVN_HighMCInfo = 38;
    public const int nNVN_HighSCInfo = 39;
    public const int nNVN_HighOnlineInfo = 40;
    public const int nNVN_RequestCastLewarItem = 41;
    public const int nNVN_RequestCastLewarDay = 42;
    public const int nNVN_RequestBuildGuildItem = 43;
    public const int nNVN_GuildWarFee = 44;
    public const int nNVN_BuildGuildFee = 45;
    public const int nNVN_CMD_Date = 46;
    public const int nNVN_CMD_AllowMsg = 47;
    public const int nNVN_CMD_LetShout = 48;
    public const int nNVN_CMD_LetTrade = 49;
    public const int nNVN_CMD_LetGuild = 50;
    public const int nNVN_CMD_LetChallenge = 51;
    public const int nNVN_CMD_EndGuild = 52;
    public const int nNVN_CMD_BanGuildChat = 53;
    public const int nNVN_CMD_AutHally = 54;
    public const int nNVN_CMD_Auth = 55;
    public const int nNVN_CMD_AuthCancel = 56;
    public const int nNVN_CMD_UserMove = 57;
    public const int nNVN_CMD_Searching = 58;
    public const int nNVN_CMD_AllowGroupCall = 59;
    public const int nNVN_CMD_GroupRecall = 60;
    public const int nNVN_CMD_AttackMode = 61;
    public const int nNVN_CMD_Rest = 62;
    public const int nNVN_CMD_StorageSetPassword = 63;
    public const int nNVN_CMD_StorageChgPassword = 64;
    public const int nNVN_CMD_StorageLock = 65;
    public const int nNVN_CMD_StorageUnlock = 66;
    public const int nNVN_CMD_Unlock = 67;
    public const int nNVN_Item = 68;
    public const int nNVN_NpcSetUser = 69;
    public const int nNVN_NpcSetLevel = 70;
    public const int nNVN_Param0 = 71;
    public const int nNVN_Param1 = 72;
    public const int nNVN_Param2 = 73;
    public const int nNVN_Param3 = 74;
    public const int nNVN_Param4 = 75;
    public const int nNVN_Param5 = 76;
    public const int nNVN_Param6 = 77;
    public const int nNVN_Params = 78;
    public const int nNVN_ScriptParam1 = 79;
    public const int nNVN_ScriptParam2 = 80;
    public const int nNVN_ScriptParam3 = 81;
    public const int nNVN_ScriptParam4 = 82;
    public const int nNVN_ScriptParam5 = 83;
    public const int nNVN_ScriptParam6 = 84;
    public const int nNVN_ScriptParam7 = 85;
    public const int nNVN_ScriptParam8 = 86;
    public const int nNVN_ScriptParam9 = 87;
    public const int nNVN_UserID = 88;
    public const int nNVN_UserName = 89;
    public const int nNVN_UserNewName = 90;
    public const int nNVN_Password = 91;
    public const int nNVN_Birthday = 92;
    public const int nNVN_Quiz1 = 93;
    public const int nNVN_Answer1 = 94;
    public const int nNVN_Quiz2 = 95;
    public const int nNVN_Answer2 = 96;
    public const int nNVN_Email = 97;
    public const int nNVN_Phone = 98;
    public const int nNVN_MobilePhone = 99;
    public const int nNVN_AccountUserName = 100;
    public const int nNVN_MobileNumber = 101;
    public const int nNVN_BindMobileNumber = 102;
    public const int nNVN_Gender = 103;
    public const int nNVN_Job = 104;
    public const int nNVN_Map = 105;
    public const int nNVN_MapTitle = 106;
    public const int nNVN_MapName = 107;
    public const int nNVN_FBMapName = 108;
    public const int nNVN_FBmap = 109;
    public const int nNVN_X = 110;
    public const int nNVN_Y = 111;
    public const int nNVN_Level = 112;
    public const int nNVN_ReLevel = 113;
    public const int nNVN_Hit = 114;
    public const int nNVN_Spd = 115;
    public const int nNVN_HitSpd = 116;
    public const int nNVN_Luck = 117;
    public const int nNVN_MoveSpeed = 118;
    public const int nNVN_AttackSpeed = 119;
    public const int nNVN_SpellSpeed = 120;
    public const int nNVN_PoisonRecover = 121;
    public const int nNVN_AntiPoison = 122;
    public const int nNVN_SpellRecover = 123;
    public const int nNVN_AntiMagic = 124;
    public const int nNVN_HealthRecover = 125;
    public const int nNVN_HP = 126;
    public const int nNVN_MaxHP = 127;
    public const int nNVN_MP = 128;
    public const int nNVN_MaxMP = 129;
    public const int nNVN_AC = 130;
    public const int nNVN_MaxAC = 131;
    public const int nNVN_MAC = 132;
    public const int nNVN_MaxMAC = 133;
    public const int nNVN_DC = 134;
    public const int nNVN_MaxDC = 135;
    public const int nNVN_MC = 136;
    public const int nNVN_MaxMC = 137;
    public const int nNVN_SC = 138;
    public const int nNVN_MaxSC = 139;
    public const int nNVN_EXP = 140;
    public const int nNVN_MaxEXP = 141;
    public const int nNVN_HW = 142;
    public const int nNVN_MaxHW = 143;
    public const int nNVN_BW = 144;
    public const int nNVN_MaxBW = 145;
    public const int nNVN_WW = 146;
    public const int nNVN_MaxWW = 147;
    public const int nNVN_NGLEVEL = 148;
    public const int nNVN_NH = 149;
    public const int nNVN_MaxNH = 150;
    public const int nNVN_NGExp = 151;
    public const int nNVN_NGMaxExp = 152;
    public const int nNVN_PKPoint = 153;
    public const int nNVN_PKPower = 154;
    public const int nNVN_GoldCount = 155;
    public const int nNVN_GameGold = 156;
    public const int nNVN_GameGoldEX = 157;
    public const int nNVN_GamePoint = 158;
    public const int nNVN_GameGird = 159;
    public const int nNVN_GameDiamond = 160;
    public const int nNVN_GameGlory = 161;
    public const int nNVN_Credit = 162;
    public const int nNVN_CreditPoint = 163;
    public const int nNVN_Element = 164;
    public const int nNVN_Element1 = 165;
    public const int nNVN_Element2 = 166;
    public const int nNVN_Element3 = 167;
    public const int nNVN_Element4 = 168;
    public const int nNVN_Element5 = 169;
    public const int nNVN_Element6 = 170;
    public const int nNVN_Element7 = 171;
    public const int nNVN_Element8 = 172;
    public const int nNVN_Element9 = 173;
    public const int nNVN_Element10 = 174;
    public const int nNVN_Element11 = 175;
    public const int nNVN_Element12 = 176;
    public const int nNVN_Element13 = 177;
    public const int nNVN_Element14 = 178;
    public const int nNVN_Element15 = 179;
    public const int nNVN_Element16 = 180;
    public const int nNVN_Element17 = 181;
    public const int nNVN_Element18 = 182;
    public const int nNVN_Element19 = 183;
    public const int nNVN_Element20 = 184;
    public const int nNVN_Element21 = 185;
    public const int nNVN_Element22 = 186;
    public const int nNVN_Element23 = 187;
    public const int nNVN_Element24 = 188;
    public const int nNVN_UnParalysisRate = 189;
    public const int nNVN_UnMagicShieldRate = 190;
    public const int nNVN_UnRevivalRate = 191;
    public const int nNVN_UnPosionRate = 192;
    public const int nNVN_UnTammingRate = 193;
    public const int nNVN_UnFirecrossRate = 194;
    public const int nNVN_UnFrozenRate = 195;
    public const int nNVN_UnCobwebwindingRate = 196;
    public const int nNVN_UnForeverFrozenRate = 197;
    public const int nNVN_RevivalTime = 198;
    public const int nNVN_Hunger = 199;
    public const int nNVN_LoginTime = 200;
    public const int nNVN_LoginLong = 201;
    public const int nNVN_AttackHumPowerRate = 202;
    public const int nNVN_AttackHumPowerRateTime = 203;
    public const int nNVN_KillMonExpRate = 204;
    public const int nNVN_KillMonExpRateTime = 205;
    public const int nNVN_KillMonBurstRate = 206;
    public const int nNVN_KillMonBurstRateTime = 207;
    public const int nNVN_SaveKillMonBurstRate = 208;
    public const int nNVN_RandomNO = 209;
    public const int nNVN_MachineID = 210;
    public const int nNVN_UserMachineID = 211;
    public const int nNVN_IPLocal = 212;
    public const int nNVN_IPaddr = 213;
    public const int nNVN_ScreenWidth = 214;
    public const int nNVN_ScreenHeight = 215;
    public const int nNVN_ClientWidth = 216;
    public const int nNVN_ClientHeight = 217;
    public const int nNVN_CurUseMagicId = 218;
    public const int nNVN_GetExp = 219;
    public const int nNVN_DearName = 220;
    public const int nNVN_Stname = 221;
    public const int nNVN_HeroName = 222;
    public const int nNVN_GuildName = 223;
    public const int nNVN_RankName = 224;
    public const int nNVN_GuildMaster1 = 225;
    public const int nNVN_GuildMaster2 = 226;
    public const int nNVN_GuildMemberCount = 227;
    public const int nNVN_GamePetName = 228;
    public const int nNVN_CurSlaveName = 229;
    public const int nNVN_CurSlaveFullName = 230;
    public const int nNVN_OwnerGuild = 231;
    public const int nNVN_GuildBuildPoint = 232;
    public const int nNVN_GuildAuraePoint = 233;
    public const int nNVN_GuildStabilityPoint = 234;
    public const int nNVN_GuildMemberMaxLimit = 235;
    public const int nNVN_GuildFlourishPoint = 236;
    public const int nNVN_Nation = 237;
    public const int nNVN_NationPeople = 238;
    public const int nNVN_NationName = 239;
    public const int nNVN_NationGold = 240;
    public const int nNVN_NationBuilding = 241;
    public const int nNVN_NationArm = 242;
    public const int nNVN_NationEconomy = 243;
    public const int nNVN_NationPolitics = 244;
    public const int nNVN_NationContribution = 245;
    public const int nNVN_NationMaps = 246;
    public const int nNVN_NationKing = 247;
    public const int nNVN_CastleName = 248;
    public const int nNVN_SuckDamage = 249;
    public const int nNVN_CastleWarDate = 250;
    public const int nNVN_ListOfWar = 251;
    public const int nNVN_CastleChangeDate = 252;
    public const int nNVN_CastleWarlastDate = 253;
    public const int nNVN_CastleGetDays = 254;
    public const int nNVN_Lord = 255;
    public const int nNVN_CurTargetName = 256;
    public const int nNVN_KillMonName = 257;
    public const int nNVN_KillMonX = 258;
    public const int nNVN_KillMonY = 259;
    public const int nNVN_CurTargetFullName = 260;
    public const int nNVN_DieSlaveName = 261;
    public const int nNVN_Killer = 262;
    public const int nNVN_MonKiller = 263;
    public const int nNVN_HumKiller = 264;
    public const int nNVN_AttackMonster_Name = 265;
    public const int nNVN_AttackMonster_X = 266;
    public const int nNVN_AttackMonster_Y = 267;
    public const int nNVN_AttackMonster_HP = 268;
    public const int nNVN_AttackMonster_MaxHP = 269;
    public const int nNVN_GroupMemberCount = 270;
    public const int nNVN_BoxItemCount = 271;
    public const int nNVN_DealGoldPlay = 272;
    public const int nNVN_QueryYBDealLog = 273;
    public const int nNVN_Dress = 274;
    public const int nNVN_Weapon = 275;
    public const int nNVN_Righthand = 276;
    public const int nNVN_Helmet = 277;
    public const int nNVN_Necklace = 278;
    public const int nNVN_Ring_R = 279;
    public const int nNVN_Ring_L = 280;
    public const int nNVN_Armring_R = 281;
    public const int nNVN_Armring_L = 282;
    public const int nNVN_Bujuk = 283;
    public const int nNVN_Belt = 284;
    public const int nNVN_Boots = 285;
    public const int nNVN_Charm = 286;
    public const int nNVN_Hat = 287;
    public const int nNVN_Drum = 288;
    public const int nNVN_Shield = 289;
    public const int nNVN_Horse = 290;
    public const int nNVN_Jade = 291;
    public const int nNVN_FashionDress = 292;
    public const int nNVN_FashionWeapon = 293;
    public const int nNVN_FashionNecklace = 294;
    public const int nNVN_FashionHelmet = 295;
    public const int nNVN_FashionArmringl = 296;
    public const int nNVN_FashionArmringr = 297;
    public const int nNVN_FashionRingl = 298;
    public const int nNVN_FashionRingr = 299;
    public const int nNVN_FashionRighthand = 300;
    public const int nNVN_FashionBelt = 301;
    public const int nNVN_FashionBoots = 302;
    public const int nNVN_FashionCharm = 303;
    public const int nNVN_JewelryItem1 = 304;
    public const int nNVN_JewelryItem2 = 305;
    public const int nNVN_JewelryItem3 = 306;
    public const int nNVN_JewelryItem4 = 307;
    public const int nNVN_JewelryItem5 = 308;
    public const int nNVN_JewelryItem6 = 309;
    public const int nNVN_GodBlessItem1 = 310;
    public const int nNVN_GodBlessItem2 = 311;
    public const int nNVN_GodBlessItem3 = 312;
    public const int nNVN_GodBlessItem4 = 313;
    public const int nNVN_GodBlessItem5 = 314;
    public const int nNVN_GodBlessItem6 = 315;
    public const int nNVN_GodBlessItem7 = 316;
    public const int nNVN_GodBlessItem8 = 317;
    public const int nNVN_GodBlessItem9 = 318;
    public const int nNVN_GodBlessItem10 = 319;
    public const int nNVN_GodBlessItem11 = 320;
    public const int nNVN_GodBlessItem12 = 321;
    public const int nNVN_G_Dress = 322;
    public const int nNVN_G_Weapon = 323;
    public const int nNVN_G_Righthand = 324;
    public const int nNVN_G_Helmet = 325;
    public const int nNVN_G_Necklace = 326;
    public const int nNVN_G_Ring_R = 327;
    public const int nNVN_G_Ring_L = 328;
    public const int nNVN_G_Armring_R = 329;
    public const int nNVN_G_Armring_L = 330;
    public const int nNVN_G_Bujuk = 331;
    public const int nNVN_G_Belt = 332;
    public const int nNVN_G_Boots = 333;
    public const int nNVN_G_Charm = 334;
    public const int nNVN_G_Hat = 335;
    public const int nNVN_G_Drum = 336;
    public const int nNVN_G_Shield = 337;
    public const int nNVN_G_Horse = 338;
    public const int nNVN_G_Jade = 339;
    public const int nNVN_G_FashionDress = 340;
    public const int nNVN_G_FashionWeapon = 341;
    public const int nNVN_G_FashionNecklace = 342;
    public const int nNVN_G_FashionHelmet = 343;
    public const int nNVN_G_FashionArmringL = 344;
    public const int nNVN_G_FashionArmringR = 345;
    public const int nNVN_G_FashionRingL = 346;
    public const int nNVN_G_FashionRingR = 347;
    public const int nNVN_G_FashionRighthand = 348;
    public const int nNVN_G_FashionBelt = 349;
    public const int nNVN_G_FashionBoots = 350;
    public const int nNVN_G_FashionCharm = 351;
    public const int nNVN_G_JewelryItem1 = 352;
    public const int nNVN_G_JewelryItem2 = 353;
    public const int nNVN_G_JewelryItem3 = 354;
    public const int nNVN_G_JewelryItem4 = 355;
    public const int nNVN_G_JewelryItem5 = 356;
    public const int nNVN_G_JewelryItem6 = 357;
    public const int nNVN_G_GodblessItem1 = 358;
    public const int nNVN_G_GodblessItem2 = 359;
    public const int nNVN_G_GodblessItem3 = 360;
    public const int nNVN_G_GodblessItem4 = 361;
    public const int nNVN_G_GodblessItem5 = 362;
    public const int nNVN_G_GodblessItem6 = 363;
    public const int nNVN_G_GodblessItem7 = 364;
    public const int nNVN_G_GodblessItem8 = 365;
    public const int nNVN_G_GodblessItem9 = 366;
    public const int nNVN_G_GodblessItem10 = 367;
    public const int nNVN_G_GodblessItem11 = 368;
    public const int nNVN_G_GodblessItem12 = 369;
    public const int nNVN_StoneUpgrade_Name = 370;
    public const int nNVN_StoneUpgrade_StdMode = 371;
    public const int nNVN_StoneUpgrade_Dura = 372;
    public const int nNVN_StoneUpgrade_DuraMax = 373;
    public const int nNVN_StoneUpgrade_UpgCount = 374;
    public const int nNVN_DlgItem_Name = 375;
    public const int nNVN_DlgItem_Index = 376;
    public const int nNVN_DlgItem_MakeIndex = 377;
    public const int nNVN_DlgItem_StdMode = 378;
    public const int nNVN_DlgItem_Dura = 379;
    public const int nNVN_DlgItem_DuraMax = 380;
    public const int nNVN_PickDropItemName = 381;
    public const int nNVN_PickDropItemMakeIndex = 382;
    public const int nNVN_PickDropItem = 383;
    public const int nNVN_DropInsuranceItemName = 384;
    public const int nNVN_DropInsuranceItemCount = 385;
    public const int nNVN_DropInsuranceItemCurrency = 386;
    public const int nNVN_DropInsuranceItemGold = 387;
    public const int nNVN_ScatterItemName = 388;
    public const int nNVN_ScatterItemX = 389;
    public const int nNVN_ScatterItemY = 390;
    public const int nNVN_ShowItem = 391;
    public const int nNVN_AuctionItemName = 392;
    public const int nNVN_AuctionItemHumanName = 393;
    public const int nNVN_AuctionItemBidHumanName = 394;
    public const int nNVN_AuctionItemStartPrice = 395;
    public const int nNVN_AuctionItemSellPrice = 396;
    public const int nNVN_AuctionItemInvalidPrice = 397;
    public const int nNVN_AuctionItemFinaPrice = 398;
    public const int nNVN_AuctionItemMoneyTypeValue = 399;
    public const int nNVN_AuctionItemMoneyType = 400;
    public const int nNVN_AuctionItemSelled = 401;
    public const int NNVN_LearnMagicID = 402;
    public const int NNVN_NpcRebornCount = 403;
    public const int NNVN_TriggerNpcRebornCount = 404;
    public const int NNVN_NGAddPower = 405;
    public const int NNVN_NGDecPower = 406;
    public const int NNVN_ExpiredItemName = 407;
    public const int NNVN_CustomButtonID = 408;
    public const int nNVN_UpgradeCount = 409;
    public const int nNVN_StruckHP = 410;
    public const int nNVN_RecallRemainingTime = 411;
    public const int nNVN_CombatPower = 412;
    public const int nNVN_ExtBagPageCount = 413;
    public const int nNVN_ExtBagOpenItemCount = 414;
    public const int nNVN_ExtBagCloseItemCount = 415;
    public const int nNVN_SelectGamePetIndex = 416;
    public const int nNVN_SelectGamePetName = 417;
    public const int nNVN_GamePetLevel = 418;
    public const int nNVN_GamePetCount = 419;
    public const int nNVN_GamePetMagicID = 420;
    public const int nNVN_GamePetMagicName = 421;
    public const int nNVN_GamePetMagicIndex = 422;
    public const int nNVN_AddMaxBW = 423;
    public const int nNVN_UseStoneItemIndex = 424;
    public const int nNVN_UserStateName = 425;
    public const int nNVN_SellPlayDelegater = 426;
    public const int nNVN_SellPlayMoneyType = 427;
    public const int nNVN_SellPlayMoneyValue = 428;
    public const int nNVN_UseItemFrom = 429;
    public const int nNVN_UseItemMakeIndex = 430;
    public const int nNVN_UseItemName = 431;
    public const int nNVN_BagItemMakeIndex = 432;
    public const int nNVN_BagItemName = 433;
    public const int nNVN_SlaveX = 434;
    public const int nNVN_SlaveY = 435;
    public const int nNVN_G_UseItemName = 436;
    public const int nNVN_G_BagItemName = 437;
    public const int nNVN_AttackMonPowerRate = 438;
    public const int nNVN_AttackMonPowerRateTime = 439;
    public const int nNVN_SlaveCount = 440;
    public const int nNVN_HumCloneCount = 441;
    public const int nNVN_CurItemName = 442;
    public const int nNVN_DamageValue = 443;
    public const int nNVN_CurrentItemMakeIndex = 444;
    public const int nNVN_CurrentItemPos = 445;
    public const int nNVN_G_CurrentItemName = 446;
    public const int nNVN_MagicID = 447;
    public const int nNVN_MagicName = 448;
    public const int nNVN_MagicTarget = 449;
    public const int nNVN_MagicTargetRace = 450;
    public const int nNVN_CurItemMoneyTypeValue = 451;
    public const int nNVN_CurItemMoneyType = 452;
    public const int nNVN_CurItemPrices = 453;
    public const int nNVN_CurUserName = 454;
    public const int nNVN_AttackMonster_Name_Ex = 455;
    public const int nNVN_AttackMonster_MaxHP_Ex = 456;
    public const int nNVN_AttackMonster_HP_Ex = 457;
    public const int nNVN_AttackMonster_X_Ex = 458;
    public const int nNVN_AttackMonster_Y_Ex = 459;
    public const int nNVN_RegMonName = 460;
    public const int nNVN_RegMonMap = 461;
    public const int nNVN_RegMonMapDesc = 462;
    public const int nNVN_RegMonX = 463;
    public const int nNVN_RegMonY = 464;
    public const int nNVN_ClientBuildVer = 465;
    public const int nNVN_GamePromotionFlag = 466;
    public const int nNVN_Date = 467;
    public const int nNVN_Time = 468;
    public const int nNVN_JoinGuildHuman = 469;
    public const int nNVN_SlaveTargetX = 470;
    public const int nNVN_SlaveTargetY = 471;
    public const int nNVN_CurTargetMasterName = 472;
    public const int nNVN_CurrentItemOverlapCount = 473;
    public const int nNVN_UserShopName = 474;
    public const int nNVN_BeadExp = 475;
    public const int nNVN_BeadExpSource = 476;
    public const int nNVN_IDCard = 477;
    public const int nNVN_H_Gender = 1000;
    public const int nNVN_H_Job = 1001;
    public const int nNVN_H_Map = 1002;
    public const int nNVN_H_MapTitle = 1003;
    public const int nNVN_H_MapName = 1004;
    public const int nNVN_H_X = 1005;
    public const int nNVN_H_Y = 1006;
    public const int nNVN_H_Level = 1007;
    public const int nNVN_H_Relevel = 1008;
    public const int nNVN_H_Hit = 1009;
    public const int nNVN_H_Spd = 1010;
    public const int nNVN_H_HitSpd = 1011;
    public const int nNVN_H_HP = 1012;
    public const int nNVN_H_MaxHP = 1013;
    public const int nNVN_H_MP = 1014;
    public const int nNVN_H_MaxMP = 1015;
    public const int nNVN_H_AC = 1016;
    public const int nNVN_H_MaxAC = 1017;
    public const int nNVN_H_MAC = 1018;
    public const int nNVN_H_MaxMAC = 1019;
    public const int nNVN_H_DC = 1020;
    public const int nNVN_H_MaxDC = 1021;
    public const int nNVN_H_MC = 1022;
    public const int nNVN_H_MaxMC = 1023;
    public const int nNVN_H_SC = 1024;
    public const int nNVN_H_MaxSC = 1025;
    public const int nNVN_H_EXP = 1026;
    public const int nNVN_H_MaxEXP = 1027;
    public const int nNVN_H_HW = 1028;
    public const int nNVN_H_MaxHW = 1029;
    public const int nNVN_H_BW = 1030;
    public const int nNVN_H_MaxBW = 1031;
    public const int nNVN_H_WW = 1032;
    public const int nNVN_H_MaxWW = 1033;
    public const int nNVN_H_NGLevel = 1034;
    public const int nNVN_H_NH = 1035;
    public const int nNVN_H_MaxNH = 1036;
    public const int nNVN_H_NGExp = 1037;
    public const int nNVN_H_NGMaxExp = 1038;
    public const int nNVN_H_PKPoint = 1039;
    public const int nNVN_H_PKPower = 1040;
    public const int nNVN_H_Element = 1041;
    public const int nNVN_H_Element1 = 1042;
    public const int nNVN_H_Element2 = 1043;
    public const int nNVN_H_Element3 = 1044;
    public const int nNVN_H_Element4 = 1045;
    public const int nNVN_H_Element5 = 1046;
    public const int nNVN_H_Element6 = 1047;
    public const int nNVN_H_Element7 = 1048;
    public const int nNVN_H_Element8 = 1049;
    public const int nNVN_H_Element9 = 1050;
    public const int nNVN_H_Element10 = 1051;
    public const int nNVN_H_Element11 = 1052;
    public const int nNVN_H_Element12 = 1053;
    public const int nNVN_H_Element13 = 1054;
    public const int nNVN_H_Element14 = 1055;
    public const int nNVN_H_Element15 = 1056;
    public const int nNVN_H_Element16 = 1057;
    public const int nNVN_H_Element17 = 1058;
    public const int nNVN_H_Element18 = 1059;
    public const int nNVN_H_Element19 = 1060;
    public const int nNVN_H_Element20 = 1061;
    public const int nNVN_H_Element21 = 1062;
    public const int nNVN_H_Element22 = 1063;
    public const int nNVN_H_Element23 = 1064;
    public const int nNVN_H_Element24 = 1065;
    public const int nNVN_H_UnParalysisRate = 1066;
    public const int nNVN_H_UnMagicShieldRate = 1067;
    public const int nNVN_H_UnRevivalRate = 1068;
    public const int nNVN_H_UnPosionRate = 1069;
    public const int nNVN_H_UnTammingRate = 1070;
    public const int nNVN_H_UnFirecrossRate = 1071;
    public const int nNVN_H_UnFrozenRate = 1072;
    public const int nNVN_H_UnCobwebwindingRate = 1073;
    public const int nNVN_H_UnForeverFrozenRate = 1074;
    public const int nNVN_H_CurUseMagicId = 1075;
    public const int nNVN_H_GetExp = 1076;
    public const int nNVN_H_SuckDamage = 1077;
    public const int nNVN_H_CurTargetName = 1078;
    public const int nNVN_H_CurTargetFullName = 1079;
    public const int nNVN_H_KillMonName = 1080;
    public const int nNVN_H_KillMonX = 1081;
    public const int nNVN_H_KillMonY = 1082;
    public const int nNVN_H_AttackMonster_Name = 1083;
    public const int nNVN_H_AttackMonster_X = 1084;
    public const int nNVN_H_AttackMonster_Y = 1085;
    public const int nNVN_H_AttackMonster_HP = 1086;
    public const int nNVN_H_AttackMonster_MaxHP = 1087;
    public const int nNVN_H_Dress = 1088;
    public const int nNVN_H_Weapon = 1089;
    public const int nNVN_H_Righthand = 1090;
    public const int nNVN_H_Helmet = 1091;
    public const int nNVN_H_Necklace = 1092;
    public const int nNVN_H_Ring_R = 1093;
    public const int nNVN_H_Ring_L = 1094;
    public const int nNVN_H_Armring_R = 1095;
    public const int nNVN_H_Armring_L = 1096;
    public const int nNVN_H_Bujuk = 1097;
    public const int nNVN_H_Belt = 1098;
    public const int nNVN_H_Boots = 1099;
    public const int nNVN_H_Charm = 1100;
    public const int nNVN_H_Hat = 1101;
    public const int nNVN_H_Drum = 1102;
    public const int nNVN_H_Shield = 1103;
    public const int nNVN_H_Horse = 1104;
    public const int nNVN_H_Jade = 1105;
    public const int nNVN_H_FashionDress = 1106;
    public const int nNVN_H_FashionWeapon = 1107;
    public const int nNVN_H_FashionNecklace = 1108;
    public const int nNVN_H_FashionHelmet = 1109;
    public const int nNVN_H_FashionArmringL = 1110;
    public const int nNVN_H_FashionArmringR = 1111;
    public const int nNVN_H_FashionRingL = 1112;
    public const int nNVN_H_FashionRingR = 1113;
    public const int nNVN_H_FashionRighthand = 1114;
    public const int nNVN_H_FashionBelt = 1115;
    public const int nNVN_H_FashionBoots = 1116;
    public const int nNVN_H_FashionCharm = 1117;
    public const int nNVN_H_JewelryItem1 = 1118;
    public const int nNVN_H_JewelryItem2 = 1119;
    public const int nNVN_H_JewelryItem3 = 1120;
    public const int nNVN_H_JewelryItem4 = 1121;
    public const int nNVN_H_JewelryItem5 = 1122;
    public const int nNVN_H_JewelryItem6 = 1123;
    public const int nNVN_H_GodBlessItem1 = 1124;
    public const int nNVN_H_GodBlessItem2 = 1125;
    public const int nNVN_H_GodBlessItem3 = 1126;
    public const int nNVN_H_GodBlessItem4 = 1127;
    public const int nNVN_H_GodBlessItem5 = 1128;
    public const int nNVN_H_GodBlessItem6 = 1129;
    public const int nNVN_H_GodBlessItem7 = 1130;
    public const int nNVN_H_GodBlessItem8 = 1131;
    public const int nNVN_H_GodBlessItem9 = 1132;
    public const int nNVN_H_GodBlessItem10 = 1133;
    public const int nNVN_H_GodBlessItem11 = 1134;
    public const int nNVN_H_GodBlessItem12 = 1135;
    public const int nNVN_H_G_Dress = 1136;
    public const int nNVN_H_G_Weapon = 1137;
    public const int nNVN_H_G_Righthand = 1138;
    public const int nNVN_H_G_Helmet = 1139;
    public const int nNVN_H_G_Necklace = 1140;
    public const int nNVN_H_G_Ring_R = 1141;
    public const int nNVN_H_G_Ring_L = 1142;
    public const int nNVN_H_G_Armring_R = 1143;
    public const int nNVN_H_G_Armring_L = 1144;
    public const int nNVN_H_G_Bujuk = 1145;
    public const int nNVN_H_G_Belt = 1146;
    public const int nNVN_H_G_Boots = 1147;
    public const int nNVN_H_G_Charm = 1148;
    public const int nNVN_H_G_Hat = 1149;
    public const int nNVN_H_G_Drum = 1150;
    public const int nNVN_H_G_Shield = 1151;
    public const int nNVN_H_G_Horse = 1152;
    public const int nNVN_H_G_Jade = 1153;
    public const int nNVN_H_G_FashionDress = 1154;
    public const int nNVN_H_G_FashionWeapon = 1155;
    public const int nNVN_H_G_FashionNecklace = 1156;
    public const int nNVN_H_G_FashionHelmet = 1157;
    public const int nNVN_H_G_FashionArmringL = 1158;
    public const int nNVN_H_G_FashionArmringR = 1159;
    public const int nNVN_H_G_FashionRingL = 1160;
    public const int nNVN_H_G_FashionRingR = 1161;
    public const int nNVN_H_G_FashionRighthand = 1162;
    public const int nNVN_H_G_FashionBelt = 1163;
    public const int nNVN_H_G_FashionBoots = 1164;
    public const int nNVN_H_G_FashionCharm = 1165;
    public const int nNVN_H_G_JewelryItem1 = 1166;
    public const int nNVN_H_G_JewelryItem2 = 1167;
    public const int nNVN_H_G_JewelryItem3 = 1168;
    public const int nNVN_H_G_JewelryItem4 = 1169;
    public const int nNVN_H_G_JewelryItem5 = 1170;
    public const int nNVN_H_G_JewelryItem6 = 1171;
    public const int nNVN_H_G_GodBlessItem1 = 1172;
    public const int nNVN_H_G_GodBlessItem2 = 1173;
    public const int nNVN_H_G_GodBlessItem3 = 1174;
    public const int nNVN_H_G_GodBlessItem4 = 1175;
    public const int nNVN_H_G_GodBlessItem5 = 1176;
    public const int nNVN_H_G_GodBlessItem6 = 1177;
    public const int nNVN_H_G_GodBlessItem7 = 1178;
    public const int nNVN_H_G_GodBlessItem8 = 1179;
    public const int nNVN_H_G_GodBlessItem9 = 1180;
    public const int nNVN_H_G_GodBlessItem10 = 1181;
    public const int nNVN_H_G_GodBlessItem11 = 1182;
    public const int nNVN_H_G_GodBlessItem12 = 1183;
    public const int nNVN_H_DropInsuranceItemName = 1184;
    public const int nNVN_H_DropInsuranceItemCount = 1185;
    public const int nNVN_H_DropInsuranceItemCurrency = 1186;
    public const int nNVN_H_DropInsuranceItemGold = 1187;
    public const int NNVN_H_LearnMagicID = 1188;
    public const int NNVN_H_NpcRebornCount = 1189;
    public const int NNVN_H_TriggerNpcRebornCount = 1190;
    public const int NNVN_H_NGAddPower = 1191;
    public const int NNVN_H_NGDecPower = 1192;
    public const int NNVN_H_EXPIREDITEMNAME = 1193;
    public const int nNVN_H_RevivalTime = 1194;
    public const int nNVN_H_UpgradeCount = 1195;
    public const int nNVN_H_StruckHP = 1196;
    public const int nNVN_H_CurSlaveName = 1197;
    public const int nNVN_H_CurSlaveFullName = 1198;
    public const int nNVN_H_DieSlaveName = 1199;
    public const int nNVN_H_LoyalPoint = 1200;
    public const int nNVN_H_UseItemFrom = 1201;
    public const int nNVN_H_UseItemMakeIndex = 1202;
    public const int nNVN_H_UseItemName = 1203;
    public const int nNVN_H_BagItemMakeIndex = 1204;
    public const int nNVN_H_BagItemName = 1205;
    public const int nNVN_H_G_UseItemName = 1206;
    public const int nNVN_H_G_BagItemName = 1207;
    public const int nNVN_H_CombatPower = 1208;
    public const int nNVN_H_AttackHumPowerRate = 1209;
    public const int nNVN_H_AttackHumPowerRateTime = 1210;
    public const int nNVN_H_AttackMonPowerRate = 1211;
    public const int nNVN_H_AttackMonPowerRateTime = 1212;
    public const int nNVN_H_SlaveCount = 1213;
    public const int nNVN_H_HumCloneCount = 1214;
    public const int nNVN_H_CurItemName = 1215;
    public const int nNVN_H_DamageValue = 1216;
    public const int nNVN_H_CurrentItemMakeIndex = 1217;
    public const int nNVN_H_CurrentItemPos = 1218;
    public const int nNVN_H_G_CurrentItemName = 1219;
    public const int nNVN_H_AttackMonster_Name_Ex = 1220;
    public const int nNVN_H_AttackMonster_MaxHP_Ex = 1221;
    public const int nNVN_H_AttackMonster_HP_Ex = 1222;
    public const int nNVN_H_AttackMonster_X_Ex = 1223;
    public const int nNVN_H_AttackMonster_Y_Ex = 1224;
    public const int nNVN_H_Killer = 1225;
    public const int nNVN_H_MagicID = 1226;
    public const int nNVN_H_MagicName = 1227;
    public const int nNVN_H_MagicTarget = 1228;
    public const int nNVN_H_MagicTargetRace = 1229;
    public const int nNVN_H_LUCK = 1230;
    public const int nNVN_H_ANGRYVALUE = 1231;
    public const int nNVN_H_BEADEXP = 1232;
    public const int nNVN_H_BEADEXPSOURCE = 1233;
    public const int nNVN_H_CurTargetMasterName = 1234;
    public const int nNVN_H_Direction = 1235;
    public const int nNVN_PET_X = 2000;
    public const int nNVN_PET_Y = 2001;
    public const int nNVN_PET_HP = 2002;
    public const int nNVN_PET_MAXHP = 2003;
    public const int nNVN_PET_MP = 2004;
    public const int nNVN_PET_MAXMP = 2005;
    public const int nNVN_PET_CURTARGETNAME = 2006;
    public const int nNVN_PET_CURTARGETFULLNAME = 2007;
    public const int nNVN_PET_CURTARGETX = 2008;
    public const int nNVN_PET_CURTARGETY = 2009;
    public const int nNVN_PET_CURTARGETHP = 2010;
    public const int nNVN_PET_CURTARGETMAXHP = 2011;
    public const int nNVN_PET_DAMAGEVALUE = 2012;
    public const int nNVN_PET_KILLMONNAME = 2013;
    public const int nNVN_CurSlaveTargetName = 2014;
    public const int nNVN_PlayerBuyUser = 2015;
    public const int nNVN_PlayerBuyUserDelegater = 2016;
    public const int nNVN_PlayerBuyPrices = 2017;
    public const int nNVN_PlayerBuyMoneyType = 2018;
    public const int nNVN_PlayerBuyMoneyTypeValue = 2019;

    private static readonly NpcCommonEntry[] NpcProcessCommandEntries =
    [
        new(sNF_ReclaimItem, nNF_ReclaimItem),
        new(sNF_PlayDrink, nNF_PlayDrink),
        new(sNF_PlayMakeWine, nNF_PlayMakeWine),
        new(sNF_BuHero, nNF_BuHero),
        new(sNF_CreateHero, nNF_CreateHero),
        new(sNF_CreateDeputy, nNF_CreateDeputy),
        new(sNF_UpgradeNew, nNF_UpgradeNew),
        new(sNF_SendMsg, nNF_SendMsg),
        new(sNF_SuperRepair, nNF_SuperRepair),
        new(sNF_SuperRepairOK, nNF_SuperRepairOK),
        new(sNF_SuperRepairFail, nNF_SuperRepairFail),
        new(sNF_Repair, nNF_Repair),
        new(sNF_RepairOK, nNF_RepairOK),
        new(sNF_Buy, nNF_Buy),
        new(sNF_Trading, nNF_Trading),
        new(sNF_Sell, nNF_Sell),
        new(sNF_MakedUrg, nNF_MakedUrg),
        new(sNF_Prices, nNF_Prices),
        new(sNF_Storage, nNF_Storage),
        new(sNF_Storage2, nNF_Storage2),
        new(sNF_Storage3, nNF_Storage3),
        new(sNF_Storage4, nNF_Storage4),
        new(sNF_Getback, nNF_Getback),
        new(sNF_Getback2, nNF_Getback2),
        new(sNF_Getback3, nNF_Getback3),
        new(sNF_Getback4, nNF_Getback4),
        new(sNF_BigStorage, nNF_BigStorage),
        new(sNF_BigGetback, nNF_BigGetback),
        new(sNF_GetPreviousPage, nNF_GetPreviousPage),
        new(sNF_GetNextPage, nNF_GetNextPage),
        new(sNF_ArmRemoveStone, nNF_ArmRemoveStone),
        new(sNF_UpgradeNow, nNF_UpgradeNow),
        new(sNF_Upgradeing, nNF_Upgradeing),
        new(sNF_UpgradeOK, nNF_UpgradeOK),
        new(sNF_UpgradeFail, nNF_UpgradeFail),
        new(sNF_GetBackupgNow, nNF_GetBackupgNow),
        new(sNF_GetBackupgOK, nNF_GetBackupgOK),
        new(sNF_GetBackupgFail, nNF_GetBackupgFail),
        new(sNF_GetBackupgFull, nNF_GetBackupgFull),
        new(sNF_GetBackupging, nNF_GetBackupging),
        new(sNF_Exit, nNF_Exit),
        new(sNF_Back, nNF_Back),
        new(sNF_Main, nNF_Main),
        new(sNF_FailMain, nNF_FailMain),
        new(sNF_GetMaster, nNF_GetMaster),
        new(sNF_GetMarry, nNF_GetMarry),
        new(sNF_UseItemName, nNF_UseItemName),
        new(sNF_Rmst, nNF_Rmst),
        new(sNF_OfflineMsg, nNF_OfflineMsg),
        new(sNF_StartDealGold, nNF_StartDealGold),
        new(sNF_DealGold, nNF_DealGold),
        new(sNF_InputInteger, nNF_InputInteger),
        new(sNF_InputString, nNF_InputString),
        new(sNF_BuildGuildNow, nNF_BuildGuildNow),
        new(sNF_GuildWar, nNF_GuildWar),
        new(sNF_Donate, nNF_Donate),
        new(sNF_RequestCastleWar, nNF_RequestCastleWar),
        new(sNF_CastleName, nNF_CastleName),
        new(sNF_WithDrawal, nNF_WithDrawal),
        new(sNF_Receipts, nNF_Receipts),
        new(sNF_OpenMainDoor, nNF_OpenMainDoor),
        new(sNF_CloseMainDoor, nNF_CloseMainDoor),
        new(sNF_RepairDoorNow, nNF_RepairDoorNow),
        new(sNF_RepairWallNow1, nNF_RepairWallNow1),
        new(sNF_RepairWallNow2, nNF_RepairWallNow2),
        new(sNF_RepairWallNow3, nNF_RepairWallNow3),
        new(sNF_HirearcherNow, nNF_HirearcherNow),
        new(sNF_HireguardNow, nNF_HireguardNow),
    ];

    public static IReadOnlyList<NpcCommonEntry> NpcProcessCommand => Array.AsReadOnly(NpcProcessCommandEntries);
    private static readonly IReadOnlyDictionary<string, int> NpcProcessCommandLookup = BuildLookup(NpcProcessCommandEntries);

    private static readonly NpcCommonEntry[] CmdConditionListEntries =
    [
        new("CHECK", nNC_CHECK),
        new("RANDOM", nNC_RANDOM),
        new("RANDOMEX", nNC_RANDOMEX),
        new("GENDER", nNC_GENDER),
        new("DAYTIME", nNC_DAYTIME),
        new("CHECKLEVEL", nNC_CHECKLEVEL),
        new("CHECKJOB", nNC_CHECKJOB),
        new("CHECKBBCOUNT", nNC_CHECKBBCOUNT),
        new("CHECKITEM", nNC_CHECKITEM),
        new("CHECKITEMW", nNC_CHECKITEMW),
        new("CHECKGOLD", nNC_CHECKGOLD),
        new("ISTAKEITEM", nNC_ISTAKEITEM),
        new("CHECKDURA", nNC_CHECKDURA),
        new("CHECKDURAEVA", nNC_CHECKDURAEVA),
        new("DAYOFWEEK", nNC_DAYOFWEEK),
        new("HOUR", nNC_HOUR),
        new("MIN", nNC_MIN),
        new("CHECKPKPOINT", nNC_CHECKPKPOINT),
        new("CHECKMONMAP", nNC_CHECKMONMAP),
        new("CHECKHUM", nNC_CHECKHUM),
        new("CHECKBAGGAGE", nNC_CHECKBAGGAGE),
        new("EQUAL", nNC_EQUAL),
        new("LARGE", nNC_LARGE),
        new("SMALL", nNC_SMALL),
        new("CHECKNAMELIST", nNC_CHECKNAMELIST),
        new("ISGUILDMASTER", nNC_ISGUILDMASTER),
        new("ISCASTLEGUILD", nNC_ISCASTLEGUILD),
        new("ISATTACKGUILD", nNC_ISATTACKGUILD),
        new("ISDEFENSEGUILD", nNC_ISDEFENSEGUILD),
        new("HAVEGUILD", nNC_HASGUILD),
        new("CHECKCASTLEDOOR", nNC_CHECKCASTLEDOOR),
        new("CHECKPOS", nNC_CHECKPOS),
        new("ISATTACKALLYGUILD", nNC_ISATTACKALLYGUILD),
        new("ISDEFENSEALLYGUILD", nNC_ISDEFENSEALLYGUILD),
        new("ISSYSOP", nNC_ISSYSOP),
        new("ISADMIN", nNC_ISADMIN),
        new("CHECKGROUPCOUNT", nNC_CHECKGROUPCOUNT),
        new("CHECKACCOUNTLIST", nNC_CHECKACCOUNTLIST),
        new("CHECKIPLIST", nNC_CHECKIPLIST),
        new("CHECKCREDITPOINT", nNC_CHECKCREDITPOINT),
        new("CHECKPOSEDIR", nNC_CHECKPOSEDIR),
        new("CHECKPOSELEVEL", nNC_CHECKPOSELEVEL),
        new("CHECKPOSEGENDER", nNC_CHECKPOSEGENDER),
        new("CHECKLEVELEX", nNC_CHECKLEVELEX),
        new("CHECKBONUSPOINT", nNC_CHECKBONUSPOINT),
        new("CHECKMARRY", nNC_CHECKMARRY),
        new("CHECKPOSEMARRY", nNC_CHECKPOSEMARRY),
        new("CHECKMARRYCOUNT", nNC_CHECKMARRYCOUNT),
        new("CHECKMASTER", nNC_CHECKMASTER),
        new("HAVEMASTER", nNC_HAVEMASTER),
        new("CHECKPOSEMASTER", nNC_CHECKPOSEMASTER),
        new("POSEHAVEMASTER", nNC_POSEHAVEMASTER),
        new("CHECKISMASTER", nNC_CHECKISMASTER),
        new("CHECKPOSEISMASTER", nNC_CHECKPOSEISMASTER),
        new("CHECKNAMEIPLIST", nNC_CHECKNAMEIPLIST),
        new("CHECKACCOUNTIPLIST", nNC_CHECKACCOUNTIPLIST),
        new("CHECKSLAVECOUNT", nNC_CHECKSLAVECOUNT),
        new("ISCASTLEMASTER", nNC_CHECKCASTLEMASTER),
        new("ISNEWHUMAN", nNC_ISNEWHUMAN),
        new("CHECKMEMBERTYPE", nNC_CHECKMEMBERTYPE),
        new("CHECKMEMBERLEVEL", nNC_CHECKMEMBERLEVEL),
        new("CHECKGAMEGOLD", nNC_CHECKGAMEGOLD),
        new("CHECKGAMEPOINT", nNC_CHECKGAMEPOINT),
        new("CHECKNAMELISTPOSITION", nNC_CHECKNAMELISTPOSITION),
        new("CHECKGUILDLIST", nNC_CHECKGUILDLIST),
        new("CHECKRENEWLEVEL", nNC_CHECKRENEWLEVEL),
        new("CHECKSLAVELEVEL", nNC_CHECKSLAVELEVEL),
        new("CHECKSLAVENAME", nNC_CHECKSLAVENAME),
        new("CHECKOFGUILD", nNC_CHECKOFGUILD),
        new("CHECKPAYMENT", nNC_CHECKPAYMENT),
        new("CHECKUSEITEM", nNC_CHECKUSEITEM),
        new("CHECKBAGSIZE", nNC_CHECKBAGSIZE),
        new("CHECKLISTCOUNT", nNC_CHECKLISTCOUNT),
        new("CHECKDC", nNC_CHECKDC),
        new("CHECKMC", nNC_CHECKMC),
        new("CHECKSC", nNC_CHECKSC),
        new("CHECKHP", nNC_CHECKHP),
        new("CHECKMP", nNC_CHECKMP),
        new("CHECKITEMTYPE", nNC_CHECKITEMTYPE),
        new("CHECKEXP", nNC_CHECKEXP),
        new("CHECKCASTLEGOLD", nNC_CHECKCASTLEGOLD),
        new("PASSWORDERRORCOUNT", nNC_PASSWORDERRORCOUNT),
        new("ISLOCKPASSWORD", nNC_ISLOCKPASSWORD),
        new("ISLOCKSTORAGE", nNC_ISLOCKSTORAGE),
        new("CHECKGUILDBUILDPOINT", nNC_CHECKBUILDPOINT),
        new("CHECKGUILDAURAEPOINT", nNC_CHECKAURAEPOINT),
        new("CHECKGUILDSTABILITYPOINT", nNC_CHECKSTABILITYPOINT),
        new("CHECKGUILDFLOURISHPOINT", nNC_CHECKFLOURISHPOINT),
        new("CHECKCONTRIBUTION", nNC_CHECKCONTRIBUTION),
        new("CHECKRANGEMONCOUNT", nNC_CHECKRANGEMONCOUNT),
        new("CHECKITEMADDVALUE", nNC_CHECKITEMADDVALUE),
        new("CHECKINMAPRANGE", nNC_CHECKINMAPRANGE),
        new("CASTLECHANGEDAY", nNC_CASTLECHANGEDAY),
        new("CASTLEWARAY", nNC_CASTLEWARDAY),
        new("ONLINELONGMIN", nNC_ONLINELONGMIN),
        new("CHECKGUILDCHIEFITEMCOUNT", nNC_CHECKGUILDCHIEFITEMCOUNT),
        new("CHECKNAMEDATELIST", nNC_CHECKNAMEDATELIST),
        new("CHECKMAPHUMANCOUNT", nNC_CHECKMAPHUMANCOUNT),
        new("CHECKMAPMONCOUNT", nNC_CHECKMAPMONCOUNT),
        new("CHECKVAR", nNC_CHECKVAR),
        new("CHECKSERVERNAME", nNC_CHECKSERVERNAME),
        new("ISONMAP", nNC_CHECKMAPNAME),
        new("CHECKMAPNAME", nNC_CHECKMAPNAME),
        new("INSAFEZONE", nNC_INSAFEZONE),
        new("CHECKSKILL", nNC_CHECKSKILL),
        new("CHECKUSERDATE", nNC_CHECKUSERDATE),
        new("CHECKCONTAINSTEXT", nNC_CHECKCONTAINSTEXT),
        new("COMPARETEXT", nNC_COMPARETEXT),
        new("CHECKTEXTLIST", nNC_CHECKTEXTLIST),
        new("ISGROUPMASTER", nNC_ISGROUPMASTER),
        new("CHECKCONTAINSTEXTLIST", nNC_CHECKCONTAINSTEXTLIST),
        new("CHECKONLINE", nNC_CHECKONLINE),
        new("CHECKTEXTLENGTH", nNC_CHECKTEXTLENGTH),
        new("ISDUPMODE", nNC_ISDUPMODE),
        new("CHECKGAMEDIAMOND", nNC_CHECKGAMEDIAMOND),
        new("CHECKGAMEGIRD", nNC_CHECKGAMEGIRD),
        new("CHECKHUMCREDITEX", nNC_CHECKGAMEGLORY),
        new("CHECKGAMEGLORY", nNC_CHECKGAMEGLORY),
        new("CHECKSTRINGLENGTH", nNC_CHECKSTRINGLENGTH),
        new("HAVHERO", nNC_HAVHERO),
        new("CHECKONLINEPLAYCOUNT", nNC_CHECKONLINEPLAYCOUNT),
        new("CHECKRANGEMONCOUNTEX", nNC_CHECKRANGEMONCOUNTEX),
        new("CHECKMAPMOVE", nNC_CHECKMAPMOVE),
        new("CHECKNAMEDATETIMELIST", nNC_CHECKNAMEDATETIMELIST),
        new("KILLERRACE", nNC_KILLERRACE),
        new("CHECKCASTLEWARAREA", nNC_CHECKCASTLEWARAREA),
        new("CHECKCASTLEWAR", nNC_CHECKUNDERWAR),
        new("CHECKUNDERWAR", nNC_CHECKUNDERWAR),
        new("CHECKCURRTARGETRACE", nNC_CHECKCURRRTARGETRACE),
        new("CHECKMAPSAMEMONCOUNT", nNC_CHECKMAPSAMEMONCOUNT),
        new("CHECKMYSHOP", nNC_CHECKMYSHOP),
        new("CHECKSHOPNAME", nNC_CHECKSHOPNAME),
        new("CHECKSLAVEINRANGE", nNC_CHECKSLAVEINRANGE),
        new("CHECKRANGEHUMCOUNT", nNC_CHECKRANGEHUMCOUNT),
        new("CHECKHUMINRANGE", nNC_CHECKHUMINRANGE),
        new("CHECKGUILDMEMBERMAXLIMITCOUNT", nNC_CHECKGUILDMEMBERMAXLIMITCOUNT),
        new("CHECKNEWITEMVALUE", nNC_CHECKNEWITEMVALUE),
        new("CHECKSHOPSTALLSTATUS", nNC_CHECKSHOPSTALLSTATUS),
        new("CHECKHEROLOYAL", nNC_CHECKHEROLOYAL),
        new("ISDUMMY", nNC_ISDUMMY),
        new("CHECKDUMMYCOUNT", nNC_CHECKDUMMYCOUNT),
        new("MAPHUMISSAMEGUILD", nNC_MAPHUMISSAMEGUILD),
        new("CHECKKILLMONNAME", nNC_CHECKKILLMONNAME),
        new("CHECKHITMONNAME", nNC_CHECKHITMONNAME),
        new("CHECKOFFLINE", nNC_CHECKOFFLINE),
        new("CHECKITEMNAMECOLOR", nNC_CHECKITEMNAMECOLOR),
        new("KILLBYHUM", nNC_KILLBYHUM),
        new("CHECKRANDOMNO", nNC_CHECKRANDOMNO),
        new("CHECKFOUNDRYITEM", nNC_CHECKFOUNDRYITEM),
        new("CHECKGUILDMEMBERCOUNT", nNC_CHECKGUILDMEMBERCOUNT),
        new("CHECKUPGRADEITEMNAME", nNC_CHECKUPGRADEITEMNAME),
        new("CHECKLUCKPOINT", nNC_CHECKLUCKPOINT),
        new("CHECKMINE", nNC_CHECKMINE),
        new("CHECKHEROCOUNT", nNC_CHECKHEROCOUNT),
        new("CHECKMAGICNAME", nNC_CHECKMAGICNAME),
        new("CHECKKILLMOBNAME", nNC_CHECKKILLMOBNAME),
        new("CHECKKILLSLAVENAME", nNC_CHECKKILLSLAVENAME),
        new("CHECKGUILDMEMBER", nNC_CHECKGUILDMEMBER),
        new("CHECKNATIONCREDIT", nNC_CHECKNATIONCREDIT),
        new("CHECKGAMEGOLDEX", nNC_CHECKGAMEGOLDEX),
        new("CHECKPULSELEVEL", nNC_CHECKPULSELEVEL),
        new("CHECKHUMANPULSE", nNC_CHECKHUMANPULSE),
        new("CHECKOPENPULSELEVEL", nNC_CHECKOPENPULSELEVEL),
        new("CHECKHEROAUTOPRACTICE", nNC_CHECKHEROAUTOPRACTICE),
        new("CHECKDEPUTYHERO", nNC_CHECKDEPUTYHERO),
        new("CHECKHEROINSTORAGE", nNC_CHECKHEROINSTORAGE),
        new("CHECKREADSKILLNG", nNC_CHECKREADSKILLNG),
        new("CHECKNGLEVEL", nNC_CHECKNGLEVEL),
        new("CHECKOPENLASTSKILL", nNC_CHECKOPENLASTSKILL),
        new("CHECKHEROJOB", nNC_CHECKHEROJOB),
        new("CHECKHEROONLINE", nNC_CHECKHEROONLINE),
        new("CHECKINWARAREA", nNC_CHECKINWARAREA),
        new("CHECKITEMSTATE", nNC_CHECKITEMSTATE),
        new("CHECKPKPOINTEX", nNC_CHECKPKPOINTEX),
        new("ISNEWSERVER", nNC_ISNEWSERVER),
        new("CHECKSUCKDAMAGE", nNC_CHECKSUCKDAMAGE),
        new("CHECKMAPDUMMYCOUNT", nNC_CHECKMAPDUMMYCOUNT),
        new("CHECKGUILDMASTER", nNC_CHECKGUILDMASTER),
        new("CHECKRECALL", nNC_CHECKRECALL),
        new("CHECKTAKEOFFITEM", nNC_CHECKTAKEOFFITEM),
        new("ISHIGH", nNC_ISHIGH),
        new("CHECKHUMBAG", nNC_CHECKHUMBAG),
        new("CHECKHAVEHERO", nNC_CHECKHAVEHERO),
        new("CHECKHEROLEVEL", nNC_CHECKHEROLEVEL),
        new("CHECKHEROPKPOINT", nNC_CHECKHEROPKPOINT),
        new("CHECKHEROSUCKDAMAGE", nNC_CHECKHEROSUCKDAMAGE),
        new("CHECKITEMUPGRADECOUNT", nNC_CHECKITEMUPGRADECOUNT),
        new("CHECKATTACKMODE", nNC_CHECKATTACKMODE),
        new("DAYOFMONTH", nNC_DAYOFMONTH),
        new("CHECKITEMDURA", nNC_CHECKITEMDURA),
        new("MONTHOFYEAR", nNC_MONTHOFYEAR),
        new("CHECKNUMOFKICK", nNC_CHECKNUMOFKICK),
        new("CHECKNATION", nNC_CHECKNATION),
        new("CHECKNATIONHUMCOUNT", nNC_CHECKNATIONHUMCOUNT),
        new("CHECKITEMADDVALUEEX", nNC_CHECKITEMADDVALUEEX),
        new("CHECKGROUPMEMBERCOUNT", nNC_CHECKGROUPMEMBERCOUNT),
        new("CHECKTRANPOINT", nNC_CHECKTRANPOINT),
        new("CHECKMAPQUEST", nNC_CHECKMAPQUEST),
        new("CHECKSTATIONTIME", nNC_CHECKSTATIONTIME),
        new("CHECKKIMNEEDLE", nNC_CHECKKIMNEEDLE),
        new("CHECKHPPER", nNC_CHECKHPPER),
        new("CHECKMPPER", nNC_CHECKMPPER),
        new("CHECKDEARONLINE", nNC_CHECKDEARONLINE),
        new("CHECKDEARONMAP", nNC_CHECKDEARONMAP),
        new("CHECKREPAIRALLGOLD", nNC_CHECKREPAIRALLGOLD),
        new("CHECKOPENGODBLESS", nNC_CHECKOPENGODBLESS),
        new("CHECKSHOWGODBLESS", nNC_CHECKSHOWGODBLESS),
        new("CHECKFENGHAO", nNC_CHECKFENGHAO),
        new("CHECKFENGHAOCOUNT", nNC_CHECKFENGHAOCOUNT),
        new("CHECKCLIENTWIDTH", nNC_CHECKCLIENTWIDTH),
        new("CHECKCLIENTHEIGHT", nNC_CHECKCLIENTHEIGHT),
        new("CHECKNEWFENGHAOVALUE", nNC_CHECKNEWFENGHAOVALUE),
        new("CHECKKILLBYHUM", nNC_CHECKKILLBYHUM),
        new("CHECKMASTERONLINE", nNC_CHECKMASTERONLINE),
        new("CHECKMASTERONMAP", nNC_CHECKMASTERONMAP),
        new("CHECKISPRENTICE", nNC_CHECKISPRENTICE),
        new("CHECKPOSEISPRENTICE", nNC_CHECKPOSEISPRENTICE),
        new("CHECKFLUTECOUNT", nNC_CHECKFLUTECOUNT),
        new("CHECKITEMSTONECOUNT", nNC_CHECKITEMSTONECOUNT),
        new("CHECKNPCSETIMAGE", nNC_CHECKNPCSETIMAGE),
        new("CHECKUPGRADECOUNT", nNC_CHECKUPGRADECOUNT),
        new("CHECKITEMS", nNC_CHECKITEMS),
        new("CHECKITEMWLOOKS", nNC_CHECKITEMWLOOKS),
        new("CHECKBOXITEMCOUNT", nNC_CHECKBOXITEMCOUNT),
        new("CHECKONHORSE", nNC_CHECKONHORSE),
        new("CHECKITEMHASSTONE", nNC_CHECKITEMHASSTONE),
        new("CHECKACTIVEFENGHAO", nNC_CHECKActiveFengHao),
        new("CHECKCUSTOMITEMPROGRESSBAR", nNC_CHECKCUSTOMITEMPROGRESSBAR),
        new("CHECKCUSTOMITEMPROGRESSBARVALUE", nNC_CHECKCUSTOMITEMPROGRESSBARVALUE),
        new("CHECKCUSTOMITEMVALUE", nNC_CHECKCUSTOMITEMVALUE),
        new("CHECKCUSTOMITEMBINDTYPE", nNC_CHECKCUSTOMITEMBINDTYPE),
        new("CHECKBAGITEMCOUNTEX", nNC_CHECKBAGITEMCOUNTEX),
        new("CHECKTAKEONITEM", nNC_CHECKTAKEONITEM),
        new("CHECKSTONECOUNT", nNC_CheckStoneCount),
        new("CHECKITEMFLUTEINDEXHASSTONE", nNC_CheckItemFluteIndexHasStone),
        new("ISNATIONKING", nNC_IsNationKing),
        new("CHECKNATIONNAMEEXISTS", nNC_CheckNationNameExists),
        new("CANVERIFYCODE", nNC_CanVerifyCode),
        new("CHECKVERIFYCODE", nNC_CheckVerifyCode),
        new("CHECKMIRRORMAP", nNC_CheckMirrorMap),
        new("CHECKMOBILENUMBER", nNC_CheckMobileNumber),
        new("CHECKMOBILEBIND", nNC_CheckMobileBind),
        new("CHECKSTORAGEOPEN", nNC_CheckStorageOpen),
        new("CHECKSCRIPTPARAM", nNC_CheckScriptParam),
        new("CANMOVEECTYPE", nNC_CheckCanMoveEctype),
        new("POSEHAVEPRENTICE", nNC_CheckPoseHavePrentice),
        new("CHECKSELFRANKNO", nNC_CheckSelfRankNo),
        new("CHECKMAPMONINFO", nNC_CheckMapMonInfo),
        new("CHECKCALLGAMEPET", nNC_CheckCallGamePet),
        new("CHECKGAMEPETLEVEL", nNC_CheckGamePetLevel),
        new("CHECKGAMEPETSKILLMAGIC", nNC_CheckGamePetSkillMagic),
        new("CHECKSHOWFASHION", nNC_CheckShowFashion),
        new("CHECKISSELLPLAYER", nNC_CheckIsSellPlayer),
        new("CHECKISSELLPLAYDELEGATOR", nNC_CheckIsSellPlayDelegator),
        new("GETSTRINGPOSEX", nNC_GetStringPosEx),
        new("CHECKCACHECONTAINSTEXTLIST", nNC_CheckCacheContainsTextList),
        new("CHECKCURRENTITEM", nNC_CheckCurrentItem),
        new("CHECKGROUPLEADER", nNC_CheckGroupLeader),
        new("CHECKSTOPM2MAKEMON", nNC_CheckStopM2MakeMon),
        new("CHECKANGRYVALUE", nNC_CheckAngryValue),
        new("ISSYNCKILLMONBURSTRATE", nNC_ISSYNCKILLMONBURSTRATE),
        new("CHECKBAGITEMS", nNC_CHECKBAGITEMS),
        new("CACHECHECKBAGITEMS", nNC_CACHECHECKBAGITEMS),
        new("FINDNPCPOINT", nNC_FindNpcPoint),
        new("FINDMONPOINT", nNC_FindMonPoint),
        new("CHECKGROUPITEM", nNC_CHECKGROUPITEM),
        new("ISMOBILE", nNC_ISMOBILE),
        new("CHECKMONEY", nNC_CHECKMONEY),
        new("CHECKBINDMONEY", nNC_CHECKBINDMONEY),
        new("CHECKCURRTARGETSLAVE", nNC_CHECKCURRTARGETSLAVE),
        new("CHECKSELFSTATUS", nNC_CHECKSELFSTATUS),
        new("CHECKSHIELDSTATEOPEN", nNC_CheckShieldStateOpen),
        new("CHECKFULLBEAD", nNC_CheckFullBead),
        new("CHECKCACHETEXTLIST", nNC_CHECKCACHETEXTLIST),
        new("CheckVarInList", nNA_CheckVarInList),
        new("CheckListAllDigit", nNA_CheckListAllDigit),
        new("CheckStateValue", nNA_CheckStateValue),
    ];

    public static IReadOnlyList<NpcCommonEntry> CmdConditionList => Array.AsReadOnly(CmdConditionListEntries);
    private static readonly IReadOnlyDictionary<string, int> CmdConditionListLookup = BuildLookup(CmdConditionListEntries);

    private static readonly NpcCommonEntry[] CmdActionListEntries =
    [
        new("SET", nNA_SET),
        new("TAKE", nNA_TAKE),
        new("GIVE", nNA_GIVE),
        new("TAKEW", nNA_TAKEW),
        new("CLOSE", nNA_CLOSE),
        new("RESET", nNA_RESET),
        new("BREAK", nNA_BREAK),
        new("RETURN", nNA_RETURN),
        new("TIMERECALL", nNA_TIMERECALL),
        new("PARAM1", nNA_PARAM1),
        new("PARAM2", nNA_PARAM2),
        new("PARAM3", nNA_PARAM3),
        new("PARAM4", nNA_PARAM4),
        new("EXEACTION", nNA_EXEACTION),
        new("MAPMOVE", nNA_MAPMOVE),
        new("MAP", nNA_MAP),
        new("TAKECHECKITEM", nNA_TAKECHECKITEM),
        new("MONGEN", nNA_MONGEN),
        new("MONCLEAR", nNA_MONCLEAR),
        new("MOV", nNA_MOV),
        new("INC", nNA_INC),
        new("DEC", nNA_DEC),
        new("SUM", nNA_DEC),
        new("DIV", nNA_DIV),
        new("MUL", nNA_MUL),
        new("PERCENT", nNA_PERCENT),
        new("BREAKTIMERECALL", nNA_BREAKTIMERECALL),
        new("SENDMSG", nNA_SENDMSG),
        new("LINEMSG", nNA_SENDMSG),
        new("CHANGEMODE", nNA_CHANGEMODE),
        new("PKPOINT", nNA_PKPOINT),
        new("RECALLMOB", nNA_RECALLMOB),
        new("KICK", nNA_KICK),
        new("MOVR", nNA_MOVR),
        new("EXCHANGEMAP", nNA_EXCHANGEMAP),
        new("RECALLMAP", nNA_RECALLMAP),
        new("ADDBATCH", nNA_ADDBATCH),
        new("BATCHDELAY", nNA_BATCHDELAY),
        new("BATCHMOVE", nNA_BATCHMOVE),
        new("PLAYDICE", nNA_PLAYDICE),
        new("ADDNAMELIST", nNA_ADDNAMELIST),
        new("DELNAMELIST", nNA_DELNAMELIST),
        new("ADDGUILDLIST", nNA_ADDGUILDLIST),
        new("DELGUILDLIST", nNA_DELGUILDLIST),
        new("ADDACCOUNTLIST", nNA_ADDACCOUNTLIST),
        new("DELACCOUNTLIST", nNA_DELACCOUNTLIST),
        new("ADDIPLIST", nNA_ADDIPLIST),
        new("DELIPLIST", nNA_DELIPLIST),
        new("GOTO", nNA_GOTO),
        new("HAIRCOLOR", nNA_HAIRCOLOR),
        new("WEARCOLOR", nNA_WEARCOLOR),
        new("HAIRSTYLE", nNA_HAIRSTYLE),
        new("MONRECALL", nNA_MONRECALL),
        new("HAIRRNDCOL", nNA_HAIRRNDCOL),
        new("RANDSETDAILYQUEST", nNA_RANDSETDAILYQUEST),
        new("RECALLGROUPMEMBERS", nNA_RECALLGROUPMEMBERS),
        new("MAPTING", nNA_MAPTING),
        new("DELAYCALL", nNA_DELAYGOTO),
        new("DELAYGOTO", nNA_DELAYGOTO),
        new("MONADDITEM", nNA_MONADDITEM),
        new("CLEARITEMMAP", nNA_CLEARITEMMAP),
        new("CHANGEGENDER", nNA_CHANGEGENDER),
        new("CREATENPC", nNA_CREATENPC),
        new("CLEARDELAYGOTO", nNA_CLEARDELAYGOTO),
        new("GROUPMOVE", nNA_GROUPMOVE),
        new("CLEARNAMELIST", nNA_CLEARNAMELIST),
        new("KILLSLAVE", nNA_KILLSLAVE),
        new("CHANGELEVEL", nNA_CHANGELEVEL),
        new("MARRY", nNA_MARRY),
        new("UNMARRY", nNA_UNMARRY),
        new("GETMARRY", nNA_GETMARRY),
        new("GETMASTER", nNA_GETMASTER),
        new("CLEARSKILL", nNA_CLEARSKILL),
        new("DELNOJOBSKILL", nNA_DELNOJOBSKILL),
        new("DELSKILL", nNA_DELSKILL),
        new("ADDSKILL", nNA_ADDSKILL),
        new("SKILLLEVEL", nNA_SKILLLEVEL),
        new("CHANGEPKPOINT", nNA_CHANGEPKPOINT),
        new("CHANGEEXP", nNA_CHANGEEXP),
        new("CHANGEJOB", nNA_CHANGEJOB),
        new("MISSION", nNA_MISSION),
        new("MOBPLACE", nNA_MOBPLACE),
        new("SETMEMBERTYPE", nNA_SETMEMBERTYPE),
        new("SETMEMBERLEVEL", nNA_SETMEMBERLEVEL),
        new("GAMEGOLD", nNA_GAMEGOLD),
        new("AUTOADDGAMEGOLD", nNA_AUTOADDGAMEGOLD),
        new("AUTOSUBGAMEGOLD", nNA_AUTOSUBGAMEGOLD),
        new("CHANGENAMECOLOR", nNA_CHANGENAMECOLOR),
        new("CLEARPASSWORD", nNA_CLEARPASSWORD),
        new("RENEWLEVEL", nNA_RENEWLEVEL),
        new("KILLMONEXPRATE", nNA_KILLMONEXPRATE),
        new("POWERRATE", nNA_POWERRATE),
        new("CHANGEPERMISSION", nNA_CHANGEPERMISSION),
        new("KILL", nNA_KILL),
        new("KICK", nNA_KICK),
        new("BONUSPOINT", nNA_BONUSPOINT),
        new("RESTRENEWLEVEL", nNA_RESTRENEWLEVEL),
        new("DELMARRY", nNA_DELMARRY),
        new("DELMASTER", nNA_DELMASTER),
        new("MASTER", nNA_MASTER),
        new("UNMASTER", nNA_UNMASTER),
        new("CREDITPOINT", nNA_CREDITPOINT),
        new("CLEARNEEDITEMS", nNA_CLEARNEEDITEMS),
        new("CLEARMAKEITEMS", nNA_CLEARMAEKITEMS),
        new("SETSENDMSGFLAG", nNA_SETSENDMSGFLAG),
        new("UPGRADEITEM", nNA_UPGRADEITEM),
        new("UPGRADEITEMEX", nNA_UPGRADEITEMEX),
        new("MONGENEX", nNA_MONGENEX),
        new("CLEARMAPMON", nNA_CLEARMAPMON),
        new("SETMPAMODE", nNA_SETMAPMODE),
        new("GAMEPOINT", nNA_GAMEPOINT),
        new("PKZONE", nNA_PKZONE),
        new("RESTBONUSPOINT", nNA_RESTBONUSPOINT),
        new("TAKECASTLEGOLD", nNA_TAKECASTLEGOLD),
        new("HUMANHP", nNA_HUMANHP),
        new("HUMANMP", nNA_HUMANMP),
        new("GUILDBUILDPOINT", nNA_BUILDPOINT),
        new("GUILDAURAEPOINT", nNA_AURAEPOINT),
        new("GUILDSTABILITYPOINT", nNA_STABILITYPOINT),
        new("GUILDFLOURISHPOINT", nNA_FLOURISHPOINT),
        new("OPENITEMBOX", nNA_OPENMAGICBOX),
        new("SETRANKLEVELNAME", nNA_SETRANKLEVELNAME),
        new("GMEXECUTE", nNA_GMEXECUTE),
        new("GUILDCHIEFITEMCOUNT", nNA_GUILDCHIEFITEMCOUNT),
        new("ADDNAMEDATELIST", nNA_ADDNAMEDATELIST),
        new("ADDUSERDATE", nNA_ADDNAMEDATELIST),
        new("DELNAMEDATELIST", nNA_DELNAMEDATELIST),
        new("DELUSERDATE", nNA_DELNAMEDATELIST),
        new("MOBFIREBURN", nNA_MOBFIREBURN),
        new("MESSAGEBOX", nNA_MESSAGEBOX),
        new("SETSCRIPTFLAG", nNA_SETSCRIPTFLAG),
        new("SETAUTOGETEXP", nNA_SETAUTOGETEXP),
        new("VAR", nNA_VAR),
        new("LOADVAR", nNA_LOADVAR),
        new("SAVEVAR", nNA_SAVEVAR),
        new("CALCVAR", nNA_CALCVAR),
        new("OFFLINE", nNA_OFFLINE),
        new("OFFLINEPLAY", nNA_OFFLINE),
        new("KICKOFFLINE", nNA_KICKOFFLINE),
        new("STARTTAKEGOLD", nNA_STARTTAKEGOLD),
        new("ANSIREPLACETEXT", nNA_ANSIREPLACETEXT),
        new("ENCODETEXT", nNA_ENCODETEXT),
        new("DECODETEXT", nNA_DECODETEXT),
        new("ADDTEXTLIST", nNA_ADDTEXTLIST),
        new("DELTEXTLIST", nNA_DELTEXTLIST),
        new("DELTEXTLISTLINE", nNA_DELTEXTLISTLINE),
        new("GROUPMAPMOVE", nNA_GROUPMAPMOVE),
        new("RECALLHUMAN", nNA_RECALLHUMAN),
        new("REGOTO", nNA_REGOTO),
        new("GUILDMOVE", nNA_GUILDMOVE),
        new("GUILDMAPMOVE", nNA_GUILDMAPMOVE),
        new("USEBONUSPOINT", nNA_USEBONUSPOINT),
        new("GAMEDIAMOND", nNA_GAMEDIAMOND),
        new("GAMEGIRD", nNA_GAMEGIRD),
        new("CHANGENHUMCREDITEX", nNA_GAMEGLORY),
        new("GAMEGLORY", nNA_GAMEGLORY),
        new("AUTOTAKEONITEM", nNA_TAKEONITEM),
        new("TAKEONITEM", nNA_TAKEONITEM),
        new("TAKEON", nNA_TAKEONITEM),
        new("AUTOTAKEOFFITEM", nNA_TAKEOFFITEM),
        new("TAKEOFFITEM", nNA_TAKEOFFITEM),
        new("TAKEOFF", nNA_TAKEOFFITEM),
        new("AUTOGOTOXY", nNA_AUTOGOTOXY),
        new("CLICKNPCLABEL", nNA_CLICKNPCLABEL),
        new("CREATEHERO", nNA_CREATEHERO),
        new("DELETEHERO", nNA_DELETEHERO),
        new("OPENMISSIONDLG", nNA_OPENMISSIONDLG),
        new("GETRANDOMTEXT", nNA_GETRANDOMLINETEXT),
        new("GETRANDOMLINETEXT", nNA_GETRANDOMLINETEXT),
        new("CREATEFILE", nNA_CREATEFILE),
        new("RECALLMOBEX", nNA_RECALLMOBEX),
        new("CHANGERANGEMONPOS", nNA_CHANGERANGEMONPOS),
        new("SETONTIMER", nNA_SETSCTIMER),
        new("SETOFFTIMER", nNA_KILLSCTIMER),
        new("SENDMOVEMSG", nNA_SENDMOVEMSG),
        new("SENDCENTERMSG", nNA_SENDCENTERMSG),
        new("SENDDELAYMSG", nNA_SENDDELAYMSG),
        new("QUERYYBDEAL", nNA_QUERYYBDEAL),
        new("QUERYYBSELL", nNA_QUERYYBSELL),
        new("OPENYBDEAL", nNA_OPENYBDEAL),
        new("ADDNAMEDATETIMELIST", nNA_ADDNAMEDATETIMELIST),
        new("SENDTOPCHATBOARDMSG", nNA_SENDTOPCHATBOARDMSG),
        new("TAGMAPMOVE", nNA_TAGMAPMOVE),
        new("TAGMAPINFO", nNA_TAGMAPINFO),
        new("CLEARREMEMBER", nNA_CLEARREMEMBER),
        new("PLAYEFFECT", nNA_PLAYEFFECT),
        new("SCREENEFFECT", nNA_SCREENEFFECT),
        new("MAPEFFECT", nNA_MAPEFFECT),
        new("PLAYSOUND", nNA_PLAYSOUND),
        new("OPENBIGDIALOGBOX", nNA_OPENMERCHANTBIGDLG),
        new("OPENMERCHANTBIGDLG", nNA_OPENMERCHANTBIGDLG),
        new("CLOSEMERCHANTBIGDLG", nNA_CLOSEMERCHANTBIGDLG),
        new("CHANGESPEED", nNA_CHANGESPEED),
        new("ACTREPAIRALL", nNA_ACTREPAIRALL),
        new("GOHOME", nNA_GOHOME),
        new("ADDTOCASTLEWARLIST", nNA_ADDTOCASTLEWARLIST),
        new("ADDGUILDMEMBER", nNA_ADDGUILDMEMBER),
        new("RELIVE", nNA_REALIVE),
        new("REALIVE", nNA_REALIVE),
        new("THROWITEM", nNA_THROWITEM),
        new("CREATEMYSHOP", nNA_CREATEMYSHOP),
        new("GUILDNOTICEMSG", nNA_GUILDNOTICEMSG),
        new("HCALL", nNA_HCALL),
        new("CHANGEGUILDMEMBERMAXLIMITCOUNT", nNA_CHANGEGUILDMEMBERMAXLIMITCOUNT),
        new("OPENUPGRADEDLG", nNA_OPENUPGRADEDLG),
        new("TAKEDLGITEM", nNA_TAKEDLGITEM),
        new("RECLAIMITEM", nNA_RECLAIMITEM),
        new("SETNEWITEMVALUE", nNA_SETNEWITEMVALUE),
        new("SETITEMEFFECT", nNA_SETITEMEFFECT),
        new("SETBODYCOLOR", nNA_SETBODYCOLOR),
        new("MAKEPOSION", nNA_MAKEPOSION),
        new("SHOPSTALL", nNA_SHOPSTALL),
        new("SETICON", nNA_SETICON),
        new("OPENWEBSITE", nNA_WEBBROWSER),
        new("WEBBROWSER", nNA_WEBBROWSER),
        new("CHANGEHUMABILITY", nNA_CHANGEHUMABILITY),
        new("CHANGEHUMABILITYEX", nNA_CHANGEHUMABILITYEX),
        new("CHANGEHUMABILITYPERCENTAGE", nNA_CHANGEHUMABILITYPERCENTAGE),
        new("SETSTRINGBLANK", nNA_SETSTRINGBLANK),
        new("GETITEMADDVALUE", nNA_GETITEMADDVALUE),
        new("CHANGEITEMADDVALUE", nNA_CHANGEITEMADDVALUE),
        new("CHANGEMODEEX", nNA_CHANGEMODEEX),
        new("MOVEMAPPLAY", nNA_MOVEMAPPLAY),
        new("CHANGEHEROLOYAL", nNA_CHANGEHEROLOYAL),
        new("MAGICDISABLED", nNA_MAGICDISABLED),
        new("GETRANDOMLINETEXTEX", nNA_GETRANDOMLINETEXTEX),
        new("GETPOSENAME", nNA_GETPOSENAME),
        new("CHANGEATTATCKMODE", nNA_CHANGEATTATCKMODE),
        new("GETDUMMYNAME", nNA_GETDUMMYNAME),
        new("RECALLHERO", nNA_RECALLHERO),
        new("SETDUMMYHERONAME", nNA_SETDUMMYHERONAME),
        new("SETDUMMYCONFIGFILENAME", nNA_SETDUMMYCONFIGFILENAME),
        new("LOADDUMMYCONFIGFILE", nNA_LOADDUMMYCONFIGFILE),
        new("DUMMYSTART", nNA_DUMMYSTART),
        new("DUMMYSTOP", nNA_DUMMYSTOP),
        new("DUMMYLOGON", nNA_DUMMYLOGON),
        new("SETWEATHEREFFECT", nNA_SETWEATHEREFFECT),
        new("ADDMAPGATE", nNA_ADDMAPGATE),
        new("DELMAPGATE", nNA_DELMAPGATE),
        new("GETMAPGATE", nNA_GETMAPGATE),
        new("RECALLSELF", nNA_RECALLSELF),
        new("SENDTOPMSG", nNA_SENDTOPMSG),
        new("CHANGESLAVELEVEL", nNA_CHANGESLAVELEVEL),
        new("SETHUMATTACKMODE", nNA_SETHUMATTACKMODE),
        new("GETLISTSTRING", nNA_GETLISTSTRING),
        new("GETUSERITEMNAME", nNA_GETUSERITEMNAME),
        new("GETCALLMOB", nNA_GETCALLMOB),
        new("KILLCALLMOB", nNA_KILLCALLMOB),
        new("ADDATTACKSABUKALL", nNA_ADDATTACKSABUKALL),
        new("CHANGEITEMNAMECOLOR", nNA_CHANGEITEMNAMECOLOR),
        new("SETRANDOMNO", nNA_SETRANDOMNO),
        new("GIVEFOUNDRYITEM", nNA_GIVEFOUNDRYITEM),
        new("SHOWFOUNDRYITEM", nNA_SHOWFOUNDRYITEM),
        new("CHALLENGMAPMOVE", nNA_CHALLENGMAPMOVE),
        new("GETCHALLENGEBAKITEM", nNA_GETCHALLENGEBAKITEM),
        new("DELNPC", nNA_DELNPC),
        new("PLAYMUSIC", nNA_PLAYMUSIC),
        new("OPENUPGRADEDIALOG", nNA_OPENUPGRADEDIALOG),
        new("SETUPGRADEFAIL", nNA_SETUPGRADEFAIL),
        new("CLEARSTONEUPGRADE", nNA_CLEARSTONEUPGRADE),
        new("TAKEMINE", nNA_TAKEMINE),
        new("SETSUCKDAMAGE", nNA_SETSUCKDAMAGE),
        new("SETHEROSUCKDAMAGE", nNA_SETHEROSUCKDAMAGE),
        new("GETSTRINGPOS", nNA_GETSTRINGPOS),
        new("CHANGEITEMNAME", nNA_CHANGEITEMNAME),
        new("THROUGHHUM", nNA_THROUGHHUM),
        new("CREATEGROUPFAIL", nNA_CREATEGROUPFAIL),
        new("CHANGEHEARMSGCOLOR", nNA_CHANGEHEARMSGCOLOR),
        new("ADDGUILDMEMBERCOUNT", nNA_ADDGUILDMEMBERCOUNT),
        new("GOTONOW", nNA_GOTONOW),
        new("CHANGESLAVENAMECOLOR", nNA_CHANGESLAVENAMECOLOR),
        new("ADDFUNITEMDURA", nNA_ADDFUNITEMDURA),
        new("GIVEMINE", nNA_GIVEMINE),
        new("GAMEGOLDEX", nNA_GAMEGOLDEX),
        new("GETOPPOSITEHUMNAME", nNA_GETOPPOSITEHUMNAME),
        new("OPENDRAGONBOX", nNA_OPENDRAGONBOX),
        new("SAVEHERO", nNA_SAVEHERO),
        new("GETHERO", nNA_GETHERO),
        new("CLOSEDRINK", nNA_CLOSEDRINK),
        new("PLAYDRINKMSG", nNA_PLAYDRINKMSG),
        new("OPENPLAYDRINK", nNA_OPENPLAYDRINK),
        new("ASSESSMENTHERO", nNA_ASSESSMENTHERO),
        new("OPENHEROAUTOPRACTICE", nNA_OPENHEROAUTOPRACTICE),
        new("STOPHEROAUTOPRACTICE", nNA_STOPHEROAUTOPRACTICE),
        new("OPENPULSE", nNA_OPENPULSE),
        new("CHANGEPULSELEVEL", nNA_CHANGEPULSELEVEL),
        new("READSKILLNG", nNA_READSKILLNG),
        new("CHANGENGLEVEL", nNA_CHANGENGLEVEL),
        new("CHANGENGEXP", nNA_CHANGENGEXP),
        new("OPENLASTSKILL", nNA_OPENLASTSKILL),
        new("CHANGEHEROLEVEL", nNA_CHANGEHEROLEVEL),
        new("CHANGEHEROPKPOINT", nNA_CHANGEHEROPKPOINT),
        new("GIVESTATEITEM", nNA_GIVESTATEITEM),
        new("SETITEMSTATE", nNA_SETITEMSTATE),
        new("DELETESKILLNG", nNA_DELETESKILLNG),
        new("SORTVARTOLIST", nNA_SORTVARTOLIST),
        new("SORTHUMVARTOLIST", nNA_SORTHUMVARTOLIST),
        new("SORTHUMVARTOLISTEX", nNA_SORTHUMVARTOLISTEX),
        new("SETSHOPNAME", nNA_SETSHOPNAME),
        new("FORBIDMYSHOP", nNA_FORBIDMYSHOP),
        new("ADDMAPROUTE", nNA_ADDMAPROUTE),
        new("SETMAPROUTE", nNA_SETMAPROUTE),
        new("DELMAPROUTE", nNA_DELMAPROUTE),
        new("GETMAPROUTEINFO", nNA_GETMAPROUTEINFO),
        new("CHANGEMAPDESC", nNA_CHANGEMAPDESC),
        new("CHANGEITEMDURA", nNA_CHANGEITEMDURA),
        new("CHANGEDRESSEFFECT", nNA_CHANGEDRESSEFFECT),
        new("CHANGEGUILDMASTER", nNA_CHANGEGUILDMASTER),
        new("ADDGUILD", nNA_ADDGUILD),
        new("CLEARHEROALLSKILL", nNA_CLEARHEROALLSKILL),
        new("TAKEEX", nNA_TAKEEX),
        new("RANDOMKILLMON", nNA_RANDOMKILLMON),
        new("SETSHOPITEMPRICERATE", nNA_SETSHOPITEMPRICERATE),
        new("SETITEMSLIGHT", nNA_SETITEMSLIGHT),
        new("TAKEHERO", nNA_TAKEHERO),
        new("ADDTEXTLISTEX", nNA_ADDTEXTLISTEX),
        new("MOVEMONTOPOS", nNA_MOVEMONTOPOS),
        new("FORCEDIRECTORIES", nNA_FORCEDIRECTORIES),
        new("OPENITEMBOXEX", nNA_OPENITEMBOXEX),
        new("GETUSERNAME", nNA_GETUSERNAME),
        new("GOTOLABEL", nNA_GOTOLABEL),
        new("JOINNATION", nNA_JOINNATION),
        new("ADDBUTTON", nNA_ADDBUTTON),
        new("DELBUTTON", nNA_DELBUTTON),
        new("CHANGENATIONCREDIT", nNA_CHANGENATIONCREDIT),
        new("SHOWPHANTOM", nNA_SHOWPHANTOM),
        new("SETCLIENTBUFF", nNA_SETCLIENTBUFF),
        new("CLOSECLIENTBUFF", nNA_CLOSECLIENTBUFF),
        new("CHANGEITEMUPGRADECOUNT", nNA_CHANGEITEMUPGRADECOUNT),
        new("CHANGEHEROJOB", nNA_CHANGEHEROJOB),
        new("CHANGETRANPOINT", nNA_CHANGETRANPOINT),
        new("SUPERMOVEMSG", nNA_SUPERMOVEMSG),
        new("SENDNEWLINEMSG", nNA_SENDNEWLINEMSG),
        new("OPENBOOKS", nNA_OPENBOOKS),
        new("CREATEECTYPE", nNA_CREATEECTYPE),
        new("MOVEECTYPE", nNA_MOVEECTYPE),
        new("MOVEGROUPECTYPE", nNA_MOVEGROUPECTYPE),
        new("MOBECTYPEMON", nNA_MOBECTYPEMON),
        new("CLEARECTYPEMON", nNA_CLEARECTYPEMON),
        new("SETMAPQUEST", nNA_SETMAPQUEST),
        new("TAKEKIMNEEDLE", nNA_TAKEKIMNEEDLE),
        new("SCENESHAKE", nNA_SCENESHAKE),
        new("CHANGESTATE", nNA_CHANGESTATE),
        new("ACTIVATIONCASKET", nNA_ACTIVATIONCASKET),
        new("CLOSESNDACASKET", nNA_CLOSESNDACASKET),
        new("SETSNDACASKET", nNA_SETSNDACASKET),
        new("SHOWPROGRESSBARDLG", nNA_SHOWPROGRESSBARDLG),
        new("TAKEBAGITEM", nNA_TAKEBAGITEM),
        new("ADDHPPER", nNA_ADDHPPER),
        new("ADDMPPER", nNA_ADDMPPER),
        new("GETPLAYINFO", nNA_GETPLAYINFO),
        new("SETPLAYINFO", nNA_SETPLAYINFO),
        new("SETUPGRADEITEM", nNA_SETUPGRADEITEM),
        new("RETURNBOXITEM", nNA_RETURNBOXITEM),
        new("DELBOXITEM", nNA_DELBOXITEM),
        new("UNALLOWITEMINTOBOX", nNA_UNALLOWITEMINTOBOX),
        new("PLAYMAGICBALLEFFECT", nNA_PLAYMAGICBALLEFFECT),
        new("REFRESHBAG", nNA_REFRESHBAG),
        new("GIVEBOXITEM", nNA_GIVEBOXITEM),
        new("SETMONCOLOR", nNA_SETMONCOLOR),
        new("CHANGEBMZ", nNA_CHANGEBMZ),
        new("GETNEWITEMVALUE", nNA_GETNEWITEMVALUE),
        new("SETNEWITEMVALUEEX", nNA_SETNEWITEMVALUEEX),
        new("HIGHLEVELKILLMONFIXEXP", nNA_HIGHLEVELKILLMONFIXEXP),
        new("SETOFFLINEPLAY", nNA_SETOFFLINEPLAY),
        new("SHOWGODBLESS", nNA_SHOWGODBLESS),
        new("OPENGODBLESS", nNA_OPENGODBLESS),
        new("CLOSEGODBLESS", nNA_CLOSEGODBLESS),
        new("STOPPLAYEFFECT", nNA_STOPPLAYEFFECT),
        new("CLEARPLAYEFFECT", nNA_CLEARPLAYEFFECT),
        new("HEROLOGINOUT", nNA_HEROLOGINOUT),
        new("GOLDCOUNT", nNA_GOLDCOUNT),
        new("GIVEFENGHAO", nNA_GIVEFENGHAO),
        new("RECYCFENGHAO", nNA_RECYCFENGHAO),
        new("UPGRADEFENGHAO", nNA_UPGRADEFENGHAO),
        new("SETNEWFENGHAOVALUE", nNA_SETNEWFENGHAOVALUE),
        new("CLEARALLPULSE", nNA_CLEARALLPULSE),
        new("OPENGAMESHOP", nNA_OPENGAMESHOP),
        new("DELGUILDMEMBER", nNA_DELGUILDMEMBER),
        new("CREATGROUP", nNA_CREATGROUP),
        new("GETGROUPCOUNT", nNA_GETGROUPCOUNT),
        new("GETMASTERCOUNT", nNA_GETMASTERCOUNT),
        new("GETMASTERLIST", nNA_GETMASTERLIST),
        new("SETFLUTECOUNT", nNA_SETFLUTECOUNT),
        new("SETNPCIMAGE", nNA_SETNPCIMAGE),
        new("SETNPCIMAGETIME", nNA_SETNPCIMAGETIME),
        new("OPENSTORAGEVIEW", nNA_OPENSTORAGEVIEW),
        new("CLOSEBIGDIALOGBOX", nNA_CLOSEBIGDIALOGBOX),
        new("STARTAUTOPLAYGAME", nNA_STARTAUTOPLAYGAME),
        new("STOPAUTOPLAYGAME", nNA_STOPAUTOPLAYGAME),
        new("OPENGAMESHOPDLG", nNA_OPENGAMESHOPDLG),
        new("ITEMFLUTESTONE", nNA_ITEMFLUTESTONE),
        new("ITEMFLUTESTONEEX", nNA_ITEMFLUTESTONEEX),
        new("PLAYSOUNDEXT", nNA_PLAYSOUNDEXT),
        new("DETOXIFCATION", nNA_DETOXIFCATION),
        new("REFRESHMISSPAGE", nNA_REFRESHMISSPAGE),
        new("OPENUSERSHOP", nNA_OPENUSERSHOP),
        new("CHANGEHUMNAME", nNA_CHANGEHUMNAME),
        new("CHANGEHUMNAMEFILE", nNA_CHANGEHUMNAMEFILE),
        new("STOPSCREENEFFECT", nNA_STOPSCREENEFFECT),
        new("FILTERGLOBALMSG", nNA_FILTERGLOBALMSG),
        new("SETCUSTOMITEMPROGRESSBAR", nNA_SETCUSTOMITEMPROGRESSBAR),
        new("GETCUSTOMITEMPROGRESSBAR", nNA_GETCUSTOMITEMPROGRESSBAR),
        new("SETCUSTOMITEMPROGRESSBARVALUE", nNA_SETCUSTOMITEMPROGRESSBARVALUE),
        new("GETCUSTOMITEMPROGRESSBARVALUE", nNA_GETCUSTOMITEMPROGRESSBARVALUE),
        new("SETCUSTOMITEMTEXT", nNA_SETCUSTOMITEMTEXT),
        new("GETCUSTOMITEMTEXT", nNA_GETCUSTOMITEMTEXT),
        new("SETCUSTOMITEMTEXTCOLOR", nNA_SETCUSTOMITEMTEXTCOLOR),
        new("GETCUSTOMITEMTEXTCOLOR", nNA_GETCUSTOMITEMTEXTCOLOR),
        new("SETCUSTOMITEMVALUE", nNA_SETCUSTOMITEMVALUE),
        new("GETCUSTOMITEMVALUE", nNA_GETCUSTOMITEMVALUE),
        new("SETCUSTOMITEMABIL", nNA_SETCUSTOMITEMABIL),
        new("GETCUSTOMITEMABIL", nNA_GETCUSTOMITEMABIL),
        new("LOCKUPDATEABIL", nNA_LOCKUPDATEABIL),
        new("UPDATEABIL", nNA_UPDATEABIL),
        new("LOCKUPDATEITEM", nNA_LOCKUPDATEITEM),
        new("UPDATEITEM", nNA_UPDATEITEM),
        new("GIVEONITEM", nNA_GIVEONITEM),
        new("LINKPICKUPITEM", nNA_LINKPICKUPITEM),
        new("LINKGIVEITEM", nNA_LINKGIVEITEM),
        new("CLOSEITEMFLUTE", nNA_CLOSEITEMFLUTE),
        new("KILLMONBURSTRATE", nNA_KILLMONBURSTRATE),
        new("GETHUMVAR", nNA_GETHUMVAR),
        new("SETHUMVAR", nNA_SETHUMVAR),
        new("EXTRACTSTRING", nNA_EXTRACTSTRING),
        new("CLEARSCREENEFFECT", nNA_CLEARSCREENEFFECT),
        new("EXITGAME", nNA_EXITGAME),
        new("GETDBITEMFIELDVALUE", nNA_GETDBITEMFIELDVALUE),
        new("LOOPGOTO", nNA_LOOPGOTO),
        new("CLEARLINKITEM", nNA_CLEARLINKITEM),
        new("GETALLCUSTOMITEMVALUE", nNA_GETALLCUSTOMITEMVALUE),
        new("GETITEMSTONEINFO", nNA_GETITEMSTONEINFO),
        new("READCONFIGFILEITEM", nNA_READCONFIGFILEITEM),
        new("WRITECONFIGFILEITEM", nNA_WRITECONFIGFILEITEM),
        new("SETSLAVEATTACKHUMPOWERRATE", nNA_SETSLAVEATTACKHUMPOWERRATE),
        new("OPENHUMDLG", nNA_OPENHUMDLG),
        new("OPENHERODLG", nNA_OPENHERODLG),
        new("ADDNUMBERBUTTON", nNA_ADDNUMBERBUTTON),
        new("DELNUMBERBUTTON", nNA_DELNUMBERBUTTON),
        new("CHANGEHERONAME", nNA_CHANGEHERONAME),
        new("DELCONFIGFILEITEM", nNA_DELCONFIGFILEITEM),
        new("DELCONFIGFILESECTION", nNA_DELCONFIGFILESECTION),
        new("PARAM5", nNA_PARAM5),
        new("PARAM6", nNA_PARAM6),
        new("PARAM7", nNA_PARAM7),
        new("PARAM8", nNA_PARAM8),
        new("PARAM9", nNA_PARAM9),
        new("SETBIGSTORAGECOUNT", nNA_SETBIGSTORAGECOUNT),
        new("GETBIGSTORAGECOUNT", nNA_GETBIGSTORAGECOUNT),
        new("GIVEGAMEPET", nNA_GIVEGAMEPET),
        new("CLEARGAMEPETMAGIC", nNA_CLEARGAMEPETMAGIC),
        new("GAMEPETCHANGEEXP", nNA_GAMEPETCHANGEEXP),
        new("SETINSURANCECOUNTXX", nNA_SETINSURANCECOUNT),
        new("GETINSURANCECOUNTXX", nNA_GETINSURANCECOUNT),
        new("SETITEMLOOKS", nNA_SETITEMLOOKS),
        new("SETITEMSHAPE", nNA_SETITEMSHAPE),
        new("CREATEHEROEX", nNA_CREATEHEROEX),
        new("RECTMAPEFFECT", nNA_RECTMAPEFFECT),
        new("GETITEMFROM", nNA_GETITEMFROM),
        new("SETITEMFROM", nNA_SETITEMFROM),
        new("ITEMADDSTONE", nNA_ITEMADDSTONE),
        new("ITEMDELSTONE", nNA_ITEMDELSTONE),
        new("ITEMOFFSTONE", nNA_ITEMOFFSTONE),
        new("CLEARVARP", nNA_CLEARVARP),
        new("ADDHUMNEWVALUE", nNA_ADDHUMNEWVALUE),
        new("EXITNATION", nNA_EXITNATION),
        new("SETNATIONKING", nNA_SETNATIONKING),
        new("SETNATIONNAME", nNA_SETNATIONNAME),
        new("SETNATIONVALUE", nNA_SETNATIONVALUE),
        new("AUTOUSEMAGIC", nNA_AUTOUSEMAGIC),
        new("STOPAUTOUSEMAGIC", nNA_STOPAUTOUSEMAGIC),
        new("VERIFYCODE", nNA_VERIFYCODE),
        new("STOPCOLLECT", nNA_STOPCOLLECT),
        new("GETNPCNAME", nNA_GETNPCNAME),
        new("RELEASEMAGIC", nNA_RELEASEMAGIC),
        new("RELEASEMAGICEX", nNA_RELEASEMAGICEX),
        new("READCACHECONFIGFILEITEM", nNA_READCACHECONFIGFILEITEM),
        new("WRITECACHECONFIGFILEITEM", nNA_WRITECACHECONFIGFILEITEM),
        new("DELCACHECONFIGFILEITEM", nNA_DELCACHECONFIGFILEITEM),
        new("DELCACHECONFIGFILESECTION", nNA_DELCACHECONFIGFILESECTION),
        new("ADDMIRRORMAP", nNA_ADDMIRRORMAP),
        new("DELMIRRORMAP", nNA_DELMIRRORMAP),
        new("GETMIRRORMAPNAME", nNA_GETMIRRORMAPNAME),
        new("GETMIRRORMAPTIME", nNA_GETMIRRORMAPTIME),
        new("SETMIRRORMAPTIME", nNA_SETMIRRORMAPTIME),
        new("DELMAPEFFECT", nNA_DELMAPEFFECT),
        new("PLAYMUSICEX", nNA_PLAYMUSICEX),
        new("CHANGESLAVEAPPR", nNA_CHANGESLAVEAPPR),
        new("CHANGESLAVEABILITY", nNA_CHANGESLAVEABILITY),
        new("CHANGESLAVEABILITYEX", nNA_CHANGESLAVEABILITYEX),
        new("RECALCSLAVEABILITY", nNA_RECALCSLAVEABILITY),
        new("REPAIRALL", nNA_REPAIRALL),
        new("SETNEXTDAMAGE", nNA_SETNEXTDAMAGE),
        new("RANGEHARM", nNA_RANGEHARM),
        new("RANGEHARMEX", nNA_RANGEHARMEX),
        new("CANCELHEROFORCEPEACEMODE", nNA_CANCELHEROFORCEPEACEMODE),
        new("DECADDANGRYVALUETIME", nNA_DECADDANGRYVALUETIME),
        new("SETBLASTHITRATE", nNA_SETBLASTHITRATE),
        new("OPENURL", nNA_OPENURL),
        new("SHOWCLIENTBUFF", nNA_SHOWCLIENTBUFF),
        new("SETMOBILENUMBER", nNA_SETMOBILENUMBER),
        new("SETMOBILEBIND", nNA_SETMOBILEBIND),
        new("SENDMOBILEVERIFYCODE", nNA_SENDMOBILEVERIFYCODE),
        new("OPENSTORATGE", nNA_OPENSTORATGE),
        new("DOTAUNT", nNA_DOTAUNT),
        new("DELETEGROUPMENBER", nNA_DELETEGROUPMENBER),
        new("EXITGROUP", nNA_EXITGROUP),
        new("GIVEIDX", nNA_GIVEIDX),
        new("GETDBIDXITEMFIELDVALUE", nNA_GETDBIDXITEMFIELDVALUE),
        new("OPENAUCTIONVIEW", nNA_OPENAUCTIONVIEW),
        new("LOADMONITEMS", nNA_LOADMONITEMS),
        new("RESETMONITEMS", nNA_RESETMONITEMS),
        new("RESETALLMONITEMS", nNA_RESETALLMONITEMS),
        new("GETDBMONSTERFIELDVALUE", nNA_GETDBMONSTERFIELDVALUE),
        new("MOVEMONTO", nNA_MOVEMONTO),
        new("RECALLMOBEX2", nNA_RECALLMOBEX2),
        new("SETGUARDIANLEVELINFO", nNA_SETGUARDIANLEVELINFO),
        new("SETGUARDIANLEVELBATCHINFO", nNA_SETGUARDIANLEVELBATCHINFO),
        new("STARTGUARDIANLEVEL", nNA_STARTGUARDIANLEVEL),
        new("SETREBORN", nNA_SETREBORN),
        new("SENDMOVEHINTMSG", nNA_SENDMOVEHINTMSG),
        new("GETRANKNAMEBYNO", nNA_GETRANKNAMEBYNO),
        new("GETRANKNOBYNAME", nNA_GETRANKNOBYNAME),
        new("ENDLOOP", nNA_ENDLOOP),
        new("GETITEMSTONECOUNT", nNA_GETITEMSTONECOUNT),
        new("GETSTONECOUNT", nNA_GETSTONECOUNT),
        new("SHOWCUSTOMBUTTON", nNA_SHOWCUSTOMBUTTON),
        new("CALCPERCENT", nNA_CALCPERCENT),
        new("TEXTREPLACE", nNA_TEXTREPLACE),
        new("TEXTSPLIT", nNA_TEXTSPLIT),
        new("TEXTLENGTH", nNA_TEXTLENGTH),
        new("GETBAGITEMCOUNT", nNA_GETBAGITEMCOUNT),
        new("WRITELINE", nNA_WRITELINE),
        new("INSERTLINE", nNA_INSERTLINE),
        new("GETMAPHUMANCOUNT", nNA_GETMAPHUMANCOUNT),
        new("GETMAPMONCOUNT", nNA_GETMAPMONCOUNT),
        new("CLEARVAR", nNA_CLEARVAR),
        new("CONVERTSKILL", nNA_CONVERTSKILL),
        new("KILLMAPMON", nNA_KILLMAPMON),
        new("ADDDLG", nNA_ADDDLG),
        new("ADDDLGEX", nNA_ADDDLGEX),
        new("DELDLG", nNA_DELDLG),
        new("TAKEBAGITEMEX", nNA_TAKEBAGITEMEX),
        new("GETUPGRADECOUNT", nNA_GETUPGRADECOUNT),
        new("SETSKILLPOWER", nNA_SETSKILLPOWER),
        new("GETSKILLPOWER", nNA_GETSKILLPOWER),
        new("OPENGAMEPETDLG", nNA_OPENGAMEPETDLG),
        new("SETGAMEPETATTACKHUMPOWERRATE", nNA_SETGAMEPETATTACKHUMPOWERRATE),
        new("EXTBAGPAGECOUNT", nNA_EXTBAGPAGECOUNT),
        new("EXTBAGOPENITEMCOUNT", nNA_EXTBAGOPENITEMCOUNT),
        new("OPENCLIENTDLG", nNA_OPENCLIENTDLG),
        new("ADDARRBUTTON", nNA_ADDARRBUTTON),
        new("DELARRBUTTON", nNA_DELARRBUTTON),
        new("CHANGEGAMEPETLEVEL", nNA_CHANGEGAMEPETLEVEL),
        new("CHANGEGAMEPETABILITY", nNA_CHANGEGAMEPETABILITY),
        new("CHANGEGAMEPETABILITYEX", nNA_CHANGEGAMEPETABILITYEX),
        new("RECALCGAMEPETABILITY", nNA_RECALCGAMEPETABILITY),
        new("GETGAMEPETABILITY", nNA_GETGAMEPETABILITY),
        new("GETGAMEPETABILITYEX", nNA_GETGAMEPETABILITYEX),
        new("CHANGEGAMEPETNAME", nNA_CHANGEGAMEPETNAME),
        new("CHANGEGAMEPETAPPR", nNA_CHANGEGAMEPETAPPR),
        new("GAMEPETTOBAG", nNA_GAMEPETTOBAG),
        new("GETGAMEPETLISTCOUNT", nNA_GETGAMEPETLISTCOUNT),
        new("GETRECALGAMEPETINDEX", nNA_GETRECALGAMEPETINDEX),
        new("CHANGEGAMEPETEGGABIL", nNA_CHANGEGAMEPETEGGABIL),
        new("GETGAMEPETEGGABIL", nNA_GETGAMEPETEGGABIL),
        new("RECALLGAMEPET", nNA_RECALLGAMEPET),
        new("OPENGAMEPETBAG", nNA_OPENGAMEPETBAG),
        new("SETGAMEPETENABLEPICK", nNA_SETGAMEPETENABLEPICK),
        new("SETARRBUFF", nNA_SETARRBUFF),
        new("CLOSEARRBUFF", nNA_CLOSEARRBUFF),
        new("SHOWARRBUFF", nNA_SHOWARRBUFF),
        new("SETCUSTOMITEMVALUEEX", nNA_SETCUSTOMITEMVALUEEX),
        new("GETCUSTOMITEMVALUEEX", nNA_GETCUSTOMITEMVALUEEX),
        new("GETITEMFIELDVALUE", nNA_GETITEMFIELDVALUE),
        new("SETITEMFIELDVALUE", nNA_SETITEMFIELDVALUE),
        new("SCATTERMONITEMS", nNA_SCATTERMONITEMS),
        new("SHOWFASHION", nNA_SHOWFASHION),
        new("ADDGAMEPETMAGIC", nNA_ADDGAMEPETMAGIC),
        new("DELGAMEPETMAGIC", nNA_DELGAMEPETMAGIC),
        new("ADDMAXWEIGHT", nNA_ADDMAXWEIGHT),
        new("CHANGENGPOINT", nNA_CHANGENGPOINT),
        new("CHANGEMONABILITY", nNA_CHANGEMONABILITY),
        new("RECALCMONABILITY", nNA_RECALCMONABILITY),
        new("SETSKILLDECCD", nNA_SETSKILLDECCD),
        new("GETSKILLDECCD", nNA_GETSKILLDECCD),
        new("GETSKILLCD", nNA_GETSKILLCD),
        new("SETSKILLITEMVALUE", nNA_SETSKILLITEMVALUE),
        new("GETSKILLITEMVALUE", nNA_GETSKILLITEMVALUE),
        new("GETMAGICINFO", nNA_GETMAGICINFO),
        new("GETALLCUSTOMITEMVALUEBYTEXTLINE", nNA_GETALLCUSTOMITEMVALUEBYTEXTLINE),
        new("RETAKEGAMEPET", nNA_RETAKEGAMEPET),
        new("DELETEGAMEPET", nNA_DELETEGAMEPET),
        new("GAMEPETSETATTACKOPTION", nNA_GAMEPETSETATTACKOPTION),
        new("OPENADDSELLPLAYERDLG", nNA_OPENADDSELLPLAYERDLG),
        new("BREAKADDSELLPLAYER", nNA_BREAKADDSELLPLAYER),
        new("GETSELLPLAYERCOUNT", nNA_GETSELLPLAYERCOUNT),
        new("DELSELLPLAYER", nNA_DELSELLPLAYER),
        new("OPENDELSELLPLAYERDLG", nNA_OPENDELSELLPLAYERDLG),
        new("OPENSELLPLAYERSHOPDLG", nNA_OPENSELLPLAYERSHOPDLG),
        new("OPENAUTODROPITEMTOBAG", nNA_OPENAUTODROPITEMTOBAG),
        new("CLOSEAUTODROPITEMTOBAG", nNA_CLOSEAUTODROPITEMTOBAG),
        new("OPENAUTOPICKITEM", nNA_OPENAUTOPICKITEM),
        new("CLOSEAUTOPICKITEM", nNA_CLOSEAUTOPICKITEM),
        new("FORCEPICKITEM", nNA_FORCEPICKITEM),
        new("BREAKGAMEPETTRAININGMAGIC", nNA_BREAKGAMEPETTRAININGMAGIC),
        new("GETGAMEPETMAGICCOUNT", nNA_GETGAMEPETMAGICCOUNT),
        new("GETGAMEPETMAGICINFO", nNA_GETGAMEPETMAGICINFO),
        new("GIVEGAMEPETMAGIC", nNA_GIVEGAMEPETMAGIC),
        new("GIVEGAMEPETEX", nNA_GIVEGAMEPETEX),
        new("LINKBAGITEM", nNA_LINKBAGITEM),
        new("DELLINKITEM", nNA_DELLINKITEM),
        new("GETCACHERANDOMTEXT", nNA_GETCACHERANDOMLINETEXT),
        new("SELFMAPEFFECT", nNA_SELFMAPEFFECT),
        new("SETGUILDMASTER", nNA_SETGUILDMASTER),
        new("SETSECRETMODE", nNA_SETSECRETMODE),
        new("CHANGEAPPR", nNA_CHANGEAPPR),
        new("GETSKILLKEY", nNA_GETSKILLKEY),
        new("SETSKILLKEY", nNA_SETSKILLKEY),
        new("SETITEMADDBYTE", nNA_SETITEMADDBYTE),
        new("SETITEMADDINT", nNA_SETITEMADDINT),
        new("SETITEMADDTEXT", nNA_SETITEMADDTEXT),
        new("GETITEMADDBYTE", nNA_GETITEMADDBYTE),
        new("GETITEMADDINT", nNA_GETITEMADDINT),
        new("GETITEMADDTEXT", nNA_GETITEMADDTEXT),
        new("STRUCKDAMAGEABSORB", nNA_STRUCKDAMAGEABSORB),
        new("PROTECTHP", nNA_PROTECTHP),
        new("ENABLEUSECLIENTPICKITEMS", nNA_ENABLEUSECLIENTPICKITEMS),
        new("SETSLAVEBODYCOLOR", nNA_SETSLAVEBODYCOLOR),
        new("CHANGEMAPMONNAME", nNA_CHANGEMAPMONNAME),
        new("CHANGEMAPMONAPPR", nNA_CHANGEMAPMONAPPR),
        new("GETMAPHUMCLONECOUNT", nNA_GETMAPHUMCLONECOUNT),
        new("StopDropItem", nNA_STOPDROPITEM),
        new("MonDropItems", nNA_MONDROPITEMS),
        new("MonDropItemsEx", nNA_MONDROPITEMSEX),
        new("ChangeDamageValue", nNA_CHANGEDAMAGEVALUE),
        new("GetMultiRandomText", nNA_GETMULTIRANDOMTEXT),
        new("GetMultiRandomNumber", nNA_GETMULTIRANDOMNUMBER),
        new("StopMagic", nNA_STOPMAGIC),
        new("GetMapHumCount", nNA_GETMAPHUMCOUNT),
        new("AddHPPerEx", nNA_ADDHPPEREX),
        new("AddMpperEx", nNA_ADDMPPEREX),
        new("MoveMapMonToPos", nNA_MOVEMAPMONTOPOS),
        new("GetObjectAbilityEx", nNA_GETOBJECTABILITYEX),
        new("PreviewMonDropItem", nNA_PREVIEWMONDROPITEM),
        new("ChangeAccountInfo", nNA_CHANGEACCOUNTINFO),
        new("SetSlaveAttackHumPowerRateEx", nNA_SETSLAVEATTACKHUMPOWERRATEEX),
        new("GetSlaveAttackHumPowerRate", nNA_GETSLAVEATTACKHUMPOWERRATE),
        new("SetGamePetAttackHumPowerRateEx", nNA_SETGAMEPETATTACKHUMPOWERRATEEX),
        new("GetGamePetAttackHumPowerRate", nNA_GETGAMEPETATTACKHUMPOWERRATE),
        new("GetRankLevelByNo", nNA_GETRANKLEVELBYNO),
        new("GetRankLevelByName", nNA_GETRANKLEVELBYNAME),
        new("StopM2MakeMon", nNA_STOPM2MAKEMON),
        new("ChangeMapMonNameEx", nNA_CHANGEMAPMONNAMEEX),
        new("StopTeleport", nNA_STOPTELEPORT),
        new("SetThrowItemFrom", nNA_SETTHROWITEMFROM),
        new("PreviewMonDropItemRefresh", nNA_PREVIEWMONDROPITEMREFRESH),
        new("ClearSkillCD", nNA_CLEARSKILLCD),
        new("StopHumanJoinGuild", nNA_STOPHUMANJOINGUILD),
        new("HumanDropUseItem", nNA_HUMANDROPUSEITEM),
        new("while", nNA_WHILE),
        new("endwhile", nNA_ENDWHILE),
        new("SetAngryValue", nNA_SETANGRYVALUE),
        new("UpOrDownHorse", nNA_UPORDOWNHORSE),
        new("CopyFile", nNA_COPYFILE),
        new("StopSound", nNA_STOPSOUND),
        new("GETGUILDMEMBERCOUNT", nNA_GETGUILDMEMBERCOUNT),
        new("FORMULATION", nNA_FORMULATION),
        new("SETSAYITEM", nNA_SETSAYITEM),
        new("GETITEMCOUNT", nNA_GETITEMCOUNT),
        new("SYNCKILLMONBURSTRATE", nNA_SYNCKILLMONBURSTRATE),
        new("HIDEMODEEX", nNA_HIDEMODEEX),
        new("STOPTAKEOFF", nNA_STOPTAKEOFF),
        new("STOPSHOPITEM", nNA_STOPSHOPITEM),
        new("BAGITEMTOSTORAGE", nNA_BAGITEMTOSTORAGE),
        new("BAGITEMTOSTORAGEIDX", nNA_BAGITEMTOSTORAGEIDX),
        new("EXCHANGELINETEXT", nNA_EXCHANGELINETEXT),
        new("CACHEEXCHANGELINETEXT", nNA_CACHEEXCHANGELINETEXT),
        new("STOPTAKEON", nNA_STOPTAKEON),
        new("ADDITEMTOHEROM2SHOP", nNA_ADDITEMTOHEROM2SHOP),
        new("TAKEPOSW", nNA_TAKEPOSW),
        new("CLICKNPC", nNA_CLICKNPC),
        new("CLICKNPCLOCAL", nNA_CLICKNPCLOCAL),
        new("CHANGEGETBEADEXP", nNA_CHANGEGETBEADEXP),
        new("CLONECOMMONFILE", nNA_CLONECOMMONFILE),
        new("PUSHCOMMONFILE", nNA_PUSHCOMMONFILE),
        new("CHANGECOMMONFILE", nNA_CHANGECOMMONFILE),
        new("GUIDE", nNA_GUIDE),
        new("ExtractStringEX", nNA_EXTRACTSTRINGEX),
        new("GETTEXTLINECOUNT", nNA_GETTEXTLINECOUNT),
        new("MONEY", nNA_MONEY),
        new("CHANGEBINDMONEY", nNA_CHANGEBINDMONEY),
        new("GETINTERVAL", nNA_GETINTERVAL),
        new("REDDOT", nNA_REDDOT),
        new("OPENDLG", nNA_OPENDLG),
        new("CHANGEDATETIME", nNA_CHANGEDATETIME),
        new("GIVEBOXITEMEX", nNA_GIVEBOXITEMEX),
        new("PRINTUSETIME", nNA_PRINTUSETIME),
        new("GUILDWAR", nNA_GUILDWAR),
        new("GetSlavePosition", nNA_GetSlavePosition),
        new("StopExitGuild", nNA_StopExitGuild),
        new("GiveFullBead", nNA_GiveFullBead),
        new("TakeFullBead", nNA_TakeFullBead),
        new("ClearStorageItem", nNA_ClearStorageItem),
        new("StopUseBead", nNA_StopUseBead),
        new("GetAllDBItemFieldValue", nNA_GetAllDBItemFieldValue),
        new("GetDBMagicFieldValue", nNA_GetDBMagicFieldValue),
        new("GetDBMagicIDFieldValue", nNA_GetDBMagicIDFieldValue),
        new("StopAuctionBuy", nNA_StopAuctionBuy),
        new("SetSpaceMotaebo", nNA_SetSpaceMotaebo),
        new("RandomSplit", nNA_RandomSplit),
        new("RunLuaScript", nNA_RunLuaScript),
        new("TextLengthW", nNA_TextLengthW),
        new("TextCopy", nNA_TextCopy),
        new("TextCopyW", nNA_TextCopyW),
        new("TextPos", nNA_TextPos),
        new("TextPosW", nNA_TextPosW),
        new("SetUserItemSettled", nNA_SetUserItemSettled),
        new("StopBuyUser", nNA_StopBuyUser),
        new("GetBagInfo", nNA_GetBagInfo),
        new("GetListVarIndex", nNA_GetListVarIndex),
        new("GetListVarCount", nNA_GetListVarCount),
        new("GetListMaxVar", nNA_GetListMaxVar),
        new("GetListMinVar", nNA_GetListMinVar),
        new("GetAllFengHao", nNA_GetAllFengHao),
        new("GetBagItemFieldValue", nNA_GetBagItemFieldValue),
    ];

    public static IReadOnlyList<NpcCommonEntry> CmdActionList => Array.AsReadOnly(CmdActionListEntries);
    private static readonly IReadOnlyDictionary<string, int> CmdActionListLookup = BuildLookup(CmdActionListEntries);

    private static readonly NpcCommonEntry[] NpcVarNameListEntries =
    [
        new("$SERVERNAME", nNVN_ServerName),
        new("$SERVERIP", nNVN_ServerIP),
        new("$WEBSITE", nNVN_Website),
        new("$BBSSITE", nNVN_BBSSite),
        new("$CLIENTDOWNLOAD", nNVN_ClientDownload),
        new("$QQ", nNVN_QQ),
        new("$CONFIGPHONE", nNVN_ConfigPhone),
        new("$BANKACCOUNT0", nNVN_BankAccount0),
        new("$BANKACCOUNT1", nNVN_BankAccount1),
        new("$BANKACCOUNT2", nNVN_BankAccount2),
        new("$BANKACCOUNT3", nNVN_BankAccount3),
        new("$BANKACCOUNT4", nNVN_BankAccount4),
        new("$BANKACCOUNT5", nNVN_BankAccount5),
        new("$BANKACCOUNT6", nNVN_BankAccount6),
        new("$BANKACCOUNT7", nNVN_BankAccount7),
        new("$BANKACCOUNT8", nNVN_BankAccount8),
        new("$BANKACCOUNT9", nNVN_BankAccount9),
        new("$GAMEGOLDNAME", nNVN_GameGoldName),
        new("$GAMEPOINTNAME", nNVN_GamePointName),
        new("$USERCOUNT", nNVN_UserCount),
        new("$LIUSERCOUNT", nNVN_LiUserCount),
        new("$DUMMYCOUNT", nNVN_DummyCount),
        new("$ONUSERCOUNT", nNVN_OnUserCount),
        new("$MACRUNTIME", nNVN_MacRunTime),
        new("$RUNDATETIME", nNVN_RunDateTime),
        new("$SERVERRUNTIME", nNVN_ServerRunTime),
        new("$STATSERVERTIME", nNVN_StatServerTime),
        new("$DATETIME", nNVN_DateTime),
        new("$YEAR", nNVN_Year),
        new("$MONTH", nNVN_Month),
        new("$DAY", nNVN_Day),
        new("$HOUR", nNVN_Hour),
        new("$MINUTE", nNVN_Minute),
        new("$SECOND", nNVN_Second),
        new("$HIGHLEVELINFO", nNVN_HighLevelInfo),
        new("$HIGHPKINFO", nNVN_HighPKInfo),
        new("$HIGHDCINFO", nNVN_HighDCInfo),
        new("$HIGHMCINFO", nNVN_HighMCInfo),
        new("$HIGHSCINFO", nNVN_HighSCInfo),
        new("$HIGHONLINEINFO", nNVN_HighOnlineInfo),
        new("$REQUESTCASTLEWARITEM", nNVN_RequestCastLewarItem),
        new("$REQUESTCASTLEWARDAY", nNVN_RequestCastLewarDay),
        new("$REQUESTBUILDGUILDITEM", nNVN_RequestBuildGuildItem),
        new("$GUILDWARFEE", nNVN_GuildWarFee),
        new("$BUILDGUILDFEE", nNVN_BuildGuildFee),
        new("$CMD_DATE", nNVN_CMD_Date),
        new("$CMD_ALLOWMSG", nNVN_CMD_AllowMsg),
        new("$CMD_LETSHOUT", nNVN_CMD_LetShout),
        new("$CMD_LETTRADE", nNVN_CMD_LetTrade),
        new("$CMD_LETGUILD", nNVN_CMD_LetGuild),
        new("$CMD_LETCHALLENGE", nNVN_CMD_LetChallenge),
        new("$CMD_ENDGUILD", nNVN_CMD_EndGuild),
        new("$CMD_BANGUILDCHAT", nNVN_CMD_BanGuildChat),
        new("$CMD_AUTHALLY", nNVN_CMD_AutHally),
        new("$CMD_AUTH", nNVN_CMD_Auth),
        new("$CMD_AUTHCANCEL", nNVN_CMD_AuthCancel),
        new("$CMD_USERMOVE", nNVN_CMD_UserMove),
        new("$CMD_SEARCHING", nNVN_CMD_Searching),
        new("$CMD_ALLOWGROUPCALL", nNVN_CMD_AllowGroupCall),
        new("$CMD_GROUPRECALL", nNVN_CMD_GroupRecall),
        new("$CMD_ATTACKMODE", nNVN_CMD_AttackMode),
        new("$CMD_REST", nNVN_CMD_Rest),
        new("$CMD_STORAGESETPASSWORD", nNVN_CMD_StorageSetPassword),
        new("$CMD_STORAGECHGPASSWORD", nNVN_CMD_StorageChgPassword),
        new("$CMD_STORAGELOCK", nNVN_CMD_StorageLock),
        new("$CMD_STORAGEUNLOCK", nNVN_CMD_StorageUnlock),
        new("$CMD_UNLOCK", nNVN_CMD_Unlock),
        new("$ITEM", nNVN_Item),
        new("$NPCSETUSER", nNVN_NpcSetUser),
        new("$NPCSETLEVEL", nNVN_NpcSetLevel),
        new("$PARAM(0)", nNVN_Param0),
        new("$PARAM(1)", nNVN_Param1),
        new("$PARAM(2)", nNVN_Param2),
        new("$PARAM(3)", nNVN_Param3),
        new("$PARAM(4)", nNVN_Param4),
        new("$PARAM(5)", nNVN_Param5),
        new("$PARAM(6)", nNVN_Param6),
        new("$PARAMS", nNVN_Params),
        new("$SCRIPTPARAM1", nNVN_ScriptParam1),
        new("$SCRIPTPARAM2", nNVN_ScriptParam2),
        new("$SCRIPTPARAM3", nNVN_ScriptParam3),
        new("$SCRIPTPARAM4", nNVN_ScriptParam4),
        new("$SCRIPTPARAM5", nNVN_ScriptParam5),
        new("$SCRIPTPARAM6", nNVN_ScriptParam6),
        new("$SCRIPTPARAM7", nNVN_ScriptParam7),
        new("$SCRIPTPARAM8", nNVN_ScriptParam8),
        new("$SCRIPTPARAM9", nNVN_ScriptParam9),
        new("$SCRIPTPARAM(1)", nNVN_ScriptParam1),
        new("$SCRIPTPARAM(2)", nNVN_ScriptParam2),
        new("$SCRIPTPARAM(3)", nNVN_ScriptParam3),
        new("$SCRIPTPARAM(4)", nNVN_ScriptParam4),
        new("$SCRIPTPARAM(5)", nNVN_ScriptParam5),
        new("$SCRIPTPARAM(6)", nNVN_ScriptParam6),
        new("$SCRIPTPARAM(7)", nNVN_ScriptParam7),
        new("$SCRIPTPARAM(8)", nNVN_ScriptParam8),
        new("$SCRIPTPARAM(9)", nNVN_ScriptParam9),
        new("$USERID", nNVN_UserID),
        new("$USERNAME", nNVN_UserName),
        new("$USERNEWNAME", nNVN_UserNewName),
        new("$PASSWORD", nNVN_Password),
        new("$BIRTHDAY", nNVN_Birthday),
        new("$QUIZ1", nNVN_Quiz1),
        new("$ANSWER1", nNVN_Answer1),
        new("$QUIZ2", nNVN_Quiz2),
        new("$ANSWER2", nNVN_Answer2),
        new("$EMAIL", nNVN_Email),
        new("$PHONE", nNVN_Phone),
        new("$MOBILEPHONE", nNVN_MobilePhone),
        new("$ACCOUNTUSERNAME", nNVN_AccountUserName),
        new("$IDCARD", nNVN_IDCard),
        new("$MOBILENUMBER", nNVN_MobileNumber),
        new("$BINDMOBILENUMBER", nNVN_BindMobileNumber),
        new("$GENDER", nNVN_Gender),
        new("$JOB", nNVN_Job),
        new("$MAP", nNVN_Map),
        new("$MAPTITLE", nNVN_MapTitle),
        new("$MAPNAME", nNVN_MapName),
        new("$FBMAPNAME", nNVN_FBMapName),
        new("$FBMAP", nNVN_FBmap),
        new("$X", nNVN_X),
        new("$Y", nNVN_Y),
        new("$LEVEL", nNVN_Level),
        new("$RELEVEL", nNVN_ReLevel),
        new("$HIT", nNVN_Hit),
        new("$SPD", nNVN_Spd),
        new("$HITSPD", nNVN_HitSpd),
        new("$LUCK", nNVN_Luck),
        new("$MOVESPEED", nNVN_MoveSpeed),
        new("$ATTACKSPEED", nNVN_AttackSpeed),
        new("$SPELLSPEED", nNVN_SpellSpeed),
        new("$POISONRECOVER", nNVN_PoisonRecover),
        new("$ANTIPOISON", nNVN_AntiPoison),
        new("$SPELLRECOVER", nNVN_SpellRecover),
        new("$ANTIMAGIC", nNVN_AntiMagic),
        new("$HEALTHRECOVER", nNVN_HealthRecover),
        new("$HP", nNVN_HP),
        new("$MAXHP", nNVN_MaxHP),
        new("$MP", nNVN_MP),
        new("$MAXMP", nNVN_MaxMP),
        new("$AC", nNVN_AC),
        new("$MAXAC", nNVN_MaxAC),
        new("$MAC", nNVN_MAC),
        new("$MAXMAC", nNVN_MaxMAC),
        new("$DC", nNVN_DC),
        new("$MAXDC", nNVN_MaxDC),
        new("$MC", nNVN_MC),
        new("$MAXMC", nNVN_MaxMC),
        new("$SC", nNVN_SC),
        new("$MAXSC", nNVN_MaxSC),
        new("$EXP", nNVN_EXP),
        new("$MAXEXP", nNVN_MaxEXP),
        new("$HW", nNVN_HW),
        new("$MAXHW", nNVN_MaxHW),
        new("$BW", nNVN_BW),
        new("$MAXBW", nNVN_MaxBW),
        new("$ADDMAXBW", nNVN_AddMaxBW),
        new("$WW", nNVN_WW),
        new("$MAXWW", nNVN_MaxWW),
        new("$NGLEVEL", nNVN_NGLEVEL),
        new("$NH", nNVN_NH),
        new("$MAXNH", nNVN_MaxNH),
        new("$NGEXP", nNVN_NGExp),
        new("$NGMAXEXP", nNVN_NGMaxExp),
        new("$PKPOINT", nNVN_PKPoint),
        new("$PKPOWER", nNVN_PKPower),
        new("$GOLDCOUNT", nNVN_GoldCount),
        new("$GAMEGOLD", nNVN_GameGold),
        new("$GAMEGOLDEX", nNVN_GameGoldEX),
        new("$GAMEPOINT", nNVN_GamePoint),
        new("$GAMEGIRD", nNVN_GameGird),
        new("$GAMEDIAMOND", nNVN_GameDiamond),
        new("$GAMEGLORY", nNVN_GameGlory),
        new("$CREDIT", nNVN_Credit),
        new("$CREDITPOINT", nNVN_CreditPoint),
        new("$ELEMENT", nNVN_Element),
        new("$ELEMENT1", nNVN_Element1),
        new("$ELEMENT2", nNVN_Element2),
        new("$ELEMENT3", nNVN_Element3),
        new("$ELEMENT4", nNVN_Element4),
        new("$ELEMENT5", nNVN_Element5),
        new("$ELEMENT6", nNVN_Element6),
        new("$ELEMENT7", nNVN_Element7),
        new("$ELEMENT8", nNVN_Element8),
        new("$ELEMENT9", nNVN_Element9),
        new("$ELEMENT10", nNVN_Element10),
        new("$ELEMENT11", nNVN_Element11),
        new("$ELEMENT12", nNVN_Element12),
        new("$ELEMENT13", nNVN_Element13),
        new("$ELEMENT14", nNVN_Element14),
        new("$ELEMENT15", nNVN_Element15),
        new("$ELEMENT16", nNVN_Element16),
        new("$ELEMENT17", nNVN_Element17),
        new("$ELEMENT18", nNVN_Element18),
        new("$ELEMENT19", nNVN_Element19),
        new("$ELEMENT20", nNVN_Element20),
        new("$ELEMENT21", nNVN_Element21),
        new("$ELEMENT22", nNVN_Element22),
        new("$ELEMENT23", nNVN_Element23),
        new("$ELEMENT24", nNVN_Element24),
        new("$UNPARALYSISRATE", nNVN_UnParalysisRate),
        new("$UNMAGICSHIELDRATE", nNVN_UnMagicShieldRate),
        new("$UNREVIVALRATE", nNVN_UnRevivalRate),
        new("$UNPOSIONRATE", nNVN_UnPosionRate),
        new("$UNTAMMINGRATE", nNVN_UnTammingRate),
        new("$UNFIRECROSSRATE", nNVN_UnFirecrossRate),
        new("$UNFROZENRATE", nNVN_UnFrozenRate),
        new("$UNCOBWEBWINDINGRATE", nNVN_UnCobwebwindingRate),
        new("$UNFOREVERFROZENRATE", nNVN_UnForeverFrozenRate),
        new("$REVIVALTIME", nNVN_RevivalTime),
        new("$HUNGER", nNVN_Hunger),
        new("$LOGINTIME", nNVN_LoginTime),
        new("$LOGINLONG", nNVN_LoginLong),
        new("$POWERRATE", nNVN_AttackHumPowerRate),
        new("$POWERRATETIME", nNVN_AttackHumPowerRateTime),
        new("$KILLMONEXPRATE", nNVN_KillMonExpRate),
        new("$KILLMONEXPRATETIME", nNVN_KillMonExpRateTime),
        new("$KILLMONBURSTRATE", nNVN_KillMonBurstRate),
        new("$KILLMONBURSTRATETIME", nNVN_KillMonBurstRateTime),
        new("$SAVEKILLMONBURSTRATE", nNVN_SaveKillMonBurstRate),
        new("$RANDOMNO", nNVN_RandomNO),
        new("$MACHINEID", nNVN_MachineID),
        new("$USERMACHINEID", nNVN_UserMachineID),
        new("$IPLOCAL", nNVN_IPLocal),
        new("$IPADDR", nNVN_IPaddr),
        new("$SCREENWIDTH", nNVN_ScreenWidth),
        new("$SCREENHEIGHT", nNVN_ScreenHeight),
        new("$CLIENTWIDTH", nNVN_ClientWidth),
        new("$CLIENTHEIGHT", nNVN_ClientHeight),
        new("$CURRRUSEMAGICID", nNVN_CurUseMagicId),
        new("$GETEXP", nNVN_GetExp),
        new("$DEARNAME", nNVN_DearName),
        new("$STNAME", nNVN_Stname),
        new("$HERONAME", nNVN_HeroName),
        new("$GUILDNAME", nNVN_GuildName),
        new("$RANKNAME", nNVN_RankName),
        new("$GUILDMASTER1", nNVN_GuildMaster1),
        new("$GUILDMASTER2", nNVN_GuildMaster2),
        new("$GUILDMEMBERCOUNT", nNVN_GuildMemberCount),
        new("$GAMEPETNAME", nNVN_GamePetName),
        new("$CURSLAVENAME", nNVN_CurSlaveName),
        new("$CURSLAVEFULLNAME", nNVN_CurSlaveFullName),
        new("$CurSlaveTargetName", nNVN_CurSlaveTargetName),
        new("$OWNERGUILD", nNVN_OwnerGuild),
        new("$GUILDBUILDPOINT", nNVN_GuildBuildPoint),
        new("$GUILDAURAEPOINT", nNVN_GuildAuraePoint),
        new("$GUILDSTABILITYPOINT", nNVN_GuildStabilityPoint),
        new("$GUILDMEMBERMAXLIMIT", nNVN_GuildMemberMaxLimit),
        new("$GUILDFLOURISHPOINT", nNVN_GuildFlourishPoint),
        new("$NATION", nNVN_Nation),
        new("$NATIONPEOPLE", nNVN_NationPeople),
        new("$NATIONNAME", nNVN_NationName),
        new("$NATIONGOLD", nNVN_NationGold),
        new("$NATIONBUILDING", nNVN_NationBuilding),
        new("$NATIONARM", nNVN_NationArm),
        new("$NATIONECONOMY", nNVN_NationEconomy),
        new("$NATIONPOLITICS", nNVN_NationPolitics),
        new("$NATIONCONTRIBUTION", nNVN_NationContribution),
        new("$NATIONMAPS", nNVN_NationMaps),
        new("$NATIONKING", nNVN_NationKing),
        new("$CASTLENAME", nNVN_CastleName),
        new("$SUCKDAMAGE", nNVN_SuckDamage),
        new("$CASTLEWARDATE", nNVN_CastleWarDate),
        new("$LISTOFWAR", nNVN_ListOfWar),
        new("$CASTLECHANGEDATE", nNVN_CastleChangeDate),
        new("$CASTLEWARLASTDATE", nNVN_CastleWarlastDate),
        new("$CASTLEGETDAYS", nNVN_CastleGetDays),
        new("$LORD", nNVN_Lord),
        new("$CURRRTARGETNAME", nNVN_CurTargetName),
        new("$CurTargetMasterName", nNVN_CurTargetMasterName),
        new("$KILLMONNAME", nNVN_KillMonName),
        new("$KILLMONX", nNVN_KillMonX),
        new("$KILLMONY", nNVN_KillMonY),
        new("$CURRRTARGETFULLNAME", nNVN_CurTargetFullName),
        new("$DIESLAVENAME", nNVN_DieSlaveName),
        new("$KILLER", nNVN_Killer),
        new("$MONKILLER", nNVN_MonKiller),
        new("$HUMKILLER", nNVN_HumKiller),
        new("$ATTACKMONSTER_NAME", nNVN_AttackMonster_Name),
        new("$ATTACKMONSTER_X", nNVN_AttackMonster_X),
        new("$ATTACKMONSTER_Y", nNVN_AttackMonster_Y),
        new("$ATTACKMONSTER_HP", nNVN_AttackMonster_HP),
        new("$ATTACKMONSTER_MAXHP", nNVN_AttackMonster_MaxHP),
        new("$GROUPMEMBERCOUNT", nNVN_GroupMemberCount),
        new("$BOXITEMCOUNT", nNVN_BoxItemCount),
        new("$DEALGOLDPLAY", nNVN_DealGoldPlay),
        new("$QUERYYBDEALLOG", nNVN_QueryYBDealLog),
        new("$DRESS", nNVN_Dress),
        new("$WEAPON", nNVN_Weapon),
        new("$RIGHTHAND", nNVN_Righthand),
        new("$HELMET", nNVN_Helmet),
        new("$NECKLACE", nNVN_Necklace),
        new("$RING_R", nNVN_Ring_R),
        new("$RING_L", nNVN_Ring_L),
        new("$ARMRING_R", nNVN_Armring_R),
        new("$ARMRING_L", nNVN_Armring_L),
        new("$BUJUK", nNVN_Bujuk),
        new("$BELT", nNVN_Belt),
        new("$BOOTS", nNVN_Boots),
        new("$CHARM", nNVN_Charm),
        new("$HAT", nNVN_Hat),
        new("$DRUM", nNVN_Drum),
        new("$SHIELD", nNVN_Shield),
        new("$HORSE", nNVN_Horse),
        new("$JADE", nNVN_Jade),
        new("$FASHIONDRESS", nNVN_FashionDress),
        new("$FASHIONWEAPON", nNVN_FashionWeapon),
        new("$FASHIONNECKLACE", nNVN_FashionNecklace),
        new("$FASHIONHELMET", nNVN_FashionHelmet),
        new("$FASHIONARMRINGL", nNVN_FashionArmringl),
        new("$FASHIONARMRINGR", nNVN_FashionArmringr),
        new("$FASHIONRINGL", nNVN_FashionRingl),
        new("$FASHIONRINGR", nNVN_FashionRingr),
        new("$FASHIONRIGHTHAND", nNVN_FashionRighthand),
        new("$FASHIONBELT", nNVN_FashionBelt),
        new("$FASHIONBOOTS", nNVN_FashionBoots),
        new("$FASHIONCHARM", nNVN_FashionCharm),
        new("$JEWELRYITEM1", nNVN_JewelryItem1),
        new("$JEWELRYITEM2", nNVN_JewelryItem2),
        new("$JEWELRYITEM3", nNVN_JewelryItem3),
        new("$JEWELRYITEM4", nNVN_JewelryItem4),
        new("$JEWELRYITEM5", nNVN_JewelryItem5),
        new("$JEWELRYITEM6", nNVN_JewelryItem6),
        new("$GODBLESSITEM1", nNVN_GodBlessItem1),
        new("$GODBLESSITEM2", nNVN_GodBlessItem2),
        new("$GODBLESSITEM3", nNVN_GodBlessItem3),
        new("$GODBLESSITEM4", nNVN_GodBlessItem4),
        new("$GODBLESSITEM5", nNVN_GodBlessItem5),
        new("$GODBLESSITEM6", nNVN_GodBlessItem6),
        new("$GODBLESSITEM7", nNVN_GodBlessItem7),
        new("$GODBLESSITEM8", nNVN_GodBlessItem8),
        new("$GODBLESSITEM9", nNVN_GodBlessItem9),
        new("$GODBLESSITEM10", nNVN_GodBlessItem10),
        new("$GODBLESSITEM11", nNVN_GodBlessItem11),
        new("$GODBLESSITEM12", nNVN_GodBlessItem12),
        new("$G_DRESS", nNVN_G_Dress),
        new("$G_WEAPON", nNVN_G_Weapon),
        new("$G_RIGHTHAND", nNVN_G_Righthand),
        new("$G_HELMET", nNVN_G_Helmet),
        new("$G_NECKLACE", nNVN_G_Necklace),
        new("$G_RING_R", nNVN_G_Ring_R),
        new("$G_RING_L", nNVN_G_Ring_L),
        new("$G_ARMRING_R", nNVN_G_Armring_R),
        new("$G_ARMRING_L", nNVN_G_Armring_L),
        new("$G_BUJUK", nNVN_G_Bujuk),
        new("$G_BELT", nNVN_G_Belt),
        new("$G_BOOTS", nNVN_G_Boots),
        new("$G_CHARM", nNVN_G_Charm),
        new("$G_HAT", nNVN_G_Hat),
        new("$G_DRUM", nNVN_G_Drum),
        new("$G_SHIELD", nNVN_G_Shield),
        new("$G_HORSE", nNVN_G_Horse),
        new("$G_JADE", nNVN_G_Jade),
        new("$G_FASHIONDRESS", nNVN_G_FashionDress),
        new("$G_FASHIONWEAPON", nNVN_G_FashionWeapon),
        new("$G_FASHIONNECKLACE", nNVN_G_FashionNecklace),
        new("$G_FASHIONHELMET", nNVN_G_FashionHelmet),
        new("$G_FASHIONARMRINGL", nNVN_G_FashionArmringL),
        new("$G_FASHIONARMRINGR", nNVN_G_FashionArmringR),
        new("$G_FASHIONRINGL", nNVN_G_FashionRingL),
        new("$G_FASHIONRINGR", nNVN_G_FashionRingR),
        new("$G_FASHIONRIGHTHAND", nNVN_G_FashionRighthand),
        new("$G_FASHIONBELT", nNVN_G_FashionBelt),
        new("$G_FASHIONBOOTS", nNVN_G_FashionBoots),
        new("$G_FASHIONCHARM", nNVN_G_FashionCharm),
        new("$G_JEWELRYITEM1", nNVN_G_JewelryItem1),
        new("$G_JEWELRYITEM2", nNVN_G_JewelryItem2),
        new("$G_JEWELRYITEM3", nNVN_G_JewelryItem3),
        new("$G_JEWELRYITEM4", nNVN_G_JewelryItem4),
        new("$G_JEWELRYITEM5", nNVN_G_JewelryItem5),
        new("$G_JEWELRYITEM6", nNVN_G_JewelryItem6),
        new("$G_GODBLESSITEM1", nNVN_G_GodblessItem1),
        new("$G_GODBLESSITEM2", nNVN_G_GodblessItem2),
        new("$G_GODBLESSITEM3", nNVN_G_GodblessItem3),
        new("$G_GODBLESSITEM4", nNVN_G_GodblessItem4),
        new("$G_GODBLESSITEM5", nNVN_G_GodblessItem5),
        new("$G_GODBLESSITEM6", nNVN_G_GodblessItem6),
        new("$G_GODBLESSITEM7", nNVN_G_GodblessItem7),
        new("$G_GODBLESSITEM8", nNVN_G_GodblessItem8),
        new("$G_GODBLESSITEM9", nNVN_G_GodblessItem9),
        new("$G_GODBLESSITEM10", nNVN_G_GodblessItem10),
        new("$G_GODBLESSITEM11", nNVN_G_GodblessItem11),
        new("$G_GODBLESSITEM12", nNVN_G_GodblessItem12),
        new("$STONEUPGRADE.NAME", nNVN_StoneUpgrade_Name),
        new("$STONEUPGRADE.STDMODE", nNVN_StoneUpgrade_StdMode),
        new("$STONEUPGRADE.DURA", nNVN_StoneUpgrade_Dura),
        new("$STONEUPGRADE.DURAMAX", nNVN_StoneUpgrade_DuraMax),
        new("$STONEUPGRADE.UPGCOUNT", nNVN_StoneUpgrade_UpgCount),
        new("$DLGITEM.NAME", nNVN_DlgItem_Name),
        new("$DLGITEM.INDEX", nNVN_DlgItem_Index),
        new("$DLGITEM.MAKEINDEX", nNVN_DlgItem_MakeIndex),
        new("$DLGITEM.STDMODE", nNVN_DlgItem_StdMode),
        new("$DLGITEM.DURA", nNVN_DlgItem_Dura),
        new("$DLGITEM.DURAMAX", nNVN_DlgItem_DuraMax),
        new("$PICKDROPITEMNAME", nNVN_PickDropItemName),
        new("$PICKDROPITEMMAKEINDEX", nNVN_PickDropItemMakeIndex),
        new("$PICKDROPITEM", nNVN_PickDropItem),
        new("$DROPINSURANCEITEMNAME", nNVN_DropInsuranceItemName),
        new("$DROPINSURANCEITEMCOUNT", nNVN_DropInsuranceItemCount),
        new("$DROPINSURANCEITEMCURRENCY", nNVN_DropInsuranceItemCurrency),
        new("$DROPINSURANCEITEMGOLD", nNVN_DropInsuranceItemGold),
        new("$SCATTERITEMNAME", nNVN_ScatterItemName),
        new("$SCATTERITEMX", nNVN_ScatterItemX),
        new("$SCATTERITEMY", nNVN_ScatterItemY),
        new("$SHOWITEM", nNVN_ShowItem),
        new("$AUCTIONITEMNAME", nNVN_AuctionItemName),
        new("$AUCTIONITEMHUMANNAME", nNVN_AuctionItemHumanName),
        new("$AUCTIONITEMBIDHUMANNAME", nNVN_AuctionItemBidHumanName),
        new("$AUCTIONITEMSTARTPRICE", nNVN_AuctionItemStartPrice),
        new("$AUCTIONITEMSELLPRICE", nNVN_AuctionItemSellPrice),
        new("$AUCTIONITEMINVALIDPRICE", nNVN_AuctionItemInvalidPrice),
        new("$AUCTIONITEMFINAPRICE", nNVN_AuctionItemFinaPrice),
        new("$AUCTIONITEMMONEYTYPEVALUE", nNVN_AuctionItemMoneyTypeValue),
        new("$AUCTIONITEMMONEYTYPE", nNVN_AuctionItemMoneyType),
        new("$AUCTIONITEMSELLED", nNVN_AuctionItemSelled),
        new("$LEARNMAGICID", NNVN_LearnMagicID),
        new("$NPCREBORNCOUNT", NNVN_NpcRebornCount),
        new("$TRIGGERNPCREBORNCOUNT", NNVN_TriggerNpcRebornCount),
        new("$NGADDPOWER", NNVN_NGAddPower),
        new("$NGDECPOWER", NNVN_NGDecPower),
        new("$EXPIREDITEMNAME", NNVN_ExpiredItemName),
        new("$CUSTOMBUTTONID", NNVN_CustomButtonID),
        new("$UPGRADECOUNT", nNVN_UpgradeCount),
        new("$STRUCKHP", nNVN_StruckHP),
        new("$RECALLREMAININGTIME", nNVN_RecallRemainingTime),
        new("$COMBATPOWER", nNVN_CombatPower),
        new("$ExtBagPageCount", nNVN_ExtBagPageCount),
        new("$ExtBagOpenItemCount", nNVN_ExtBagOpenItemCount),
        new("$ExtBagCloseItemCount", nNVN_ExtBagCloseItemCount),
        new("$SelectGamePetIndex", nNVN_SelectGamePetIndex),
        new("$SelectGamePetName", nNVN_SelectGamePetName),
        new("$GamePetLevel", nNVN_GamePetLevel),
        new("$GamePetCount", nNVN_GamePetCount),
        new("$GamePetMagicID", nNVN_GamePetMagicID),
        new("$GamePetMagicName", nNVN_GamePetMagicName),
        new("$GamePetMagicIndex", nNVN_GamePetMagicIndex),
        new("$UseStoneItemIndex", nNVN_UseStoneItemIndex),
        new("$UserStateName", nNVN_UserStateName),
        new("$SellPlayDelegater", nNVN_SellPlayDelegater),
        new("$PlayerBuyUser", nNVN_PlayerBuyUser),
        new("$PlayerBuyUserDelegater", nNVN_PlayerBuyUserDelegater),
        new("$PlayerBuyPrices", nNVN_PlayerBuyPrices),
        new("$PlayerBuyMoneyType", nNVN_PlayerBuyMoneyType),
        new("$PlayerBuyMoneyTypeValue", nNVN_PlayerBuyMoneyTypeValue),
        new("$SellPlayMoneyType", nNVN_SellPlayMoneyType),
        new("$SellPlayMoneyValue", nNVN_SellPlayMoneyValue),
        new("$UseItemFrom", nNVN_UseItemFrom),
        new("$UseItemMakeIndex", nNVN_UseItemMakeIndex),
        new("$UseItemName", nNVN_UseItemName),
        new("$BagItemMakeIndex", nNVN_BagItemMakeIndex),
        new("$BagItemName", nNVN_BagItemName),
        new("$SlaveX", nNVN_SlaveX),
        new("$SlaveY", nNVN_SlaveY),
        new("$SlaveTargetX", nNVN_SlaveTargetX),
        new("$SlaveTargetY", nNVN_SlaveTargetY),
        new("$G_UseItemName", nNVN_G_UseItemName),
        new("$G_BagItemName", nNVN_G_BagItemName),
        new("$AttackMonPOWERRATE", nNVN_AttackMonPowerRate),
        new("$AttackMonPOWERRATETIME", nNVN_AttackMonPowerRateTime),
        new("$SlaveCount", nNVN_SlaveCount),
        new("$HumCloneCount", nNVN_HumCloneCount),
        new("$CURITEMNAME", nNVN_CurItemName),
        new("$DAMAGEVALUE", nNVN_DamageValue),
        new("$CURITEMMAKEINDEX", nNVN_CurrentItemMakeIndex),
        new("$CURITEMPOS", nNVN_CurrentItemPos),
        new("$G_CURITEMNAME", nNVN_G_CurrentItemName),
        new("$CurItemOverlapCount", nNVN_CurrentItemOverlapCount),
        new("$MagicID", nNVN_MagicID),
        new("$MagicName", nNVN_MagicName),
        new("$MagicTarget", nNVN_MagicTarget),
        new("$MagicTargetRace", nNVN_MagicTargetRace),
        new("$CurItemMoneyTypeValue", nNVN_CurItemMoneyTypeValue),
        new("$CurItemMoneyType", nNVN_CurItemMoneyType),
        new("$CurItemPrices", nNVN_CurItemPrices),
        new("$CurUserName", nNVN_CurUserName),
        new("$AttackMonster_NameEx", nNVN_AttackMonster_Name_Ex),
        new("$AttackMonster_MaxHPEx", nNVN_AttackMonster_MaxHP_Ex),
        new("$AttackMonster_HPEx", nNVN_AttackMonster_HP_Ex),
        new("$AttackMonster_XEx", nNVN_AttackMonster_X_Ex),
        new("$AttackMonster_YEx", nNVN_AttackMonster_Y_Ex),
        new("$RegMonName", nNVN_RegMonName),
        new("$RegMonMap", nNVN_RegMonMap),
        new("$RegMonMapDesc", nNVN_RegMonMapDesc),
        new("$RegMonX", nNVN_RegMonX),
        new("$RegMonY", nNVN_RegMonY),
        new("$ClientBuildVer", nNVN_ClientBuildVer),
        new("$GamePromotionFlag", nNVN_GamePromotionFlag),
        new("$Date", nNVN_Date),
        new("$Time", nNVN_Time),
        new("$JoinGuildHuman", nNVN_JoinGuildHuman),
        new("$UserShopName", nNVN_UserShopName),
        new("$BeadExp", nNVN_BeadExp),
        new("$H.GENDER", nNVN_H_Gender),
        new("$H.JOB", nNVN_H_Job),
        new("$H.MAP", nNVN_H_Map),
        new("$H.MAPTITLE", nNVN_H_MapTitle),
        new("$H.MAPNAME", nNVN_H_MapName),
        new("$H.X", nNVN_H_X),
        new("$H.Y", nNVN_H_Y),
        new("$H.LEVEL", nNVN_H_Level),
        new("$H.RELEVEL", nNVN_H_Relevel),
        new("$H.HIT", nNVN_H_Hit),
        new("$H.SPD", nNVN_H_Spd),
        new("$H.HITSPD", nNVN_H_HitSpd),
        new("$H.HP", nNVN_H_HP),
        new("$H.MAXHP", nNVN_H_MaxHP),
        new("$H.MP", nNVN_H_MP),
        new("$H.MAXMP", nNVN_H_MaxMP),
        new("$H.AC", nNVN_H_AC),
        new("$H.MAXAC", nNVN_H_MaxAC),
        new("$H.MAC", nNVN_H_MAC),
        new("$H.MAXMAC", nNVN_H_MaxMAC),
        new("$H.DC", nNVN_H_DC),
        new("$H.MAXDC", nNVN_H_MaxDC),
        new("$H.MC", nNVN_H_MC),
        new("$H.MAXMC", nNVN_H_MaxMC),
        new("$H.SC", nNVN_H_SC),
        new("$H.MAXSC", nNVN_H_MaxSC),
        new("$H.EXP", nNVN_H_EXP),
        new("$H.MAXEXP", nNVN_H_MaxEXP),
        new("$H.HW", nNVN_H_HW),
        new("$H.MAXHW", nNVN_H_MaxHW),
        new("$H.BW", nNVN_H_BW),
        new("$H.MAXBW", nNVN_H_MaxBW),
        new("$H.WW", nNVN_H_WW),
        new("$H.MAXWW", nNVN_H_MaxWW),
        new("$H.NGLEVEL", nNVN_H_NGLevel),
        new("$H.NH", nNVN_H_NH),
        new("$H.MAXNH", nNVN_H_MaxNH),
        new("$H.NGEXP", nNVN_H_NGExp),
        new("$H.NGMAXEXP", nNVN_H_NGMaxExp),
        new("$H.PKPOINT", nNVN_H_PKPoint),
        new("$H.PKPOWER", nNVN_H_PKPower),
        new("$H.ELEMENT", nNVN_H_Element),
        new("$H.ELEMENT1", nNVN_H_Element1),
        new("$H.ELEMENT2", nNVN_H_Element2),
        new("$H.ELEMENT3", nNVN_H_Element3),
        new("$H.ELEMENT4", nNVN_H_Element4),
        new("$H.ELEMENT5", nNVN_H_Element5),
        new("$H.ELEMENT6", nNVN_H_Element6),
        new("$H.ELEMENT7", nNVN_H_Element7),
        new("$H.ELEMENT8", nNVN_H_Element8),
        new("$H.ELEMENT9", nNVN_H_Element9),
        new("$H.ELEMENT10", nNVN_H_Element10),
        new("$H.ELEMENT11", nNVN_H_Element11),
        new("$H.ELEMENT12", nNVN_H_Element12),
        new("$H.ELEMENT13", nNVN_H_Element13),
        new("$H.ELEMENT14", nNVN_H_Element14),
        new("$H.ELEMENT15", nNVN_H_Element15),
        new("$H.ELEMENT16", nNVN_H_Element16),
        new("$H.ELEMENT17", nNVN_H_Element17),
        new("$H.ELEMENT18", nNVN_H_Element18),
        new("$H.ELEMENT19", nNVN_H_Element19),
        new("$H.ELEMENT20", nNVN_H_Element20),
        new("$H.ELEMENT21", nNVN_H_Element21),
        new("$H.ELEMENT22", nNVN_H_Element22),
        new("$H.ELEMENT23", nNVN_H_Element23),
        new("$H.ELEMENT24", nNVN_H_Element24),
        new("$H.UNPARALYSISRATE", nNVN_H_UnParalysisRate),
        new("$H.UNMAGICSHIELDRATE", nNVN_H_UnMagicShieldRate),
        new("$H.UNREVIVALRATE", nNVN_H_UnRevivalRate),
        new("$H.UNPOSIONRATE", nNVN_H_UnPosionRate),
        new("$H.UNTAMMINGRATE", nNVN_H_UnTammingRate),
        new("$H.UNFIRECROSSRATE", nNVN_H_UnFirecrossRate),
        new("$H.UNFROZENRATE", nNVN_H_UnFrozenRate),
        new("$H.UNCOBWEBWINDINGRATE", nNVN_H_UnCobwebwindingRate),
        new("$H.UNFOREVERFROZENRATE", nNVN_H_UnForeverFrozenRate),
        new("$H.REVIVALTIME", nNVN_H_RevivalTime),
        new("$H.CURRRUSEMAGICID", nNVN_H_CurUseMagicId),
        new("$H.GETEXP", nNVN_H_GetExp),
        new("$H.SUCKDAMAGE", nNVN_H_SuckDamage),
        new("$H.CURRRTARGETNAME", nNVN_H_CurTargetName),
        new("$H.CURRRTARGETFULLNAME", nNVN_H_CurTargetFullName),
        new("$H.KILLMONNAME", nNVN_H_KillMonName),
        new("$H.KILLMONX", nNVN_H_KillMonX),
        new("$H.KILLMONY", nNVN_H_KillMonY),
        new("$H.ATTACKMONSTER_NAME", nNVN_H_AttackMonster_Name),
        new("$H.ATTACKMONSTER_X", nNVN_H_AttackMonster_X),
        new("$H.ATTACKMONSTER_Y", nNVN_H_AttackMonster_Y),
        new("$H.ATTACKMONSTER_HP", nNVN_H_AttackMonster_HP),
        new("$H.ATTACKMONSTER_MAXHP", nNVN_H_AttackMonster_MaxHP),
        new("$H.DRESS", nNVN_H_Dress),
        new("$H.WEAPON", nNVN_H_Weapon),
        new("$H.RIGHTHAND", nNVN_H_Righthand),
        new("$H.HELMET", nNVN_H_Helmet),
        new("$H.NECKLACE", nNVN_H_Necklace),
        new("$H.RING_R", nNVN_H_Ring_R),
        new("$H.RING_L", nNVN_H_Ring_L),
        new("$H.ARMRING_R", nNVN_H_Armring_R),
        new("$H.ARMRING_L", nNVN_H_Armring_L),
        new("$H.BUJUK", nNVN_H_Bujuk),
        new("$H.BELT", nNVN_H_Belt),
        new("$H.BOOTS", nNVN_H_Boots),
        new("$H.CHARM", nNVN_H_Charm),
        new("$H.HAT", nNVN_H_Hat),
        new("$H.DRUM", nNVN_H_Drum),
        new("$H.SHIELD", nNVN_H_Shield),
        new("$H.HORSE", nNVN_H_Horse),
        new("$H.JADE", nNVN_H_Jade),
        new("$H.FASHIONDRESS", nNVN_H_FashionDress),
        new("$H.FASHIONWEAPON", nNVN_H_FashionWeapon),
        new("$H.FASHIONNECKLACE", nNVN_H_FashionNecklace),
        new("$H.FASHIONHELMET", nNVN_H_FashionHelmet),
        new("$H.FASHIONARMRINGL", nNVN_H_FashionArmringL),
        new("$H.FASHIONARMRINGR", nNVN_H_FashionArmringR),
        new("$H.FASHIONRINGL", nNVN_H_FashionRingL),
        new("$H.FASHIONRINGR", nNVN_H_FashionRingR),
        new("$H.FASHIONRIGHTHAND", nNVN_H_FashionRighthand),
        new("$H.FASHIONBELT", nNVN_H_FashionBelt),
        new("$H.FASHIONBOOTS", nNVN_H_FashionBoots),
        new("$H.FASHIONCHARM", nNVN_H_FashionCharm),
        new("$H.JEWELRYITEM1", nNVN_H_JewelryItem1),
        new("$H.JEWELRYITEM2", nNVN_H_JewelryItem2),
        new("$H.JEWELRYITEM3", nNVN_H_JewelryItem3),
        new("$H.JEWELRYITEM4", nNVN_H_JewelryItem4),
        new("$H.JEWELRYITEM5", nNVN_H_JewelryItem5),
        new("$H.JEWELRYITEM6", nNVN_H_JewelryItem6),
        new("$H.GODBLESSITEM1", nNVN_H_GodBlessItem1),
        new("$H.GODBLESSITEM2", nNVN_H_GodBlessItem2),
        new("$H.GODBLESSITEM3", nNVN_H_GodBlessItem3),
        new("$H.GODBLESSITEM4", nNVN_H_GodBlessItem4),
        new("$H.GODBLESSITEM5", nNVN_H_GodBlessItem5),
        new("$H.GODBLESSITEM6", nNVN_H_GodBlessItem6),
        new("$H.GODBLESSITEM7", nNVN_H_GodBlessItem7),
        new("$H.GODBLESSITEM8", nNVN_H_GodBlessItem8),
        new("$H.GODBLESSITEM9", nNVN_H_GodBlessItem9),
        new("$H.GODBLESSITEM10", nNVN_H_GodBlessItem10),
        new("$H.GODBLESSITEM11", nNVN_H_GodBlessItem11),
        new("$H.GODBLESSITEM12", nNVN_H_GodBlessItem12),
        new("$H.G_DRESS", nNVN_H_G_Dress),
        new("$H.G_WEAPON", nNVN_H_G_Weapon),
        new("$H.G_RIGHTHAND", nNVN_H_G_Righthand),
        new("$H.G_HELMET", nNVN_H_G_Helmet),
        new("$H.G_NECKLACE", nNVN_H_G_Necklace),
        new("$H.G_RING_R", nNVN_H_G_Ring_R),
        new("$H.G_RING_L", nNVN_H_G_Ring_L),
        new("$H.G_ARMRING_R", nNVN_H_G_Armring_R),
        new("$H.G_ARMRING_L", nNVN_H_G_Armring_L),
        new("$H.G_BUJUK", nNVN_H_G_Bujuk),
        new("$H.G_BELT", nNVN_H_G_Belt),
        new("$H.G_BOOTS", nNVN_H_G_Boots),
        new("$H.G_CHARM", nNVN_H_G_Charm),
        new("$H.G_HAT", nNVN_H_G_Hat),
        new("$H.G_DRUM", nNVN_H_G_Drum),
        new("$H.G_SHIELD", nNVN_H_G_Shield),
        new("$H.G_HORSE", nNVN_H_G_Horse),
        new("$H.G_JADE", nNVN_H_G_Jade),
        new("$H.G_FASHIONDRESS", nNVN_H_G_FashionDress),
        new("$H.G_FASHIONWEAPON", nNVN_H_G_FashionWeapon),
        new("$H.G_FASHIONNECKLACE", nNVN_H_G_FashionNecklace),
        new("$H.G_FASHIONHELMET", nNVN_H_G_FashionHelmet),
        new("$H.G_FASHIONARMRINGL", nNVN_H_G_FashionArmringL),
        new("$H.G_FASHIONARMRINGR", nNVN_H_G_FashionArmringR),
        new("$H.G_FASHIONRINGL", nNVN_H_G_FashionRingL),
        new("$H.G_FASHIONRINGR", nNVN_H_G_FashionRingR),
        new("$H.G_FASHIONRIGHTHAND", nNVN_H_G_FashionRighthand),
        new("$H.G_FASHIONBELT", nNVN_H_G_FashionBelt),
        new("$H.G_FASHIONBOOTS", nNVN_H_G_FashionBoots),
        new("$H.G_FASHIONCHARM", nNVN_H_G_FashionCharm),
        new("$H.G_JEWELRYITEM1", nNVN_H_G_JewelryItem1),
        new("$H.G_JEWELRYITEM2", nNVN_H_G_JewelryItem2),
        new("$H.G_JEWELRYITEM3", nNVN_H_G_JewelryItem3),
        new("$H.G_JEWELRYITEM4", nNVN_H_G_JewelryItem4),
        new("$H.G_JEWELRYITEM5", nNVN_H_G_JewelryItem5),
        new("$H.G_JEWELRYITEM6", nNVN_H_G_JewelryItem6),
        new("$H.G_GODBLESSITEM1", nNVN_H_G_GodBlessItem1),
        new("$H.G_GODBLESSITEM2", nNVN_H_G_GodBlessItem2),
        new("$H.G_GODBLESSITEM3", nNVN_H_G_GodBlessItem3),
        new("$H.G_GODBLESSITEM4", nNVN_H_G_GodBlessItem4),
        new("$H.G_GODBLESSITEM5", nNVN_H_G_GodBlessItem5),
        new("$H.G_GODBLESSITEM6", nNVN_H_G_GodBlessItem6),
        new("$H.G_GODBLESSITEM7", nNVN_H_G_GodBlessItem7),
        new("$H.G_GODBLESSITEM8", nNVN_H_G_GodBlessItem8),
        new("$H.G_GODBLESSITEM9", nNVN_H_G_GodBlessItem9),
        new("$H.G_GODBLESSITEM10", nNVN_H_G_GodBlessItem10),
        new("$H.G_GODBLESSITEM11", nNVN_H_G_GodBlessItem11),
        new("$H.G_GODBLESSITEM12", nNVN_H_G_GodBlessItem12),
        new("$H.DROPINSURANCEITEMNAME", nNVN_H_DropInsuranceItemName),
        new("$H.DROPINSURANCEITEMCOUNT", nNVN_H_DropInsuranceItemCount),
        new("$H.DROPINSURANCEITEMCURRENCY", nNVN_H_DropInsuranceItemCurrency),
        new("$H.DROPINSURANCEITEMGOLD", nNVN_H_DropInsuranceItemGold),
        new("$H.LEARNMAGICID", NNVN_H_LearnMagicID),
        new("$H.NPCREBORNCOUNT", NNVN_H_NpcRebornCount),
        new("$H.TRIGGERNPCREBORNCOUNT", NNVN_H_TriggerNpcRebornCount),
        new("$H.NGADDPOWER", NNVN_H_NGAddPower),
        new("$H.NGDECPOWER", NNVN_H_NGDecPower),
        new("$H.EXPIREDITEMNAME", NNVN_H_EXPIREDITEMNAME),
        new("$H.UPGRADECOUNT", nNVN_H_UpgradeCount),
        new("$H.STRUCKHP", nNVN_H_StruckHP),
        new("$H.CURSLAVENAME", nNVN_H_CurSlaveName),
        new("$H.CURSLAVEFULLNAME", nNVN_H_CurSlaveFullName),
        new("$H.DIESLAVENAME", nNVN_H_DieSlaveName),
        new("$H.LOYALPOINT", nNVN_H_LoyalPoint),
        new("$H.UseItemFrom", nNVN_H_UseItemFrom),
        new("$H.UseItemMakeIndex", nNVN_H_UseItemMakeIndex),
        new("$H.UseItemName", nNVN_H_UseItemName),
        new("$H.BagItemMakeIndex", nNVN_H_BagItemMakeIndex),
        new("$H.BagItemName", nNVN_H_BagItemName),
        new("$H.G_UseItemName", nNVN_H_G_UseItemName),
        new("$H.G_BagItemName", nNVN_H_G_BagItemName),
        new("$H.COMBATPOWER", nNVN_H_CombatPower),
        new("$H.POWERRATE", nNVN_H_AttackHumPowerRate),
        new("$H.POWERRATETIME", nNVN_H_AttackHumPowerRateTime),
        new("$H.AttackMonPOWERRATE", nNVN_H_AttackMonPowerRate),
        new("$H.AttackMonPOWERRATETIME", nNVN_H_AttackMonPowerRateTime),
        new("$H.SlaveCount", nNVN_H_SlaveCount),
        new("$H.HumCloneCount", nNVN_H_HumCloneCount),
        new("$H.CurItemName", nNVN_H_CurItemName),
        new("$H.DamageValue", nNVN_H_DamageValue),
        new("$H.CURITEMMAKEINDEX", nNVN_H_CurrentItemMakeIndex),
        new("$H.CURITEMPOS", nNVN_H_CurrentItemPos),
        new("$H.G_CURITEMNAME", nNVN_H_G_CurrentItemName),
        new("$H.AttackMonster_NameEx", nNVN_H_AttackMonster_Name_Ex),
        new("$H.AttackMonster_MaxHPEx", nNVN_H_AttackMonster_MaxHP_Ex),
        new("$H.AttackMonster_HPEx", nNVN_H_AttackMonster_HP_Ex),
        new("$H.AttackMonster_XEx", nNVN_H_AttackMonster_X_Ex),
        new("$H.AttackMonster_YEx", nNVN_H_AttackMonster_Y_Ex),
        new("$HeroKiller", nNVN_H_Killer),
        new("$H.MagicID", nNVN_H_MagicID),
        new("$H.MagicName", nNVN_H_MagicName),
        new("$H.MagicTarget", nNVN_H_MagicTarget),
        new("$H.MagicTargetRace", nNVN_H_MagicTargetRace),
        new("$H.Luck", nNVN_H_LUCK),
        new("$H.ANGRYVALUE", nNVN_H_ANGRYVALUE),
        new("$H.BEADEXP", nNVN_H_BEADEXP),
        new("$H.CurTargetMasterName", nNVN_H_CurTargetMasterName),
        new("$H.Direction", nNVN_H_Direction),
        new("$Pet.X", nNVN_PET_X),
        new("$Pet.Y", nNVN_PET_Y),
        new("$Pet.HP", nNVN_PET_HP),
        new("$Pet.MaxHP", nNVN_PET_MAXHP),
        new("$Pet.MP", nNVN_PET_MP),
        new("$Pet.MaxMP", nNVN_PET_MAXMP),
        new("$Pet.CurTargetName", nNVN_PET_CURTARGETNAME),
        new("$Pet.CurTargetFullName", nNVN_PET_CURTARGETFULLNAME),
        new("$Pet.CurTargetX", nNVN_PET_CURTARGETX),
        new("$Pet.CurTargetY", nNVN_PET_CURTARGETY),
        new("$Pet.CurTargetHP", nNVN_PET_CURTARGETHP),
        new("$Pet.CurTargetMaxHP", nNVN_PET_CURTARGETMAXHP),
        new("$Pet.DamageValue", nNVN_PET_DAMAGEVALUE),
        new("$Pet.KillMonName", nNVN_PET_KILLMONNAME),
    ];

    public static IReadOnlyList<NpcCommonEntry> NpcVarNameList => Array.AsReadOnly(NpcVarNameListEntries);
    private static readonly IReadOnlyDictionary<string, int> NpcVarNameListLookup = BuildLookup(NpcVarNameListEntries);

    private static IReadOnlyDictionary<string, int> BuildLookup(IEnumerable<NpcCommonEntry> entries)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries) map.TryAdd(entry.Name, entry.Code);
        return new ReadOnlyDictionary<string, int>(map);
    }

    public static bool CheckLableNpcProcessCommand(string? label) => TryGetProcessCommandCode(label, out _);
    public static bool TryGetProcessCommandCode(string? label, out int code) => TryLookup(NpcProcessCommandLookup, label, out code);
    public static bool TryGetConditionCode(string? name, out int code) => TryLookup(CmdConditionListLookup, name, out code);
    public static bool TryGetActionCode(string? name, out int code) => TryLookup(CmdActionListLookup, name, out code);
    public static bool TryGetVariableCode(string? name, out int code) => TryLookup(NpcVarNameListLookup, name, out code);

    private static bool TryLookup(IReadOnlyDictionary<string, int> lookup, string? key, out int value)
    {
        if (key is not null) return lookup.TryGetValue(key, out value);
        value = default;
        return false;
    }
}
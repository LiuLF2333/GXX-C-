// C# port of RunGate-NewIOCP2/Grobal2_Ex.pas.
// Protocol constants and fixed-width records are retained for wire compatibility.
// Delphi short strings are represented as length-prefixed byte buffers; encoding is
// deliberately left to callers because the original ANSI code page is build-specific.
// Packed structs use Pack=1. Non-packed legacy records use natural .NET sequential layout.
// Grobal2_Ex is used by the legacy Win32 gateway; its Delphi Pointer is 32-bit.
using System;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

public static class Grobal2Ex
{
    // NEED_REGISTER=1, as configured by the original Delphi source.
    public const int CLIENT_ANTIPLUG = 1;
    public const int VERSION_TYPE = 2;
    public const int NEED_REGISTER = 1;
    public const int REGISTER_TEST = 0;
    public const int MultiThreadRunContext = 1;
    public const int RungateLEG_IOCP = 6;
    public const int DEFBLOCKSIZE = 22;
    public const uint RUN_GATE_MSG_CODE = 0xAABBCCDDU;
    public const int MAX_UPLOAD_PICKITEMS = 10000;
    public const int SG_CHECKCODEADDR = 1006;
    public const int GS_QUIT = 2000;
    public const int SG_FORMHANDLE = 1000;
    public const int SG_STARTNOW = 1001;
    public const int SG_STARTOK = 1002;
    public const int SG_ACTIVE = 1003;
    public const int CM_SENDSELLGAMEGOLDDALITEM = 102;
    public const int CM_QUERYUSERSHOPITEMS = 111;
    public const int CM_SEARCHSHOPITEMS = 113;
    public const int CM_SENDBUYUSERSHOPITEM = 124;
    public const int CM_HEROTAKEONITEM = 155;
    public const int CM_SENDUSERSPEEDING = 126;
    public const int CM_RUNGATE_SENDFILTERMSG = 174;
    public const int CM_AUTOEAT = 170;
    public const int CM_HEROEAT = 157;
    public const int CM_RUNGATE_HEARTBEAT = 500;
    public const int CM_TAKEONITEM = 1003;
    public const int CM_EAT = 1006;
    public const int CM_MERCHANTDLGSELECT = 1011;
    public const int CM_LOGINNOTICEOK = 1018;
    public const int CM_GUILDUPDATENOTICE = 1040;
    public const int CM_GUILDUPDATERANKINFO = 1041;
    public const int CM_113HIT = 3113;
    public const int CM_115HIT = 3115;
    public const int CM_CLIENTDATAFILE = 5120;
    public const int CM_RUNGATE_CHECK_INFO = 5249;
    public const int CM_SENDPROCESS_LIST = 5250;
    public const int CM_SENDSCREENSHOT_GAME = 5251;
    public const int CM_SENDSCREENSHOT = 5252;
    public const int CM_ANTIPLUG_LOAD = 5255;
    public const int CM_RECVRUNGATE_CHECKCODE = 5257;
    public const int CM_DISABLECONNECT = 5266;
    public const int CM_RUNGATEDOOR = 5267;
    public const int CM_TradingBUYITEM = 5277;
    public const int CM_TradingSELLITEMS = 5278;
    public const int CM_PLUGINCONFIG = 5000;
    public const int CM_GETRUNGATEVERIFYCODE = 5268;
    public const int CM_CHECKRUNGATEVERIFYCODE = 5269;
    public const int CM_SENDUSERVERIFYFAIL = 5270;
    public const int CM_SENDCHECKPLUGIN = 5274;
    public const int CM_IOCP_SENDSCREENSHOT_GAME = 5300;
    public const int CM_IOCP_SENDSCREENSHOT = 5301;
    public const int CM_IOCP_SENDPROCESS_LIST = 5302;
    public const int CM_IOCP_SENDPROCESS_LIST2 = 5303;
    public const int CM_IOCP_SENDDIR_LIST = 5304;
    public const int CM_IOCP_RESPONSE_FILE = 5305;
    public const int CM_IOCP_APPEXIT = 5306;
    public const int CM_IOCP_ANTIPLUG_CRC = 5307;
    public const int CM_IOCP_RESPONSE_FILE2 = 5310;
    public const int CM_REQUEST_UPDATE_DLL = 5321;
    public const int CM_UPDATE_RECV = 5322;
    public const int CM_IOCP_PLUG_LOAD_FAIL = 5323;
    public const int CM_UPLOAD_PICK_ITMES = 5333;
    public const int CM_CUSTOM_HIT001 = 6000;
    public const int SM_NEWMAP = 51;
    public const int SM_NEWLINEMESSAGE = 96;
    public const int SM_SUPERMOVEMESSAGE = 97;
    public const int SM_SCREENMESSAGE = 98;
    public const int SM_MOVEMESSAGE = 99;
    public const int SM_SYSMESSAGE = 100;
    public const int SM_ACTION_RET = 110;
    public const int SM_RUNGATE_HEARTBEAT = 112;
    public const int SM_MENU_OK = 767;
    public const int SM_CHANGESPEED = 1369;
    public const int SM_LOCK_USER = 8956;
    public const int SM_MAGICFIRE_FAIL = 639;
    public const int SM_TOPCHATBOARDMESSAGE = 1182;
    public const int SM_HEROABILITY = 1466;
    public const int SM_ADDMAGIC = 210;
    public const int SM_SENDMYMAGIC = 211;
    public const int SM_ADDITEM = 200;
    public const int SM_BAGITEMS = 201;
    public const int SM_DELITEM = 202;
    public const int SM_DROPITEM_SUCCESS = 600;
    public const int SM_DELITEMS = 709;
    public const int SM_TAKEON_FAIL = 616;
    public const int SM_EAT_OK = 635;
    public const int SM_AUTOEAT_OK = 1511;
    public const int SM_AUTOEAT_FAIL = 1512;
    public const int SM_HEROTAKEON_FAIL = 1474;
    public const int SM_HEROEAT_OK = 1477;
    public const int SM_HEROAUTOEAT_OK = 1513;
    public const int SM_HEROBAGITEMS = 1468;
    public const int SM_HEROADDITEM = 1471;
    public const int SM_HERODELITEM = 1472;
    public const int SM_HERODELITEMS = 1492;
    public const int SM_HERODROPITEM_SUCCESS = 1484;
    public const int SM_MASTERBAGTOHEROBAG_OK = 1458;
    public const int SM_HEROBAGTOMASTERBAG_OK = 1460;
    public const int SM_CHECK_RUNGATE1 = 5008;
    public const int SM_SENDDROPITEMEFFECTLIST = 8974;
    public const int SM_SENDDROPITEMEFFECTLIST_CACHE = 10117;
    public const int SM_CHECK_RUNGATE2 = 5040;
    public const int SM_ITEMEAT_CDTIME = 10270;
    public const int SM_RUNGATE_VERIFYCODE = 10271;
    public const int SM_RUNGATE_VERIFYCODE_CHECK_RET = 10272;
    public const int SM_RUNGATE_SPEED_INTERVALS = 10277;
    public const int SM_RUNGATE_DISABLE_LOGIN = 10278;
    public const int SM_ANTIPLUGSTREAM_2 = 10317;
    public const int SM_IOCP_ANTIPLUGSTREAM_CACHE_2 = 10318;
    public const int SM_CONTINUEANTIPLUGSTREAM_2 = 10319;
    public const int SM_IOCP_GETSCREENSHOT_GAME = 10400;
    public const int SM_IOCP_GETSCREENSHOT = 10401;
    public const int SM_IOCP_GETPROCESS_LIST = 10402;
    public const int SM_IOCP_GETDIR_LIST = 10403;
    public const int SM_IOCP_REQUEST_FILE = 10404;
    public const int SM_IOCP_GETPROCESS_LIST2 = 10405;
    public const int SM_ANTIPLUGSTREAM_IOCP2 = 10423;
    public const int SM_IOCP_ANTIPLUGSTREAM_CACHE_IOCP2 = 10424;
    public const int SM_CONTINUEANTIPLUGSTREAM_IOCP2 = 10425;
    public const int SM_IOCP_ANTIPLUG_UNLOAD_IOCP2 = 10426;
    public const int SM_RESPONSE_UPDATE_DLL = 10603;
    public const int SM_ENABLE_UPLOAD_PICKITEMS = 10619;
    public const int SM_SOFT_DELAY_EXIT = 10626;
    public const int SM_SOFT_EXIT = 10627;
    public const int MAP_NAME_LEN = 30;
    public const int ACTOR_NAME_LEN = 14;
    public const int ITEM_NAME_LEN = 60;
    public const int MAX_FLUTE_COUNT = 8;
    public const int ITEM_PROP_COUNT = 20;
    public const int ITEM_PROP_VALUES_COUNT = 3;
    public const int CUSTOM_MAGIC_COUNT = 300;
    public const int GM_OPEN = 1;
    public const int GM_CLOSE = 2;
    public const int GM_CHECKSERVER = 3;
    public const int GM_CHECKCLIENT = 4;
    public const int GM_SERVERUSERINDEX = 6;
    public const int GM_RECEIVE_OK = 7;
    public const int GM_CLOSECONNECT = 8;
    public const int GM_DELAY_CLOSE = 20;
    public const int GM_DATA = 5;
    public const int GM_COMPDATA = 9;
    public const int GM_KICK = 10;
    public const int GM_DATA_CACHE = 11;
    public const int GM_NO_CERTIFICATION = 12;
    public const int GM_FULL_SERVICE_MSG = 13;
    public const int GM_RANDOM_DATA = 14;
    public const int GM_RUN_GATE_VER = 15;
    public const int GM_RUN_GATE_MAGICS = 16;
    public const int CM_QUERYBAGITEMS = 81;
    public const int CM_CHALLENGETRY = 129;
    public const int CM_SOFTCLOSE = 1009;
    public const int CM_DEALTRY = 1025;
    public const int CM_SAY = 3030;
    public const int CM_SPELL = 3017;
    public const int CM_TURN = 3010;
    public const int CM_WALK = 3011;
    public const int CM_SITDOWN = 3012;
    public const int CM_RUN = 3013;
    public const int CM_HIT = 3014;
    public const int CM_HEAVYHIT = 3015;
    public const int CM_BIGHIT = 3016;
    public const int CM_POWERHIT = 3018;
    public const int CM_LONGHIT = 3019;
    public const int CM_WIDEHIT = 3024;
    public const int CM_FIREHIT = 3025;
    public const int CM_CRSHIT = 3036;
    public const int CM_TWNHIT = 3037;
    public const int CM_43HIT = 3043;
    public const int CM_SWORDHIT = 3056;
    public const int CM_66HIT = 3066;
    public const int CM_66HIT1 = 3166;
    public const int CM_101HIT = 3101;
    public const int CM_102HIT = 3102;
    public const int CM_103HIT = 3103;
    public const int CM_DROPITEM = 1000;
    public const int CM_PICKUP = 1001;
    public const int SM_LOGON = 50;
    public const int SM_ABILITY = 52;
    public const int SM_WHISPER = 103;
    public const int SM_CHANGEMAP = 634;
    public const int SM_EAT_FAIL = 636;
    public const int SM_HEROEAT_FAIL = 1478;
    public const int SM_SENDNOTICE = 658;
    public const int SM_EFFECTIMAGELIST = 1353;
    public const int SM_SPECIALCMD = 1396;
    public const int SM_PLUGFILE = 1454;
    public const int SM_MODULEMD5 = 1455;
    public const int SM_BLACKMODULEMD5 = 1456;
    public const int SM_STDITEMLIST = 1520;
    public const int SM_SENDFILTERITEMLIST = 1506;
    public const int SM_SENDITEMDESCLIST = 1507;
    public const int SM_SENDTZITEMDESCLIST = 1508;
    public const int SM_SERVERCONFIG = 5007;
    public const int SM_SENDCUSTOMMONSTERCONFIG = 8945;
    public const int SM_SENDCUSTOMMAGICCONFIG = 8970;
    public const int SM_SENDCUSTOMNPCCONFIG = 8972;
    public const int SM_SENDITEMDESCTOPLIST = 8973;
    public const int SM_SENDRUNGATE_CHECKCODE = 9190;
    public const int SM_MODULEMD5_CACHE = 10104;
    public const int SM_SENDCUSTOMMONSTERCONFIG_CACHE = 10105;
    public const int SM_STDITEMLIST_CACHE = 10106;
    public const int SM_SENDITEMDESCLIST_CACHE = 10107;
    public const int SM_SENDTZITEMDESCLIST_CACHE = 10108;
    public const int SM_SENDFILTERITEMLIST_CACHE = 10109;
    public const int SM_EFFECTIMAGELIST_CACHE = 10110;
    public const int SM_SPECIALCMD_CACHE = 10111;
    public const int SM_SENDCUSTOMMAGICCONFIG_CACHE = 10112;
    public const int SM_PLUGFILE_CACHE = 10113;
    public const int SM_SERVERCONFIG_CACHE = 10114;
    public const int SM_SENDCUSTOMNPCCONFIG_CACHE = 10115;
    public const int SM_SENDITEMDESCTOPLIST_CACHE = 10116;
    public const int SM_GETPROCESS_LIST = 10238;
    public const int SM_GETSCREENSHOT_GAME = 10239;
    public const int SM_GETSCREENSHOT = 10240;
    public const int SM_PROCESSBLACKLIST = 10269;
    public const int LOG_PLUG_DATA = 0;
    public static uint RUNGATECODE = 0xAA55AA55U;
    public static uint RUNGATECODEX = 0xAA9AAA9AU;
}

public enum TBaseAction : byte { baOther, baHit, baSpell, baWalk, baRun, baTurn, baCutMeat }
public enum TMagicAttr : byte { mtHum, mtHero, mtContinuous, mtDefense, mtAttack }
public enum TItemFormType : byte { ifUnknow, ifGM, ifScript, ifShopBuy, ifMonDrop, ifSysGive, ifMine, ifBoxGive, ifButchItem, ifCaptureMon }

[StructLayout(LayoutKind.Sequential)]
public struct TDefaultMessage { public long Recog; public ushort Ident, Param, Tag, Series; }
[StructLayout(LayoutKind.Sequential)]
public struct TM2MsgHeader { public uint dwCode; public int nSocket; public ushort wGSocketIdx, wIdent; public uint wUserListIndex; public int nLength; }
[StructLayout(LayoutKind.Sequential)]
public struct TRungateMsgHeader { public uint Code, DataLen; public TDefaultMessage Msg; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public struct TCheckDBMsgHeader { public ushort wIndent, wData; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public struct TRungateVerifyHeader { public uint dwCode, dwCmd, nLength; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
// Delphi 10.3 Unicode Char occupies two bytes inside these packed records.
public unsafe struct TRungateVerifyData { public uint Key; public fixed ushort IP[15]; public fixed uint HWID[8]; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TRungateVerifyData_New { public uint Key; public fixed ushort IP[15]; public fixed uint HWID[8]; public uint UpdateDate, Version; }

// Pascal ShortString[N] occupies N+1 bytes: one length byte followed by payload.
[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TPluginFileHeader { public uint PluginFlag1, PluginFlag2, PluginFlag3, PluginFlag4; public int PluginID, PluginType; public fixed byte Reserved[3]; public fixed byte PluginName[41]; public fixed byte Reserved2[3]; public fixed byte UserDevOrganization[41]; public int PluginVersion; public uint PluginCRC; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TMagic_C { public TMagicAttr MagicAttr; public ushort wMagicId; public fixed byte sMagicName[61]; public byte btEffectType, btEffect; public ushort wSpell; public fixed int MaxTrain[16]; public byte btTrainLv; public uint dwMagicDelayTime; public ushort wDefSpell; public int CanUpgrade, MaxUpgradeLevel; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public struct TClientMagic { public ushort Key; public byte Level, NewLevel; public int CurTrain; public TMagic_C Def; public uint dwInterval, dwRealInterval, dwLastUseTick; }

[StructLayout(LayoutKind.Sequential, Pack=1)]
public struct TStdItemEffect { public short FileIndex; public ushort ImageStart; public byte ImageCount, IsDrawCenter, IsDrawNoBlend, IsDrawBelow; public short OffsetX, OffsetY; public ushort Time; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TStdItem { public fixed byte Name[61]; public fixed byte DBName[61]; public byte StdMode; public ushort Shape; public byte Weight; public ushort AniCount; public int Source; public byte Reserved, NeedIdentify; public ushort Looks, DuraMax, Reserved1; public int HP, MP, AC1, AC2, MAC1, MAC2, DC1, DC2, MC1, MC2, SC1, SC2, Need, NeedLevel, Price; public ushort OverLap; public byte Color; public int Stock, Light, Horse, Expand1, Expand2, Expand3, Expand4, Expand5; public fixed ushort Elements[21]; public int InsuranceCurrency, InsuranceGold; public TStdItemEffect BagEffect, BodyEffect; public uint Effect; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TUserItemProgress { public byte boOpen, btNameColor, btCount, btShowType; public ushort wMax, wValue, wLevel; public fixed byte sName[32]; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TCustomProperty { public byte btColor, btBindType, btShowFlag, boPercent; public fixed int nValues[3]; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TUserItemProperty { public fixed byte sText[129]; public byte btTextColor; public TCustomProperty20 Properties; }

// A fixed-layout property collection that can be embedded by-value in wire structures.
[StructLayout(LayoutKind.Sequential, Pack=1)]
public struct TCustomProperty20
{
    public TCustomProperty P0, P1, P2, P3, P4, P5, P6, P7, P8, P9;
    public TCustomProperty P10, P11, P12, P13, P14, P15, P16, P17, P18, P19;
}
[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TUserItemFrom { public TItemFormType ItemForm; public fixed byte sMapName[31]; public fixed byte sMonName[41]; public fixed byte sMakerName[15]; public double DateTime; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TClientItem { public TStdItem s; public int MakeIndex; public ushort Dura, DuraMax; public byte IsBind, btFluteCount, btUpgradeCount, btHeroM2Light; public fixed int btValue[14]; public fixed ushort NewValue[30]; public fixed ushort wFlute[8]; public fixed byte Progress[2 * 42]; public TUserItemProperty CustomProperty; public TUserItemFrom ItemFrom; public int wInsuranceCount; }

[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TOStdItem { public fixed byte Name[15]; public byte StdMode, Shape, Weight, AniCount; public sbyte Source; public byte Reserved, NeedIdentify; public ushort Looks, DuraMax, AC, MAC, DC, MC, SC; public byte Need, NeedLevel; public ushort w26; public int Price; }
[StructLayout(LayoutKind.Sequential)]
public struct TOClientItem { public TOStdItem s; public int MakeIndex; public ushort Dura, DuraMax; }

[StructLayout(LayoutKind.Sequential, Pack=1)]
public struct TServerMessageFlag { public ushort gmData, gmKick, gmCompData, gmDataCache, gmNoCertification, gmFullServiceMsg; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public struct TServerMessageClientFlag
{
    public ushort smModuleMD5, smBlackModuleMd5, smStdItemList, smSendItemDescList, smSendTZItemDescList;
    public ushort smSendFilterItemList, smEffectImageList, smSpecialCmd, smSendCustomMagicConfig, smPlugFile;
    public ushort smServerConfig, smSendCustomNpcConfig, smSendItemDescTopList, smSendCustomMonsterConfig;
    public ushort smModuleMd5Cache, smSendCustomMonsterConfigCache, smStdItemListCache, smSendItemDescListCache;
    public ushort smSendTZItemDescListCache, smSendFilterItemListCache, smEffectImageListCache, smSpecialCmdCache;
    public ushort smSendCustomMagicConfigCache, smPlugFileCache, smServerConfigCache, smSendCustomNpcConfigCache;
    public ushort smSendItemDescTopListCache;
    public ushort smLogon, smAbility, smWhisper, smChangeMap, smEatFail, smSendNotice, smHeroEatFail;
    public ushort smProcessBlacklist;
}
[StructLayout(LayoutKind.Sequential, Pack=1)]
public struct TClientMessageFlag
{
    public ushort cmSoftClose, cmSay, cmQueryBagItems, cmDealTry, cmChallengeTry, cmSpell;
    public ushort cmWalk, cmRun, cmTurn, cmSitdown, cmDropItem, cmPickUp;
    public ushort cmHit, cmHeavyHit, cmBigHit, cmPowerHit, cmLongHit, cmWideHit, cmFireHit, cmCrsHit;
    public ushort cmTwnHit, cm43HIT, cmSwordHit, cm66HIT, cm66HIT1, cm101HIT, cm102HIT, cm103HIT;
    public ushort cmCustomHit1, cmCustomHit100;
}
[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TLicenseDataInfo { public uint KeyVersion; public fixed uint Reseved[10]; public fixed byte Key[8]; public TServerMessageClientFlag SrvMsgClientFlag; public fixed uint RandomCode1Arr[20]; public uint SrvMsgClientFlagCRC, SrvMsgClientFlagCRC_Enc; public int KeyLastDay; }
[StructLayout(LayoutKind.Sequential, Pack=1)]
public unsafe struct TRemoteKeyDataInfo { public fixed uint RandomCode1Arr[20]; public long TimeLeft; public TServerMessageFlag SrvMsgFlag; public uint SrvMsgFlagCRC; public TClientMessageFlag ClientMsgFlag; public uint ClientMsgFlagCRC; }

/// <summary>Helpers for validating unmanaged sizes before exchanging legacy records.</summary>
public static class Grobal2ExLayout
{
    public static int SizeOf<T>() where T : struct => Marshal.SizeOf<T>();
}

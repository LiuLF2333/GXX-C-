// C# contract port of Client-HGE/GameConfig/Common/GameConfigDlg.pas.
// The Delphi unit declares the shared item/configuration types and the abstract API
// implemented by the concrete Mir and JSY dialogs. Their VCL/HGE behavior remains
// in the concrete dialog ports and host adapters.

using System;
using GameOfGeeM2.CSharp.ClientHge;

namespace GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;

public enum TConfigDlgType : byte
{
    ptDefault = 0,
    ptJSY = 1
}

public enum TItemType : byte
{
    i_All = 0,
    i_Other = 1,
    i_HPMPDurg = 2,
    i_Dress = 3,
    i_Weapon = 4,
    i_Jewelry = 5,
    i_Decoration = 6,
    i_Decorate = 7,
    i_diy = 8
}

/// <summary>Stable ordinal mapping of the Delphi TConfigChecked enum used by client flags.</summary>
public enum TConfigChecked : byte
{
    ckShowHPLabel = 0,
    ckShowNumberLable = 1,
    ckShowJobAndLevel = 2,
    ckFilterExp = 3,
    ckShowGreenHint = 4,
    ckShowUserName = 5,
    ckOnlyShowCharName = 6,
    ckShowMoveLable = 7,
    ckAutoPickUpItem = 8,
    ckNoCaton = 9,
    ckSimpleShowHumanWeapon = 10,
    ckDisableSelfStruck = 11,
    ckSpeedSlow = 12,
    ckMagicLock = 13,
    ckPickUpAll = 14,
    ckAutoOrderItem = 15,
    ckAutoCloseGroup = 16,
    ckDuraWarning = 17,
    ckNotNeedShift = 18,
    ckShiftSwitch = 19,
    ckHideGhost = 20,
    ckHideHumEffect = 21,
    ckHideWeaponEffect = 22,
    ckShowMapDesc = 23,
    ckShowHighlightHPLabel = 24,
    ckAutoHideMode = 25,
    ckSmart113Hit = 26,
    ckHumAutoShield = 27,
    ckHumStruckShield = 28,
    ckSmartLongHit = 29,
    ckSmartPosLongHit = 30,
    ckSmartWalkLongHit = 31,
    ckSmartWideHit = 32,
    ckSmartFireHit = 33,
    ckSmartSwordHit = 34,
    ckSmartCrsHit = 35,
    ckSmartTwnHit = 36,
    ckBGMusic = 37,
    ckRepeatBGMusic = 38,
    ckShowMonName = 39,
    ckShowNGLabel = 40,
    ckNotParaly = 41,
    ckHumManuallySnowWind = 42,
    ckHumManuallyFireBoom = 43,
    ckHumShootLightenLockTarget = 44,
    ckHumManuallyMeteorShower = 45,
    ckAutoCHangePoison = 46,
    ckParam9 = 47,
    ckSmart66Hit = 48,
    ckHeroAutoShield = 49,
    ckAssistantHeroAutoShield = 50,
    ckParam10 = 51,
    ckParam11 = 52,
    ckSceneShake = 53,
    ckShowNpcName = 54,
    ckShowNpcHPLabel = 55,
    ckHideTitle = 56,
    ckAutoOpenSpell = 57,
    ckDisableChartMemoSize = 58,
    ckItemCompare = 59,
    ckVolume = 60,
    ckContinueButchItem = 61,
    ckDisableDeal = 62,
    ckShowUpdateStatus = 63,
    ckSimpleShowActor = 64,
    ckShowFashion = 65,
    ckHumManuallyMove10Attack = 66,
    ckSimpleShowHumanDress = 67,
    ckHideItemEffect = 68,
    ckAutoGroupAttack = 69,
    ckAutoGroupNoAttackMon = 70,
    ckBagFastItemCompare = 71,
    ckHumManuallyFire = 72,
    ckShowHPUnit = 73,
    ckShowTargetAperture = 74,
    ckShowNewGroupInfo = 75,
    ckSimpleShowBB = 76,
    ckSmartCustomHit1 = 77,
    ckSmartCustomHit2 = 78,
    ckSmartCustomHit3 = 79,
    ckSmartCustomHit4 = 80,
    ckSmartCustomHit5 = 81,
    ckSmartCustomHit6 = 82,
    ckSmartCustomHit7 = 83,
    ckSmartCustomHit8 = 84,
    ckHumManuallyCustomHit1 = 85,
    ckHumManuallyCustomHit2 = 86,
    ckHumManuallyCustomHit3 = 87,
    ckHumManuallyCustomHit4 = 88,
    ckHumManuallyCustomHit5 = 89,
    ckShowValueItemEffect = 90,
    ckAutoContinueAttack = 91,
    ckHideActorIcons = 92,
    ckHideMonsterIcons = 93,
    ckDimFireEffect = 94,
    ckAutoDetourPath = 95,
    ckParam12 = 96,
    ckParam13 = 97,
    ckParam14 = 98,
    ckParam15 = 99,
    ckParam16 = 100,
    ckParam17 = 101,
    ckParam18 = 102,
    ckParam19 = 103,
    ckParam20 = 104,
    ckUseSuperMedica = 105,
    ckAutoUseMagic = 106,
    ckHeroAutoReCallSlave = 107,
    ckUseKeyBoard = 108,
    ckShowRadarPlayer = 109,
    ckShowRadarActor = 110,
    ckShowRadarNpc = 111,
    ckShowRadarAttackNpc = 112,
    ckNearHint = 113,
    ckAutoLock = 114,
    ckColorShow = 115,
    ckSpecialQuickFlashing = 116,
    ckBlacklistHit = 117,
    ckFriendHit = 118,
    ckAutoDownHorse = 119,
    ckHeroContinuousNoHitMon = 120,
    ckGJ_NoRedPoison = 121,
    ckGJ_NoBluePoison = 122,
    ckGJ_PlayAttack = 123,
    ckGJ_NotRushMon = 124,
    ckGJ_NoDuFu = 125,
    ckGJ_BagFull = 126,
    ckGJ_AutoPickup = 127,
    ckGJ_LimitScreen = 128,
    ckGJ_GroupAttack = 129,
    ckGJ_DFStopAvoid = 130,
    ckHideBigHPProgress = 131,
    ckHeroShowNumberState = 132,
    ckObjectHintEffect = 133
}

/// <summary>Mutable view row shared with the configuration dialog's item list.</summary>
public sealed class TShowItem
{
    public bool boHintMsg { get; set; }
    public bool boPickup { get; set; }
    public bool boShowName { get; set; }
    public bool boShowSpecial { get; set; }
    public bool boAutoMove { get; set; }
    public TItemType ItemType { get; set; }
    public string sItemName { get; set; } = string.Empty;
    public string sItemType { get; set; } = string.Empty;
    public bool boFromSystem { get; set; }
}

/// <summary>
/// Opaque packed client-config bytes passed to LoadClientConfig. The common record is
/// declared in the separate Common/Grobal2 unit and is deliberately not redefined here.
/// </summary>
public readonly record struct TClientConfigPayload(ReadOnlyMemory<byte> PackedBytes);

/// <summary>
/// Shared abstract contract for the JSY and Mir client configuration dialogs. Concrete
/// implementations own their UI and game-specific behavior; this class preserves the
/// Delphi unit's common API without supplying behavior-free implementations.
/// </summary>
public abstract class TGameConfigObject
{
    public abstract TConfigDlgType GetDialogType();
    public abstract bool GetConfigChecked(TConfigChecked index);
    public abstract void SetConfigChecked(TConfigChecked index, bool value);
    public abstract bool GetVisible();
    public abstract void SetVisible(bool value);
    public abstract bool GetEnabled();
    public abstract void SetEnabled(bool value);
    public abstract bool GetProtectEnabled();
    public abstract void SetProtectEnabled(bool value);
    public abstract void Open();
    public abstract void Close();

    public abstract void LoadConfig(string charName);
    public abstract void Initialize(nint handle, byte screenMode, ClientGameVersion clientVersion, bool windowMode);
    public abstract void FinalizeDialog();
    public abstract void Logon(string serverName);
    public abstract void Logout();
    public abstract bool FormKeyDown(ref ushort key, ShiftState shift);
    public abstract bool FormKeyPress(ref char key);
    public abstract void RefreshMySelfAbil();
    public abstract void RefreshMyHeroAbil();
    public abstract void RefreshMySelfMagicList();
    public abstract void RefreshMyHeroMagicList();
    public abstract void RefreshUnBindItemList();
    public abstract void RefKeyboardConfig();
    public abstract void Struck(object actor, int hp, int maxHp);
    public abstract void HealthChange(object actor, int hp, int mp, int maxHp);
    public abstract void LoadClientConfig(TClientConfigPayload clientConfig);
    public abstract void Run();
    public abstract void RefActorList();
    public abstract bool CanFilterExp(uint exp);
    public abstract TShowItem? GetShowItem(string itemName);
    public abstract bool FindShowItem(string itemName);
    public abstract bool FindHintItem(string itemName);
    public abstract bool FindPickItem(string itemName);
    public abstract void HintItem(string itemName, int x, int y);
    public abstract void ClearShowItem();
    public abstract void RefShowItem();
    public abstract void AddToBossList(string name);
    public abstract void RemoveFromBossList(string name);
    public abstract void AddOrRemoveBossList(string name);

    public TConfigDlgType ConfigDlgType => GetDialogType();
    public bool Visible { get => GetVisible(); set => SetVisible(value); }
    public bool Enabled { get => GetEnabled(); set => SetEnabled(value); }
    public bool ProtectEnabled { get => GetProtectEnabled(); set => SetProtectEnabled(value); }

    public bool this[TConfigChecked index]
    {
        get => GetConfigChecked(index);
        set => SetConfigChecked(index, value);
    }
}

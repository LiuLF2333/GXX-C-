namespace GameOfGeeM2.CSharp.ClientHge
{
    public enum ClientGameVersion { Cv176, Cv185, CvHero, CvSerial, CvMirSequel, CvMirNewUi205, Other }
}

namespace GameOfGeeM2.CSharp.ClientHge.GameConfig.Common
{
    public enum TConfigDlgType : byte { ptDefault, ptJSY }
    public enum TItemType : byte { i_All, i_Other, i_HPMPDurg, i_Dress, i_Weapon, i_Jewelry, i_Decoration, i_Decorate, i_diy }
    public enum TConfigChecked : byte
    {
        ckShowHPLabel, ckShowNumberLable, ckShowJobAndLevel, ckFilterExp, ckShowGreenHint, ckShowUserName, ckOnlyShowCharName, ckShowMoveLable, ckAutoPickUpItem, ckNoCaton,
        ckSimpleShowHumanWeapon, ckDisableSelfStruck, ckSpeedSlow, ckMagicLock, ckPickUpAll, ckAutoOrderItem, ckAutoCloseGroup, ckDuraWarning, ckNotNeedShift, ckShiftSwitch,
        ckHideGhost, ckHideHumEffect, ckHideWeaponEffect, ckShowMapDesc, ckShowHighlightHPLabel, ckAutoHideMode, ckSmart113Hit, ckHumAutoShield, ckHumStruckShield, ckSmartLongHit,
        ckSmartPosLongHit, ckSmartWalkLongHit, ckSmartWideHit, ckSmartFireHit, ckSmartSwordHit, ckSmartCrsHit, ckSmartTwnHit, ckBGMusic, ckRepeatBGMusic, ckShowMonName, ckShowNGLabel,
        ckNotParaly, ckHumManuallySnowWind, ckHumManuallyFireBoom, ckHumShootLightenLockTarget, ckHumManuallyMeteorShower, ckAutoCHangePoison, ckParam9, ckSmart66Hit, ckHeroAutoShield,
        ckAssistantHeroAutoShield, ckParam10, ckParam11, ckSceneShake, ckShowNpcName, ckShowNpcHPLabel, ckHideTitle, ckAutoOpenSpell, ckDisableChartMemoSize, ckItemCompare, ckVolume,
        ckContinueButchItem, ckDisableDeal, ckShowUpdateStatus, ckSimpleShowActor, ckShowFashion, ckHumManuallyMove10Attack, ckSimpleShowHumanDress, ckHideItemEffect, ckAutoGroupAttack,
        ckAutoGroupNoAttackMon, ckBagFastItemCompare, ckHumManuallyFire, ckShowHPUnit, ckShowTargetAperture, ckShowNewGroupInfo, ckSimpleShowBB, ckSmartCustomHit1, ckSmartCustomHit2,
        ckSmartCustomHit3, ckSmartCustomHit4, ckSmartCustomHit5, ckSmartCustomHit6, ckSmartCustomHit7, ckSmartCustomHit8, ckHumManuallyCustomHit1, ckHumManuallyCustomHit2,
        ckHumManuallyCustomHit3, ckHumManuallyCustomHit4, ckHumManuallyCustomHit5, ckShowValueItemEffect, ckAutoContinueAttack, ckHideActorIcons, ckHideMonsterIcons, ckDimFireEffect,
        ckAutoDetourPath, ckParam12, ckParam13, ckParam14, ckParam15, ckParam16, ckParam17, ckParam18, ckParam19, ckParam20, ckUseSuperMedica, ckAutoUseMagic, ckHeroAutoReCallSlave,
        ckUseKeyBoard, ckShowRadarPlayer, ckShowRadarActor, ckShowRadarNpc, ckShowRadarAttackNpc, ckNearHint, ckAutoLock, ckColorShow, ckSpecialQuickFlashing, ckBlacklistHit, ckFriendHit,
        ckAutoDownHorse, ckHeroContinuousNoHitMon, ckGJ_NoRedPoison, ckGJ_NoBluePoison, ckGJ_PlayAttack, ckGJ_NotRushMon, ckGJ_NoDuFu, ckGJ_BagFull, ckGJ_AutoPickup,
        ckGJ_LimitScreen, ckGJ_GroupAttack, ckGJ_DFStopAvoid, ckHideBigHPProgress, ckHeroShowNumberState, ckObjectHintEffect
    }
    public sealed class TShowItem { public bool boHintMsg {get;set;} public bool boPickup {get;set;} public bool boShowName {get;set;} public TItemType ItemType {get;set;} public string sItemName {get;set;} = ""; }
}

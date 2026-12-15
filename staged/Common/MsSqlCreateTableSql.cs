// Generated from Common/MsSqlCreateTableSql.pas; preserve its SQL text and CRLF line breaks.
namespace GameOfGeeM2.CSharp.Common;

/// <summary>Microsoft SQL Server schema/version text ported verbatim from the Delphi source.</summary>
public static class MsSqlCreateTableSql
{
    private const string LineBreak = "\r\n";
    public const string MSSQL_DBVERSION =
        "20180719";

    public const string MSSQL_CEATE_DB_CONSTANT =
        "if object_id('db_constant', 'u') is null " +
        LineBreak +
        "CREATE TABLE db_constant(" +
        LineBreak +
        "  ConstName varchar(30) NOT NULL," +
        LineBreak +
        "  ConstValue INT," +
        LineBreak +
        "  PRIMARY KEY (ConstName) " +
        LineBreak +
        ");";

    public const string MSSQL_CREATE_ACCOUNT_TABLES =
        "if object_id('Account', 'u') is not null drop table Account;" +
        LineBreak +
        "CREATE TABLE Account  (" +
        LineBreak +
        "  Account varchar(10) NOT NULL," +
        LineBreak +
        "  Password varchar(10) NOT NULL," +
        LineBreak +
        "  UserName varchar(20) NOT NULL," +
        LineBreak +
        "  Disable INT DEFAULT 0," +
        LineBreak +
        "  IDCard varchar(18)," +
        LineBreak +
        "  BirthDay varchar(10)," +
        LineBreak +
        "  Questions1 varchar(20)," +
        LineBreak +
        "  Answers1 varchar(12)," +
        LineBreak +
        "  Questions2 varchar(20)," +
        LineBreak +
        "  Answers2 varchar(12)," +
        LineBreak +
        "  Phone varchar(14)," +
        LineBreak +
        "  MobilePhone varchar(13)," +
        LineBreak +
        "  Mail varchar(40)," +
        LineBreak +
        "  L2Password varchar(20)," +
        LineBreak +
        "  CreateDate INT," +
        LineBreak +
        "  LoginDate INT," +
        LineBreak +
        "  LoginMac varchar(32)," +
        LineBreak +
        "  LoginIP INT," +
        LineBreak +
        "  LastActionTick INT," +
        LineBreak +
        "  ErrorCount INT," +
        LineBreak +
        "  Memo varchar(20)," +
        LineBreak +
        "  PRIMARY KEY (Account)" +
        LineBreak +
        ");" +
        LineBreak +
        MSSQL_CEATE_DB_CONSTANT +
        LineBreak +
        "IF EXISTS(SELECT 1 FROM db_constant WHERE ConstName = 'account_version')" +
        LineBreak +
        "BEGIN" +
        LineBreak +
        "UPDATE db_constant SET ConstValue = " +
        MSSQL_DBVERSION +
        " WHERE ConstName = 'account_version'" +
        LineBreak +
        "END" +
        LineBreak +
        "ELSE" +
        LineBreak +
        "BEGIN" +
        LineBreak +
        "INSERT INTO db_constant(ConstName, ConstValue) VALUES('account_version', " +
        MSSQL_DBVERSION +
        ")" +
        LineBreak +
        "END";

    public const string MSSQL_CREATE_ROLEDATA_TABLES =
        "if object_id('HeroAbil', 'u') is not null drop table HeroAbil;" +
        LineBreak +
        "if object_id('HeroAbilNG', 'u') is not null drop table HeroAbilNG;" +
        LineBreak +
        "if object_id('HeroAbilNpcAdd', 'u') is not null drop table HeroAbilNpcAdd;" +
        LineBreak +
        "if object_id('HeroAbilWine', 'u') is not null drop table HeroAbilWine;" +
        LineBreak +
        "if object_id('HeroGodBlessState', 'u') is not null drop table HeroGodBlessState;" +
        LineBreak +
        "if object_id('HeroMagic', 'u') is not null drop table HeroMagic;" +
        LineBreak +
        "if object_id('HeroQuestFlag', 'u') is not null drop table HeroQuestFlag;" +
        LineBreak +
        "if object_id('HeroStatusTime', 'u') is not null drop table HeroStatusTime;" +
        LineBreak +
        "if object_id('HeroItems', 'u') is not null drop table HeroItems;" +
        LineBreak +
        "if object_id('HeroItemElementAdd', 'u') is not null drop table HeroItemElementAdd;" +
        LineBreak +
        "if object_id('HeroItemFlute', 'u') is not null drop table HeroItemFlute;" +
        LineBreak +
        "if object_id('HeroItemProgress', 'u') is not null drop table HeroItemProgress;" +
        LineBreak +
        "if object_id('HeroItemProperty', 'u') is not null drop table HeroItemProperty;" +
        LineBreak +
        "if object_id('HeroItemValueAdd', 'u') is not null drop table HeroItemValueAdd;" +
        LineBreak +
        "if object_id('Hero', 'u') is not null drop table Hero;" +
        LineBreak +
        "if object_id('HumanAbil', 'u') is not null drop table HumanAbil;" +
        LineBreak +
        "if object_id('HumanAbilNG', 'u') is not null drop table HumanAbilNG;" +
        LineBreak +
        "if object_id('HumanAbilNpcAdd', 'u') is not null drop table HumanAbilNpcAdd;" +
        LineBreak +
        "if object_id('HumanAbilWine', 'u') is not null drop table HumanAbilWine;" +
        LineBreak +
        "if object_id('HumanGamePetData', 'u') is not null drop table HumanGamePetData;" +
        LineBreak +
        "if object_id('HumanGodBlessState', 'u') is not null drop table HumanGodBlessState;" +
        LineBreak +
        "if object_id('HumanMagic', 'u') is not null drop table HumanMagic;" +
        LineBreak +
        "if object_id('HumanMagicUseTick', 'u') is not null drop table HumanMagicUseTick;" +
        LineBreak +
        "if object_id('HumanQuestFlag', 'u') is not null drop table HumanQuestFlag;" +
        LineBreak +
        "if object_id('HumanStatusTime', 'u') is not null drop table HumanStatusTime;" +
        LineBreak +
        "if object_id('HumanVariableT', 'u') is not null drop table HumanVariableT;" +
        LineBreak +
        "if object_id('HumanVariableU', 'u') is not null drop table HumanVariableU;" +
        LineBreak +
        "if object_id('HumanVariableJ', 'u') is not null drop table HumanVariableJ;" +
        LineBreak +
        "if object_id('HumanItems', 'u') is not null drop table HumanItems;" +
        LineBreak +
        "if object_id('HumanItemElementAdd', 'u') is not null drop table HumanItemElementAdd;" +
        LineBreak +
        "if object_id('HumanItemFlute', 'u') is not null drop table HumanItemFlute;" +
        LineBreak +
        "if object_id('HumanItemProgress', 'u') is not null drop table HumanItemProgress;" +
        LineBreak +
        "if object_id('HumanItemProperty', 'u') is not null drop table HumanItemProperty;" +
        LineBreak +
        "if object_id('HumanItemValueAdd', 'u') is not null drop table HumanItemValueAdd;" +
        LineBreak +
        "if object_id('Human', 'u') is not null drop table Human;" +
        LineBreak +
        "CREATE TABLE Human (" +
        LineBreak +
        "HumanID  int IDENTITY(1,1) NOT NULL," +
        LineBreak +
        "Account  varchar(10) NOT NULL," +
        LineBreak +
        "HumanName  varchar(14) NOT NULL," +
        LineBreak +
        "IsDelete  INT," +
        LineBreak +
        "IsSelect  INT," +
        LineBreak +
        "CreateDate  INT," +
        LineBreak +
        "LoginDate  INT," +
        LineBreak +
        "Sex  INT," +
        LineBreak +
        "Job  INT," +
        LineBreak +
        "Hair  INT," +
        LineBreak +
        "Dir  INT," +
        LineBreak +
        "Level  INT DEFAULT 0," +
        LineBreak +
        "ReLevel  INT DEFAULT 0," +
        LineBreak +
        "Map  varchar(30)," +
        LineBreak +
        "X  INT," +
        LineBreak +
        "Y  INT," +
        LineBreak +
        "HomeMap  varchar(30)," +
        LineBreak +
        "HomeX  INT," +
        LineBreak +
        "HomeY  INT," +
        LineBreak +
        "AttackMode  INT," +
        LineBreak +
        "StoragePassword  varchar(7)," +
        LineBreak +
        "CreditPoint  INT," +
        LineBreak +
        "Gold  INT," +
        LineBreak +
        "GameGold  INT," +
        LineBreak +
        "GamePoint  INT," +
        LineBreak +
        "GameDiamond  INT," +
        LineBreak +
        "GameGird  INT," +
        LineBreak +
        "GameGoldEx  INT," +
        LineBreak +
        "GameGlory  INT," +
        LineBreak +
        "PKPoint  INT," +
        LineBreak +
        "PayMentPoint  INT," +
        LineBreak +
        "MemberType  INT," +
        LineBreak +
        "MemberLevel  INT," +
        LineBreak +
        "IsMaster  INT," +
        LineBreak +
        "MasterName  varchar(14)," +
        LineBreak +
        "MasterCount  INT," +
        LineBreak +
        "MarryCount  INT," +
        LineBreak +
        "DearName  varchar(14)," +
        LineBreak +
        "IncHP  INT," +
        LineBreak +
        "IncMP  INT," +
        LineBreak +
        "IncHP2  INT," +
        LineBreak +
        "FightZoneDieCount  INT," +
        LineBreak +
        "BodyLuck  REAL," +
        LineBreak +
        "Contribution  INT," +
        LineBreak +
        "HungerStatus  INT," +
        LineBreak +
        "KickCount  INT," +
        LineBreak +
        "IsLockLogin  INT," +
        LineBreak +
        "IsAllowGroup  INT," +
        LineBreak +
        "IsAllowGroupRecall  INT," +
        LineBreak +
        "GroupRecallTime  INT," +
        LineBreak +
        "IsAllowGuildReCall  INT," +
        LineBreak +
        "IsDisableTrading  INT," +
        LineBreak +
        "IsDisableInviteHorseRiding  INT," +
        LineBreak +
        "IsGameGoldTrading  INT," +
        LineBreak +
        "IsNewServer  INT," +
        LineBreak +
        "IsFilterGlobalDropItemMsg  INT," +
        LineBreak +
        "IsFilterGlobalCenterMsg  INT," +
        LineBreak +
        "IsFilterGolbalSendMsg  INT," +
        LineBreak +
        "IsFixedHero  INT," +
        LineBreak +
        "IsStorageHero  INT," +
        LineBreak +
        "IsStorageDeputyHero  INT," +
        LineBreak +
        "HeroName  varchar(14)," +
        LineBreak +
        "DeputyHeroName  varchar(14)," +
        LineBreak +
        "DeputyHeroJob  INT," +
        LineBreak +
        "Nation  INT," +
        LineBreak +
        "NationCredit  INT," +
        LineBreak +
        "RevivalTime  INT," +
        LineBreak +
        "InfinityStorageExtCount  INT," +
        LineBreak +
        "IsSaveKillMonExpRate  INT," +
        LineBreak +
        "KillMonExpRate  INT," +
        LineBreak +
        "KillMonExpRateTime  INT," +
        LineBreak +
        "IsSavePowerRate  INT," +
        LineBreak +
        "PowerRate  INT," +
        LineBreak +
        "PowerRateTime  INT," +
        LineBreak +
        "IsSaveKillMonBurstRate  INT," +
        LineBreak +
        "KillMonBurstRate  INT," +
        LineBreak +
        "KillMonBurstRateTime  INT," +
        LineBreak +
        "FBCreateTime  INT," +
        LineBreak +
        "JewelryBoxStatus  INT," +
        LineBreak +
        "IsShowFashion  INT," +
        LineBreak +
        "IsShowGodBless  INT," +
        LineBreak +
        "ActiveFengHao  INT," +
        LineBreak +
        "IsOpenStorage1 INT," +
        LineBreak +
        "IsOpenStorage2 INT," +
        LineBreak +
        "IsOpenStorage3 INT," +
        LineBreak +
        "HighLevelKillMonFixExpTimeLeft  INT," +
        LineBreak +
        "MobileNumber  varchar(20) ," +
        LineBreak +
        "IsMobileBind  INT," +
        LineBreak +
        "MobileVerifyCode  varchar(8)," +
        LineBreak +
        "MobileSendTick  INT," +
        LineBreak +
        "MobileResendCount  INT," +
        LineBreak +
        "ClearDayVarTime  INT DEFAULT 0," +
        LineBreak +
        "PRIMARY KEY (HumanID)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanAbil (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "AC1  INT DEFAULT 0," +
        LineBreak +
        "AC2  INT DEFAULT 0," +
        LineBreak +
        "MAC1  INT DEFAULT 0," +
        LineBreak +
        "MAC2  INT DEFAULT 0," +
        LineBreak +
        "DC1  INT DEFAULT 0," +
        LineBreak +
        "DC2  INT DEFAULT 0," +
        LineBreak +
        "MC1  INT DEFAULT 0," +
        LineBreak +
        "MC2  INT DEFAULT 0," +
        LineBreak +
        "SC1  INT DEFAULT 0," +
        LineBreak +
        "SC2  INT," +
        LineBreak +
        "HP  INT DEFAULT 0," +
        LineBreak +
        "MaxHP  INT DEFAULT 0," +
        LineBreak +
        "MP  INT DEFAULT 0," +
        LineBreak +
        "MaxMP  INT DEFAULT 0," +
        LineBreak +
        "Exp  INT DEFAULT 0," +
        LineBreak +
        "MaxExp  INT DEFAULT 0," +
        LineBreak +
        "Weight  INT DEFAULT 0," +
        LineBreak +
        "MaxWeight  INT DEFAULT 0," +
        LineBreak +
        "WearWeight  INT DEFAULT 0," +
        LineBreak +
        "MaxWearWeight  INT DEFAULT 0," +
        LineBreak +
        "HandWeight  INT DEFAULT 0," +
        LineBreak +
        "MaxHandWeight  INT DEFAULT 0," +
        LineBreak +
        "AdjustAbilPoint  INT DEFAULT 0," +
        LineBreak +
        "AdjustAbilDC  INT DEFAULT 0," +
        LineBreak +
        "AdjustAbilMC  INT DEFAULT 0," +
        LineBreak +
        "AdjustAbilSC  INT DEFAULT 0," +
        LineBreak +
        "AdjustAbilAC  INT DEFAULT 0," +
        LineBreak +
        "AdjustAbilMAC  INT DEFAULT 0," +
        LineBreak +
        "AdjustAbilHP  INT DEFAULT 0," +
        LineBreak +
        "AdjustAbilMP  INT DEFAULT 0," +
        LineBreak +
        "AdjustAbilHit  INT DEFAULT 0," +
        LineBreak +
        "AdjustAbilSpeed  INT DEFAULT 0," +
        LineBreak +
        "AdjustAbilMaxRate  INT DEFAULT 0," +
        LineBreak +
        "PRIMARY KEY (HumanID)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanAbilNG (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "IsTrainingNG  INT," +
        LineBreak +
        "IsTrainingXF  INT," +
        LineBreak +
        "AbilNGLevel  INT," +
        LineBreak +
        "AbilNGValue  INT," +
        LineBreak +
        "AbilNGMaxValue  INT," +
        LineBreak +
        "AbilNGExp  INT," +
        LineBreak +
        "AbilNGMaxExp  INT," +
        LineBreak +
        "ContinuousMagicOrder1  INT," +
        LineBreak +
        "ContinuousMagicOrder2  INT," +
        LineBreak +
        "ContinuousMagicOrder3  INT," +
        LineBreak +
        "IsOpenLastContinuous  INT," +
        LineBreak +
        "LastContinuousMagicOrder  INT," +
        LineBreak +
        "Meridians1Level  INT," +
        LineBreak +
        "Meridians1BlastHitRate1  INT," +
        LineBreak +
        "Meridians1Acupoints1  INT," +
        LineBreak +
        "Meridians1Acupoints2  INT," +
        LineBreak +
        "Meridians1Acupoints3  INT," +
        LineBreak +
        "Meridians1Acupoints4  INT," +
        LineBreak +
        "Meridians1Acupoints5  INT," +
        LineBreak +
        "Meridians2Level  INT," +
        LineBreak +
        "Meridians2BlastHitRate  INT," +
        LineBreak +
        "Meridians2Acupoints1  INT," +
        LineBreak +
        "Meridians2Acupoints2  INT," +
        LineBreak +
        "Meridians2Acupoints3  INT," +
        LineBreak +
        "Meridians2Acupoints4  INT," +
        LineBreak +
        "Meridians2Acupoints5  INT," +
        LineBreak +
        "Meridians3Level  INT," +
        LineBreak +
        "Meridians3BlastHitRate  INT," +
        LineBreak +
        "Meridians3Acupoints1  INT," +
        LineBreak +
        "Meridians3Acupoints2  INT," +
        LineBreak +
        "Meridians3Acupoints3  INT," +
        LineBreak +
        "Meridians3Acupoints4  INT," +
        LineBreak +
        "Meridians3Acupoints5  INT," +
        LineBreak +
        "Meridians4Level  INT," +
        LineBreak +
        "Meridians4BlastHitRate  INT," +
        LineBreak +
        "Meridians4Acupoints1  INT," +
        LineBreak +
        "Meridians4Acupoints2  INT," +
        LineBreak +
        "Meridians4Acupoints3  INT," +
        LineBreak +
        "Meridians4Acupoints4  INT," +
        LineBreak +
        "Meridians4Acupoints5  INT," +
        LineBreak +
        "Meridians5Level  INT," +
        LineBreak +
        "Meridians5BlastHitRate  INT," +
        LineBreak +
        "Meridians5Acupoints1  INT," +
        LineBreak +
        "Meridians5Acupoints2  INT," +
        LineBreak +
        "Meridians5Acupoints3  INT," +
        LineBreak +
        "Meridians5Acupoints4  INT," +
        LineBreak +
        "Meridians5Acupoints5  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanAbilNpcAdd (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, [Index])" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanAbilWine (" +
        LineBreak +
        "HumanID  INT NOT NULL ," +
        LineBreak +
        "IsDrinkedWine  INT," +
        LineBreak +
        "IsDrinkWineDrunk  INT," +
        LineBreak +
        "DrinkWineQuality  INT," +
        LineBreak +
        "DrinkWineAlcohol  INT," +
        LineBreak +
        "AbilAlcohol  INT," +
        LineBreak +
        "AbilMaxAlcohol  INT," +
        LineBreak +
        "AbilDrinkValue  INT," +
        LineBreak +
        "AbilMedicineLevel  INT," +
        LineBreak +
        "AbilMedicineValue  INT," +
        LineBreak +
        "AbilMaxMedicineValue  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanGamePetData (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "[Name]  VARCHAR(30)," +
        LineBreak +
        "[Level]  INT," +
        LineBreak +
        "HP  INT," +
        LineBreak +
        "MP  INT," +
        LineBreak +
        "Exp  INT," +
        LineBreak +
        "Magic1  INT," +
        LineBreak +
        "Magic2  INT," +
        LineBreak +
        "Magic3  INT," +
        LineBreak +
        "Magic4  INT," +
        LineBreak +
        "Magic5  INT," +
        LineBreak +
        "Magic6  INT," +
        LineBreak +
        "Magic7  INT," +
        LineBreak +
        "Magic8  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, [Index])" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanGodBlessState (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, [Index])" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanMagic (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "MagicType  INT NOT NULL," +
        LineBreak +
        "MagicIndex  INT NOT NULL," +
        LineBreak +
        "MagicID  INT," +
        LineBreak +
        "MagicAttr  INT," +
        LineBreak +
        "MagicLevel  INT," +
        LineBreak +
        "MagicNewLevel  INT," +
        LineBreak +
        "MagicKey  INT," +
        LineBreak +
        "MagicTranPoint  INT," +
        LineBreak +
        "MagicIsUseItemAdd  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, MagicType, MagicIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanMagicUseTick (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "MagicID  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, MagicID)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanQuestFlag (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, [Index])" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanStatusTime (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, [Index]) " +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanVariableT (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "Value  varchar(100)," +
        LineBreak +
        "PRIMARY KEY (HumanID, [Index])" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanVariableU (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, [Index])" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanVariableJ (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "Value  INT DEFAULT 0," +
        LineBreak +
        "PRIMARY KEY (HumanID, [Index])" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanItems (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "MakeIndex  INT," +
        LineBreak +
        "DBIndex  INT," +
        LineBreak +
        "[Name]  VARCHAR(30)," +
        LineBreak +
        "Dura  INT," +
        LineBreak +
        "DuraMax  INT," +
        LineBreak +
        "HeroM2DressEffect  INT," +
        LineBreak +
        "UpgradeCount  INT," +
        LineBreak +
        "IsStartTime  INT," +
        LineBreak +
        "LimitTime  INT," +
        LineBreak +
        "HeroM2Light  INT," +
        LineBreak +
        "Color  INT," +
        LineBreak +
        "IsBind  INT," +
        LineBreak +
        "BindOption  INT," +
        LineBreak +
        "Effect  INT," +
        LineBreak +
        "NewLooks  INT," +
        LineBreak +
        "NewShape  INT," +
        LineBreak +
        "FluteCount  INT," +
        LineBreak +
        "PropertyText  VARCHAR(64)," +
        LineBreak +
        "PropertyTextColor  INT," +
        LineBreak +
        "ItemFrom  INT," +
        LineBreak +
        "ItemFromMap  VARCHAR(30)," +
        LineBreak +
        "ItemFromMon  VARCHAR(40)," +
        LineBreak +
        "ItemFromMaker  VARCHAR(40)," +
        LineBreak +
        "ItemFromDate  REAL," +
        LineBreak +
        "InsuranceCount  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, ItemType, ItemIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanItemElementAdd (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "ValueIndex  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanItemFlute (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "ValueIndex  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanItemProgress (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "ValueIndex  INT NOT NULL," +
        LineBreak +
        "IsOpen  INT," +
        LineBreak +
        "NameColor  INT," +
        LineBreak +
        "[Count]  INT," +
        LineBreak +
        "ShowType  INT," +
        LineBreak +
        "[Max]  INT," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "[Level]  INT," +
        LineBreak +
        "[Name]  varchar(31)," +
        LineBreak +
        "PRIMARY KEY (HumanID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanItemProperty (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "ValueIndex  INT NOT NULL," +
        LineBreak +
        "Color  INT," +
        LineBreak +
        "BindType  INT," +
        LineBreak +
        "ShowFlag  INT," +
        LineBreak +
        "IsPercent  INT," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HumanItemValueAdd (" +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "ValueIndex  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HumanID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE Hero (" +
        LineBreak +
        "HeroID  int IDENTITY(1,1) NOT NULL FOREIGN KEY REFERENCES Human (HumanID)," +
        LineBreak +
        "HumanID  INT NOT NULL," +
        LineBreak +
        "HeroName  VARCHAR(14) NOT NULL," +
        LineBreak +
        "IsDelete  INT," +
        LineBreak +
        "CreateDate  INT," +
        LineBreak +
        "Sex  INT," +
        LineBreak +
        "Job  INT," +
        LineBreak +
        "Hair  INT," +
        LineBreak +
        "Status  INT," +
        LineBreak +
        "Dir  INT," +
        LineBreak +
        "Level  INT," +
        LineBreak +
        "ReLevel  INT," +
        LineBreak +
        "LoyalPoint  REAL, " +
        LineBreak +
        "Map  VARCHAR(30)," +
        LineBreak +
        "X  INT," +
        LineBreak +
        "Y  INT," +
        LineBreak +
        "HomeMap  VARCHAR(30)," +
        LineBreak +
        "HomeX  INT," +
        LineBreak +
        "HomeY  INT," +
        LineBreak +
        "AttackMode  INT," +
        LineBreak +
        "CreditPoint  INT," +
        LineBreak +
        "PKPoint  INT," +
        LineBreak +
        "IncHP  INT," +
        LineBreak +
        "IncMP  INT," +
        LineBreak +
        "IncHP2  INT," +
        LineBreak +
        "FightZoneDieCount  INT," +
        LineBreak +
        "BodyLuck  REAL," +
        LineBreak +
        "HungerStatus  INT," +
        LineBreak +
        "RevivalTime  INT," +
        LineBreak +
        "IsSaveKillMonExpRate  INT," +
        LineBreak +
        "KillMonExpRate  INT," +
        LineBreak +
        "KillMonExpRateTime  INT," +
        LineBreak +
        "IsSavePowerRate  INT," +
        LineBreak +
        "PowerRate  INT," +
        LineBreak +
        "PowerRateTime  INT," +
        LineBreak +
        "IsSaveKillMonBurstRate  INT," +
        LineBreak +
        "KillMonBurstRate  INT," +
        LineBreak +
        "KillMonBurstRateTime  INT," +
        LineBreak +
        "JewelryBoxStatus  INT," +
        LineBreak +
        "IsShowFashion  INT," +
        LineBreak +
        "IsShowGodBless  INT," +
        LineBreak +
        "ActiveFengHao  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroAbil (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "AC1  INT DEFAULT 0," +
        LineBreak +
        "AC2  INT DEFAULT 0," +
        LineBreak +
        "MAC1  INT DEFAULT 0," +
        LineBreak +
        "MAC2  INT DEFAULT 0," +
        LineBreak +
        "DC1  INT DEFAULT 0," +
        LineBreak +
        "DC2  INT DEFAULT 0," +
        LineBreak +
        "MC1  INT DEFAULT 0," +
        LineBreak +
        "MC2  INT DEFAULT 0," +
        LineBreak +
        "SC1  INT DEFAULT 0," +
        LineBreak +
        "SC2  INT," +
        LineBreak +
        "HP  INT DEFAULT 0," +
        LineBreak +
        "MaxHP  INT DEFAULT 0," +
        LineBreak +
        "MP  INT DEFAULT 0," +
        LineBreak +
        "MaxMP  INT DEFAULT 0," +
        LineBreak +
        "Exp  INT DEFAULT 0," +
        LineBreak +
        "MaxExp  INT DEFAULT 0," +
        LineBreak +
        "Weight  INT DEFAULT 0," +
        LineBreak +
        "MaxWeight  INT DEFAULT 0," +
        LineBreak +
        "WearWeight  INT DEFAULT 0," +
        LineBreak +
        "MaxWearWeight  INT DEFAULT 0," +
        LineBreak +
        "HandWeight  INT DEFAULT 0," +
        LineBreak +
        "MaxHandWeight  INT DEFAULT 0," +
        LineBreak +
        "PRIMARY KEY (HeroID)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroAbilNG (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "IsTrainingNG  INT," +
        LineBreak +
        "IsTrainingXF  INT," +
        LineBreak +
        "AbilNGLevel  INT," +
        LineBreak +
        "AbilNGValue  INT," +
        LineBreak +
        "AbilNGMaxValue  INT," +
        LineBreak +
        "AbilNGExp  INT," +
        LineBreak +
        "AbilNGMaxExp  INT," +
        LineBreak +
        "ContinuousMagicOrder1  INT," +
        LineBreak +
        "ContinuousMagicOrder2  INT," +
        LineBreak +
        "ContinuousMagicOrder3  INT," +
        LineBreak +
        "IsOpenLastContinuous  INT," +
        LineBreak +
        "LastContinuousMagicOrder  INT," +
        LineBreak +
        "Meridians1Level  INT," +
        LineBreak +
        "Meridians1BlastHitRate1  INT," +
        LineBreak +
        "Meridians1Acupoints1  INT," +
        LineBreak +
        "Meridians1Acupoints2  INT," +
        LineBreak +
        "Meridians1Acupoints3  INT," +
        LineBreak +
        "Meridians1Acupoints4  INT," +
        LineBreak +
        "Meridians1Acupoints5  INT," +
        LineBreak +
        "Meridians2Level  INT," +
        LineBreak +
        "Meridians2BlastHitRate  INT," +
        LineBreak +
        "Meridians2Acupoints1  INT," +
        LineBreak +
        "Meridians2Acupoints2  INT," +
        LineBreak +
        "Meridians2Acupoints3  INT," +
        LineBreak +
        "Meridians2Acupoints4  INT," +
        LineBreak +
        "Meridians2Acupoints5  INT," +
        LineBreak +
        "Meridians3Level  INT," +
        LineBreak +
        "Meridians3BlastHitRate  INT," +
        LineBreak +
        "Meridians3Acupoints1  INT," +
        LineBreak +
        "Meridians3Acupoints2  INT," +
        LineBreak +
        "Meridians3Acupoints3  INT," +
        LineBreak +
        "Meridians3Acupoints4  INT," +
        LineBreak +
        "Meridians3Acupoints5  INT," +
        LineBreak +
        "Meridians4Level  INT," +
        LineBreak +
        "Meridians4BlastHitRate  INT," +
        LineBreak +
        "Meridians4Acupoints1  INT," +
        LineBreak +
        "Meridians4Acupoints2  INT," +
        LineBreak +
        "Meridians4Acupoints3  INT," +
        LineBreak +
        "Meridians4Acupoints4  INT," +
        LineBreak +
        "Meridians4Acupoints5  INT," +
        LineBreak +
        "Meridians5Level  INT," +
        LineBreak +
        "Meridians5BlastHitRate  INT," +
        LineBreak +
        "Meridians5Acupoints1  INT," +
        LineBreak +
        "Meridians5Acupoints2  INT," +
        LineBreak +
        "Meridians5Acupoints3  INT," +
        LineBreak +
        "Meridians5Acupoints4  INT," +
        LineBreak +
        "Meridians5Acupoints5  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroAbilNpcAdd (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID, [Index])" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroAbilWine (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "IsDrinkWineDrunk  INT," +
        LineBreak +
        "DrinkWineQuality  INT," +
        LineBreak +
        "DrinkWineAlcohol  INT," +
        LineBreak +
        "AbilAlcohol  INT," +
        LineBreak +
        "AbilMaxAlcohol  INT," +
        LineBreak +
        "AbilDrinkValue  INT," +
        LineBreak +
        "AbilMedicineLevel  INT," +
        LineBreak +
        "AbilMedicineValue  INT," +
        LineBreak +
        "AbilMaxMedicineValue  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroGodBlessState (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID, [Index])" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroMagic (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "MagicType  INT NOT NULL," +
        LineBreak +
        "MagicIndex  INT NOT NULL," +
        LineBreak +
        "MagicID  INT," +
        LineBreak +
        "MagicAttr  INT," +
        LineBreak +
        "MagicLevel  INT," +
        LineBreak +
        "MagicNewLevel  INT," +
        LineBreak +
        "MagicKey  INT," +
        LineBreak +
        "MagicTranPoint  INT," +
        LineBreak +
        "MagicIsUseItemAdd  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID, MagicType, MagicIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroQuestFlag (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID, [Index])" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroStatusTime (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "[Index]  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID, [Index])" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroItems (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "MakeIndex  INT," +
        LineBreak +
        "DBIndex  INT," +
        LineBreak +
        "[Name]  VARCHAR(30)," +
        LineBreak +
        "Dura  INT," +
        LineBreak +
        "DuraMax  INT," +
        LineBreak +
        "HeroM2DressEffect  INT," +
        LineBreak +
        "UpgradeCount  INT," +
        LineBreak +
        "IsStartTime  INT," +
        LineBreak +
        "LimitTime  INT," +
        LineBreak +
        "HeroM2Light  INT," +
        LineBreak +
        "Color  INT," +
        LineBreak +
        "IsBind  INT," +
        LineBreak +
        "BindOption  INT," +
        LineBreak +
        "Effect  INT," +
        LineBreak +
        "NewLooks  INT," +
        LineBreak +
        "NewShape  INT," +
        LineBreak +
        "FluteCount  INT," +
        LineBreak +
        "PropertyText  VARCHAR(64)," +
        LineBreak +
        "PropertyTextColor  INT," +
        LineBreak +
        "ItemFrom  INT," +
        LineBreak +
        "ItemFromMap  VARCHAR(30)," +
        LineBreak +
        "ItemFromMon  VARCHAR(40)," +
        LineBreak +
        "ItemFromMaker  VARCHAR(40)," +
        LineBreak +
        "ItemFromDate  REAL," +
        LineBreak +
        "InsuranceCount  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID, ItemType, ItemIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroItemElementAdd (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "ValueIndex  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroItemFlute (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "ValueIndex  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroItemProgress (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "ValueIndex  INT NOT NULL," +
        LineBreak +
        "IsOpen  INT," +
        LineBreak +
        "NameColor  INT," +
        LineBreak +
        "Count  INT," +
        LineBreak +
        "ShowType  INT," +
        LineBreak +
        "[Max]  INT," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "[Level]  INT," +
        LineBreak +
        "[Name]  varchar(31)," +
        LineBreak +
        "PRIMARY KEY (HeroID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroItemProperty (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "ValueIndex  INT NOT NULL," +
        LineBreak +
        "Color  INT," +
        LineBreak +
        "BindType  INT," +
        LineBreak +
        "ShowFlag  INT," +
        LineBreak +
        "IsPercent  INT," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "CREATE TABLE HeroItemValueAdd (" +
        LineBreak +
        "HeroID  INT NOT NULL," +
        LineBreak +
        "ItemType  INT NOT NULL," +
        LineBreak +
        "ItemIndex  INT NOT NULL," +
        LineBreak +
        "ValueIndex  INT NOT NULL," +
        LineBreak +
        "Value  INT," +
        LineBreak +
        "PRIMARY KEY (HeroID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        MSSQL_CEATE_DB_CONSTANT +
        LineBreak +
        "IF EXISTS(SELECT 1 FROM db_constant WHERE ConstName = 'role_version')" +
        LineBreak +
        "BEGIN" +
        LineBreak +
        "UPDATE db_constant SET ConstValue = " +
        MSSQL_DBVERSION +
        " WHERE ConstName = 'role_version'" +
        LineBreak +
        "END" +
        LineBreak +
        "ELSE" +
        LineBreak +
        "BEGIN" +
        LineBreak +
        "INSERT INTO db_constant(ConstName, ConstValue) VALUES('role_version', " +
        MSSQL_DBVERSION +
        ")" +
        LineBreak +
        "END";

    public const string MSSQL_M2DBVERSION =
        "20180615";

    public const string MSSQL_CREATE_M2DATA_TABLES =
        "if object_id('AuctionAttention', 'u') is not null drop table AuctionAttention;" +
        LineBreak +
        "CREATE TABLE AuctionAttention (" +
        LineBreak +
        "HumanName  VARCHAR(14) NOT NULL," +
        LineBreak +
        "AuctionID  INTEGER NOT NULL," +
        LineBreak +
        "[time] datetime DEFAULT (getdate())," +
        LineBreak +
        "PRIMARY KEY (HumanName, AuctionID)" +
        LineBreak +
        ");" +
        LineBreak +
        "if object_id('AuctionData', 'u') is not null drop table AuctionData;" +
        LineBreak +
        "CREATE TABLE AuctionData (" +
        LineBreak +
        "AuctionID  INTEGER NOT NULL," +
        LineBreak +
        "HumanName   VARCHAR(14) NOT NULL," +
        LineBreak +
        "ItemGroup  INTEGER NOT NULL DEFAULT 0," +
        LineBreak +
        "ItemColor  INTEGER DEFAULT 0," +
        LineBreak +
        "AddDateTime  datetime DEFAULT (getdate())," +
        LineBreak +
        "AuctionTime  INTEGER NOT NULL," +
        LineBreak +
        "StartingPrice  INTEGER DEFAULT 0," +
        LineBreak +
        "SellingPrice  INTEGER DEFAULT 0," +
        LineBreak +
        "CurrencyType  INTEGER," +
        LineBreak +
        "LastBidder   VARCHAR(14)," +
        LineBreak +
        "LastBidPrice  INTEGER," +
        LineBreak +
        "LastBidTime  INTEGER," +
        LineBreak +
        "TradingStatus  INTEGER NOT NULL DEFAULT 0," +
        LineBreak +
        "IsItemGive  INTEGER NOT NULL DEFAULT 0," +
        LineBreak +
        "IsTopmost  INTEGER NOT NULL DEFAULT 0," +
        LineBreak +
        "ItemDBName  VARCHAR(30)," +
        LineBreak +
        "ItemName  VARCHAR(30)," +
        LineBreak +
        "PRIMARY KEY (AuctionID)" +
        LineBreak +
        ");" +
        LineBreak +
        "if object_id('ItemElementAdd', 'u') is not null drop table ItemElementAdd;" +
        LineBreak +
        "CREATE TABLE ItemElementAdd (" +
        LineBreak +
        "ParentID  INTEGER NOT NULL," +
        LineBreak +
        "ItemType  INTEGER NOT NULL," +
        LineBreak +
        "ItemIndex  INTEGER NOT NULL," +
        LineBreak +
        "ValueIndex  INTEGER NOT NULL," +
        LineBreak +
        "[Value]  INTEGER," +
        LineBreak +
        "PRIMARY KEY (ParentID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "if object_id('ItemFlute', 'u') is not null drop table ItemFlute;" +
        LineBreak +
        "CREATE TABLE ItemFlute (" +
        LineBreak +
        "ParentID  INTEGER NOT NULL," +
        LineBreak +
        "ItemType  INTEGER NOT NULL," +
        LineBreak +
        "ItemIndex  INTEGER NOT NULL," +
        LineBreak +
        "ValueIndex  INTEGER NOT NULL," +
        LineBreak +
        "[Value]  INTEGER," +
        LineBreak +
        "PRIMARY KEY (ParentID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "if object_id('ItemProgress', 'u') is not null drop table ItemProgress;" +
        LineBreak +
        "CREATE TABLE ItemProgress (" +
        LineBreak +
        "ParentID  INTEGER NOT NULL," +
        LineBreak +
        "ItemType  INTEGER NOT NULL," +
        LineBreak +
        "ItemIndex  INTEGER NOT NULL," +
        LineBreak +
        "ValueIndex  INTEGER NOT NULL," +
        LineBreak +
        "IsOpen  INTEGER," +
        LineBreak +
        "NameColor  INTEGER," +
        LineBreak +
        "[Count]  INTEGER," +
        LineBreak +
        "ShowType  INTEGER," +
        LineBreak +
        "[Max]  INTEGER," +
        LineBreak +
        "[Value]  INTEGER," +
        LineBreak +
        "[Level]  INTEGER," +
        LineBreak +
        "[Name]  varchar(31)," +
        LineBreak +
        "PRIMARY KEY (ParentID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "if object_id('ItemProperty', 'u') is not null drop table ItemProperty;" +
        LineBreak +
        "CREATE TABLE ItemProperty (" +
        LineBreak +
        "ParentID  INTEGER NOT NULL," +
        LineBreak +
        "ItemType  INTEGER NOT NULL," +
        LineBreak +
        "ItemIndex  INTEGER NOT NULL," +
        LineBreak +
        "ValueIndex  INTEGER NOT NULL," +
        LineBreak +
        "Color  INTEGER," +
        LineBreak +
        "BindType  INTEGER," +
        LineBreak +
        "ShowFlag  INTEGER," +
        LineBreak +
        "IsPercent  INTEGER," +
        LineBreak +
        "[Value]  INTEGER," +
        LineBreak +
        "PRIMARY KEY (ParentID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "if object_id('Items', 'u') is not null drop table Items;" +
        LineBreak +
        "CREATE TABLE Items (" +
        LineBreak +
        "ParentID  INTEGER NOT NULL," +
        LineBreak +
        "ItemType  INTEGER NOT NULL," +
        LineBreak +
        "ItemIndex  INTEGER NOT NULL," +
        LineBreak +
        "MakeIndex  INTEGER," +
        LineBreak +
        "DBIndex  INTEGER," +
        LineBreak +
        "[Name]  VARCHAR(30)," +
        LineBreak +
        "Dura  INTEGER," +
        LineBreak +
        "DuraMax  INTEGER," +
        LineBreak +
        "HeroM2DressEffect  INTEGER," +
        LineBreak +
        "UpgradeCount  INTEGER," +
        LineBreak +
        "IsStartTime  INTEGER," +
        LineBreak +
        "LimitTime  INTEGER," +
        LineBreak +
        "HeroM2Light  INTEGER," +
        LineBreak +
        "Color  INTEGER," +
        LineBreak +
        "IsBind  INTEGER," +
        LineBreak +
        "BindOption  INTEGER," +
        LineBreak +
        "Effect  INTEGER," +
        LineBreak +
        "NewLooks  INTEGER," +
        LineBreak +
        "NewShape  INTEGER," +
        LineBreak +
        "FluteCount  INTEGER," +
        LineBreak +
        "PropertyText  VARCHAR(64)," +
        LineBreak +
        "PropertyTextColor  INTEGER," +
        LineBreak +
        "ItemFrom  INTEGER," +
        LineBreak +
        "ItemFromMap  VARCHAR(30)," +
        LineBreak +
        "ItemFromMon  VARCHAR(40)," +
        LineBreak +
        "ItemFromMaker  VARCHAR(40)," +
        LineBreak +
        "ItemFromDate  REAL," +
        LineBreak +
        "InsuranceCount  INTEGER," +
        LineBreak +
        "PRIMARY KEY (ParentID, ItemType, ItemIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "if object_id('ItemValueAdd', 'u') is not null drop table ItemValueAdd;" +
        LineBreak +
        "CREATE TABLE ItemValueAdd (" +
        LineBreak +
        "ParentID  INTEGER NOT NULL," +
        LineBreak +
        "ItemType  INTEGER NOT NULL," +
        LineBreak +
        "ItemIndex  INTEGER NOT NULL," +
        LineBreak +
        "ValueIndex  INTEGER NOT NULL," +
        LineBreak +
        "[Value]  INTEGER," +
        LineBreak +
        "PRIMARY KEY (ParentID, ItemType, ItemIndex, ValueIndex)" +
        LineBreak +
        ");" +
        LineBreak +
        "if object_id('StorageEx', 'u') is not null drop table StorageEx;" +
        LineBreak +
        "CREATE TABLE StorageEx (" +
        LineBreak +
        "StorageID  int IDENTITY(1,1) NOT NULL," +
        LineBreak +
        "HumanName  VARCHAR(14) NOT NULL," +
        LineBreak +
        "PRIMARY KEY (StorageID)" +
        LineBreak +
        ");" +
        LineBreak +
        "if object_id('UserShop', 'u') is not null drop table UserShop;" +
        LineBreak +
        "CREATE TABLE UserShop (" +
        LineBreak +
        "ShopID  int IDENTITY(1,1) NOT NULL," +
        LineBreak +
        "HumanName  VARCHAR(14)," +
        LineBreak +
        "ShopName  VARCHAR(14)," +
        LineBreak +
        "IsBusiness  INTEGER," +
        LineBreak +
        "CreateDate datetime DEFAULT (getdate())," +
        LineBreak +
        "CareValue  INTEGER DEFAULT 0," +
        LineBreak +
        "PRIMARY KEY (ShopID)" +
        LineBreak +
        ");" +
        LineBreak +
        "if object_id('UserShopItem', 'u') is not null drop table UserShopItem;" +
        LineBreak +
        "CREATE TABLE UserShopItem (" +
        LineBreak +
        "ShopID  INTEGER NOT NULL," +
        LineBreak +
        "ItemID  INTEGER NOT NULL," +
        LineBreak +
        "ItemType  INTEGER," +
        LineBreak +
        "CreateDate  datetime DEFAULT (getdate())," +
        LineBreak +
        "IsAllowSell  INTEGER," +
        LineBreak +
        "MoneyType  INTEGER," +
        LineBreak +
        "ItemPrice  INTEGER," +
        LineBreak +
        "IsGetMoney  INTEGER," +
        LineBreak +
        "BuyerName  VARCHAR(14)," +
        LineBreak +
        "ItemDBName  VARCHAR(30)," +
        LineBreak +
        "ItemName  VARCHAR(30) ," +
        LineBreak +
        "PRIMARY KEY (ShopID, ItemID)" +
        LineBreak +
        ");" +
        LineBreak +
        MSSQL_CEATE_DB_CONSTANT +
        LineBreak +
        "IF EXISTS(SELECT 1 FROM db_constant WHERE ConstName = 'm2data_version')" +
        LineBreak +
        "BEGIN" +
        LineBreak +
        "UPDATE db_constant SET ConstValue = " +
        MSSQL_M2DBVERSION +
        " WHERE ConstName = 'm2data_version'" +
        LineBreak +
        "END" +
        LineBreak +
        "ELSE" +
        LineBreak +
        "BEGIN" +
        LineBreak +
        "INSERT INTO db_constant(ConstName, ConstValue) VALUES('m2data_version', " +
        MSSQL_M2DBVERSION +
        ")" +
        LineBreak +
        "END";

}

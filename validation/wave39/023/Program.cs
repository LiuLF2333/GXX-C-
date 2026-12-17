using System.Reflection;
using GameOfGeeM2.CSharp.M2Engine;

internal static class Program
{
    private static int Main()
    {
        CheckSourceAnchors();
        CheckModelShapeAndDefaults();
        CheckDummyNormalization();
        CheckDelphiNarrowing();
        CheckMagicKeyDefaultsAndToggle();
        CheckTrainingGate();
        CheckTrainSkillArithmetic();
        CheckTrainSkillNG();
        CheckMagicLevelup();
        CheckHitPointNarrowing();
        CheckHealGaugeSideEffect();
        CheckOwnershipStateAndDefaults();

        Console.WriteLine("Wave 39 / 023 M2UserMagic parity checks passed.");
        return 0;
    }

    private static void CheckSourceAnchors()
    {
        string compilerConfig = Read("M2Server.cfg");
        RequireAnchors(compilerConfig, "M2Server.cfg",
            "-$B-", "-$R-", "-$Q-", "-$Z1");

        string grobal2 = Read("Grobal2.pas");
        RequireAnchors(grobal2, "Grobal2.pas",
            "RC_PLAYOBJECT = 0;",
            "RC_HEROOBJECT = 1;",
            "RC_PLAYMOSTER = 150;",
            "TMagicAttr = (mtHum, mtHero, mtContinuous, mtDefense, mtAttack);");

        string definition = Read("M2Definition.pas");
        RequireAnchors(definition, "M2Definition.pas",
            "TMagic = packed record",
            "MagicAttr: TMagicAttr;",
            "wMagicId: Word;",
            "TrainLevel: array [0 .. 15] of Byte;",
            "MaxTrain: array [0 .. 15] of Integer;",
            "btTrainLv: Byte;",
            "btJob: Byte;",
            "wMagicIdx: Word;",
            "dwMagicDelayTime: LongWord;",
            "TUserMagic = packed record",
            "MagicInfo: pTMagic;",
            "MagicAttr: TMagicAttr;",
            "wMagIdx: Word;",
            "btLevel: Byte;",
            "btNewLevel: Byte;",
            "btKey: Byte;",
            "nTranPoint: Integer;",
            "boUsesItemAdd: Boolean;");

        string dummy = Slice(Read("ObjDummy.pas"),
            "procedure TDummyObject.Initialize;",
            "function TDummyObject.IsProperTarget",
            "ObjDummy.Initialize");
        RequireAnchors(dummy, "ObjDummy.Initialize",
            "if UserMagic.btLevel > High(UserMagic.MagicInfo.TrainLevel) then",
            "UserMagic.btLevel := 0;");

        string objBase = Read("ObjBase.pas");
        RequireAnchors(objBase, "ObjBase.pas",
            "m_btHitPoint: Word;",
            "procedure TBaseObject.SendUpdateDelayMsg",
            "if (SendMessage.wIdent = wIdent) and (SendMessage.nParam1 = lParam1) then");

        string training = Slice(objBase,
            "procedure TBaseObject.TrainSkillNG",
            "procedure TBaseObject.SetTargetCreat",
            "ObjBase training methods");
        RequireAnchors(training, "ObjBase training methods",
            "if (UserMagic <> nil) and (UserMagic.MagicInfo <> nil) then",
            "if (m_btRaceServer in [RC_PLAYOBJECT, RC_HEROOBJECT]) and (UserMagic.btLevel < UserMagic.MagicInfo.btTrainLv) and",
            "(UserMagic.MagicInfo.TrainLevel[UserMagic.btLevel] <= TSmartObject(Self).m_AbilNG.Level) then",
            "TrainSkill(UserMagic, Random(3) + 1);",
            "if not CheckMagicLevelup(UserMagic) then",
            "3000);",
            "if (m_btRaceServer in [RC_PLAYOBJECT, RC_HEROOBJECT, RC_PLAYMOSTER]) and TSmartObject(Self).m_boFastTrain then",
            "nTranPoint := nTranPoint * 3;",
            "Inc(UserMagic.nTranPoint, nTranPoint);",
            "if (UserMagic.btLevel < UserMagic.MagicInfo.btTrainLv) then",
            "n10 := UserMagic.btLevel",
            "n10 := 0;",
            "if (UserMagic.MagicInfo.btTrainLv > UserMagic.btLevel) and (UserMagic.MagicInfo.MaxTrain[n10] <= UserMagic.nTranPoint) then",
            "Dec(UserMagic.nTranPoint, UserMagic.MagicInfo.MaxTrain[n10]);",
            "Inc(UserMagic.btLevel);",
            "SendUpdateDelayMsg(Self, RM_MAGIC_LVEXP, 0, UserMagic.MagicInfo.wMagicID, MakeWord(UserMagic.btLevel, UserMagic.btNewLevel),",
            "800);",
            "btOldHitPoint: Byte;",
            "btOldHitPoint := m_btHitPoint;",
            "RecalcAbilitys;",
            "if btOldHitPoint <> m_btHitPoint then",
            "SendMsg(Self, RM_SUBABILITY, 0, 0, 0, 0, '');",
            "sub_4C713C(UserMagic);");

        string healGauge = Slice(objBase,
            "procedure TBaseObject.sub_4C713C",
            "procedure TSmartObject.UseLamp",
            "ObjBase.sub_4C713C");
        RequireAnchors(healGauge, "ObjBase.sub_4C713C",
            "if (Magic.MagicAttr in [mtHum, mtHero]) and (Magic.MagicInfo <> nil) and (Magic.MagicInfo.wMagicID = 28) then",
            "if Magic.btLevel >= 2 then",
            "m_boAbilSeeHealGauge := True;");

        string addItemSkill = Slice(objBase,
            "procedure TSmartObject.AddItemSkill",
            "function TBaseObject.AddToMap",
            "ObjBase.AddItemSkill");
        RequireAnchors(addItemSkill, "ObjBase.AddItemSkill",
            "if not IsTrainingSkill(Magic.wMagicID, Magic.MagicAttr) then",
            "UserMagic.btKey := 0;",
            "UserMagic.btLevel := Min(Level, 255);",
            "UserMagic.btNewLevel := Min(Level, 255);",
            "UserMagic.btLevel := 1;",
            "UserMagic.nTranPoint := 0;",
            "UserMagic.boUsesItemAdd := True;");

        string delItemSkill = Slice(objBase,
            "procedure TSmartObject.DelItemSkill",
            "procedure TSmartObject.DoDamageWeapon",
            "ObjBase.DelItemSkill");
        RequireAnchors(delItemSkill, "ObjBase.DelItemSkill",
            "if m_btRaceServer <> RC_PLAYOBJECT then",
            "if UserMagic.boUsesItemAdd then",
            "Break;");

        string isTraining = Slice(objBase,
            "function TSmartObject.IsTrainingSkill",
            "procedure TBaseObject.InitSpeed",
            "ObjBase.IsTrainingSkill");
        RequireAnchors(isTraining, "ObjBase.IsTrainingSkill",
            "(UserMagic <> nil) and (UserMagic.wMagIdx = nIndex) and (UserMagic.MagicAttr = MagicAttr)");

        string localDb = Read("LocalDB.pas");
        RequireAnchors(localDb, "LocalDB.pas",
            "FillChar(Magic^, SizeOf(TMagic), #0);",
            "Magic.btTrainLv := TempQuery.FieldByName('MaxTrainLv').AsInteger;",
            "for II := 0 to High(Magic.TrainLevel) - 1 do",
            "Magic.TrainLevel[High(Magic.TrainLevel)] := Magic.TrainLevel[High(Magic.TrainLevel) - 1];",
            "Magic.MaxTrain[High(Magic.TrainLevel)] := Magic.MaxTrain[High(Magic.TrainLevel) - 1];");

        string handleCommands = Read("HandleCommands.pas");
        RequireAnchors(handleCommands, "HandleCommands.pas",
            "UserMagic.btLevel := nLevel;",
            "UserMagic.btKey := VK_F1",
            "UserMagic.btNewLevel := Min(100, nNewLevel);",
            "UserMagic.nTranPoint := 0;",
            "UserMagic.boUsesItemAdd := False;");

        string npcAction = Read("NpcActionCmd.pas");
        RequireAnchors(npcAction, "NpcActionCmd.pas",
            "UserMagic.btLevel := Min(nLevel, Magic.btTrainLv);",
            "UserMagic.btNewLevel := nNewLevel;",
            "UserMagic.boUsesItemAdd := False;",
            "TempMagic.btLevel := QuestActionInfo.nParam3",
            "TempMagic.btNewLevel := QuestActionInfo.nParam3");

        string objPlayer = Read("ObjPlayer.pas");
        RequireAnchors(objPlayer, "ObjPlayer.pas",
            "UserMagic.btKey := 0;",
            "UserMagic.btLevel := 0;",
            "UserMagic.btNewLevel := 0;",
            "UserMagic.boUsesItemAdd := False;",
            "HumMagics[n1C].boUsesItemAdd := UserMagic.boUsesItemAdd;",
            "HumNGMagics[n2C].boUsesItemAdd := UserMagic.boUsesItemAdd;",
            "HumContinuousMagics[n3C].boUsesItemAdd := UserMagic.boUsesItemAdd;");

        string objHero = Read("ObjHero.pas");
        RequireAnchors(objHero, "ObjHero.pas",
            "UserMagic.btKey := VK_F1;",
            "UserMagic.boUsesItemAdd := False;",
            "HumMagics[n1C].boUsesItemAdd := UserMagic.boUsesItemAdd;",
            "HumNGMagics[n2C].boUsesItemAdd := UserMagic.boUsesItemAdd;",
            "HumContinuousMagics[n3C].boUsesItemAdd := UserMagic.boUsesItemAdd;");

        string usrEngn = Read("UsrEngn.pas");
        RequireAnchors(usrEngn, "UsrEngn.pas",
            "UserMagic.nTranPoint := HumMagics[I].nTranPoint;",
            "UserMagic.boUsesItemAdd := HumMagics[I].boUsesItemAdd;",
            "UserMagic.boUsesItemAdd := HumNGMagics[I].boUsesItemAdd;",
            "UserMagic.boUsesItemAdd := HumContinuousMagics[I].boUsesItemAdd;");

        string share = Read("M2Share.pas");
        RequireAnchors(share, "M2Share.pas",
            "ClientMagic.Key := AnsiChar(UserMagic.btKey);",
            "ClientMagic.Level := UserMagic.btLevel;",
            "ClientMagic.NewLevel := UserMagic.btNewLevel;",
            "ClientMagic.CurTrain := UserMagic.nTranPoint;");
    }

    private static void CheckModelShapeAndDefaults()
    {
        Check(Enum.GetUnderlyingType(typeof(M2MagicAttribute)) == typeof(byte),
            "M2MagicAttribute retains Delphi -$Z1 one-byte enum storage");
        Check(Enum.GetNames<M2MagicAttribute>().SequenceEqual(new[]
            {
                "Human", "Hero", "Continuous", "Defense", "Attack"
            }),
            "M2MagicAttribute names and declaration order match TMagicAttr");
        Check((byte)M2MagicAttribute.Human == 0 &&
              (byte)M2MagicAttribute.Hero == 1 &&
              (byte)M2MagicAttribute.Continuous == 2 &&
              (byte)M2MagicAttribute.Defense == 3 &&
              (byte)M2MagicAttribute.Attack == 4,
            "M2MagicAttribute ordinals match mtHum..mtAttack");
        Check((byte)(M2MagicAttribute)255 == 255,
            "undefined enum ordinals remain representable without validation");

        CheckProperty(typeof(TMagic), nameof(TMagic.MagicAttr), typeof(M2MagicAttribute));
        CheckProperty(typeof(TMagic), nameof(TMagic.wMagicId), typeof(ushort));
        CheckProperty(typeof(TMagic), nameof(TMagic.sMagicName), typeof(string));
        CheckProperty(typeof(TMagic), nameof(TMagic.btEffectType), typeof(byte));
        CheckProperty(typeof(TMagic), nameof(TMagic.btEffect), typeof(byte));
        CheckProperty(typeof(TMagic), nameof(TMagic.wSpell), typeof(ushort));
        CheckProperty(typeof(TMagic), nameof(TMagic.wPower), typeof(ushort));
        CheckProperty(typeof(TMagic), nameof(TMagic.TrainLevel), typeof(byte[]));
        CheckProperty(typeof(TMagic), nameof(TMagic.MaxTrain), typeof(int[]));
        CheckProperty(typeof(TMagic), nameof(TMagic.btTrainLv), typeof(byte));
        CheckProperty(typeof(TMagic), nameof(TMagic.btJob), typeof(byte));
        CheckProperty(typeof(TMagic), nameof(TMagic.wMagicIdx), typeof(ushort));
        CheckProperty(typeof(TMagic), nameof(TMagic.dwMagicDelayTime), typeof(uint));
        CheckProperty(typeof(TMagic), nameof(TMagic.wDefSpell), typeof(ushort));
        CheckProperty(typeof(TMagic), nameof(TMagic.wDefPower), typeof(ushort));
        CheckProperty(typeof(TMagic), nameof(TMagic.wMaxPower), typeof(ushort));
        CheckProperty(typeof(TMagic), nameof(TMagic.wDefMaxPower), typeof(ushort));
        CheckProperty(typeof(TMagic), nameof(TMagic.sDescr), typeof(string));
        CheckProperty(typeof(TMagic), nameof(TMagic.CanUpgrade), typeof(int));
        CheckProperty(typeof(TMagic), nameof(TMagic.MaxUpgradeLevel), typeof(int));
        Check(!typeof(TMagic).GetProperty(nameof(TMagic.TrainLevel))!.CanWrite &&
              !typeof(TMagic).GetProperty(nameof(TMagic.MaxTrain))!.CanWrite,
            "TrainLevel and MaxTrain arrays cannot be replaced");

        CheckProperty(typeof(TUserMagic), nameof(TUserMagic.MagicInfo), typeof(TMagic));
        CheckProperty(typeof(TUserMagic), nameof(TUserMagic.MagicAttr), typeof(M2MagicAttribute));
        CheckProperty(typeof(TUserMagic), nameof(TUserMagic.wMagIdx), typeof(ushort));
        CheckProperty(typeof(TUserMagic), nameof(TUserMagic.btLevel), typeof(byte));
        CheckProperty(typeof(TUserMagic), nameof(TUserMagic.btNewLevel), typeof(byte));
        CheckProperty(typeof(TUserMagic), nameof(TUserMagic.btKey), typeof(byte));
        CheckProperty(typeof(TUserMagic), nameof(TUserMagic.nTranPoint), typeof(int));
        CheckProperty(typeof(TUserMagic), nameof(TUserMagic.boUsesItemAdd), typeof(bool));

        Check(TMagic.TrainLevelCount == 16 && TMagic.TrainLevelHigh == 15,
            "TMagic exposes the fixed Delphi array bounds 0..15");

        var magic = new TMagic();
        Check(magic.MagicAttr == M2MagicAttribute.Human &&
              magic.wMagicId == 0 &&
              magic.sMagicName.Length == 0 &&
              magic.btEffectType == 0 &&
              magic.btEffect == 0 &&
              magic.wSpell == 0 &&
              magic.wPower == 0 &&
              magic.btTrainLv == 0 &&
              magic.btJob == 0 &&
              magic.wMagicIdx == 0 &&
              magic.dwMagicDelayTime == 0 &&
              magic.wDefSpell == 0 &&
              magic.wDefPower == 0 &&
              magic.wMaxPower == 0 &&
              magic.wDefMaxPower == 0 &&
              magic.sDescr.Length == 0 &&
              magic.CanUpgrade == 0 &&
              magic.MaxUpgradeLevel == 0,
            "TMagic zero defaults match FillChar(Magic^, SizeOf(TMagic), #0)");
        Check(magic.TrainLevel.Length == 16 &&
              magic.MaxTrain.Length == 16 &&
              magic.TrainLevel.All(value => value == 0) &&
              magic.MaxTrain.All(value => value == 0),
            "TMagic arrays initialize to 16 zero slots");

        var userMagic = new TUserMagic();
        Check(userMagic.MagicInfo is null &&
              userMagic.MagicAttr == M2MagicAttribute.Human &&
              userMagic.wMagIdx == 0 &&
              userMagic.btLevel == 0 &&
              userMagic.btNewLevel == 0 &&
              userMagic.btKey == 0 &&
              userMagic.nTranPoint == 0 &&
              !userMagic.boUsesItemAdd,
            "TUserMagic managed defaults match the normal all-fields-set source paths");
    }

    private static void CheckDummyNormalization()
    {
        var magic = new TMagic { btTrainLv = 3 };
        magic.TrainLevel[0] = 1;
        magic.TrainLevel[15] = 200;

        var keptLow = new TUserMagic { MagicInfo = magic, btLevel = 0 };
        var keptConfiguredGap = new TUserMagic { MagicInfo = magic, btLevel = 7 };
        var keptHigh = new TUserMagic { MagicInfo = magic, btLevel = 15 };
        var resetFirstInvalid = new TUserMagic
        {
            MagicInfo = magic,
            btLevel = 16,
            btNewLevel = 19,
            btKey = 23,
            nTranPoint = 29,
            boUsesItemAdd = true
        };
        var resetByteHigh = new TUserMagic { MagicInfo = magic, btLevel = byte.MaxValue };

        DummyMagicTrainingPolicy.NormalizeUserMagicLevels(new List<TUserMagic>
        {
            keptLow, keptConfiguredGap, keptHigh, resetFirstInvalid, resetByteHigh
        });

        Check(keptLow.btLevel == 0 && keptConfiguredGap.btLevel == 7 && keptHigh.btLevel == 15,
            "Dummy normalization preserves 0..15 and ignores the lower btTrainLv limit");
        Check(resetFirstInvalid.btLevel == 0 && resetByteHigh.btLevel == 0,
            "Dummy normalization clears levels 16..255");
        Check(resetFirstInvalid.btNewLevel == 19 &&
              resetFirstInvalid.btKey == 23 &&
              resetFirstInvalid.nTranPoint == 29 &&
              resetFirstInvalid.boUsesItemAdd,
            "Dummy normalization changes only btLevel");

        DummyMagicTrainingPolicy.NormalizeUserMagicLevels(new List<TUserMagic>());
        ExpectThrows<ArgumentNullException>(
            () => DummyMagicTrainingPolicy.NormalizeUserMagicLevels(null!),
            "null magic list");
        ExpectThrows<InvalidOperationException>(
            () => DummyMagicTrainingPolicy.NormalizeUserMagicLevels(new List<TUserMagic> { null! }),
            "null magic list item");
        ExpectThrows<InvalidOperationException>(
            () => DummyMagicTrainingPolicy.NormalizeUserMagicLevels(
                new List<TUserMagic> { new TUserMagic { MagicInfo = null, btLevel = 20 } }),
            "user magic without MagicInfo");
    }

    private static void CheckDelphiNarrowing()
    {
        Check(DelphiMagicNarrowing.NarrowWord(-1) == ushort.MaxValue &&
              DelphiMagicNarrowing.NarrowWord(0x12345) == 0x2345 &&
              DelphiMagicNarrowing.NarrowWord(65536) == 0 &&
              DelphiMagicNarrowing.NarrowWord(65537) == 1 &&
              DelphiMagicNarrowing.NarrowWord(long.MaxValue) == ushort.MaxValue &&
              DelphiMagicNarrowing.NarrowWord(long.MinValue) == 0,
            "Word assignment keeps the low 16 bits for signed wide inputs");

        Check(DelphiMagicNarrowing.NarrowByte(-1) == 255 &&
              DelphiMagicNarrowing.NarrowByte(-256) == 0 &&
              DelphiMagicNarrowing.NarrowByte(-257) == 255 &&
              DelphiMagicNarrowing.NarrowByte(256) == 0 &&
              DelphiMagicNarrowing.NarrowByte(257) == 1 &&
              DelphiMagicNarrowing.NarrowByte(long.MaxValue) == 255 &&
              DelphiMagicNarrowing.NarrowByte(long.MinValue) == 0,
            "Byte assignment keeps the low 8 bits for signed wide inputs");

        Check((byte)DelphiMagicNarrowing.NarrowMagicAttribute(-1) == 255 &&
              DelphiMagicNarrowing.NarrowMagicAttribute(256) == M2MagicAttribute.Human &&
              DelphiMagicNarrowing.NarrowMagicAttribute(257) == M2MagicAttribute.Hero &&
              (byte)DelphiMagicNarrowing.NarrowMagicAttribute(5) == 5 &&
              (byte)DelphiMagicNarrowing.NarrowMagicAttribute(long.MaxValue) == 255,
            "TMagicAttr cast retains the low byte without Enum.IsDefined validation");

        Check(DelphiMagicNarrowing.NarrowByteAfterMin(255, 255) == 255 &&
              DelphiMagicNarrowing.NarrowByteAfterMin(256, 255) == 255 &&
              DelphiMagicNarrowing.NarrowByteAfterMin(int.MaxValue, 255) == 255 &&
              DelphiMagicNarrowing.NarrowByteAfterMin(-1, 255) == 255 &&
              DelphiMagicNarrowing.NarrowByteAfterMin(-256, 255) == 0 &&
              DelphiMagicNarrowing.NarrowByteAfterMin(int.MinValue, 255) == 0,
            "Min(Level, 255) clamps positive values before unchecked Byte narrowing");
        Check(DelphiMagicNarrowing.NarrowByteAfterMin(-1, UserMagicStatePolicy.CommandNewLevelCap) == 255 &&
              DelphiMagicNarrowing.NarrowByteAfterMin(100, UserMagicStatePolicy.CommandNewLevelCap) == 100 &&
              DelphiMagicNarrowing.NarrowByteAfterMin(101, UserMagicStatePolicy.CommandNewLevelCap) == 100,
            "Min(100, nNewLevel) caps at 100 but still wraps negative values into Byte");
    }

    private static void CheckMagicKeyDefaultsAndToggle()
    {
        Check(UserMagicStatePolicy.DefaultTrainedMagicKey(false, false, M2MagicAttribute.Human) == 0 &&
              UserMagicStatePolicy.DefaultTrainedMagicKey(false, false, M2MagicAttribute.Continuous) == 0 &&
              UserMagicStatePolicy.DefaultTrainedMagicKey(false, false, (M2MagicAttribute)255) == 0,
            "ordinary player learned skills default to key zero");
        Check(UserMagicStatePolicy.DefaultTrainedMagicKey(true, false, M2MagicAttribute.Human) == 0x70 &&
              UserMagicStatePolicy.DefaultTrainedMagicKey(false, true, M2MagicAttribute.Human) == 0x70 &&
              UserMagicStatePolicy.DefaultTrainedMagicKey(false, false, M2MagicAttribute.Defense) == 0x70 &&
              UserMagicStatePolicy.DefaultTrainedMagicKey(false, false, M2MagicAttribute.Attack) == 0x70,
            "heroes, dummies, defense, and attack skills default to VK_F1");

        Check(UserMagicStatePolicy.CommandKeyAfterChange(0, 123, M2MagicAttribute.Defense) == 0x70 &&
              UserMagicStatePolicy.CommandKeyAfterChange(0x70, 0, M2MagicAttribute.Defense) == 0 &&
              UserMagicStatePolicy.CommandKeyAfterChange(1, 0, M2MagicAttribute.Attack) == 0,
            "defense and attack command keys toggle between zero and VK_F1");
        Check(UserMagicStatePolicy.CommandKeyAfterChange(0, 0x170, M2MagicAttribute.Human) == 0x70 &&
              UserMagicStatePolicy.CommandKeyAfterChange(0, -1, M2MagicAttribute.Continuous) == 255 &&
              UserMagicStatePolicy.CommandKeyAfterChange(0x70, 256, M2MagicAttribute.Human) == 0 &&
              UserMagicStatePolicy.CommandKeyAfterChange(0, 257, M2MagicAttribute.Hero) == 1,
            "non-defense command keys assign the requested key with unchecked Byte narrowing");
    }

    private static void CheckTrainingGate()
    {
        var magic = new TMagic { btTrainLv = 2 };
        magic.TrainLevel[0] = 10;
        magic.TrainLevel[1] = 15;
        magic.TrainLevel[15] = 200;
        var userMagic = new TUserMagic { MagicInfo = magic, btLevel = 0 };
        var host = new TrainingHost { RaceServer = 0, InternalPowerLevel = 10 };

        host.ResetReads();
        Check(!UserMagicTrainingPolicy.CanTrain(null, host) &&
              host.RaceReads == 0 &&
              host.InternalPowerLevelReads == 0,
            "null user magic exits before reading actor race or internal power");

        userMagic.MagicInfo = null;
        host.ResetReads();
        Check(!UserMagicTrainingPolicy.CanTrain(userMagic, host) &&
              host.RaceReads == 0 &&
              host.InternalPowerLevelReads == 0,
            "missing MagicInfo exits before reading actor race or internal power");

        userMagic.MagicInfo = magic;
        host.RaceServer = 150;
        host.InternalPowerLevel = ushort.MaxValue;
        host.ResetReads();
        Check(!UserMagicTrainingPolicy.CanTrain(userMagic, host) &&
              host.RaceReads == 1 &&
              host.InternalPowerLevelReads == 0,
            "play-monster race 150 is rejected by TrainSkillNG before the level table is read");
        host.RaceServer = 2;
        host.ResetReads();
        Check(!UserMagicTrainingPolicy.CanTrain(userMagic, host) &&
              host.RaceReads == 1 &&
              host.InternalPowerLevelReads == 0,
            "non-player/non-hero race is rejected before the level table is read");

        host.RaceServer = 0;
        magic.btTrainLv = 0;
        host.InternalPowerLevel = ushort.MaxValue;
        host.ResetReads();
        Check(!UserMagicTrainingPolicy.CanTrain(userMagic, host) &&
              host.InternalPowerLevelReads == 0,
            "btTrainLv zero never passes the strict level comparison");

        magic.btTrainLv = 1;
        userMagic.btLevel = 1;
        host.ResetReads();
        Check(!UserMagicTrainingPolicy.CanTrain(userMagic, host) &&
              host.InternalPowerLevelReads == 0,
            "btLevel equal to btTrainLv is the highest non-trainable level");

        magic.btTrainLv = 2;
        userMagic.btLevel = 0;
        host.InternalPowerLevel = 9;
        host.ResetReads();
        Check(!UserMagicTrainingPolicy.CanTrain(userMagic, host) &&
              host.InternalPowerLevelReads == 1,
            "internal power below TrainLevel[btLevel] blocks training");
        host.InternalPowerLevel = 10;
        Check(UserMagicTrainingPolicy.CanTrain(userMagic, host),
            "internal power equal to TrainLevel[btLevel] allows training");
        host.RaceServer = 1;
        host.InternalPowerLevel = 15;
        userMagic.btLevel = 1;
        Check(UserMagicTrainingPolicy.CanTrain(userMagic, host),
            "hero race uses the same TrainLevel threshold");

        var highSlotMagic = new TMagic { btTrainLv = 16 };
        highSlotMagic.TrainLevel[15] = 200;
        var highSlotUser = new TUserMagic { MagicInfo = highSlotMagic, btLevel = 15 };
        var highSlotHost = new TrainingHost { RaceServer = 0, InternalPowerLevel = 199 };
        Check(!UserMagicTrainingPolicy.CanTrain(highSlotUser, highSlotHost),
            "slot 15 is still guarded by its TrainLevel value");
        highSlotHost.InternalPowerLevel = 200;
        Check(UserMagicTrainingPolicy.CanTrain(highSlotUser, highSlotHost),
            "slot 15 is the final valid TrainLevel index");

        var outOfBoundsMagic = new TMagic { btTrainLv = 17 };
        var outOfBoundsUser = new TUserMagic { MagicInfo = outOfBoundsMagic, btLevel = 16 };
        var outOfBoundsHost = new TrainingHost { RaceServer = 0, InternalPowerLevel = ushort.MaxValue };
        outOfBoundsHost.ResetReads();
        InvalidOperationException boundary = ExpectThrows<InvalidOperationException>(
            () => UserMagicTrainingPolicy.CanTrain(outOfBoundsUser, outOfBoundsHost),
            "TrainLevel index 16");
        Check(boundary.Message.Contains("TrainLevel[16]", StringComparison.Ordinal) &&
              outOfBoundsHost.InternalPowerLevelReads == 0,
            "out-of-bounds TrainLevel access fails explicitly before reading m_AbilNG.Level");

        outOfBoundsHost.RaceServer = 150;
        outOfBoundsHost.ResetReads();
        Check(!UserMagicTrainingPolicy.CanTrain(outOfBoundsUser, outOfBoundsHost) &&
              outOfBoundsHost.InternalPowerLevelReads == 0,
            "short-circuit race rejection avoids the invalid TrainLevel index");
        outOfBoundsHost.RaceServer = 0;
        outOfBoundsMagic.btTrainLv = 16;
        outOfBoundsHost.ResetReads();
        Check(!UserMagicTrainingPolicy.CanTrain(outOfBoundsUser, outOfBoundsHost) &&
              outOfBoundsHost.InternalPowerLevelReads == 0,
            "btLevel >= btTrainLv short-circuits before the invalid index");

        var highByteMagic = new TMagic { btTrainLv = 255 };
        var highByteUser = new TUserMagic { MagicInfo = highByteMagic, btLevel = 255 };
        Check(!UserMagicTrainingPolicy.CanTrain(highByteUser, outOfBoundsHost),
            "btLevel 255 with btTrainLv 255 returns false without indexing");
        ExpectThrows<ArgumentNullException>(
            () => UserMagicTrainingPolicy.CanTrain(userMagic, null!),
            "null training host");
    }

    private static void CheckTrainSkillArithmetic()
    {
        foreach (byte race in new byte[] { 0, 1, 150 })
        {
            var userMagic = new TUserMagic { nTranPoint = 0 };
            var host = new TrainingHost { RaceServer = race, FastTrain = true };
            UserMagicTrainingPolicy.TrainSkill(userMagic, 5, host);
            Check(userMagic.nTranPoint == 15,
                $"fast train multiplies by three for race {race}");
        }

        foreach (byte race in new byte[] { 2, 149, 151, 255 })
        {
            var userMagic = new TUserMagic { nTranPoint = 0 };
            var host = new TrainingHost { RaceServer = race, FastTrain = true };
            UserMagicTrainingPolicy.TrainSkill(userMagic, 5, host);
            Check(userMagic.nTranPoint == 5,
                $"fast train does not multiply for race {race}");
        }

        var noFastUser = new TUserMagic { nTranPoint = 0 };
        var noFastHost = new TrainingHost { RaceServer = 0, FastTrain = false };
        UserMagicTrainingPolicy.TrainSkill(noFastUser, 5, noFastHost);
        Check(noFastUser.nTranPoint == 5,
            "fast train flag false preserves the increment");

        var noDefinitionUser = new TUserMagic { MagicInfo = null, nTranPoint = 7 };
        var noDefinitionHost = new TrainingHost { RaceServer = 150, FastTrain = true };
        UserMagicTrainingPolicy.TrainSkill(noDefinitionUser, 3, noDefinitionHost);
        Check(noDefinitionUser.nTranPoint == 16,
            "TrainSkill does not require MagicInfo and supports play-monster fast training");

        var multiplyWrap = new TUserMagic { nTranPoint = 5 };
        UserMagicTrainingPolicy.TrainSkill(
            multiplyWrap,
            715_827_883,
            new TrainingHost { RaceServer = 0, FastTrain = true });
        Check(multiplyWrap.nTranPoint == -2_147_483_642,
            "fast-train multiplication and addition follow unchecked Int32 wraparound");

        var addOverflow = new TUserMagic { nTranPoint = int.MaxValue };
        UserMagicTrainingPolicy.TrainSkill(
            addOverflow,
            1,
            new TrainingHost { RaceServer = 2, FastTrain = true });
        Check(addOverflow.nTranPoint == int.MinValue,
            "Int32 addition overflow wraps to Int32.MinValue");

        var subtractWrap = new TUserMagic { nTranPoint = int.MinValue };
        UserMagicTrainingPolicy.TrainSkill(
            subtractWrap,
            -1,
            new TrainingHost { RaceServer = 2, FastTrain = false });
        Check(subtractWrap.nTranPoint == int.MaxValue,
            "negative increment wraps Int32.MinValue to Int32.MaxValue");

        var maxMultiply = new TUserMagic { nTranPoint = 0 };
        UserMagicTrainingPolicy.TrainSkill(
            maxMultiply,
            int.MaxValue,
            new TrainingHost { RaceServer = 0, FastTrain = true });
        Check(maxMultiply.nTranPoint == int.MaxValue - 2,
            "Int32.MaxValue times three wraps to 2147483645");

        var minMultiply = new TUserMagic { nTranPoint = 0 };
        UserMagicTrainingPolicy.TrainSkill(
            minMultiply,
            int.MinValue,
            new TrainingHost { RaceServer = 0, FastTrain = true });
        Check(minMultiply.nTranPoint == int.MinValue,
            "Int32.MinValue times three wraps back to Int32.MinValue");

        ExpectThrows<ArgumentNullException>(
            () => UserMagicTrainingPolicy.TrainSkill(null!, 1, noFastHost),
            "null user magic passed to TrainSkill");
        ExpectThrows<ArgumentNullException>(
            () => UserMagicTrainingPolicy.TrainSkill(noFastUser, 1, null!),
            "null host passed to TrainSkill");
    }

    private static void CheckTrainSkillNG()
    {
        var magic = new TMagic
        {
            wMagicId = 1234,
            wMagicIdx = 4321,
            MagicAttr = M2MagicAttribute.Human,
            btTrainLv = 1
        };
        magic.TrainLevel[0] = 0;
        magic.MaxTrain[0] = 100;
        var userMagic = new TUserMagic
        {
            MagicInfo = magic,
            MagicAttr = M2MagicAttribute.Defense,
            wMagIdx = 4321,
            btLevel = 0,
            btNewLevel = 7,
            btKey = 9,
            nTranPoint = 4,
            boUsesItemAdd = true
        };
        var host = new TrainingHost { RaceServer = 0, InternalPowerLevel = 10 };
        int requestedBound = -1;
        bool entered = UserMagicTrainingPolicy.TrainSkillNG(
            userMagic,
            host,
            bound =>
            {
                requestedBound = bound;
                return 0;
            });

        Check(entered && requestedBound == 3,
            "TrainSkillNG passes Random(3) only after all eligibility checks pass");
        Check(userMagic.nTranPoint == 5 &&
              userMagic.btLevel == 0 &&
              userMagic.btNewLevel == 7 &&
              userMagic.btKey == 9 &&
              userMagic.boUsesItemAdd,
            "non-leveling TrainSkillNG changes only nTranPoint");
        Check(host.DelayMessages.Count == 1 &&
              host.UpdateMessages.Count == 0 &&
              host.Calls.SequenceEqual(new[] { "Delay:3000" }),
            "failed level-up queues one SendDelayMsg-style 3000 ms update");
        UserMagicExperienceMessage delay = host.DelayMessages[0];
        Check(delay.MagicId == 1234 &&
              delay.Level == 0 &&
              delay.NewLevel == 7 &&
              delay.TrainPoint == 5 &&
              delay.MagicAttribute == M2MagicAttribute.Defense &&
              delay.DelayMilliseconds == 3000 &&
              delay.PackedLevels == 0x0700,
            "3000 ms message uses MagicInfo.wMagicId and MakeWord(level, newLevel)");

        int randomCalls = 0;
        var rejectedMagic = new TMagic { btTrainLv = 1 };
        rejectedMagic.TrainLevel[0] = 10;
        var rejectedUser = new TUserMagic { MagicInfo = rejectedMagic, nTranPoint = 3 };
        var rejectedHost = new TrainingHost { RaceServer = 0, InternalPowerLevel = 9 };
        bool rejected = UserMagicTrainingPolicy.TrainSkillNG(
            rejectedUser,
            rejectedHost,
            _ =>
            {
                randomCalls++;
                return 0;
            });
        Check(!rejected &&
              randomCalls == 0 &&
              rejectedUser.nTranPoint == 3 &&
              rejectedHost.Calls.Count == 0,
            "ineligible TrainSkillNG does not consume randomness or emit messages");

        rejectedHost.RaceServer = 150;
        rejectedHost.InternalPowerLevel = ushort.MaxValue;
        Check(!UserMagicTrainingPolicy.TrainSkillNG(
                rejectedUser,
                rejectedHost,
                _ =>
                {
                    randomCalls++;
                    return 0;
                }) &&
              randomCalls == 0,
            "play monster is not eligible for the TrainSkillNG gate");

        var fastUser = new TUserMagic
        {
            MagicInfo = magic,
            btLevel = 0,
            nTranPoint = 1
        };
        var fastHost = new TrainingHost
        {
            RaceServer = 0,
            InternalPowerLevel = 10,
            FastTrain = true
        };
        Check(UserMagicTrainingPolicy.TrainSkillNG(fastUser, fastHost, _ => 2) &&
              fastUser.nTranPoint == 10,
            "TrainSkillNG applies fast train to Random(3)+1 before adding");

        var invalidRandomUser = new TUserMagic
        {
            MagicInfo = magic,
            btLevel = 0,
            nTranPoint = 4
        };
        var invalidRandomHost = new TrainingHost { RaceServer = 0, InternalPowerLevel = 10 };
        ExpectThrows<InvalidOperationException>(
            () => UserMagicTrainingPolicy.TrainSkillNG(invalidRandomUser, invalidRandomHost, _ => 3),
            "Random(3) callback result three");
        ExpectThrows<InvalidOperationException>(
            () => UserMagicTrainingPolicy.TrainSkillNG(invalidRandomUser, invalidRandomHost, _ => -1),
            "Random(3) callback result -1");
        Check(invalidRandomUser.nTranPoint == 4 && invalidRandomHost.Calls.Count == 0,
            "invalid random provider output fails before mutating training state");

        var boundaryMagic = new TMagic { btTrainLv = 17 };
        var boundaryUser = new TUserMagic { MagicInfo = boundaryMagic, btLevel = 16 };
        var boundaryHost = new TrainingHost { RaceServer = 0, InternalPowerLevel = 65535 };
        randomCalls = 0;
        ExpectThrows<InvalidOperationException>(
            () => UserMagicTrainingPolicy.TrainSkillNG(
                boundaryUser,
                boundaryHost,
                _ =>
                {
                    randomCalls++;
                    return 0;
                }),
            "TrainSkillNG out-of-bounds TrainLevel index");
        Check(randomCalls == 0 && boundaryHost.Calls.Count == 0 && boundaryUser.btLevel == 16,
            "TrainLevel boundary failure occurs before RNG, state mutation, or callbacks");

        var levelingMagic = new TMagic { wMagicId = 55, btTrainLv = 2 };
        levelingMagic.TrainLevel[0] = 0;
        levelingMagic.MaxTrain[0] = 0;
        var levelingUser = new TUserMagic
        {
            MagicInfo = levelingMagic,
            btLevel = 0,
            btNewLevel = 9,
            nTranPoint = 0
        };
        var levelingHost = new TrainingHost
        {
            RaceServer = 0,
            InternalPowerLevel = 10,
            HitPoint = 10,
            RecalcHitPoint = 11
        };
        Check(UserMagicTrainingPolicy.TrainSkillNG(levelingUser, levelingHost, _ => 0),
            "leveling TrainSkillNG executes training path");
        Check(levelingUser.btLevel == 1 &&
              levelingUser.nTranPoint == 1 &&
              levelingHost.UpdateMessages.Count == 1 &&
              levelingHost.DelayMessages.Count == 0,
            "successful level-up suppresses the outer 3000 ms notification");
        Check(levelingHost.Calls.SequenceEqual(new[]
            {
                "UpdateDelay:800", "RecalcAbilitys", "SubAbility"
            }),
            "level-up TrainSkillNG update order");

        ExpectThrows<ArgumentNullException>(
            () => UserMagicTrainingPolicy.TrainSkillNG(userMagic, host, null!),
            "null random provider");
    }

    private static void CheckMagicLevelup()
    {
        var fixture = CreateLevelUpFixture();
        ExpectThrows<ArgumentNullException>(
            () => UserMagicTrainingPolicy.CheckMagicLevelup(null!, fixture.Host),
            "null user magic passed to CheckMagicLevelup");
        ExpectThrows<ArgumentNullException>(
            () => UserMagicTrainingPolicy.CheckMagicLevelup(fixture.User, null!),
            "null host passed to CheckMagicLevelup");

        var noInfoUser = new TUserMagic { MagicInfo = null, nTranPoint = 50, btLevel = 3 };
        var noInfoHost = new TrainingHost();
        Check(!UserMagicTrainingPolicy.CheckMagicLevelup(noInfoUser, noInfoHost) &&
              noInfoUser.nTranPoint == 50 &&
              noInfoUser.btLevel == 3 &&
              noInfoHost.Calls.Count == 0,
            "CheckMagicLevelup returns false without side effects when MagicInfo is nil");

        fixture.User.nTranPoint = 9;
        Check(!UserMagicTrainingPolicy.CheckMagicLevelup(fixture.User, fixture.Host) &&
              fixture.User.nTranPoint == 9 &&
              fixture.User.btLevel == 0 &&
              fixture.Host.Calls.Count == 0,
            "experience one point below MaxTrain produces no mutation or callback");

        fixture.User.nTranPoint = 10;
        Check(UserMagicTrainingPolicy.CheckMagicLevelup(fixture.User, fixture.Host),
            "experience equal to MaxTrain levels up");
        Check(fixture.User.nTranPoint == 0 &&
              fixture.User.btLevel == 1 &&
              fixture.User.btNewLevel == 17 &&
              fixture.User.wMagIdx == 4000 &&
              fixture.User.btKey == 5 &&
              fixture.User.boUsesItemAdd,
            "equal-threshold level-up subtracts MaxTrain and increments only btLevel");
        Check(fixture.Host.Calls.SequenceEqual(new[]
            {
                "UpdateDelay:800", "RecalcAbilitys", "SubAbility"
            }) &&
              fixture.Host.CallCountBeforeRecalc == 1,
            "level-up update precedes RecalcAbilitys and RM_SUBABILITY");
        UserMagicExperienceMessage update = fixture.Host.UpdateMessages[0];
        Check(update.MagicId == 77 &&
              update.Level == 1 &&
              update.NewLevel == 17 &&
              update.TrainPoint == 0 &&
              update.MagicAttribute == M2MagicAttribute.Hero &&
              update.DelayMilliseconds == 800 &&
              update.PackedLevels == 0x1101,
            "800 ms update carries post-level state, MagicInfo id, and UserMagic attribute");

        var above = CreateLevelUpFixture();
        above.User.nTranPoint = 27;
        Check(UserMagicTrainingPolicy.CheckMagicLevelup(above.User, above.Host) &&
              above.User.nTranPoint == 17 &&
              above.User.btLevel == 1,
            "experience above MaxTrain preserves the remainder");

        var hero = CreateLevelUpFixture();
        hero.Host.RaceServer = 1;
        Check(UserMagicTrainingPolicy.CheckMagicLevelup(hero.User, hero.Host) &&
              hero.Host.Calls.SequenceEqual(new[]
              {
                  "UpdateDelay:800", "RecalcAbilitys", "SubAbility"
              }),
            "hero race recalculates abilities just like a player");

        var monster = CreateLevelUpFixture();
        monster.Host.RaceServer = 2;
        Check(UserMagicTrainingPolicy.CheckMagicLevelup(monster.User, monster.Host) &&
              monster.Host.Calls.SequenceEqual(new[] { "UpdateDelay:800" }),
            "non-player/non-hero race sends update without RecalcAbilitys");

        var playMonster = CreateLevelUpFixture();
        playMonster.Host.RaceServer = 150;
        Check(UserMagicTrainingPolicy.CheckMagicLevelup(playMonster.User, playMonster.Host) &&
              playMonster.Host.Calls.SequenceEqual(new[] { "UpdateDelay:800" }),
            "play-monster race is excluded from RecalcAbilitys in CheckMagicLevelup");

        var noTrainMagic = new TMagic { btTrainLv = 0 };
        var noTrainUser = new TUserMagic
        {
            MagicInfo = noTrainMagic,
            btLevel = 0,
            nTranPoint = int.MaxValue
        };
        var noTrainHost = new TrainingHost();
        Check(!UserMagicTrainingPolicy.CheckMagicLevelup(noTrainUser, noTrainHost) &&
              noTrainUser.nTranPoint == int.MaxValue &&
              noTrainUser.btLevel == 0 &&
              noTrainHost.Calls.Count == 0,
            "btTrainLv zero blocks level-up even with maximum experience");

        var highLevelMagic = new TMagic { btTrainLv = 16 };
        highLevelMagic.MaxTrain[15] = 5;
        var highLevelUser = new TUserMagic
        {
            MagicInfo = highLevelMagic,
            btLevel = 15,
            nTranPoint = 5
        };
        var highLevelHost = new TrainingHost { RaceServer = 2 };
        Check(UserMagicTrainingPolicy.CheckMagicLevelup(highLevelUser, highLevelHost) &&
              highLevelUser.btLevel == 16 &&
              highLevelUser.nTranPoint == 0,
            "slot 15 can level to the final btTrainLv value 16");
        Check(!UserMagicTrainingPolicy.CheckMagicLevelup(highLevelUser, highLevelHost) &&
              highLevelHost.UpdateMessages.Count == 1,
            "btLevel equal to btTrainLv 16 returns false without reading index 16");

        var outOfBoundsMagic = new TMagic { btTrainLv = 17 };
        var outOfBoundsUser = new TUserMagic
        {
            MagicInfo = outOfBoundsMagic,
            btLevel = 16,
            nTranPoint = 100
        };
        var outOfBoundsHost = new TrainingHost();
        InvalidOperationException boundary = ExpectThrows<InvalidOperationException>(
            () => UserMagicTrainingPolicy.CheckMagicLevelup(outOfBoundsUser, outOfBoundsHost),
            "CheckMagicLevelup MaxTrain index 16");
        Check(boundary.Message.Contains("MaxTrain[16]", StringComparison.Ordinal) &&
              outOfBoundsUser.btLevel == 16 &&
              outOfBoundsUser.nTranPoint == 100 &&
              outOfBoundsHost.Calls.Count == 0,
            "MaxTrain out-of-bounds failure occurs before mutation or callbacks");

        var byteLimitMagic = new TMagic { btTrainLv = 255 };
        var byteLimitUser = new TUserMagic
        {
            MagicInfo = byteLimitMagic,
            btLevel = 255,
            nTranPoint = int.MaxValue
        };
        Check(!UserMagicTrainingPolicy.CheckMagicLevelup(byteLimitUser, outOfBoundsHost),
            "btLevel 255 with btTrainLv 255 does not index MaxTrain");

        CheckThresholdCase(0, 0, true, 0, 1, "zero MaxTrain levels with zero points");
        CheckThresholdCase(-5, -5, true, 0, 1, "negative MaxTrain preserves subtraction semantics");
        CheckThresholdCase(-5, -6, false, -6, 0, "negative MaxTrain rejects a lower point total");
        CheckThresholdCase(int.MinValue, int.MinValue, true, 0, 1,
            "Int32.MinValue MaxTrain subtracts cleanly from itself");
        CheckThresholdCase(int.MinValue, 0, true, int.MinValue, 1,
            "subtracting Int32.MinValue wraps as unchecked Int32");

        var updateThrow = CreateLevelUpFixture();
        updateThrow.Host.ThrowOnUpdate = true;
        ExpectThrows<ProbeException>(
            () => UserMagicTrainingPolicy.CheckMagicLevelup(updateThrow.User, updateThrow.Host),
            "throwing update callback");
        Check(updateThrow.User.nTranPoint == 0 &&
              updateThrow.User.btLevel == 1 &&
              updateThrow.Host.RecalcCalls == 0 &&
              !updateThrow.Host.SeeHealGauge,
            "state mutation remains visible when the update callback throws");

        var recalcThrow = CreateLevelUpFixture();
        recalcThrow.Host.ThrowOnRecalc = true;
        ExpectThrows<ProbeException>(
            () => UserMagicTrainingPolicy.CheckMagicLevelup(recalcThrow.User, recalcThrow.Host),
            "throwing RecalcAbilitys callback");
        Check(recalcThrow.User.btLevel == 1 &&
              recalcThrow.Host.UpdateMessages.Count == 1 &&
              recalcThrow.Host.RecalcCalls == 1 &&
              !recalcThrow.Host.SeeHealGauge,
            "RecalcAbilitys exception occurs after update dispatch and before sub_4C713C");

        var subAbilityThrow = CreateLevelUpFixture();
        subAbilityThrow.Magic.wMagicId = 28;
        subAbilityThrow.User.btLevel = 1;
        subAbilityThrow.User.nTranPoint = 0;
        subAbilityThrow.Magic.MaxTrain[1] = 0;
        subAbilityThrow.Host.ThrowOnSubAbility = true;
        ExpectThrows<ProbeException>(
            () => UserMagicTrainingPolicy.CheckMagicLevelup(
                subAbilityThrow.User,
                subAbilityThrow.Host),
            "throwing SendSubAbility callback");
        Check(subAbilityThrow.User.btLevel == 2 &&
              subAbilityThrow.Host.UpdateMessages.Count == 1 &&
              subAbilityThrow.Host.RecalcCalls == 1 &&
              !subAbilityThrow.Host.SeeHealGauge &&
              subAbilityThrow.Host.Calls[^1] == "SubAbility",
            "SendSubAbility exception prevents the later heal-gauge side effect");
    }

    private static void CheckThresholdCase(
        int maxTrain,
        int startPoints,
        bool expectedResult,
        int expectedPoints,
        byte expectedLevel,
        string description)
    {
        var magic = new TMagic { btTrainLv = 1 };
        magic.MaxTrain[0] = maxTrain;
        var userMagic = new TUserMagic
        {
            MagicInfo = magic,
            btLevel = 0,
            nTranPoint = startPoints
        };
        var host = new TrainingHost { RaceServer = 2 };
        bool result = UserMagicTrainingPolicy.CheckMagicLevelup(userMagic, host);
        Check(result == expectedResult &&
              userMagic.nTranPoint == expectedPoints &&
              userMagic.btLevel == expectedLevel,
            description);
    }

    private static void CheckHitPointNarrowing()
    {
        CheckHitPointPair(10, 10, false, "unchanged low hit point value");
        CheckHitPointPair(10, 11, true, "ordinary hit point change");
        CheckHitPointPair(300, 300, true,
            "Word 300 narrows to Byte 44 for the old snapshot but remains 300 for comparison");
        CheckHitPointPair(300, 44, false,
            "Word 300 to 44 matches the narrowed old Byte snapshot");
        CheckHitPointPair(44, 300, true, "Byte 44 compared with Word 300 differs");
        CheckHitPointPair(255, 511, true, "Word 511 compared with old Byte 255 differs");
        CheckHitPointPair(ushort.MaxValue, 255, false,
            "Word 65535 narrows to Byte 255 and compares equal to new Word 255");
        CheckHitPointPair(ushort.MaxValue, ushort.MaxValue, true,
            "unchanged Word 65535 still differs from its Byte 255 snapshot");
        CheckHitPointPair(0, 256, true, "Word 256 differs from old Byte zero");
    }

    private static void CheckHitPointPair(
        ushort initialHitPoint,
        ushort recalculatedHitPoint,
        bool expectSubAbility,
        string description)
    {
        var magic = new TMagic { wMagicId = 77, btTrainLv = 1 };
        magic.MaxTrain[0] = 0;
        var userMagic = new TUserMagic
        {
            MagicInfo = magic,
            btLevel = 0,
            nTranPoint = 0
        };
        var host = new TrainingHost
        {
            RaceServer = 0,
            HitPoint = initialHitPoint,
            RecalcHitPoint = recalculatedHitPoint
        };
        Check(UserMagicTrainingPolicy.CheckMagicLevelup(userMagic, host),
            $"level-up fixture for hit point case: {description}");
        bool sent = host.Calls.Contains("SubAbility");
        Check(sent == expectSubAbility, description);
    }

    private static void CheckHealGaugeSideEffect()
    {
        var nullHost = new TrainingHost();
        UserMagicTrainingPolicy.ApplyHealGaugeVisibility(null, nullHost);
        Check(!nullHost.SeeHealGauge && nullHost.Calls.Count == 0,
            "sub_4C713C ignores a null user magic");

        CheckGaugeCase("human level one", M2MagicAttribute.Human, true, 28, 1, 28,
            false, false, false);
        CheckGaugeCase("human level two", M2MagicAttribute.Human, true, 28, 2, 28,
            false, true, true);
        CheckGaugeCase("hero level three", M2MagicAttribute.Hero, true, 28, 3, 28,
            false, true, true);
        CheckGaugeCase("continuous attribute", M2MagicAttribute.Continuous, true, 28, 2, 28,
            false, false, false);
        CheckGaugeCase("defense attribute", M2MagicAttribute.Defense, true, 28, 2, 28,
            false, false, false);
        CheckGaugeCase("attack attribute", M2MagicAttribute.Attack, true, 28, 2, 28,
            false, false, false);
        CheckGaugeCase("undefined attribute", (M2MagicAttribute)255, true, 28, 2, 28,
            false, false, false);
        CheckGaugeCase("wrong MagicInfo id", M2MagicAttribute.Human, true, 27, 2, 28,
            false, false, false);
        CheckGaugeCase("missing MagicInfo", M2MagicAttribute.Human, false, 28, 2, 28,
            false, false, false);
        CheckGaugeCase("MagicInfo id ignores wMagIdx", M2MagicAttribute.Human, true, 28, 2, 99,
            false, true, true);
        CheckGaugeCase("existing true on nonqualifying skill",
            M2MagicAttribute.Continuous, true, 28, 1, 28, true, true, false);

        var magic = new TMagic { wMagicId = 28, btTrainLv = 2 };
        magic.MaxTrain[1] = 0;
        var userMagic = new TUserMagic
        {
            MagicInfo = magic,
            MagicAttr = M2MagicAttribute.Hero,
            wMagIdx = 99,
            btLevel = 1,
            nTranPoint = 0
        };
        var monsterHost = new TrainingHost { RaceServer = 150 };
        Check(UserMagicTrainingPolicy.CheckMagicLevelup(userMagic, monsterHost) &&
              userMagic.btLevel == 2 &&
              monsterHost.SeeHealGauge &&
              monsterHost.Calls.SequenceEqual(new[]
              {
                  "UpdateDelay:800", "SeeHealGauge=True"
              }),
            "sub_4C713C runs for play monster after the 800 ms update and without Recalc");

        var orderedMagic = new TMagic { wMagicId = 28, btTrainLv = 2 };
        orderedMagic.MaxTrain[1] = 0;
        var orderedUser = new TUserMagic
        {
            MagicInfo = orderedMagic,
            MagicAttr = M2MagicAttribute.Hero,
            btLevel = 1,
            nTranPoint = 0
        };
        var orderedHost = new TrainingHost
        {
            RaceServer = 0,
            HitPoint = 10,
            RecalcHitPoint = 11
        };
        Check(UserMagicTrainingPolicy.CheckMagicLevelup(orderedUser, orderedHost) &&
              orderedHost.Calls.SequenceEqual(new[]
              {
                  "UpdateDelay:800", "RecalcAbilitys", "SubAbility", "SeeHealGauge=True"
              }),
            "heal-gauge side effect is last in the player level-up order");
    }

    private static void CheckGaugeCase(
        string description,
        M2MagicAttribute magicAttr,
        bool hasDefinition,
        ushort definitionMagicId,
        byte level,
        ushort userMagicIndex,
        bool initialGauge,
        bool expectedGauge,
        bool expectWrite)
    {
        var host = new TrainingHost(HitPoint: 10);
        if (initialGauge)
        {
            host.SeeHealGauge = true;
            host.Calls.Clear();
        }

        var candidate = new TUserMagic
        {
            MagicInfo = hasDefinition
                ? new TMagic { wMagicId = definitionMagicId }
                : null,
            MagicAttr = magicAttr,
            wMagIdx = userMagicIndex,
            btLevel = level
        };

        UserMagicTrainingPolicy.ApplyHealGaugeVisibility(candidate, host);
        Check(host.SeeHealGauge == expectedGauge,
            $"heal gauge value for {description}");
        Check(host.Calls.Count == (expectWrite ? 1 : 0) &&
              (!expectWrite || host.Calls[0] == "SeeHealGauge=True"),
            $"heal gauge write behavior for {description}");
    }

    private static void CheckOwnershipStateAndDefaults()
    {
        var magic = new TMagic
        {
            wMagicId = 321,
            wMagicIdx = 654,
            MagicAttr = M2MagicAttribute.Continuous,
            btTrainLv = 3,
            btJob = 1
        };

        TUserMagic playerBook = UserMagicStatePolicy.CreateBookLearnedMagic(magic);
        Check(ReferenceEquals(playerBook.MagicInfo, magic) &&
              playerBook.MagicAttr == magic.MagicAttr &&
              playerBook.wMagIdx == magic.wMagicId &&
              playerBook.btLevel == 0 &&
              playerBook.btNewLevel == 0 &&
              playerBook.btKey == 0 &&
              playerBook.nTranPoint == 0 &&
              !playerBook.boUsesItemAdd,
            "player book learning creates a zero-level, non-item-added skill");

        TUserMagic heroBook = UserMagicStatePolicy.CreateBookLearnedMagic(
            magic,
            UserMagicStatePolicy.F1Key);
        Check(heroBook.btKey == UserMagicStatePolicy.F1Key &&
              heroBook.btLevel == 0 &&
              heroBook.btNewLevel == 0 &&
              heroBook.nTranPoint == 0 &&
              !heroBook.boUsesItemAdd,
            "hero book learning uses VK_F1 and the same non-item-added defaults");

        CheckItemCreationCase(magic, 0, false, 0, 0, "item skill level zero");
        CheckItemCreationCase(magic, 255, false, 255, 0, "item skill level 255");
        CheckItemCreationCase(magic, 256, false, 255, 0, "item skill level 256 clamps before narrowing");
        CheckItemCreationCase(magic, -1, false, 255, 0, "item skill negative level wraps");
        CheckItemCreationCase(magic, -256, false, 0, 0, "item skill -256 narrows to zero");
        CheckItemCreationCase(magic, int.MinValue, false, 0, 0, "item skill Int32.MinValue narrows");
        CheckItemCreationCase(magic, 3, true, 1, 3, "new-level item skill sets level one and new level");
        CheckItemCreationCase(magic, 300, true, 1, 255, "new-level item skill clamps new level");
        CheckItemCreationCase(magic, -1, true, 1, 255, "new-level negative item level wraps");
        CheckItemCreationCase(magic, 0, true, 1, 0, "new-level zero item level keeps new level zero");

        var list = new List<TUserMagic>();
        TUserMagic? added = UserMagicStatePolicy.TryAddItemAddedMagic(list, magic, 256, false);
        Check(added is not null &&
              list.Count == 1 &&
              ReferenceEquals(list[0], added) &&
              added.btLevel == 255 &&
              added.boUsesItemAdd,
            "TryAddItemAddedMagic resolves a fresh item-added skill");
        Check(UserMagicStatePolicy.TryAddItemAddedMagic(list, magic, 9, true) is null &&
              list.Count == 1,
            "existing same id/attribute suppresses an item-added duplicate");
        Check(UserMagicStatePolicy.TryAddItemAddedMagic(list, null, 1, false) is null &&
              list.Count == 1,
            "missing resolved magic does not add a skill");

        var suppressedMagic = new TMagic
        {
            wMagicId = 10,
            MagicAttr = M2MagicAttribute.Human
        };
        var suppressedList = new List<TUserMagic>
        {
            new() { MagicInfo = null, wMagIdx = 10, MagicAttr = M2MagicAttribute.Human }
        };
        Check(UserMagicStatePolicy.TryAddItemAddedMagic(
                suppressedList,
                suppressedMagic,
                1,
                false) is null &&
              suppressedList.Count == 1,
            "IsTrainingSkill ignores MagicInfo nil but still matches wMagIdx and MagicAttr");

        var differentAttributeList = new List<TUserMagic>
        {
            new() { MagicInfo = null, wMagIdx = 10, MagicAttr = M2MagicAttribute.Hero }
        };
        Check(UserMagicStatePolicy.TryAddItemAddedMagic(
                differentAttributeList,
                suppressedMagic,
                1,
                false) is not null &&
              differentAttributeList.Count == 2,
            "same id with a different MagicAttr is a distinct trained skill");

        var wideIndexList = new List<TUserMagic>
        {
            new() { MagicInfo = null, wMagIdx = ushort.MaxValue, MagicAttr = M2MagicAttribute.Human }
        };
        Check(UserMagicStatePolicy.IsTrainingSkill(
                wideIndexList,
                65535,
                M2MagicAttribute.Human),
            "IsTrainingSkill compares widened Word against Integer 65535");
        Check(!UserMagicStatePolicy.IsTrainingSkill(
                wideIndexList,
                -1,
                M2MagicAttribute.Human) &&
              !UserMagicStatePolicy.IsTrainingSkill(
                wideIndexList,
                65536,
                M2MagicAttribute.Human),
            "IsTrainingSkill does not narrow its Integer index to Word");
        Check(!UserMagicStatePolicy.IsTrainingSkill(
                new List<TUserMagic> { null! },
                0,
                M2MagicAttribute.Human),
            "IsTrainingSkill skips null list entries");

        var removable = UserMagicStatePolicy.CreateItemAddedMagic(magic, 1, false);
        Check(UserMagicStatePolicy.CanRemoveItemAddedMagic(0, removable),
            "player may remove a matched item-added skill");
        Check(!UserMagicStatePolicy.CanRemoveItemAddedMagic(1, removable) &&
              !UserMagicStatePolicy.CanRemoveItemAddedMagic(150, removable),
            "hero and play-monster races cannot execute DelItemSkill");
        var manuallyLearned = removable.Clone();
        manuallyLearned.boUsesItemAdd = false;
        Check(!UserMagicStatePolicy.CanRemoveItemAddedMagic(0, manuallyLearned),
            "DelItemSkill leaves manually learned skills untouched");
        Check(!UserMagicStatePolicy.CanRemoveItemAddedMagic(
                0,
                new TUserMagic { MagicInfo = null, boUsesItemAdd = true }) &&
              !UserMagicStatePolicy.CanRemoveItemAddedMagic(0, null),
            "removal eligibility requires a matched MagicInfo and non-null record");

        var original = new TUserMagic
        {
            MagicInfo = magic,
            MagicAttr = M2MagicAttribute.Attack,
            wMagIdx = 77,
            btLevel = 8,
            btNewLevel = 9,
            btKey = 0x70,
            nTranPoint = 123456,
            boUsesItemAdd = true
        };
        TUserMagic clone = original.Clone();
        Check(!ReferenceEquals(original, clone) &&
              ReferenceEquals(original.MagicInfo, clone.MagicInfo) &&
              clone.MagicAttr == original.MagicAttr &&
              clone.wMagIdx == original.wMagIdx &&
              clone.btLevel == original.btLevel &&
              clone.btNewLevel == original.btNewLevel &&
              clone.btKey == original.btKey &&
              clone.nTranPoint == original.nTranPoint &&
              clone.boUsesItemAdd == original.boUsesItemAdd,
            "TUserMagic.Clone copies every persisted field and preserves MagicInfo identity");
        clone.btLevel = 1;
        clone.nTranPoint = 0;
        clone.boUsesItemAdd = false;
        Check(original.btLevel == 8 &&
              original.nTranPoint == 123456 &&
              original.boUsesItemAdd,
            "clone mutation does not alter the source record");
        original.boUsesItemAdd = false;
        Check(!original.Clone().boUsesItemAdd,
            "Clone preserves a false boUsesItemAdd flag");
    }

    private static void CheckItemCreationCase(
        TMagic magic,
        int level,
        bool isNewLevel,
        byte expectedLevel,
        byte expectedNewLevel,
        string description)
    {
        TUserMagic userMagic = UserMagicStatePolicy.CreateItemAddedMagic(
            magic,
            level,
            isNewLevel);
        Check(ReferenceEquals(userMagic.MagicInfo, magic) &&
              userMagic.MagicAttr == magic.MagicAttr &&
              userMagic.wMagIdx == magic.wMagicId &&
              userMagic.btLevel == expectedLevel &&
              userMagic.btNewLevel == expectedNewLevel &&
              userMagic.btKey == 0 &&
              userMagic.nTranPoint == 0 &&
              userMagic.boUsesItemAdd,
            description);
    }

    private static (TMagic Magic, TUserMagic User, TrainingHost Host) CreateLevelUpFixture()
    {
        var magic = new TMagic
        {
            wMagicId = 77,
            MagicAttr = M2MagicAttribute.Human,
            btTrainLv = 3
        };
        magic.MaxTrain[0] = 10;
        magic.MaxTrain[1] = 20;
        var userMagic = new TUserMagic
        {
            MagicInfo = magic,
            MagicAttr = M2MagicAttribute.Hero,
            wMagIdx = 4000,
            btLevel = 0,
            btNewLevel = 17,
            btKey = 5,
            nTranPoint = 10,
            boUsesItemAdd = true
        };
        var host = new TrainingHost
        {
            RaceServer = 0,
            HitPoint = 10,
            RecalcHitPoint = 11
        };
        return (magic, userMagic, host);
    }

    private static void CheckProperty(Type owner, string name, Type expectedType)
    {
        PropertyInfo property = owner.GetProperty(
                name,
                BindingFlags.Instance | BindingFlags.Public) ??
            throw new InvalidOperationException($"FAILED: missing property {owner.Name}.{name}");
        Check(property.PropertyType == expectedType,
            $"{owner.Name}.{name} type is {expectedType.Name}");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("FAILED: " + message);
    }

    private static TException ExpectThrows<TException>(Action action, string description)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException exception)
        {
            return exception;
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"FAILED: {description}: expected {typeof(TException).Name}, " +
                $"received {exception.GetType().Name}: {exception.Message}",
                exception);
        }

        throw new InvalidOperationException(
            $"FAILED: {description}: expected {typeof(TException).Name}, no exception was thrown");
    }

    private static string Read(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName))
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');

    private static string Slice(
        string source,
        string startMarker,
        string endMarker,
        string description)
    {
        int startIndex = source.IndexOf(startMarker, StringComparison.Ordinal);
        Check(startIndex >= 0, $"{description}: missing start anchor '{startMarker}'");
        int bodyStart = startIndex + startMarker.Length;
        int endIndex = source.IndexOf(endMarker, bodyStart, StringComparison.Ordinal);
        Check(endIndex >= 0, $"{description}: missing end anchor '{endMarker}'");
        return source[bodyStart..endIndex];
    }

    private static void RequireAnchors(
        string source,
        string description,
        params string[] anchors)
    {
        foreach (string anchor in anchors)
        {
            Check(source.Contains(anchor, StringComparison.Ordinal),
                $"{description}: missing source anchor '{anchor}'");
        }
    }

    private sealed class ProbeException : Exception
    {
        public ProbeException(string message)
            : base(message)
        {
        }
    }

    private sealed class TrainingHost : IUserMagicTrainingHost
    {
        private byte _raceServer;
        private bool _fastTrain;
        private ushort _internalPowerLevel;
        private bool _seeHealGauge;

        public TrainingHost(ushort HitPoint = 0)
        {
            this.HitPoint = HitPoint;
        }

        public int RaceReads { get; private set; }
        public int FastTrainReads { get; private set; }
        public int InternalPowerLevelReads { get; private set; }
        public int RecalcCalls { get; private set; }
        public int CallCountBeforeRecalc { get; private set; }

        public byte RaceServer
        {
            get
            {
                RaceReads++;
                return _raceServer;
            }
            set => _raceServer = value;
        }

        public bool FastTrain
        {
            get
            {
                FastTrainReads++;
                return _fastTrain;
            }
            set => _fastTrain = value;
        }

        public ushort InternalPowerLevel
        {
            get
            {
                InternalPowerLevelReads++;
                return _internalPowerLevel;
            }
            set => _internalPowerLevel = value;
        }

        public ushort HitPoint { get; set; }
        public ushort? RecalcHitPoint { get; set; }

        public bool SeeHealGauge
        {
            get => _seeHealGauge;
            set
            {
                _seeHealGauge = value;
                Calls.Add($"SeeHealGauge={value}");
            }
        }

        public bool ThrowOnUpdate { get; set; }
        public bool ThrowOnDelay { get; set; }
        public bool ThrowOnRecalc { get; set; }
        public bool ThrowOnSubAbility { get; set; }

        public List<string> Calls { get; } = new();
        public List<UserMagicExperienceMessage> DelayMessages { get; } = new();
        public List<UserMagicExperienceMessage> UpdateMessages { get; } = new();

        public void ResetReads()
        {
            RaceReads = 0;
            FastTrainReads = 0;
            InternalPowerLevelReads = 0;
        }

        public void RecalcAbilitys()
        {
            CallCountBeforeRecalc = Calls.Count;
            Calls.Add("RecalcAbilitys");
            RecalcCalls++;
            if (ThrowOnRecalc)
                throw new ProbeException("RecalcAbilitys");
            if (RecalcHitPoint is ushort hitPoint)
                HitPoint = hitPoint;
        }

        public void SendSubAbility()
        {
            Calls.Add("SubAbility");
            if (ThrowOnSubAbility)
                throw new ProbeException("SendSubAbility");
        }

        public void SendDelayMagicExperience(UserMagicExperienceMessage message)
        {
            DelayMessages.Add(message);
            Calls.Add($"Delay:{message.DelayMilliseconds}");
            if (ThrowOnDelay)
                throw new ProbeException("SendDelayMagicExperience");
        }

        public void SendUpdateDelayMagicExperience(UserMagicExperienceMessage message)
        {
            UpdateMessages.Add(message);
            Calls.Add($"UpdateDelay:{message.DelayMilliseconds}");
            if (ThrowOnUpdate)
                throw new ProbeException("SendUpdateDelayMagicExperience");
        }
    }
}

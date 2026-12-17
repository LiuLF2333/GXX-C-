using GameOfGeeM2.CSharp.M2Engine;
using MagicDefinition = GameOfGeeM2.CSharp.M2Engine.MagicMath.MagicDefinition;
using SystemRandomSource = GameOfGeeM2.CSharp.M2Engine.MagicMath.SystemRandomSource;
using UserMagic = GameOfGeeM2.CSharp.M2Engine.MagicMath.UserMagic;

CheckSourceAnchors();
CheckPowerMath();
CheckRandomSource();
CheckAmuletBoundaries();
CheckCooldownBoundaries();
CheckPushAround();
CheckBigHealing();

Console.WriteLine("Wave39/024 Magic Delphi parity checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static void Throws<T>(Action action, string message) where T : Exception
{
    try
    {
        action();
    }
    catch (T)
    {
        return;
    }
    throw new InvalidOperationException(message);
}

static string Source(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

static void CheckSourceAnchors()
{
    string magic = Source("Magic.pas");
    string definitions = Source("M2Definition.pas");
    string common = Source("Grobal2.pas");
    string objBase = Source("ObjBase.pas");
    string share = Source("M2Share.pas");
    string cfg = Source("M2Server.cfg");

    Check(cfg.Contains("-$Q-", StringComparison.Ordinal) && cfg.Contains("-$R-", StringComparison.Ordinal),
        "Win32 Delphi build disables overflow and range checks");
    Check(definitions.Contains("wPower: Word;", StringComparison.Ordinal) &&
          definitions.Contains("wMaxPower: Word;", StringComparison.Ordinal) &&
          definitions.Contains("wDefPower: Word;", StringComparison.Ordinal) &&
          definitions.Contains("wDefMaxPower: Word;", StringComparison.Ordinal) &&
          definitions.Contains("btTrainLv: Byte;", StringComparison.Ordinal) &&
          definitions.Contains("btNewLevel: Byte;", StringComparison.Ordinal),
        "TMagic power fields are Word and skill level fields are Byte");
    Check(common.Contains("MAX_USE_ITEM_COUNT = 30;", StringComparison.Ordinal) &&
          common.Contains("THumanUseItems = array [0 .. MAX_USE_ITEM_COUNT - 1]", StringComparison.Ordinal) &&
          common.Contains("U_ARMRINGL = 5;", StringComparison.Ordinal) &&
          common.Contains("U_BUJUK = 9;", StringComparison.Ordinal) &&
          common.Contains("TStdItem = packed record", StringComparison.Ordinal) &&
          common.Contains("StdMode: Byte;", StringComparison.Ordinal) &&
          common.Contains("Shape: Word;", StringComparison.Ordinal) &&
          common.Contains("NeedIdentify: Byte;", StringComparison.Ordinal) &&
          common.Contains("TUserItem = packed record MakeIndex: Integer;", StringComparison.Ordinal) &&
          common.Contains("wIndex: Word;", StringComparison.Ordinal) &&
          common.Contains("Dura: Word;", StringComparison.Ordinal) &&
          common.Contains("DuraMax: Word;", StringComparison.Ordinal),
        "equipped item array has 30 slots and Delphi's fixed item/std field widths");
    Check(common.Contains("TAbility = packed record", StringComparison.Ordinal) &&
          common.Contains("Level: LongWord;", StringComparison.Ordinal) &&
          common.Contains("HP: LongWord;", StringComparison.Ordinal) &&
          common.Contains("MaxHP: LongWord;", StringComparison.Ordinal),
        "TAbility Level, HP, and MaxHP are LongWord under Win32 Delphi");
    Check(objBase.Contains("m_SkillUseTick: array [0 .. 300] of LongWord;", StringComparison.Ordinal),
        "cooldown storage supports skill ids 0 through 300");
    Check(objBase.Contains("function GetUserItemListEx(BaseObject: TBaseObject; Shape, nCount: Integer): Integer;", StringComparison.Ordinal) &&
          objBase.Contains("if CheckItemTypeEx(Shape, StdItem) and (Round(UserItem.Dura / g_Config.nMagicItemRate) >= nCount)", StringComparison.Ordinal) &&
          objBase.Contains("function CheckItemType(Shape: Integer; StdItem: pTStdItem): Boolean;", StringComparison.Ordinal),
        "bag searches delegate exact/loose shape and durability matching to ObjBase");
    Check(share.Contains("SKILL_FIREWIND: Word = 8;", StringComparison.Ordinal) &&
          share.Contains("nHeroNeedMagicItem: 2;", StringComparison.Ordinal) &&
          share.Contains("nMonsterNeedMagicItem: 0;", StringComparison.Ordinal) &&
          share.Contains("nMagicItemRate: 100;", StringComparison.Ordinal) &&
          share.Contains("nHumNeedMagicItem: 1;", StringComparison.Ordinal) &&
          share.Contains("g_Config.nHeroNeedMagicItem := 2;", StringComparison.Ordinal),
        "M2Share defaults and hero load normalization match the portable policy");

    Check(magic.Contains("I64 := Round(nPower * (g_Config.NewLevelMagicPowerRates[UserMagic.btNewLevel - 1] / 100))", StringComparison.Ordinal) &&
          magic.Contains("Level9Power := nPower * (g_Config.NewLevelMagicPowerRates[9 - 1] / 100);", StringComparison.Ordinal) &&
          magic.Contains("Rate := 1 + (UserMagic.btNewLevel - 9) * (g_Config.NewLevelMagicPowerRatesAfter9 / 100);", StringComparison.Ordinal) &&
          magic.Contains("I64 := Round(Level9Power * Rate);", StringComparison.Ordinal),
        "GetNewLevelPower divides rates first and uses Double locals above level nine");
    Check(magic.Contains("Result := UserMagic.MagicInfo.wPower + Random(PowerSub);", StringComparison.Ordinal) &&
          magic.Contains("Result := Min(LongWord(Random(nInt2 - nInt1 + 1) + nInt1), High(Integer));", StringComparison.Ordinal) &&
          magic.Contains("Result := Min(LongWord(Max(nInt2 - nInt1 + 1, 1) + nInt1), High(Integer))", StringComparison.Ordinal),
        "MPow and GetRPow retain the source overflow and LongWord clamping rules");
    Check(magic.Contains("Random(UserMagic.MagicInfo.wDefMaxPower - UserMagic.MagicInfo.wDefPower)", StringComparison.Ordinal),
        "GetPower13 passes the raw defence spread in the uncapped branch");
    Check(magic.Contains("boNeedMagicItem := g_Config.nHumNeedMagicItem = 2;", StringComparison.Ordinal) &&
          magic.Contains("Inc(Idx, Length(BaseObject.m_UseItems));", StringComparison.Ordinal),
        "CheckBagAmulet only searches when the requirement equals two and offsets by the full use-item array");
    Check(magic.Contains("if (Idx >= Length(BaseObject.m_UseItems)) and (nNeedMagicItem in [1, 2]) then", StringComparison.Ordinal) &&
          magic.Contains("Dec(Idx, Length(BaseObject.m_UseItems));", StringComparison.Ordinal) &&
          magic.Contains("if UserItem.Dura > nCount * g_Config.nMagicItemRate then", StringComparison.Ordinal) &&
          magic.Contains("Dec(UserItem.Dura, nCount * g_Config.nMagicItemRate);", StringComparison.Ordinal),
        "UseAmulet subtracts the array length from Idx and uses unchecked Integer durability multiplication");
    Check(magic.Contains("(not BaseObject.m_boDeath) and (BaseObject <> PlayObject) and (not BaseObject.m_boStickMode)", StringComparison.Ordinal) &&
          magic.Contains("if (abs(PlayObject.m_nCurrX - BaseObject.m_nCurrX) <= 1)", StringComparison.Ordinal) &&
          magic.Contains("if (nValue < 6 + nPushLevel * 3 + levelgap)", StringComparison.Ordinal),
        "MagPushArround excludes self and uses unchecked coordinate, level-gap, and threshold arithmetic");
    Check(magic.Contains("TPlayObject(BaseObject).SendDelItem(@BaseObject.m_UseItems[U_ARMRINGL])", StringComparison.Ordinal) &&
          magic.Contains("THeroObject(BaseObject).SendDelItem(@BaseObject.m_UseItems[U_ARMRINGL]);", StringComparison.Ordinal) &&
          magic.Contains("TPlayObject(BaseObject).SendDelItem(@BaseObject.m_UseItems[U_BUJUK])", StringComparison.Ordinal) &&
          magic.Contains("BaseObject.SendMsg(BaseObject, RM_DURACHANGE, Idx, BaseObject.m_UseItems[Idx].Dura, BaseObject.m_UseItems[Idx].DuraMax, 0,", StringComparison.Ordinal),
        "amulet deletion notifies only players/heroes while equipment wear uses unconditional RM_DURACHANGE");
}

static double[] DefaultRates(double value = 100)
{
    var rates = new double[100];
    Array.Fill(rates, value);
    return rates;
}

static IReadOnlyList<double>[] SpecificRates(double value = 100)
{
    var rows = new IReadOnlyList<double>[60];
    for (int row = 0; row < rows.Length; row++)
    {
        var rates = new double[9];
        Array.Fill(rates, value);
        rows[row] = rates;
    }
    return rows;
}

static void CheckPowerMath()
{
    double[] defaults = DefaultRates();
    IReadOnlyList<double>[] specific = SpecificRates();
    var definition = new MagicDefinition(1, 100, 150, 100, 125, 13);

    Equal(50, MagicMath.NewLevelPower(50, null, defaults, specific, 5), "null UserMagic returns input power");
    Equal(50, MagicMath.NewLevelPower(50, new UserMagic(null, 0, 5), defaults, specific, 5),
        "null MagicInfo returns input power");
    Equal(50, MagicMath.NewLevelPower(50, new UserMagic(definition, 0, 0), defaults, specific, 5),
        "NewLevel zero returns input power");
    Equal(50, MagicMath.NewLevelPower(50, new UserMagic(definition, 0, 100), defaults, specific, 5),
        "NewLevel above 99 returns input power");
    Equal(0, MagicMath.NewLevelPower(0, new UserMagic(definition, 0, 5), defaults, specific, 5),
        "non-positive power returns input power");

    defaults[0] = 200;
    Equal(100, MagicMath.NewLevelPower(50, new UserMagic(definition, 0, 1), defaults, specific, 5),
        "NewLevel is narrowed to Delphi Byte before range checking");
    Equal(100, MagicMath.NewLevelPower(50, new UserMagic(definition, 0, 257), defaults, specific, 5),
        "257 narrows to NewLevel one");
    defaults[0] = 100;

    var id52 = new MagicDefinition(52, 50, 50, 0, 0, 0);
    specific[45] = new[] { 200d, 100d, 100d, 100d, 100d, 100d, 100d, 100d, 100d };
    Equal(100, MagicMath.NewLevelPower(50, new UserMagic(id52, 0, 1), defaults, specific, 5),
        "magic id 52 selects specific row 45");
    var narrowedId52 = new MagicDefinition(52 + 65536, 50, 50, 0, 0, 0);
    Equal(100, MagicMath.NewLevelPower(50, new UserMagic(narrowedId52, 0, 1), defaults, specific, 5),
        "magic id is narrowed to Word before selecting a specific rate row");
    var id51 = new MagicDefinition(51, 50, 50, 0, 0, 0);
    specific[40] = new[] { 150d, 100d, 100d, 100d, 100d, 100d, 100d, 100d, 100d };
    Equal(75, MagicMath.NewLevelPower(50, new UserMagic(id51, 0, 1), defaults, specific, 5),
        "magic id 51 shares specific row 40");
    Throws<ArgumentOutOfRangeException>(
        () => MagicMath.NewLevelPower(50, new UserMagic(new MagicDefinition(58, 50, 50, 0, 0, 0), 0, 1), defaults,
            SpecificRates().Take(20).ToArray(), 5),
        "missing specific rate row is rejected");
    Throws<ArgumentOutOfRangeException>(
        () => MagicMath.NewLevelPower(50, new UserMagic(definition, 0, 2), new[] { 100d }, specific, 5),
        "missing default rate entry is rejected");
    var nonFiniteRates = DefaultRates();
    nonFiniteRates[0] = double.NaN;
    Throws<ArgumentOutOfRangeException>(
        () => MagicMath.NewLevelPower(50, new UserMagic(definition, 0, 1), nonFiniteRates, specific, 5),
        "non-finite malformed rate is rejected instead of silently producing an invalid power");

    var extendedLow = DefaultRates();
    extendedLow[7] = 810;
    Equal(7655,
        MagicMath.NewLevelPower(945, new UserMagic(new MagicDefinition(1, 945, 945, 0, 0, 0), 0, 8),
            extendedLow, specific, 5),
        "Win32 Extended 810 / 100 * 945 rounds to 7655");

    var extendedHigh = DefaultRates();
    extendedHigh[8] = 190;
    var highDefinition = new MagicDefinition(1, 300, 300, 0, 0, 0);
    Equal(570, MagicMath.NewLevelPower(300, new UserMagic(highDefinition, 0, 9), extendedHigh, specific, 5),
        "level nine applies the level-nine rate in Extended then rounds");
    Equal(599, MagicMath.NewLevelPower(300, new UserMagic(highDefinition, 0, 10), extendedHigh, specific, 5),
        "level ten stores Double intermediates and rounds the final Extended Double*Double product to 599");
    Equal(1045, MagicMath.NewLevelPower(100, new UserMagic(new MagicDefinition(1, 100, 100, 0, 0, 0), 0, 355),
            extendedHigh, specific, 5),
        "355 narrows to NewLevel 99 and applies the after-nine multiplier");

    var negativeRates = DefaultRates();
    negativeRates[0] = -50;
    Equal(-2, MagicMath.NewLevelPower(3, new UserMagic(definition, 0, 1), negativeRates, specific, 5),
        "negative half result uses nearest-even rounding");
    var cappedRates = DefaultRates(150);
    Equal(int.MaxValue, MagicMath.NewLevelPower(int.MaxValue, new UserMagic(definition, 0, 1), cappedRates, specific, 5),
        "GetNewLevelPower caps Int64 at High(Integer)");

    var noDraw = new ScriptedRandom();
    Equal(150, MagicMath.MinimumPower(10, 10, new UserMagic(definition, 0), noDraw),
        "MPow capped luck uses MaxPower");
    Equal(0, noDraw.Calls, "MPow capped luck does not draw");
    var spreadDraw = new ScriptedRandom(49);
    Equal(149, MagicMath.MinimumPower(0, 10, new UserMagic(definition, 0), spreadDraw),
        "MPow uncapped luck adds Random(spread)");
    Equal(50, spreadDraw.Bounds.Single(), "MPow requests the Word power spread");
    var zeroSpread = new ScriptedRandom(0);
    Equal(100, MagicMath.MinimumPower(0, 10, new UserMagic(new MagicDefinition(1, 100, 100, 0, 0, 0), 0), zeroSpread),
        "MPow still calls Random(0) when spread is zero");
    Equal(0, zeroSpread.Bounds.Single(), "MPow zero spread requests Random(0)");
    var malformedPower = new MagicDefinition(1, -1, 65535, 0, 0, 0);
    Equal(65535, MagicMath.MinimumPower(1, 1, new UserMagic(malformedPower, 0), new ScriptedRandom()),
        "Word narrowing makes -1 power 65535");
    Throws<ArgumentNullException>(
        () => MagicMath.MinimumPower(0, 10, null!, new ScriptedRandom()),
        "null UserMagic is rejected by MPow");
    Throws<ArgumentException>(
        () => MagicMath.MinimumPower(0, 10, new UserMagic(null, 0), new ScriptedRandom()),
        "null MagicInfo is rejected by MPow");
    var wrappedMpow = new ScriptedRandom(int.MaxValue);
    Equal(unchecked(100 + int.MaxValue),
        MagicMath.MinimumPower(0, 10, new UserMagic(definition, 0), wrappedMpow),
        "MPow uncapped branch keeps unchecked 32-bit addition without a LongWord cap");

    var cappedDefence = new ScriptedRandom();
    Equal(132, MagicMath.DefencePower(1, 1, 5, new UserMagic(definition, 20), cappedDefence),
        "GetPower evaluates 5 / 14 * 21 in Extended and rounds to 7 before adding 100 + 25");
    Equal(0, cappedDefence.Calls, "GetPower capped luck does not draw");
    var randomDefence = new ScriptedRandom(25);
    Equal(132, MagicMath.DefencePower(0, 1, 5, new UserMagic(definition, 20), randomDefence),
        "GetPower uncapped branch adds Random(spread)");
    Equal(25, randomDefence.Bounds.Single(), "GetPower requests the defence spread");
    var zeroDefenceSpread = new ScriptedRandom(0);
    Equal(100, MagicMath.DefencePower(0, 1, 100, new UserMagic(new MagicDefinition(1, 0, 0, 0, 0, 0), 0), zeroDefenceSpread),
        "GetPower calls Random(0) when the defence spread is zero");
    Equal(0, zeroDefenceSpread.Bounds.Single(), "GetPower zero spread requests Random(0)");
    Equal(int.MaxValue,
        MagicMath.DefencePower(1, 1, -100, new UserMagic(new MagicDefinition(1, 0, 0, 0, 0, 0), 0), new ScriptedRandom()),
        "negative rounded power is narrowed through LongWord and capped at High(Integer)");
    var wordDefence = new MagicDefinition(1, 0, 0, -1, 65535, 0);
    Equal(65635, MagicMath.DefencePower(1, 1, 100, new UserMagic(wordDefence, 0), new ScriptedRandom()),
        "Word narrowing makes DefencePower -1 represent 65535");

    var nullDefinitionRandom = new ScriptedRandom();
    Equal(7, MagicMath.SplitPower13(0, 1, 10, new UserMagic(null, 0), nullDefinitionRandom),
        "GetPower13 with nil MagicInfo rounds d18");
    Equal(0, nullDefinitionRandom.Calls, "GetPower13 nil MagicInfo does not draw");

    var power13Definition = new MagicDefinition(1, 0, 0, 100, 125, 3);
    var capped13 = new ScriptedRandom();
    Equal(127, MagicMath.SplitPower13(1, 1, 1, new UserMagic(power13Definition, 6), capped13),
        "GetPower13 preserves Double d10/d18, Extended later operations, and capped defence offset");
    Equal(0, capped13.Calls, "GetPower13 capped luck does not draw");
    var random13 = new ScriptedRandom(25);
    Equal(127, MagicMath.SplitPower13(0, 1, 1, new UserMagic(power13Definition, 6), random13),
        "GetPower13 uncapped branch adds Random(spread)");
    Equal(25, random13.Bounds.Single(), "GetPower13 requests the defence spread");
    var negativeSpread13 = new ScriptedRandom(-1);
    var badSpreadDefinition = new MagicDefinition(1, 0, 0, 100, 90, 3);
    Equal(101, MagicMath.SplitPower13(0, 1, 1, new UserMagic(badSpreadDefinition, 6), negativeSpread13),
        "GetPower13 uncapped branch passes the raw negative spread and adds its result");
    Equal(-10, negativeSpread13.Bounds.Single(), "GetPower13 passes the raw MaxDefencePower - DefencePower");
    var zeroSpread13 = new ScriptedRandom(0);
    Equal(102, MagicMath.SplitPower13(0, 1, 1, new UserMagic(new MagicDefinition(1, 0, 0, 100, 100, 3), 6), zeroSpread13),
        "GetPower13 still draws for a zero spread");
    Equal(0, zeroSpread13.Bounds.Single(), "GetPower13 zero spread requests Random(0)");

    var noDrawRandomPower = new ScriptedRandom();
    Equal(9, MagicMath.RandomPower(0, 10, 9, 9, noDrawRandomPower), "GetRPow returns minimum when maximum <= minimum");
    Equal(0, noDrawRandomPower.Calls, "GetRPow non-range does not draw");
    var cappedRandomPower = new ScriptedRandom();
    Equal(5, MagicMath.RandomPower(10, 10, 2, 4, cappedRandomPower), "GetRPow capped branch keeps one-past-maximum");
    Equal(0, cappedRandomPower.Calls, "GetRPow capped branch does not draw");
    var normalRandomPower = new ScriptedRandom(2);
    Equal(4, MagicMath.RandomPower(0, 10, 2, 4, normalRandomPower), "GetRPow adds a random offset");
    Equal(3, normalRandomPower.Bounds.Single(), "GetRPow requests maximum - minimum + 1");

    var negativeRange = new ScriptedRandom(0);
    Equal(int.MaxValue, MagicMath.RandomPower(0, 10, -10, -5, negativeRange),
        "negative GetRPow sum is narrowed through LongWord and capped at High(Integer)");
    Equal(6, negativeRange.Bounds.Single(), "negative range still has a positive width");
    var wrappedWidth = new ScriptedRandom(123);
    Equal(123, MagicMath.RandomPower(0, 10, 0, int.MaxValue, wrappedWidth),
        "maximum - minimum + 1 wraps for uncapped GetRPow");
    Equal(int.MinValue, wrappedWidth.Bounds.Single(), "wrapped GetRPow width is passed to Random unchanged");
    Equal(1, MagicMath.RandomPower(10, 10, 0, int.MaxValue, new ScriptedRandom()),
        "capped GetRPow applies Max(wrapped width, 1) before adding minimum");
    Equal(int.MaxValue, MagicMath.RandomPower(10, 10, int.MinValue, int.MaxValue, new ScriptedRandom()),
        "capped full-range GetRPow wraps and caps through LongWord");
    var zeroWidth = new ScriptedRandom(0);
    Equal(int.MaxValue, MagicMath.RandomPower(0, 10, int.MinValue, int.MaxValue, zeroWidth),
        "uncapped full-range GetRPow maps negative sum through LongWord");
    Equal(0, zeroWidth.Bounds.Single(), "wrapped full-range width is zero");

    foreach (int id in new[] { 3, 4, 7, 12, 25, 26, 27, 40, 42, 43, 56, 60, 66, 100, 101, 102, 103, 113 })
        Check(MagicMath.IsWarriorSkill(id), $"skill {id} is a warrior skill");
    foreach (int id in new[] { -1, 0, 2, 5, 41, 67, 99, 104, 112, 114 })
        Check(!MagicMath.IsWarriorSkill(id), $"skill {id} is not a warrior skill");
}

static void CheckRandomSource()
{
    const int seed = 12345;
    var control = new Random(seed);
    uint temp = unchecked((uint)control.NextInt64(1L << 32));
    int expectedZero = unchecked((int)(uint)(((ulong)unchecked((uint)0) * temp) >> 32));
    var actual = new SystemRandomSource(seed);
    Equal(expectedZero, actual.Next(0), "SystemRandomSource uses Delphi's multiply-high formula for zero");

    temp = unchecked((uint)control.NextInt64(1L << 32));
    int expected = unchecked((int)(uint)(((ulong)unchecked((uint)100) * temp) >> 32));
    Equal(expected, actual.Next(100), "zero bound consumes one 32-bit random draw");

    const int negativeSeed = 777;
    var negativeControl = new Random(negativeSeed);
    uint negativeTemp = unchecked((uint)negativeControl.NextInt64(1L << 32));
    int expectedNegative = unchecked((int)(uint)(((ulong)unchecked((uint)-1) * negativeTemp) >> 32));
    Equal(expectedNegative, new SystemRandomSource(negativeSeed).Next(-1),
        "negative Random bound uses its unsigned 32-bit pattern");

    var range = new SystemRandomSource(42);
    for (int i = 0; i < 100; i++)
    {
        int value = range.Next(10);
        Check(value is >= 0 and < 10, "SystemRandomSource positive bound stays in range");
    }
}

static FakeItemActor NewActor(MagicItemPolicy? policy = null, MagicActorKind kind = MagicActorKind.Player)
{
    return new FakeItemActor { Kind = kind, Equipment = new MagicItem?[policy?.PlayerEquipmentCount ?? 30] };
}

static StandardMagicItem AddStandard(FakeItemActor actor, int index, int shape, int mode = 25, int needIdentify = 0)
{
    var standard = new StandardMagicItem(index, mode, shape, needIdentify, $"item-{index}");
    actor.Standards[index] = standard;
    return standard;
}

static MagicItem AddInventoryItem(FakeItemActor actor, int standardIndex, int shape, int durability, int makeIndex,
    int mode = 25)
{
    AddStandard(actor, standardIndex, shape, mode);
    var item = new MagicItem
    {
        Index = standardIndex,
        Durability = durability,
        MaxDurability = durability,
        MakeIndex = makeIndex
    };
    actor.Inventory.Add(item);
    return item;
}

static void CheckAmuletBoundaries()
{
    var defaultPolicy = new MagicItemPolicy();
    Equal(1, defaultPolicy.HumanNeedItem, "default human requirement matches M2Share");
    Equal(2, defaultPolicy.HeroNeedItem, "default hero requirement matches M2Share");
    Equal(0, defaultPolicy.MonsterNeedItem, "default monster requirement matches M2Share");
    Equal(100, defaultPolicy.DurabilityPerUse, "default magic item rate matches M2Share");
    Equal(30, defaultPolicy.PlayerEquipmentCount, "THumanUseItems now has 30 slots");
    Equal(5, defaultPolicy.LeftBraceletSlot, "U_ARMRINGL is 5");
    Equal(9, defaultPolicy.AmuletSlot, "U_BUJUK is 9");

    var dummyActor = NewActor();
    dummyActor.IsDummy = true;
    dummyActor.DummyNeedItem = 0;
    Check(!MagicManager.NeedsItem(dummyActor, defaultPolicy, bagRule: false) &&
          !MagicManager.NeedsItem(dummyActor, defaultPolicy, bagRule: true),
        "dummy requirement zero bypasses both equipped and bag rules");
    dummyActor.DummyNeedItem = 1;
    Check(MagicManager.NeedsItem(dummyActor, defaultPolicy, bagRule: false) &&
          !MagicManager.NeedsItem(dummyActor, defaultPolicy, bagRule: true),
        "dummy requirement one checks equipment but rejects bag fallback");
    dummyActor.DummyNeedItem = 2;
    Check(MagicManager.NeedsItem(dummyActor, defaultPolicy, bagRule: false) &&
          MagicManager.NeedsItem(dummyActor, defaultPolicy, bagRule: true),
        "dummy requirement two checks equipment and bag fallback");

    var manager = new MagicManager(defaultPolicy, () => 0);
    var defaultMonsterActor = NewActor(kind: MagicActorKind.Monster);
    int shape = 5;
    int slot = 77;
    Check(manager.CheckAmulet(defaultMonsterActor, ref shape, 1, out slot),
        "default monster requirement zero allows CheckAmulet");
    Equal(-1, slot, "monster no-item CheckAmulet resets slot");
    Check(manager.CheckBagAmulet(defaultMonsterActor, ref shape, 1, ref slot),
        "default monster requirement zero allows CheckBagAmulet");
    Equal(-1, slot, "monster no-item CheckBagAmulet resets slot");

    var defaultHeroActor = NewActor(kind: MagicActorKind.Hero);
    AddInventoryItem(defaultHeroActor, 99, 5, 1000, 9);
    shape = 5;
    slot = -1;
    Check(manager.CheckBagAmulet(defaultHeroActor, ref shape, 1, ref slot),
        "default hero requirement two searches the bag");
    Equal(30, slot, "default hero bag item uses the 30-slot offset");

    var noNeedPolicy = new MagicItemPolicy { HumanNeedItem = 0 };
    var noNeedManager = new MagicManager(noNeedPolicy, () => 0);
    var noNeedActor = NewActor(noNeedPolicy);
    shape = 1;
    slot = 77;
    Check(noNeedManager.CheckAmulet(noNeedActor, ref shape, 1, out slot), "policy requirement zero allows CheckAmulet");
    Equal(-1, slot, "CheckAmulet no-item result slot is -1");
    Check(noNeedActor.Events.Count == 0, "CheckAmulet no-item path has no side effects");

    shape = 1;
    slot = 77;
    Check(noNeedManager.CheckBagAmulet(noNeedActor, ref shape, 1, ref slot),
        "policy requirement zero allows CheckBagAmulet");
    Equal(-1, slot, "CheckBagAmulet no-item result slot is -1");
    Check(noNeedActor.FindCalls.Count == 0, "requirement zero does not search the bag");

    var equipOnlyPolicy = new MagicItemPolicy { HumanNeedItem = 1 };
    var equipOnlyActor = NewActor(equipOnlyPolicy);
    AddInventoryItem(equipOnlyActor, 100, 1, 1000, 1);
    var equipOnlyManager = new MagicManager(equipOnlyPolicy, () => 0);
    shape = 1;
    slot = 123;
    Check(!equipOnlyManager.CheckBagAmulet(equipOnlyActor, ref shape, 1, ref slot),
        "requirement one is equip-only and must reject CheckBagAmulet");
    Equal(-1, slot, "equip-only bag rejection resets Idx to -1");
    Check(equipOnlyActor.FindCalls.Count == 0, "equip-only bag rejection does not scan inventory");

    var bagPolicy = new MagicItemPolicy { HumanNeedItem = 2 };
    var bagActor = NewActor(bagPolicy);
    AddInventoryItem(bagActor, 100, 2, 1000, 10);
    AddInventoryItem(bagActor, 101, 2, 1000, 11);
    var bagManager = new MagicManager(bagPolicy, () => 0);
    shape = 1;
    slot = -1;
    Check(bagManager.CheckBagAmulet(bagActor, ref shape, 1, ref slot, exactShape: true),
        "requirement two searches bag inventory");
    Equal(2, shape, "loose poison lookup normalizes requested shape to the found shape");
    Equal(30, slot, "bag inventory index is offset by the 30 equipped slots");
    Equal(2, bagActor.FindCalls.Count, "shape one exact lookup falls back to loose lookup");
    Check(bagActor.FindCalls[0] == (1, 1, true) && bagActor.FindCalls[1] == (1, 1, false),
        "exact lookup order matches boEqual fallback");

    var exactActor = NewActor(bagPolicy);
    AddInventoryItem(exactActor, 100, 1, 1000, 10);
    AddInventoryItem(exactActor, 101, 2, 1000, 11);
    var exactManager = new MagicManager(bagPolicy, () => 0);
    shape = 1;
    slot = -1;
    Check(exactManager.CheckBagAmulet(exactActor, ref shape, 1, ref slot, exactShape: true),
        "exact shape lookup finds matching bag item");
    Equal(30, slot, "exact lookup offset matches equipment count");
    Equal(1, shape, "exact lookup retains matching shape");
    Equal(1, exactActor.FindCalls.Count, "successful exact lookup does not fall back");

    var malformedShapeActor = NewActor(bagPolicy);
    var malformedItem = AddInventoryItem(malformedShapeActor, 200, 3, 1000, 20);
    malformedShapeActor.ForcedIndex = 0;
    var malformedManager = new MagicManager(bagPolicy, () => 0);
    shape = 3;
    slot = 999;
    Check(!malformedManager.CheckBagAmulet(malformedShapeActor, ref shape, 1, ref slot, exactShape: true),
        "exact shape lookup rejects shape outside Delphi's case 5 and 1,2");
    Equal(0, slot, "invalid bag candidate remains in Idx when no offset is applied");
    Equal(3, shape, "rejected malformed shape is not normalized");
    Equal(200, malformedItem.Index, "rejected malformed shape item is untouched");
    Check(malformedShapeActor.Events.Count == 0, "rejected malformed shape emits no item events");

    var amuletActor = NewActor(bagPolicy);
    var wrongShapeItem = AddInventoryItem(amuletActor, 300, 1, 1000, 30);
    amuletActor.ForcedIndex = 0;
    shape = 5;
    slot = -1;
    Check(!malformedManager.CheckBagAmulet(amuletActor, ref shape, 1, ref slot),
        "shape five requires standard shape five");
    Equal(0, slot, "mismatched shape five keeps raw found index");
    Equal(300, wrongShapeItem.Index, "mismatched shape five leaves item intact");

    var zeroBagActor = NewActor(bagPolicy);
    var zeroBagItem = AddInventoryItem(zeroBagActor, 400, 5, 0, 40);
    zeroBagActor.ForcedIndex = 0;
    shape = 5;
    slot = 77;
    Check(!malformedManager.CheckBagAmulet(zeroBagActor, ref shape, 0, ref slot),
        "zero-durability bag item is deleted and rejected");
    Equal(0, zeroBagActor.Inventory.Count, "zero-durability bag item is removed from inventory");
    Check(zeroBagActor.Events.SequenceEqual(new[] { "delete-bag:40" }),
        "zero-durability bag deletion sends only the delete notification");
    Equal(0, slot, "zero-durability early exit leaves raw zero-based Idx");
    Equal(0, zeroBagItem.Durability, "zero-durability bag item state stays zero");

    var nullBagActor = NewActor(bagPolicy);
    nullBagActor.Inventory.Add(null!);
    nullBagActor.ForcedIndex = 0;
    shape = 5;
    slot = -1;
    Check(!malformedManager.CheckBagAmulet(nullBagActor, ref shape, 1, ref slot),
        "null inventory entry returns false without throwing");
    Equal(0, slot, "null inventory candidate keeps raw index");

    var wrongModeActor = NewActor(bagPolicy);
    AddInventoryItem(wrongModeActor, 500, 5, 0, 50, mode: 24);
    wrongModeActor.ForcedIndex = 0;
    shape = 5;
    slot = -1;
    Check(!malformedManager.CheckBagAmulet(wrongModeActor, ref shape, 0, ref slot),
        "non-mulet std mode is rejected before durability deletion");
    Check(wrongModeActor.Events.Count == 0 && wrongModeActor.Inventory.Count == 1,
        "non-mulet std mode is not deleted");

    var emptyBagActor = NewActor(bagPolicy);
    emptyBagActor.ForcedIndex = 99;
    shape = 5;
    slot = -1;
    Check(!malformedManager.CheckBagAmulet(emptyBagActor, ref shape, 1, ref slot),
        "out-of-range finder index returns false");
    Equal(99, slot, "out-of-range finder index remains in Idx");

    var equipActor = NewActor();
    var leftItem = new MagicItem { Index = 600, Durability = 100, MakeIndex = 60 };
    var leftStd = AddStandard(equipActor, 600, 1);
    equipActor.Equipment[5] = leftItem;
    var amuletItem = new MagicItem { Index = 601, Durability = 100, MakeIndex = 61 };
    AddStandard(equipActor, 601, 2);
    equipActor.Equipment[9] = amuletItem;
    shape = 2;
    Check(manager.CheckAmulet(equipActor, ref shape, 1, out slot),
        "CheckAmulet checks left bracelet before amulet");
    Equal(5, slot, "left bracelet slot wins over amulet slot");
    Equal(1, shape, "left bracelet normalizes poison shape");
    Check(leftStd.NeedIdentify == 0 && leftItem.Index == 600, "matched left bracelet remains intact");

    var zeroEquipActor = NewActor();
    var zeroEquipItem = new MagicItem { Index = 700, Durability = 0, MakeIndex = 70 };
    AddStandard(zeroEquipActor, 700, 5, needIdentify: 1);
    zeroEquipActor.Equipment[5] = zeroEquipItem;
    zeroEquipActor.Equipment[9] = new MagicItem { Index = 701, Durability = 100, MakeIndex = 71 };
    AddStandard(zeroEquipActor, 701, 5);
    shape = 5;
    Check(!manager.CheckAmulet(zeroEquipActor, ref shape, 1, out slot),
        "zero-durability left bracelet exits false before checking amulet");
    Equal(-1, slot, "zero-durability equipment exit leaves Idx -1");
    Equal(0, zeroEquipItem.Index, "zero-durability equipment item index is cleared");
    Check(zeroEquipActor.Events.SequenceEqual(new[] { "log:700:0持久消失", "delete-equip:5:70" }),
        "zero-durability left bracelet logs NeedIdentify and deletes equipment");

    var shortActor = NewActor();
    shortActor.Equipment = Array.Empty<MagicItem?>();
    shape = 5;
    Check(!manager.CheckAmulet(shortActor, ref shape, 1, out slot),
        "short equipment list is bounded safely");

    var nullEquipActor = NewActor();
    nullEquipActor.Equipment[5] = null;
    nullEquipActor.Equipment[9] = new MagicItem { Index = 801, Durability = 100, MakeIndex = 81 };
    AddStandard(nullEquipActor, 801, 5);
    shape = 5;
    Check(manager.CheckAmulet(nullEquipActor, ref shape, 1, out slot) && slot == 9,
        "null equipment slot is skipped and amulet slot is used");

    var malformedEquipment = NewActor();
    malformedEquipment.Equipment[5] = new MagicItem { Index = 850, Durability = 100, MakeIndex = 85 };
    AddStandard(malformedEquipment, 850, 3);
    shape = 3;
    Check(!manager.CheckAmulet(malformedEquipment, ref shape, 1, out slot),
        "CheckAmulet rejects shape outside 5 and 1,2");

    var narrowedEquipActor = NewActor();
    var narrowedEquipItem = new MagicItem { Index = 65636, Durability = -1, MakeIndex = 86 };
    AddStandard(narrowedEquipActor, 100, shape: 65538, mode: 281, needIdentify: 257);
    narrowedEquipActor.Equipment[5] = narrowedEquipItem;
    shape = 1;
    Check(manager.CheckAmulet(narrowedEquipActor, ref shape, 7, out slot),
        "CheckAmulet narrows index/mode/shape and accepts Word(-1) durability above zero");
    Equal(5, slot, "narrowed malformed equipment candidate selects its slot");
    Equal(2, shape, "narrowed Word shape normalizes loose poison shape");
    Check(narrowedEquipActor.Events.Count == 0 && narrowedEquipItem.Index == 65636,
        "positive narrowed durability leaves item untouched");

    var narrowedZeroActor = NewActor();
    var narrowedZeroItem = new MagicItem { Index = 65636, Durability = 65536, MakeIndex = 87 };
    AddStandard(narrowedZeroActor, 100, shape: 65541, mode: 281, needIdentify: 257);
    narrowedZeroActor.Equipment[5] = narrowedZeroItem;
    shape = 5;
    Check(!manager.CheckAmulet(narrowedZeroActor, ref shape, 1, out slot),
        "CheckAmulet narrows 65536 durability to Word zero and removes the item");
    Equal(0, narrowedZeroItem.Index, "zero-durability equipment has its Word index cleared");
    Check(narrowedZeroActor.Events.SequenceEqual(new[] { "log:100:0持久消失", "delete-equip:5:87" }),
        "narrowed index, mode, and NeedIdentify select the same log and delete path");

    var narrowedBagActor = NewActor(bagPolicy);
    var narrowedBagItem = new MagicItem { Index = 65636, Durability = -1, MakeIndex = 88 };
    AddStandard(narrowedBagActor, 100, shape: 65541, mode: 281, needIdentify: 257);
    narrowedBagActor.Inventory.Add(narrowedBagItem);
    narrowedBagActor.ForcedIndex = 0;
    shape = 5;
    slot = -1;
    Check(malformedManager.CheckBagAmulet(narrowedBagActor, ref shape, 1, ref slot),
        "CheckBagAmulet narrows item index and standard fields before matching");
    Equal(30, slot, "narrowed bag match applies the equipment offset");
    Equal(65636, narrowedBagItem.Index, "bag selection does not mutate a live item index");

    var monsterActor = NewActor(kind: MagicActorKind.Monster);
    monsterActor.Master = new FakeItemActor();
    shape = 5;
    Check(manager.CheckAmulet(monsterActor, ref shape, 1, out slot),
        "monster with master needs no amulet");
    slot = -1;
    Check(manager.CheckBagAmulet(monsterActor, ref shape, 1, ref slot),
        "monster with master passes bag requirement check");

    var monsterPolicy = new MagicItemPolicy { MonsterNeedItem = 2 };
    var monsterManager = new MagicManager(monsterPolicy, () => 0);
    var monsterWithMaster = NewActor(monsterPolicy, MagicActorKind.Monster);
    monsterWithMaster.Master = new FakeItemActor();
    Check(!MagicManager.NeedsItem(monsterWithMaster, monsterPolicy, bagRule: false) &&
          !MagicManager.NeedsItem(monsterWithMaster, monsterPolicy, bagRule: true),
        "monster master overrides even an explicit monster requirement of two");
    var monsterZeroEquip = NewActor(monsterPolicy, MagicActorKind.Monster);
    var monsterZeroEquipItem = new MagicItem { Index = 700, Durability = 0, MakeIndex = 70 };
    AddStandard(monsterZeroEquip, 700, 5, needIdentify: 1);
    monsterZeroEquip.Equipment[5] = monsterZeroEquipItem;
    shape = 5;
    Check(!monsterManager.CheckAmulet(monsterZeroEquip, ref shape, 1, out slot),
        "monster zero-durability amulet still clears the equipped item");
    Equal(0, monsterZeroEquipItem.Index, "monster amulet index is cleared without a client notification");
    Check(monsterZeroEquip.Events.SequenceEqual(new[] { "log:700:0持久消失" }),
        "monster amulet logs disappearance but receives no SendDelItem callback");

    var monsterZeroBag = NewActor(monsterPolicy, MagicActorKind.Monster);
    AddInventoryItem(monsterZeroBag, 701, 5, 0, 71);
    monsterZeroBag.ForcedIndex = 0;
    shape = 5;
    slot = -1;
    Check(!monsterManager.CheckBagAmulet(monsterZeroBag, ref shape, 0, ref slot),
        "monster zero-durability bag amulet is deleted and rejected");
    Equal(0, monsterZeroBag.Inventory.Count, "monster bag item is removed from underlying inventory");
    Check(monsterZeroBag.Events.Count == 0, "monster bag deletion sends no client notification");

    var monsterUseBag = NewActor(monsterPolicy, MagicActorKind.Monster);
    var monsterUseBagItem = AddInventoryItem(monsterUseBag, 702, 5, 1000, 72);
    slot = 30;
    monsterManager.UseAmulet(monsterUseBag, 3, ref slot);
    Equal(700, monsterUseBagItem.Durability, "monster bag durability still decrements");
    Check(monsterUseBag.Events.Count == 0, "monster bag durability update sends no client notification");

    var monsterDeleteBag = NewActor(monsterPolicy, MagicActorKind.Monster);
    AddInventoryItem(monsterDeleteBag, 703, 5, 100, 73);
    slot = 30;
    monsterManager.UseAmulet(monsterDeleteBag, 1, ref slot);
    Equal(0, monsterDeleteBag.Inventory.Count, "monster exhausted bag item is still removed");
    Check(monsterDeleteBag.Events.Count == 0, "monster exhausted bag deletion sends no client notification");

    var monsterDeleteEquip = NewActor(monsterPolicy, MagicActorKind.Monster);
    var monsterDeleteEquipItem = new MagicItem { Index = 704, Durability = 100, MakeIndex = 74 };
    monsterDeleteEquip.Equipment[9] = monsterDeleteEquipItem;
    slot = 9;
    monsterManager.UseAmulet(monsterDeleteEquip, 1, ref slot);
    Equal(0, monsterDeleteEquipItem.Durability, "monster exhausted equipment durability becomes zero");
    Equal(0, monsterDeleteEquipItem.Index, "monster exhausted equipment index becomes zero");
    Check(monsterDeleteEquip.Events.Count == 0, "monster exhausted equipment sends no client notification");

    var heroDeleteEquip = NewActor(kind: MagicActorKind.Hero);
    var heroDeleteEquipItem = new MagicItem { Index = 705, Durability = 100, MakeIndex = 75 };
    heroDeleteEquip.Equipment[9] = heroDeleteEquipItem;
    slot = 9;
    manager.UseAmulet(heroDeleteEquip, 1, ref slot);
    Check(heroDeleteEquip.Events.SequenceEqual(new[] { "delete-equip:9:75" }),
        "hero equipment deletion still invokes the client notification");

    var useActor = new FakeItemActor { Equipment = new MagicItem?[30] };
    var bagItem = AddInventoryItem(useActor, 900, 1, 1000, 90);
    slot = 30;
    manager.UseAmulet(useActor, 3, ref slot);
    Equal(0, slot, "UseAmulet decrements inventory Idx by the 30-slot equipment count");
    Equal(700, bagItem.Durability, "UseAmulet subtracts count * rate from inventory durability");
    Check(useActor.Events.SequenceEqual(new[] { "update-bag:0:700" }),
        "UseAmulet updates bag durability");

    var deleteBagActor = new FakeItemActor { Equipment = new MagicItem?[30] };
    AddInventoryItem(deleteBagActor, 901, 1, 500, 91);
    slot = 30;
    manager.UseAmulet(deleteBagActor, 5, ref slot);
    Equal(0, slot, "inventory deletion leaves decremented Idx");
    Equal(0, deleteBagActor.Inventory.Count, "equal durability deletes bag item");
    Check(deleteBagActor.Events.SequenceEqual(new[] { "delete-bag:91" }),
        "equal durability follows the <= delete branch");

    var overflowActor = new FakeItemActor { Equipment = new MagicItem?[30] };
    var overflowItem = AddInventoryItem(overflowActor, 902, 1, 65000, 92);
    slot = 30;
    manager.UseAmulet(overflowActor, 21474837, ref slot);
    Equal(0, slot, "overflow inventory call still decrements Idx");
    Equal(64948, overflowItem.Durability, "Word durability wraps after unchecked Integer multiplication");
    Check(overflowActor.Events.SequenceEqual(new[] { "update-bag:0:64948" }),
        "overflow durability update callback receives the wrapped Word value");

    var negativeCountActor = new FakeItemActor { Equipment = new MagicItem?[30] };
    var negativeCountItem = AddInventoryItem(negativeCountActor, 903, 1, 100, 93);
    slot = 30;
    manager.UseAmulet(negativeCountActor, -1, ref slot);
    Equal(200, negativeCountItem.Durability, "negative count increases Word durability");

    var equippedActor = new FakeItemActor { Equipment = new MagicItem?[30] };
    var equippedItem = new MagicItem { Index = 904, Durability = 1000, MakeIndex = 94 };
    AddStandard(equippedActor, 904, 1);
    equippedActor.Equipment[5] = equippedItem;
    slot = 5;
    manager.UseAmulet(equippedActor, 3, ref slot);
    Equal(5, slot, "equipment use does not change Idx");
    Equal(700, equippedItem.Durability, "equipment durability is decremented");
    Check(equippedActor.Events.SequenceEqual(new[] { "update-equip:5:700", "send-dura:5:700" }),
        "equipment update notifies durability change");

    var equippedDeleteActor = new FakeItemActor { Equipment = new MagicItem?[30] };
    var equippedDeleteItem = new MagicItem { Index = 905, Durability = 100, MakeIndex = 95 };
    AddStandard(equippedDeleteActor, 905, 1);
    equippedDeleteActor.Equipment[9] = equippedDeleteItem;
    slot = 9;
    manager.UseAmulet(equippedDeleteActor, 1, ref slot);
    Equal(0, equippedDeleteItem.Durability, "equal equipped durability becomes zero");
    Equal(0, equippedDeleteItem.Index, "equal equipped durability clears item index");
    Check(equippedDeleteActor.Events.SequenceEqual(new[] { "delete-equip:9:95" }),
        "equipped deletion sends delete notification only");

    var badIndexActor = new FakeItemActor { Equipment = new MagicItem?[30] };
    slot = 35;
    manager.UseAmulet(badIndexActor, 1, ref slot);
    Equal(5, slot, "out-of-range bag index still decrements Idx before bounds check");
    Check(badIndexActor.Events.Count == 0, "out-of-range bag index has no side effects");

    var nullUseActor = new FakeItemActor { Equipment = new MagicItem?[30] };
    nullUseActor.Inventory.Add(null!);
    slot = 30;
    manager.UseAmulet(nullUseActor, 1, ref slot);
    Equal(0, slot, "null bag entry still decrements Idx");
    Check(nullUseActor.Events.Count == 0, "null bag entry is ignored");
    nullUseActor.Equipment[5] = null;
    slot = 5;
    manager.UseAmulet(nullUseActor, 1, ref slot);
    Check(nullUseActor.Events.Count == 0, "null equipment entry is ignored");

    var noUsePolicy = new MagicItemPolicy { HumanNeedItem = 0 };
    var noUseManager = new MagicManager(noUsePolicy, () => 0);
    var noUseActor = NewActor(noUsePolicy);
    var noUseItem = AddInventoryItem(noUseActor, 906, 1, 100, 96);
    slot = 30;
    noUseManager.UseAmulet(noUseActor, 1, ref slot);
    Equal(30, slot, "no-item policy does not modify Idx");
    Equal(100, noUseItem.Durability, "no-item policy does not consume durability");

    var shortOffsetPolicy = new MagicItemPolicy { HumanNeedItem = 2 };
    var shortOffsetActor = new FakeItemActor { Equipment = Array.Empty<MagicItem?>() };
    AddInventoryItem(shortOffsetActor, 907, 5, 1000, 97);
    var shortOffsetManager = new MagicManager(shortOffsetPolicy, () => 0);
    shape = 5;
    slot = -1;
    Check(shortOffsetManager.CheckBagAmulet(shortOffsetActor, ref shape, 1, ref slot),
        "empty equipment list still uses the fixed 30-slot offset");
    Equal(30, slot, "empty equipment actor reports bag offset 30");
    shortOffsetManager.UseAmulet(shortOffsetActor, 1, ref slot);
    Equal(900, shortOffsetActor.Inventory[0].Durability, "CheckBagAmulet and UseAmulet share the 30-slot offset");
}

static void CheckCooldownBoundaries()
{
    uint now = 1000;
    int tickReads = 0;
    var hints = new List<string>();
    var manager = new MagicManager(new MagicItemPolicy(), () =>
    {
        tickReads++;
        return now;
    }, hints.Add);
    var lastUse = new Dictionary<uint, uint>();

    Check(manager.CheckCooldown(lastUse, 10, 500, skipCheck: true),
        "skipCheck immediately succeeds");
    Equal(0, tickReads, "skipCheck does not read tick count");

    Check(manager.CheckCooldown(lastUse, 10, 500, false), "first skill use passes");
    Equal(1000u, lastUse[10], "success records tick count");
    Equal(1, tickReads, "skill use reads tick exactly once");

    now = 1499;
    Check(!manager.CheckCooldown(lastUse, 10, 500, false), "elapsed cooldown minus one fails");
    Equal("1", hints.Single(), "sub-second remaining time reports at least one second");
    Equal(1000u, lastUse[10], "failed cooldown does not overwrite last tick");

    now = 1500;
    Check(manager.CheckCooldown(lastUse, 10, 500, false), "elapsed == cooldown passes");
    Equal(1500u, lastUse[10], "boundary success updates tick count");

    now = 2000;
    lastUse[10] = 1000;
    Check(!manager.CheckCooldown(lastUse, 10, 4500, false), "multi-second cooldown fails");
    Equal("3", hints[^1], "remaining milliseconds divide by 1000");

    var wrapUses = new Dictionary<uint, uint> { [5] = 0xFFFFFFFEu };
    now = 5;
    Check(!manager.CheckCooldown(wrapUses, 5, 8, false), "wrap-safe elapsed of 7 is below cooldown 8");
    Check(manager.CheckCooldown(wrapUses, 5, 7, false), "wrap-safe elapsed of 7 passes cooldown 7");
    Equal(5u, wrapUses[5], "wrap success writes current low tick");

    var countBefore = tickReads;
    var hintsBefore = hints.Count;
    var highSkill = new Dictionary<uint, uint> { [301] = 17 };
    Check(!manager.CheckCooldown(highSkill, 301, 0, false), "skill id 301 is out of array range");
    Equal(countBefore + 1, tickReads, "out-of-range skill reads tick before the source range check");
    Equal(hintsBefore, hints.Count, "out-of-range skill sends no hint");
    Equal(17u, highSkill[301], "out-of-range skill does not alter map");

    lastUse.Clear();
    now = 0;
    Check(manager.CheckCooldown(lastUse, 300, 0, false), "skill id 300 with zero cooldown passes");
    Equal(0u, lastUse[300], "zero tick is stored for skill 300");
    now = 1000;
    Check(manager.CheckCooldown(new Dictionary<uint, uint>(), 1, 1000, false), "missing entry defaults last tick to zero");

    var noHintManager = new MagicManager(new MagicItemPolicy(), () => 500);
    Check(!noHintManager.CheckCooldown(new Dictionary<uint, uint>(), 1, 1000, false),
        "missing hint callback leaves cooldown failure intact");
    Throws<ArgumentNullException>(() => manager.CheckCooldown(null!, 1, 10, false),
        "null cooldown map is rejected");
}

static void CheckPushAround()
{
    var target = new PushTarget(9, 9, level: 9, proper: true);
    var random = new ScriptedRandom(9, 1);
    int pushed = MagicManager.MagPushArround(10, 10, 10, skillIndex: 7, pushLevel: 1,
        fireWindCanPushSameLevel: false, qigongCanPushSameLevel: false, new[] { target }, random);
    Equal(1, pushed, "adjacent lower-level target is pushed");
    Check(random.Bounds.SequenceEqual(new[] { 20, 2 }), "push uses Random(20) then Random(2)");
    Check(target.Pushes.SequenceEqual(new[] { ((byte)7, 2) }), "direction and push distance match source");

    var boundaryTarget = new PushTarget(9, 10, level: 9, proper: true);
    var boundaryRandom = new ScriptedRandom(10);
    pushed = MagicManager.MagPushArround(10, 10, 10, 7, 1, false, false, new[] { boundaryTarget }, boundaryRandom);
    Equal(0, pushed, "roll equal to threshold does not push");
    Check(boundaryRandom.Bounds.SequenceEqual(new[] { 20 }), "failed threshold does not draw distance");

    var sameLevelTarget = new PushTarget(9, 10, level: 10, proper: true);
    var fireWindRandom = new ScriptedRandom(8, 0);
    pushed = MagicManager.MagPushArround(10, 10, 10, skillIndex: 8, pushLevel: 1,
        fireWindCanPushSameLevel: true, qigongCanPushSameLevel: false, new[] { sameLevelTarget }, fireWindRandom);
    Equal(1, pushed, "fire wind same-level flag allows equal level");
    Check(fireWindRandom.Bounds.SequenceEqual(new[] { 10, 2 }), "same-level roll uses Random(10)");

    var narrowedFireWindTarget = new PushTarget(9, 10, level: 10, proper: true);
    var narrowedFireWindRandom = new ScriptedRandom(8, 1);
    pushed = MagicManager.MagPushArround(10, 10, 10, skillIndex: 8 + 65536, pushLevel: 1,
        fireWindCanPushSameLevel: true, qigongCanPushSameLevel: false,
        new[] { narrowedFireWindTarget }, narrowedFireWindRandom);
    Equal(1, pushed, "skill index is narrowed to Word before checking SKILL_FIREWIND 8");
    Check(narrowedFireWindRandom.Bounds.SequenceEqual(new[] { 10, 2 }),
        "narrowed skill index 8 selects Random(10) and Random(2)");

    var sameLevelBlockedTarget = new PushTarget(9, 10, level: 10, proper: true);
    var blockedRandom = new ScriptedRandom();
    pushed = MagicManager.MagPushArround(10, 10, 10, skillIndex: 8, pushLevel: 1,
        fireWindCanPushSameLevel: false, qigongCanPushSameLevel: true, new[] { sameLevelBlockedTarget }, blockedRandom);
    Equal(0, pushed, "skill 8 uses fire wind flag rather than qigong flag");
    Equal(0, blockedRandom.Calls, "blocked same-level actor consumes no random value");

    var qigongTarget = new PushTarget(9, 10, level: 10, proper: true);
    var qigongRandom = new ScriptedRandom(8, 1);
    pushed = MagicManager.MagPushArround(10, 10, 10, skillIndex: 7, pushLevel: 1,
        fireWindCanPushSameLevel: false, qigongCanPushSameLevel: true, new[] { qigongTarget }, qigongRandom);
    Equal(1, pushed, "non-fire-wind skill uses qigong same-level flag");
    Check(qigongRandom.Bounds.SequenceEqual(new[] { 10, 2 }), "qigong same-level roll uses Random(10)");

    var selfTarget = new PushTarget(9, 9, level: 9, proper: true, isSelf: true);
    var selfRandom = new ScriptedRandom();
    pushed = MagicManager.MagPushArround(10, 10, 10, 7, 1, false, false, new[] { selfTarget }, selfRandom);
    Equal(0, pushed, "self target is excluded");
    Equal(0, selfRandom.Calls, "self target consumes no random draw");

    var dead = new PushTarget(9, 9, level: 9, proper: true, dead: true);
    var stick = new PushTarget(9, 9, level: 9, proper: true, stick: true);
    var improper = new PushTarget(9, 9, level: 9, proper: false);
    var proper = new PushTarget(9, 10, level: 9, proper: true);
    var mixedRandom = new ScriptedRandom(0, 8, 0);
    pushed = MagicManager.MagPushArround(10, 10, 10, 7, 1, false, false,
        new[] { dead, stick, improper, proper }, mixedRandom);
    Equal(1, pushed, "dead and stick actors are skipped while improper target rolls before filtering");
    Check(mixedRandom.Bounds.SequenceEqual(new[] { 20, 20, 2 }),
        "dead/stick consume no RNG; improper consumes only the success roll");
    Check(improper.Pushes.Count == 0 && proper.Pushes.Count == 1, "only proper target receives push");

    var outOfRange = new PushTarget(12, 10, level: 9, proper: true);
    var outRandom = new ScriptedRandom();
    pushed = MagicManager.MagPushArround(10, 10, 10, 7, 1, false, false, new[] { outOfRange }, outRandom);
    Equal(0, pushed, "distance greater than one is not pushed");
    Equal(0, outRandom.Calls, "out-of-range target consumes no RNG");

    var minCoordinate = new PushTarget(int.MinValue, 0, level: 9, proper: true);
    var minCoordinateRandom = new ScriptedRandom(0, 0);
    pushed = MagicManager.MagPushArround(0, 0, 10, 7, 1, false, false, new[] { minCoordinate }, minCoordinateRandom);
    Equal(1, pushed, "Int32.MinValue wrapped difference passes Delphi abs <= 1 check");
    Check(minCoordinate.Pushes.SequenceEqual(new[] { ((byte)6, 1) }), "wrapped coordinate direction matches left");

    var maxToMin = new PushTarget(int.MinValue, 0, level: 9, proper: true);
    var maxToMinRandom = new ScriptedRandom(0, 0);
    pushed = MagicManager.MagPushArround(int.MaxValue, 0, 10, 7, 1, false, false, new[] { maxToMin }, maxToMinRandom);
    Equal(1, pushed, "MaxValue - MinValue wraps to -1 and is adjacent in unchecked Delphi");
    Check(maxToMin.Pushes.SequenceEqual(new[] { ((byte)6, 1) }), "wrapped difference direction is left");

    var unsignedRejected = new PushTarget(0, 0, level: int.MinValue, proper: true);
    var unsignedRejectedRandom = new ScriptedRandom();
    pushed = MagicManager.MagPushArround(0, 0, int.MaxValue, 7, 1, false, false,
        new[] { unsignedRejected }, unsignedRejectedRandom);
    Equal(0, pushed, "LongWord level comparison rejects 0x7fffffff against 0x80000000");
    Equal(0, unsignedRejectedRandom.Calls, "unsigned level-order rejection consumes no RNG");

    var unsignedAccepted = new PushTarget(0, 0, level: int.MaxValue, proper: true);
    var unsignedAcceptedRandom = new ScriptedRandom(9, 1);
    pushed = MagicManager.MagPushArround(0, 0, int.MinValue, 7, 1, false, false,
        new[] { unsignedAccepted }, unsignedAcceptedRandom);
    Equal(1, pushed, "LongWord level comparison accepts 0x80000000 against 0x7fffffff with gap one");
    Check(unsignedAcceptedRandom.Bounds.SequenceEqual(new[] { 20, 2 }),
        "unsigned gap one keeps the threshold at 10 and consumes distance on a roll of 9");

    var wrappedGapAccepted = new PushTarget(9, 9, level: 0, proper: true);
    var wrappedGapRejected = new PushTarget(9, 9, level: 0, proper: true);
    var wrappedGapRandom = new ScriptedRandom(7, 0, 8);
    pushed = MagicManager.MagPushArround(10, 10, -1, 7, 1, false, false,
        new[] { wrappedGapAccepted, wrappedGapRejected }, wrappedGapRandom);
    Equal(1, pushed, "unsigned gap 0xffffffff becomes Integer -1 and lowers threshold to 8");
    Check(wrappedGapRandom.Bounds.SequenceEqual(new[] { 20, 2, 20 }),
        "threshold comparison uses wrapped gap and consumes distance only on success");

    var hugePushLevel = new PushTarget(9, 10, level: 9, proper: true);
    var hugePushRandom = new ScriptedRandom(0);
    pushed = MagicManager.MagPushArround(10, 10, 10, 7, int.MaxValue, false, false, new[] { hugePushLevel }, hugePushRandom);
    Equal(0, pushed, "overflowing threshold wraps negative and rejects roll without throwing");
    Check(hugePushRandom.Bounds.SequenceEqual(new[] { 20 }), "overflowing threshold still draws only success roll");

    var malformedDistance = new PushTarget(9, 10, level: 9, proper: true);
    var malformedDistanceRandom = new ScriptedRandom(0, int.MaxValue);
    pushed = MagicManager.MagPushArround(10, 10, 10, 7, 1, false, false, new[] { malformedDistance }, malformedDistanceRandom);
    Equal(1, pushed, "malformed random distance value still pushes");
    Check(malformedDistance.Pushes.SequenceEqual(new[] { ((byte)6, int.MinValue) }),
        "push distance addition wraps unchecked");

    var nullTargetRandom = new ScriptedRandom();
    pushed = MagicManager.MagPushArround(10, 10, 10, 7, 1, false, false,
        new IMagicPushTarget[] { null! }, nullTargetRandom);
    Equal(0, pushed, "null visible actor is skipped");
    Equal(0, nullTargetRandom.Calls, "null visible actor consumes no random draw");
}

static void CheckBigHealing()
{
    var fullFriend = new HealingTarget(proper: true, health: 100, maxHealth: 100);
    var damagedFriend = new HealingTarget(proper: true, health: 40, maxHealth: 100);
    var improper = new HealingTarget(proper: false, health: 40, maxHealth: 100);
    bool healed = MagicManager.MagBigHealing(55, casterCanSeeHealGauge: true,
        new IMagicHealingTarget[] { null!, fullFriend, improper, damagedFriend });
    Check(healed, "proper damaged friend sets return true");
    Check(damagedFriend.Events.SequenceEqual(new[] { "heal:55:800", "gauge" }),
        "damaged friend receives delayed 800ms heal and gauge");
    Check(fullFriend.Events.SequenceEqual(new[] { "gauge" }),
        "full-health proper friend receives gauge without heal");
    Check(improper.Events.Count == 0, "improper target receives nothing");

    var hiddenFull = new HealingTarget(proper: true, health: 100, maxHealth: 100);
    Check(!MagicManager.MagBigHealing(10, casterCanSeeHealGauge: false, new[] { hiddenFull }),
        "full-health targets leave result false");
    Check(hiddenFull.Events.Count == 0, "hidden gauge visibility suppresses gauge");

    var highHpBits = new HealingTarget(proper: true, health: -1, maxHealth: 100);
    Check(!MagicManager.MagBigHealing(10, casterCanSeeHealGauge: false, new[] { highHpBits }),
        "HP 0xffffffff is not below MaxHP 100 when LongWord values are compared unsigned");
    Check(highHpBits.Events.Count == 0, "unsigned full-health target is not healed or gauged");

    var highMaxHpBits = new HealingTarget(proper: true, health: 100, maxHealth: -1);
    Check(MagicManager.MagBigHealing(42, casterCanSeeHealGauge: false, new[] { highMaxHpBits }),
        "HP 100 is below MaxHP 0xffffffff under LongWord comparison");
    Check(highMaxHpBits.Events.SequenceEqual(new[] { "heal:42:800" }),
        "unsigned damaged target receives the source delay/power payload");

    Throws<ArgumentNullException>(
        () => MagicManager.MagBigHealing(10, false, null!),
        "null map-object snapshot is rejected");
}

sealed class ScriptedRandom : MagicMath.IRandomSource
{
    private readonly Queue<int> _values;
    public List<int> Bounds { get; } = new();
    public int Calls => Bounds.Count;
    public ScriptedRandom(params int[] values) => _values = new Queue<int>(values);
    public int Next(int exclusiveUpperBound)
    {
        Bounds.Add(exclusiveUpperBound);
        if (_values.Count == 0)
            throw new InvalidOperationException("Unexpected random draw.");
        return _values.Dequeue();
    }
}

sealed class FakeItemActor : IMagicItemActor
{
    public MagicActorKind Kind { get; set; } = MagicActorKind.Player;
    public bool IsDummy { get; set; }
    public int DummyNeedItem { get; set; }
    public IMagicItemActor? Master { get; set; }
    public MagicItem?[] Equipment { get; set; } = new MagicItem?[30];
    IReadOnlyList<MagicItem?> IMagicItemActor.Equipment => Equipment;
    public IList<MagicItem> Inventory { get; } = new List<MagicItem>();
    public Dictionary<int, StandardMagicItem> Standards { get; } = new();
    public int? ForcedIndex { get; set; }
    public List<(int Shape, int Count, bool Exact)> FindCalls { get; } = new();
    public List<string> Events { get; } = new();

    public int FindInventoryItem(int shape, int count, bool exactShape)
    {
        FindCalls.Add((shape, count, exactShape));
        if (ForcedIndex.HasValue) return ForcedIndex.Value;
        for (int i = 0; i < Inventory.Count; i++)
        {
            var item = Inventory[i];
            if (item is null) continue;
            int itemIndex = unchecked((ushort)item.Index);
            if (!Standards.TryGetValue(itemIndex, out var standard) || unchecked((byte)standard.Mode) != 25) continue;
            int standardShape = unchecked((ushort)standard.Shape);
            bool matches = exactShape
                ? shape is 1 or 2 or 5 && standardShape == shape
                : shape switch
                {
                    5 => standardShape == 5,
                    1 or 2 => standardShape is 1 or 2,
                    _ => false
                };
            if (matches) return i;
        }
        return -1;
    }

    public StandardMagicItem? FindStandardItem(int index) =>
        Standards.TryGetValue(index, out var standard) ? standard : null;

    public void DeleteInventoryItem(MagicItem item) => Events.Add($"delete-bag:{item.MakeIndex}");

    public void DeleteEquipmentItem(int equipmentSlot, MagicItem item) =>
        Events.Add($"delete-equip:{equipmentSlot}:{item.MakeIndex}");

    public void UpdateInventoryDurability(int inventoryIndex, MagicItem item) =>
        Events.Add($"update-bag:{inventoryIndex}:{item.Durability}");

    public void UpdateEquipmentDurability(int equipmentSlot, MagicItem item) =>
        Events.Add($"update-equip:{equipmentSlot}:{item.Durability}");

    public void SendDurabilityChanged(int equipmentSlot, MagicItem item) =>
        Events.Add($"send-dura:{equipmentSlot}:{item.Durability}");

    public void LogItemDisappeared(StandardMagicItem item, MagicItem userItem, string reason) =>
        Events.Add($"log:{item.Index}:{reason}");
}

sealed class PushTarget : IMagicPushTarget
{
    public PushTarget(int x, int y, int level, bool proper, bool dead = false, bool stick = false, bool isSelf = false)
    {
        X = x;
        Y = y;
        Level = level;
        IsProperTarget = proper;
        IsDead = dead;
        IsStickMode = stick;
        IsSelf = isSelf;
    }

    public int X { get; }
    public int Y { get; }
    public int Level { get; }
    public bool IsDead { get; }
    public bool IsStickMode { get; }
    public bool IsProperTarget { get; }
    public bool IsSelf { get; }
    public List<(byte Direction, int Distance)> Pushes { get; } = new();
    public void Push(byte direction, int distance) => Pushes.Add((direction, distance));
}

sealed class HealingTarget : IMagicHealingTarget
{
    public HealingTarget(bool proper, int health, int maxHealth)
    {
        IsProperFriend = proper;
        Health = health;
        MaximumHealth = maxHealth;
    }

    public bool IsProperFriend { get; }
    public int Health { get; }
    public int MaximumHealth { get; }
    public List<string> Events { get; } = new();
    public void SendDelayedHealing(int power, int delayMilliseconds) =>
        Events.Add($"heal:{power}:{delayMilliseconds}");
    public void SendHealGauge() => Events.Add("gauge");
}

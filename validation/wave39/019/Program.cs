using GameOfGeeM2.CSharp.M2Engine;

ValidateDelphiAnchors();
ValidateFixedWidthFields();
ValidateGetRandomRange();
ValidateSystemRandom();
ValidateItemAddValueMappings();
ValidateItemAddValueArithmetic();
ValidateItemAddValuePostProcessing();
ValidateRandomUpgradeFamilies();
ValidateNewAbilityUpgrade();
ValidateMysteryFamilies();
ValidateNullBoundaries();

Console.WriteLine("Wave 39 / 019 ItmUnit boundary checks passed.");

static void ValidateDelphiAnchors()
{
    string itmUnit = ReadSource("ItmUnit.pas");
    string grobal = ReadSource("Grobal2.pas");
    string m2Share = ReadSource("M2Share.pas");
    string m2ServerConfig = ReadSource("M2Server.cfg");

    Check(m2ServerConfig.Contains("-$Q-", StringComparison.Ordinal) &&
          m2ServerConfig.Contains("-$R-", StringComparison.Ordinal),
        "M2Server disables both overflow and range checking");
    Check(itmUnit.Contains("for I := 0 to nCount - 1 do", StringComparison.Ordinal) &&
          itmUnit.Contains("if Random(nRate) = 0 then", StringComparison.Ordinal),
        "GetRandomRange performs nCount independent Random(nRate) zero trials");
    Check(itmUnit.Contains("nMaxIndex := High(g_Config.ItemNewAbil[0]);", StringComparison.Ordinal) &&
          itmUnit.Contains("if nIndex in [1, 7, 8, 10, 22] then", StringComparison.Ordinal),
        "new-affix selection uses the 25-element index and attack-damage subset");
    Check(itmUnit.Contains(
            "if (g_Config.nWeaponDCAddRate > 0) and (Random(g_Config.nWeaponDCAddRate) = 0) then",
            StringComparison.Ordinal) &&
          itmUnit.Contains("n14 := (nC + 1) div 3;", StringComparison.Ordinal),
        "normal affix rolls are guarded by rate > 0 and speed uses integer division by three");
    Check(itmUnit.Contains("UserItem.DuraMax := _MIN(65000, UserItem.DuraMax + n10);", StringComparison.Ordinal) &&
          itmUnit.Contains("if Byte(UserItem.btValue[7] - 1) < 10 then", StringComparison.Ordinal),
        "Delphi caps durability at 65000 and narrows the source selector through Byte");
    Check(itmUnit.Contains("V := LongWord(10) + UserItem.btValue[6];", StringComparison.Ordinal) &&
          itmUnit.Contains("Mac2 := Mac2 - UserItem.btValue[6];", StringComparison.Ordinal) &&
          itmUnit.Contains("V := LongWord(10) + Abs(Mac2);", StringComparison.Ordinal) &&
          itmUnit.Contains("V := LongWord(StdItem.DC1) + UserItem.btValue[9];", StringComparison.Ordinal),
        "GetItemAddValue combines unchecked signed MAC2 math with LongWord promotion");
    Check(itmUnit.Contains("if CheckOverLapItem(@StdItem) then", StringComparison.Ordinal) &&
          itmUnit.Contains("if UserItem.wEffect > 0 then", StringComparison.Ordinal) &&
          itmUnit.Contains("if StdItem.Color = 0 then", StringComparison.Ordinal) &&
          itmUnit.Contains("if UserItem.btColor > 0 then", StringComparison.Ordinal) &&
          itmUnit.Contains("if StdItem.Need in [101, 102, 103] then", StringComparison.Ordinal),
        "weight, effect, color, timed-item and appearance ordering matches the managed projection");
    Check(!itmUnit.Contains("Price", StringComparison.Ordinal) &&
          !itmUnit.Contains("StrToInt", StringComparison.OrdinalIgnoreCase) &&
          !itmUnit.Contains("Trim", StringComparison.Ordinal),
        "ItmUnit.pas has no price arithmetic, string trimming, or string-to-integer conversion");

    Check(grobal.Contains("TStdItem = packed record", StringComparison.Ordinal) &&
          grobal.Contains("StdMode: Byte;", StringComparison.Ordinal) &&
          grobal.Contains("Shape: Word;", StringComparison.Ordinal) &&
          grobal.Contains("Weight: Byte;", StringComparison.Ordinal) &&
          grobal.Contains("Source: Integer;", StringComparison.Ordinal) &&
          grobal.Contains("Reserved: Byte;", StringComparison.Ordinal) &&
          grobal.Contains("Looks: Word;", StringComparison.Ordinal) &&
          grobal.Contains("Color: Byte;", StringComparison.Ordinal) &&
          grobal.Contains("Price: Integer;", StringComparison.Ordinal) &&
          grobal.Contains("OverLap: Word;", StringComparison.Ordinal),
        "Grobal2.TStdItem anchors Byte/Word/Integer widths plus out-of-slice Price and OverLap fields");
    Check(grobal.Contains("TUserItem = packed record", StringComparison.Ordinal) &&
          grobal.Contains("Dura: Word;", StringComparison.Ordinal) &&
          grobal.Contains("DuraMax: Word;", StringComparison.Ordinal) &&
          grobal.Contains("btValue: array [0 .. 13] of Integer;", StringComparison.Ordinal) &&
          grobal.Contains("btNewValue: array [0 .. 30 - 1] of Word;", StringComparison.Ordinal) &&
          grobal.Contains("btColor: Byte;", StringComparison.Ordinal) &&
          grobal.Contains("wEffect: Word;", StringComparison.Ordinal) &&
          grobal.Contains("wNewLooks: Word;", StringComparison.Ordinal) &&
          grobal.Contains("wNewShape: Word;", StringComparison.Ordinal),
        "Grobal2.TUserItem anchors the packed Integer/Word/Byte field widths");
    Check(m2Share.Contains("ItemNewAbil: array [0 .. 24] of array [0 .. 25", StringComparison.Ordinal) &&
          m2Share.Contains(
              "Result := (StdItem.OverLap > 0) and (StdItem.StdMode in [0, 2, 3, 31, 40, 41, 42, 46, 47]) and (StdItem.DuraMax > 1);",
              StringComparison.Ordinal) &&
          m2Share.Contains("Result := _MIN(StdItem.Weight * (wDura + 1), High(Byte));", StringComparison.Ordinal),
        "M2Share owns new-affix bounds and overlap-weight calculation");
}

static void ValidateFixedWidthFields()
{
    var item = new ItemUpgradeData();
    item.Durability = -1;
    Check(item.Durability == ushort.MaxValue, "Durability narrows -1 to Word 65535");
    item.Durability = 65536;
    Check(item.Durability == 0, "Durability narrows 65536 to Word 0");
    item.Durability = 65537;
    Check(item.Durability == 1, "Durability narrows 65537 to Word 1");
    item.MaxDurability = -1;
    Check(item.MaxDurability == ushort.MaxValue, "MaxDurability narrows -1 to Word 65535");
    item.MaxDurability = 0x10005;
    Check(item.MaxDurability == 5, "MaxDurability keeps the low Word");
    item.Values[0] = -1;
    Check(item.Values[0] == -1, "btValue slots retain full Int32 values");
    item.NewValues[0] = unchecked((ushort)-1);
    Check(item.NewValues[0] == ushort.MaxValue, "btNewValue slots are Word-backed");

    var standard = new StandardItemData();
    standard.StdMode = 256;
    Check(standard.StdMode == 0, "StdMode narrows to Byte");
    standard.StdMode = 261;
    Check(standard.StdMode == 5, "StdMode retains the low Byte");
    standard.StdMode = -1;
    Check(standard.StdMode == byte.MaxValue, "StdMode narrows -1 to Byte 255");
    standard.Shape = -1;
    Check(standard.Shape == ushort.MaxValue, "Shape narrows to Word");
    standard.Shape = 65536;
    Check(standard.Shape == 0, "Shape narrows 65536 to Word 0");
    standard.Weight = 256;
    Check(standard.Weight == 0, "Weight narrows to Byte");
    standard.Weight = -1;
    Check(standard.Weight == byte.MaxValue, "Weight narrows -1 to Byte 255");
    standard.Weight = 257;
    Check(standard.Weight == 1, "Weight keeps the low Byte");
    standard.Looks = -1;
    Check(standard.Looks == ushort.MaxValue, "Looks narrows to Word");
    standard.Looks = 65536;
    Check(standard.Looks == 0, "Looks narrows 65536 to Word 0");
    standard.Color = -1;
    Check(standard.Color == byte.MaxValue, "Color narrows to Byte");
    standard.Color = 256;
    Check(standard.Color == 0, "Color narrows 256 to Byte 0");
    standard.Source = -1;
    standard.Need = 65537;
    Check(standard.Source == -1 && standard.Need == 65537,
        "Source and Need retain full signed Integer values");

    var unit = new TItemUnit(new RecordingSettings(), new RecordingHost());
    var wrappedItem = new ItemUpgradeData();
    wrappedItem.Values[9] = 4;
    var wrappedStandard = new StandardItemData { StdMode = 261, DC1 = 10, Color = 5 };
    unit.GetItemAddValue(wrappedItem, wrappedStandard);
    Check(wrappedStandard.StdMode == 5 && wrappedStandard.DC1 == 14,
        "Byte-narrowed StdMode dispatches through the Delphi 5/6/68/69 branch");
}

static void ValidateGetRandomRange()
{
    var random = new RecordingRandom();
    var unit = new TItemUnit(new RecordingSettings(), new RecordingHost(), random);
    Check(unit.GetRandomRange(0, 7) == 0 && random.Calls == 0,
        "GetRandomRange(0, rate) performs no trials");
    Check(unit.GetRandomRange(-1, 7) == 0 && random.Calls == 0,
        "negative trial counts other than Int32.MinValue perform no trials");

    random = new RecordingRandom((call, _) => call % 2 == 0 ? 0 : 1);
    unit = new TItemUnit(new RecordingSettings(), new RecordingHost(), random);
    Check(unit.GetRandomRange(5, 7) == 3 &&
          random.Ranges.SequenceEqual([7, 7, 7, 7, 7]),
        "GetRandomRange counts independent Random(rate) == 0 successes");

    random = new RecordingRandom();
    unit = new TItemUnit(new RecordingSettings(), new RecordingHost(), random);
    Check(unit.GetRandomRange(3, 0) == 3 &&
          random.Ranges.SequenceEqual([0, 0, 0]),
        "GetRandomRange(rate 0) follows Delphi Random(0) == 0 without a positive-rate guard");

    var rollRandom = new RecordingRandom();
    var rollUnit = new TItemUnit(new RecordingSettings(), new RecordingHost(), rollRandom);
    var rollItem = new ItemUpgradeData();
    rollUnit.RandomUpgradeDress(rollItem);
    Check(rollRandom.Ranges.SequenceEqual([10, 10, 10, 10, 10, 10, 8]) &&
          rollItem.Durability == 14000,
        "Roll(rate) short-circuits when AddRate <= 0 while durability still rolls");
}

static void ValidateSystemRandom()
{
    const int seed = 123456789;
    var expectedGenerator = new Random(seed);
    var actual = new SystemItemUpgradeRandom(seed);
    int[] ranges =
    [
        0, 1, 2, 3, 10, 15, int.MaxValue, -1, int.MinValue, -42, 1_000_003, 0, -1, int.MaxValue
    ];
    for (int round = 0; round < 32; round++)
    {
        foreach (int range in ranges)
        {
            long raw = expectedGenerator.NextInt64(0L, 1L << 32);
            uint sample = unchecked((uint)raw);
            ulong product = (ulong)unchecked((uint)range) * sample;
            int expected = unchecked((int)(product >> 32));
            int observed = actual.Next(range);
            Check(observed == expected,
                $"SystemItemUpgradeRandom matches Delphi unsigned high-product mapping for range {range}");
            if (range == 0 || range == 1)
                Check(observed == 0, $"SystemItemUpgradeRandom range {range} returns zero");
            if (range > 1)
                Check(observed >= 0 && observed < range, $"positive range {range} stays in [0, range)");
            if (range == int.MinValue)
                Check(observed >= 0, "negative Int32.MinValue uses its unsigned bit pattern and returns nonnegative");
            if (range == -1)
                Check(observed != -1, "negative -1 follows Delphi's unsigned high-product result");
        }
    }

    var probe = new SystemItemUpgradeRandom(777);
    bool sawZero = false;
    bool sawOne = false;
    for (int i = 0; i < 1024; i++)
    {
        int value = probe.Next(2);
        Check(value is 0 or 1, "SystemItemUpgradeRandom stays inside positive range 2");
        sawZero |= value == 0;
        sawOne |= value == 1;
    }
    Check(sawZero && sawOne, "SystemItemUpgradeRandom produces both outcomes for range 2");

    var first = new SystemItemUpgradeRandom(424242);
    var second = new SystemItemUpgradeRandom(424242);
    foreach (int range in ranges)
    {
        Check(first.Next(range) == second.Next(range),
            "equal seeds produce identical high-product sequences for positive and negative ranges");
    }
}

static void ValidateItemAddValueMappings()
{
    var unit = new TItemUnit(new RecordingSettings(), new RecordingHost());

    int[] weaponModes = [5, 6, 68, 69];
    foreach (int mode in weaponModes)
    {
        ItemUpgradeData item = MakeValuesItem();
        var standard = MakeMappingStandard(mode);
        standard.Mac2 = 23;
        unit.GetItemAddValue(item, standard);
        Check(standard.DC1 == 19 && standard.DC2 == 11 &&
              standard.MC1 == 21 && standard.MC2 == 12 &&
              standard.SC1 == 22 && standard.SC2 == 13 &&
              standard.AC1 == 14 && standard.AC2 == 16 &&
              standard.MAC1 == 15 && standard.Mac2 == 23 &&
              standard.Source == 1 && standard.Reserved == 4 &&
              standard.Need == 77 && standard.NeedLevel == 88,
            $"StdMode {mode} projects weapon slots: DC={standard.DC1}/{standard.DC2} MC={standard.MC1}/{standard.MC2} SC={standard.SC1}/{standard.SC2} AC={standard.AC1}/{standard.AC2} MAC={standard.MAC1}/{standard.Mac2} Source={standard.Source} Reserved={standard.Reserved} Need={standard.Need}/{standard.NeedLevel}");
    }

    int[] dressModes = [10, 11, 66, 67];
    foreach (int mode in dressModes)
    {
        ItemUpgradeData item = MakeValuesItem();
        var standard = MakeMappingStandard(mode);
        standard.AC1 = 50;
        standard.MAC1 = 51;
        standard.Source = 33;
        standard.Reserved = 64;
        unit.GetItemAddValue(item, standard);
        Check(standard.AC1 == 50 && standard.AC2 == 11 &&
              standard.MAC1 == 51 && standard.Mac2 == 12 &&
              standard.DC1 == 19 && standard.DC2 == 13 &&
              standard.MC1 == 21 && standard.MC2 == 14 &&
              standard.SC1 == 22 && standard.SC2 == 15 &&
              standard.Need == 77 && standard.NeedLevel == 88 &&
              standard.Source == 33 && standard.Reserved == 64,
            $"StdMode {mode} projects dress slots without Need or metadata changes");
    }

    int[] armorModes =
    [
        15, 12, 28, 16, 19, 20, 21, 22, 23, 24, 26, 29, 30, 51, 52, 53, 54, 62, 63, 64, 65,
        75, 76, 77, 78, 79, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90
    ];
    foreach (int mode in armorModes)
    {
        ItemUpgradeData item = MakeValuesItem();
        item.Values[6] = 7;
        var standard = MakeMappingStandard(mode);
        standard.AC1 = 50;
        standard.MAC1 = 51;
        standard.Source = 33;
        standard.Reserved = 64;
        unit.GetItemAddValue(item, standard);
        Check(standard.AC1 == 50 && standard.AC2 == 11 &&
              standard.MAC1 == 51 && standard.Mac2 == 12 &&
              standard.DC1 == 19 && standard.DC2 == 13 &&
              standard.MC1 == 21 && standard.MC2 == 14 &&
              standard.SC1 == 22 && standard.SC2 == 15 &&
              standard.Need == 6 && standard.NeedLevel == 7 &&
              standard.Source == 33 && standard.Reserved == 64,
            $"StdMode {mode} projects armor slots and positive Need/NeedLevel");
    }

    int[] nonPositiveNeed = [0, -1];
    foreach (int value in nonPositiveNeed)
    {
        var item = new ItemUpgradeData();
        item.Values[5] = value;
        item.Values[6] = value;
        var standard = MakeMappingStandard(15);
        unit.GetItemAddValue(item, standard);
        Check(standard.Need == 77 && standard.NeedLevel == 88,
            "nonpositive Need/NeedLevel affixes do not overwrite existing requirements");
    }

    int[] unlistedModes =
    [
        0, 1, 2, 3, 4, 7, 8, 9, 13, 14, 17, 18, 25, 27, 31, 50, 55, 61, 70, 74, 91, 254, 255
    ];
    foreach (int mode in unlistedModes)
    {
        ItemUpgradeData item = MakeValuesItem();
        item.Values[6] = 7;
        item.Values[10] = -1;
        var standard = MakeMappingStandard(mode);
        standard.AC1 = 50;
        standard.MAC1 = 51;
        standard.Source = 33;
        standard.Reserved = 64;
        unit.GetItemAddValue(item, standard);
        Check(standard.AC1 == 50 && standard.AC2 == 10 &&
              standard.MAC1 == 51 && standard.Mac2 == 10 &&
              standard.DC1 == 10 && standard.DC2 == 10 &&
              standard.MC1 == 10 && standard.MC2 == 10 &&
              standard.SC1 == 10 && standard.SC2 == 10 &&
              standard.Need == 77 && standard.NeedLevel == 88 &&
              standard.Source == 33 && standard.Reserved == 64,
            $"unlisted StdMode {mode} leaves all affix and metadata fields unchanged");
    }
}

static void ValidateItemAddValueArithmetic()
{
    Check(ProjectWeaponDc1(-1, 1) == 0,
        "unsigned capped addition wraps LongWord(-1) + 1 to zero");
    Check(ProjectWeaponDc1(int.MaxValue, int.MaxValue) == int.MaxValue,
        "LongWord sum 4294967294 caps at High(Integer)");
    Check(ProjectWeaponDc1(int.MinValue, int.MaxValue) == int.MaxValue,
        "LongWord sum 4294967295 caps at High(Integer)");
    Check(ProjectWeaponDc1(5, -5) == 0,
        "negative affix is added as its unsigned LongWord representation");
    Check(ProjectWeaponDc1(10, 5) == 15,
        "ordinary stat additions remain linear before the signed cap");

    (int Initial, int Affix, int Expected)[] mac2Cases =
    [
        (0, 1, 11),
        (3, 4, 11),
        (9, 9, 0),
        (10, 4, 14),
        (0, int.MaxValue, int.MaxValue),
        (3, int.MaxValue, int.MaxValue),
        (int.MinValue + 1, 1, int.MaxValue),
        (int.MinValue, 1, int.MaxValue),
        (-5, int.MaxValue, 2147483644),
        (-2147483645, 5, 2147483646),
        (5, 0, 5),
        (5, -1, 5),
        (-1, 2, 13)
    ];
    foreach (var entry in mac2Cases)
    {
        Check(ProjectMac2(entry.Initial, entry.Affix) == entry.Expected,
            $"MAC2({entry.Initial}, {entry.Affix}) matches Delphi unchecked subtraction/Abs/cap (expected {entry.Expected})");
    }

    (int Value, bool Accepted)[] sourceCases =
    [
        (1, true),
        (10, true),
        (257, true),
        (266, true),
        (-255, true),
        (-254, true),
        (0, false),
        (11, false),
        (255, false),
        (256, false),
        (267, false),
        (int.MinValue, false),
        (int.MaxValue, false)
    ];
    foreach (var entry in sourceCases)
    {
        var item = new ItemUpgradeData();
        item.Values[7] = entry.Value;
        var standard = new StandardItemData { StdMode = 5, Source = 99, Color = 5 };
        var localUnit = new TItemUnit(new RecordingSettings(), new RecordingHost());
        localUnit.GetItemAddValue(item, standard);
        int expected = entry.Accepted ? entry.Value : 99;
        Check(standard.Source == expected,
            $"Byte(btValue[7] - 1) < 10 source predicate for {entry.Value}");
    }

    var reservedItem = new ItemUpgradeData();
    reservedItem.Values[10] = -1;
    var reservedStandard = new StandardItemData { StdMode = 5, Reserved = 0xA4, Color = 5 };
    var reservedUnit = new TItemUnit(new RecordingSettings(), new RecordingHost());
    reservedUnit.GetItemAddValue(reservedItem, reservedStandard);
    Check(reservedStandard.Reserved == 0xA5,
        "btValue[10] != 0 sets Reserved bit 0 while preserving other bits");
    reservedItem.Values[10] = 0;
    reservedStandard.Reserved = 0xA4;
    reservedUnit.GetItemAddValue(reservedItem, reservedStandard);
    Check(reservedStandard.Reserved == 0xA4,
        "btValue[10] == 0 leaves Reserved unchanged");

    var durabilityUnit = new TItemUnit(new RecordingSettings(), new RecordingHost(), new RecordingRandom());
    var durabilityItem = new ItemUpgradeData { Durability = 65535, MaxDurability = 65535 };
    durabilityUnit.RandomUpgradeWeapon(durabilityItem);
    Check(durabilityItem.Durability == 65000 && durabilityItem.MaxDurability == 65000 &&
          durabilityItem.Values[5] == 7 && durabilityItem.Values[7] == 7,
            "weapon fixed rolls add 26000 durability then cap both Word values at 65000");
}

static void ValidateItemAddValuePostProcessing()
{
    var events = new List<string>();
    var host = new RecordingHost
    {
        OverlapResult = true,
        OverlapWeight = 300
    };
    host.OnWeight = standard =>
    {
        host.ObservedColorAtWeight = standard.Color;
        standard.Color = 4;
    };
    host.OnEffect = standard =>
    {
        host.ObservedWeightAtEffect = standard.Weight;
        host.ObservedColorAtEffect = standard.Color;
        standard.Color = 0;
        standard.Need = 103;
        standard.NeedLevel = 555;
    };
    host.Events = events;

    var unit = new TItemUnit(new RecordingSettings(), host);
    var item = new ItemUpgradeData
    {
        Durability = 65537,
        Color = 9,
        Effect = 65535,
        StartedTime = true,
        LimitTime = 120,
        NewLooks = 700,
        NewShape = 800
    };
    var standard = new StandardItemData
    {
        StdMode = 0,
        Weight = 12,
        Color = 0,
        Looks = 50,
        Shape = 60,
        Need = 101,
        NeedLevel = 77
    };
    unit.GetItemAddValue(item, standard);
    Check(events.SequenceEqual(["overlap-check", "overlap-weight", "effect:65535"]),
        "overlap check, overlap weight, then effect application execute in Delphi order");
    Check(item.Durability == 1 && host.LastOverlapDurability == 1,
        "overlap weight receives the Word-narrowed Durability value");
    Check(host.ObservedColorAtWeight == 0 && host.ObservedWeightAtEffect == 44 &&
          host.ObservedColorAtEffect == 4,
        "host callbacks observe each preceding mutation and Byte-narrow the overlap weight");
    Check(standard.Weight == 44, "overlap return value 300 narrows to TStdItem.Weight Byte 44");
    Check(standard.Color == 9, "btColor overrides both default and effect-written colors after SetItemEffect");
    Check(standard.Need == 103 && standard.NeedLevel == 120,
        "timed-item replacement runs after the effect callback and overrides NeedLevel");
    Check(standard.Looks == 700 && standard.Shape == 800,
        "positive wNewLooks and wNewShape override inherited appearance after effect handling");

    var quietHost = new RecordingHost();
    var quietUnit = new TItemUnit(new RecordingSettings(), quietHost);
    var quietItem = new ItemUpgradeData
    {
        Color = 0,
        Effect = 0,
        StartedTime = false,
        LimitTime = 999,
        NewLooks = 0,
        NewShape = 0
    };
    var quietStandard = new StandardItemData
    {
        StdMode = 0,
        Weight = 12,
        Color = 5,
        Looks = 50,
        Shape = 60,
        Need = 101,
        NeedLevel = 77
    };
    quietUnit.GetItemAddValue(quietItem, quietStandard);
    Check(quietStandard.Weight == 12 && quietHost.WeightCalls == 0 &&
          quietHost.Effects.Count == 0 && quietStandard.Color == 5 &&
          quietStandard.NeedLevel == 77 && quietStandard.Looks == 50 && quietStandard.Shape == 60,
        "disabled overlap/effect/timed-item/appearance paths leave fields untouched");

    (int InitialColor, int ItemColor, int Expected)[] colorCases =
    [
        (0, 0, 255),
        (5, 0, 5),
        (0, 9, 9),
        (5, 9, 9)
    ];
    foreach (var entry in colorCases)
    {
        var colorItem = new ItemUpgradeData { Color = (byte)entry.ItemColor };
        var colorStandard = new StandardItemData { Color = entry.InitialColor };
        quietUnit.GetItemAddValue(colorItem, colorStandard);
        Check(colorStandard.Color == entry.Expected,
            $"Color({entry.InitialColor}, item {entry.ItemColor}) produces {entry.Expected}");
    }

    for (int need = 100; need <= 104; need++)
    {
        foreach (bool started in new[] { false, true })
        {
            var timedItem = new ItemUpgradeData { StartedTime = started, LimitTime = 456 };
            var timedStandard = new StandardItemData { Need = need, NeedLevel = 77, Color = 5 };
            quietUnit.GetItemAddValue(timedItem, timedStandard);
            int expectedLevel = started && need is 101 or 102 or 103 ? 456 : 77;
            Check(timedStandard.NeedLevel == expectedLevel,
                $"timed Need {need}, StartedTime {started} => NeedLevel {expectedLevel}");
        }
    }

    var appearanceItem = new ItemUpgradeData { NewLooks = ushort.MaxValue, NewShape = ushort.MaxValue };
    var appearanceStandard = new StandardItemData { Looks = 50, Shape = 60, Color = 5 };
    quietUnit.GetItemAddValue(appearanceItem, appearanceStandard);
    Check(appearanceStandard.Looks == ushort.MaxValue && appearanceStandard.Shape == ushort.MaxValue,
        "wNewLooks and wNewShape support the full Word range");

    var orderedHost = new RecordingHost
    {
        OverlapResult = true,
        OverlapWeight = 255
    };
    orderedHost.OnWeight = standard => orderedHost.ObservedDc1AtWeight = standard.DC1;
    var orderedUnit = new TItemUnit(new RecordingSettings(), orderedHost);
    var orderedItem = new ItemUpgradeData { Durability = 65536, Values = { [9] = 5 } };
    var orderedStandard = new StandardItemData { StdMode = 5, DC1 = 10, Color = 5 };
    orderedUnit.GetItemAddValue(orderedItem, orderedStandard);
    Check(orderedHost.ObservedDc1AtWeight == 15 && orderedHost.LastOverlapDurability == 0 &&
          orderedStandard.Weight == 255,
        "overlap weight callback sees post-affix stdmode data and Word-normalized durability");
}

static void ValidateRandomUpgradeFamilies()
{
    var weaponSettings = new RecordingSettings()
        .Set("nWeaponDCAddValueMaxLimit", 1)
        .Set("nWeaponDCAddValueRate", 2)
        .Set("nWeaponDCAddRate", 3)
        .Set("nWeaponHitSpeedAddValueMaxLimit", 4)
        .Set("nWeaponHitSpeedAddValueRate", 5)
        .Set("nWeaponHitSpeedAddRate", 6)
        .Set("nWeaponMCAddValueMaxLimit", 7)
        .Set("nWeaponMCAddValueRate", 8)
        .Set("nWeaponMCAddRate", 9)
        .Set("nWeaponSCAddValueMaxLimit", 10)
        .Set("nWeaponSCAddValueRate", 11)
        .Set("nWeaponSCAddRate", 12);
    var weaponRandom = new RecordingRandom();
    var weaponUnit = new TItemUnit(weaponSettings, new RecordingHost(), weaponRandom);
    var weaponItem = new ItemUpgradeData { Durability = 100, MaxDurability = 100 };
    weaponUnit.RandomUpgradeWeapon(weaponItem);

    var expectedWeaponCalls = new List<int>();
    expectedWeaponCalls.AddRange([2, 3]);
    expectedWeaponCalls.AddRange(Enumerable.Repeat(5, 4));
    expectedWeaponCalls.Add(6);
    expectedWeaponCalls.AddRange(Enumerable.Repeat(8, 7));
    expectedWeaponCalls.Add(9);
    expectedWeaponCalls.AddRange(Enumerable.Repeat(11, 10));
    expectedWeaponCalls.Add(12);
    expectedWeaponCalls.AddRange(Enumerable.Repeat(15, 12));
    expectedWeaponCalls.Add(15);
    expectedWeaponCalls.AddRange(Enumerable.Repeat(12, 12));
    expectedWeaponCalls.Add(3);
    expectedWeaponCalls.AddRange(Enumerable.Repeat(15, 12));
    expectedWeaponCalls.Add(10);
    Check(weaponRandom.Ranges.SequenceEqual(expectedWeaponCalls),
        "RandomUpgradeWeapon preserves the exact Delphi trial and roll order");
    Check(weaponItem.Values[0] == 1 && weaponItem.Values[6] == 1 &&
          weaponItem.Values[1] == 7 && weaponItem.Values[2] == 10 &&
          weaponItem.Values[5] == 7 && weaponItem.Values[7] == 7 &&
          weaponItem.Durability == 26100 && weaponItem.MaxDurability == 26100,
        "RandomUpgradeWeapon computes capped stats, speed division, fixed affixes and durability");

    var fashionSettings = new RecordingSettings()
        .Set("nFashionWeaponDCAddValueMaxLimit", 2)
        .Set("nFashionWeaponDCAddValueRate", 3)
        .Set("nFashionWeaponDCAddRate", 4)
        .Set("nFashionWeaponHitSpeedAddValueMaxLimit", 7)
        .Set("nFashionWeaponHitSpeedAddValueRate", 5)
        .Set("nFashionWeaponHitSpeedAddRate", 6)
        .Set("nFashionWeaponMCAddValueMaxLimit", 1)
        .Set("nFashionWeaponMCAddValueRate", 2)
        .Set("nFashionWeaponMCAddRate", 3)
        .Set("nFashionWeaponSCAddValueMaxLimit", 3)
        .Set("nFashionWeaponSCAddValueRate", 4)
        .Set("nFashionWeaponSCAddRate", 5);
    var fashionRandom = new RecordingRandom();
    var fashionUnit = new TItemUnit(fashionSettings, new RecordingHost(), fashionRandom);
    var fashionItem = new ItemUpgradeData { Durability = 100, MaxDurability = 100 };
    fashionUnit.RandomUpgradeFashionWeapon(fashionItem);
    Check(fashionSettings.IntegerKeys.All(key => key.StartsWith("nFashionWeapon", StringComparison.Ordinal)) &&
          fashionItem.Values[0] == 2 && fashionItem.Values[6] == 2 &&
          fashionItem.Values[1] == 1 && fashionItem.Values[2] == 3 &&
          fashionItem.Values[5] == 7 && fashionItem.Values[7] == 7 &&
          fashionItem.Durability == 26100,
        "RandomUpgradeFashionWeapon binds nFashionWeapon keys and uses the fashion core path");

    var armorCases = new (string Name, string Prefix, int DurabilityRate, int ChanceRate, int Scale)[]
    {
        ("RandomUpgradeDress", "nDress", 10, 8, 2000),
        ("RandomUpgradeFashionDress", "nFashionDress", 10, 8, 2000),
        ("RandomUpgradeHorse", "nHorse", 10, 8, 2000),
        ("RandomUpgradeDrum", "nDrum", 10, 8, 2000),
        ("RandomUpgradeShield", "nShield", 10, 8, 2000),
        ("RandomUpgrade202124", "nNeckLace202124", 12, 20, 1000),
        ("RandomUpgrade26", "nArmRing26", 12, 20, 1000),
        ("RandomUpgrade19", "nNeckLace19", 10, 4, 1000),
        ("RandomUpgrade22", "nRing22", 12, 4, 1000),
        ("RandomUpgrade23", "nRing23", 12, 4, 1000),
        ("RandomUpgradeHelMet", "nHelMet", 12, 4, 1000),
        ("RandomUpgradeBoots", "nBoots", 12, 4, 1000)
    };
    foreach (var entry in armorCases)
    {
        RecordingSettings settings = CreateRegularPrefixSettings(entry.Prefix, [1, 2, 3, 4, 5], 1, 1);
        var random = new RecordingRandom();
        var unit = new TItemUnit(settings, new RecordingHost(), random);
        var item = new ItemUpgradeData { Durability = 100, MaxDurability = 100 };
        item.Values[13] = 77;
        switch (entry.Name)
        {
            case "RandomUpgradeDress": unit.RandomUpgradeDress(item); break;
            case "RandomUpgradeFashionDress": unit.RandomUpgradeFashionDress(item); break;
            case "RandomUpgradeHorse": unit.RandomUpgradeHorse(item); break;
            case "RandomUpgradeDrum": unit.RandomUpgradeDrum(item); break;
            case "RandomUpgradeShield": unit.RandomUpgradeShield(item); break;
            case "RandomUpgrade202124": unit.RandomUpgrade202124(item); break;
            case "RandomUpgrade26": unit.RandomUpgrade26(item); break;
            case "RandomUpgrade19": unit.RandomUpgrade19(item); break;
            case "RandomUpgrade22": unit.RandomUpgrade22(item); break;
            case "RandomUpgrade23": unit.RandomUpgrade23(item); break;
            case "RandomUpgradeHelMet": unit.RandomUpgradeHelMet(item); break;
            case "RandomUpgradeBoots": unit.RandomUpgradeBoots(item); break;
            default: throw new InvalidOperationException("unknown armor case");
        }

        var expectedKeys = new HashSet<string>(StringComparer.Ordinal);
        string[] stats = ["AC", "MAC", "DC", "MC", "SC"];
        foreach (string stat in stats)
        {
            expectedKeys.Add(entry.Prefix + stat + "AddValueMaxLimit");
            expectedKeys.Add(entry.Prefix + stat + "AddValueRate");
            expectedKeys.Add(entry.Prefix + stat + "AddRate");
        }
        int expectedAdd = 7 * entry.Scale;
        int[] expectedDurabilityCalls = Enumerable.Repeat(entry.DurabilityRate, 6).Append(entry.ChanceRate).ToArray();
        Check(expectedKeys.SetEquals(settings.IntegerKeys),
            $"{entry.Name} reads only its configured prefix keys");
        Check(item.Values[0] == 1 && item.Values[1] == 2 && item.Values[2] == 3 &&
              item.Values[3] == 4 && item.Values[4] == 5 && item.Values[5] == 0 &&
              item.Values[6] == 0 && item.Values[7] == 0 && item.Values[13] == 77,
            $"{entry.Name} projects five stats and preserves unrelated slots");
        Check(item.Durability == 100 + expectedAdd && item.MaxDurability == 100 + expectedAdd,
            $"{entry.Name} adds (count + 1) * scale to both durability fields");
        Check(random.Ranges.Count == 27 &&
              random.Ranges.Skip(20).SequenceEqual(expectedDurabilityCalls),
            $"{entry.Name} preserves stat order followed by the six durability trials and chance roll");
    }

    static void RunDressChanceBoundary(int chanceResult, int expectedDurability)
    {
        RecordingSettings settings = CreateRegularPrefixSettings("nDress", [0, 0, 0, 0, 0], 0, 0);
        var random = new RecordingRandom((_, range) => range == 8 ? chanceResult : 0);
        var unit = new TItemUnit(settings, new RecordingHost(), random);
        var item = new ItemUpgradeData { Durability = 100, MaxDurability = 100 };
        unit.RandomUpgradeDress(item);
        Check(item.Durability == expectedDurability && item.MaxDurability == expectedDurability,
            $"dress durability chance uses strict Random(8) < 6 for roll result {chanceResult}");
    }
    RunDressChanceBoundary(5, 14100);
    RunDressChanceBoundary(6, 100);

    RecordingSettings cappedSettings = CreateRegularPrefixSettings("nDress", [1, 1, 1, 1, 1], 1, 1);
    var cappedRandom = new RecordingRandom();
    var cappedUnit = new TItemUnit(cappedSettings, new RecordingHost(), cappedRandom);
    var cappedItem = new ItemUpgradeData { Durability = 64000, MaxDurability = 65535 };
    cappedUnit.RandomUpgradeDress(cappedItem);
    Check(cappedItem.Durability == 65000 && cappedItem.MaxDurability == 65000,
        "armor durability addition caps both Word fields at 65000");

    var negativeMaxSettings = new RecordingSettings()
        .Set("nDressACAddValueMaxLimit", -1)
        .Set("nDressACAddValueRate", 0)
        .Set("nDressACAddRate", 1);
    var negativeMaxUnit = new TItemUnit(negativeMaxSettings, new RecordingHost(), new RecordingRandom());
    var negativeMaxItem = new ItemUpgradeData();
    negativeMaxUnit.RandomUpgradeDress(negativeMaxItem);
    Check(negativeMaxItem.Values[0] == -1,
        "negative configured maximum assigns -1 after the Delphi assign-then-cap sequence");

    var zeroSpeedSettings = new RecordingSettings().Set("nWeaponHitSpeedAddRate", 1);
    var zeroSpeedUnit = new TItemUnit(zeroSpeedSettings, new RecordingHost(), new RecordingRandom());
    var zeroSpeedItem = new ItemUpgradeData();
    zeroSpeedItem.Values[6] = 99;
    zeroSpeedUnit.RandomUpgradeWeapon(zeroSpeedItem);
    Check(zeroSpeedItem.Values[6] == 99,
        "weapon speed result (0 + 1) div 3 == 0 does not overwrite btValue[6]");
}

static void ValidateNewAbilityUpgrade()
{
    var settings = new RecordingSettings
    {
        AddRate = 11,
        ValueRate = 13,
        MaxLimit = 5,
        NewAbilitySelector = (_, index) => index == 25
    };
    var random = new RecordingRandom((call, _) => call == 0 ? 7 : 0);
    var unit = new TItemUnit(settings, new RecordingHost(), random);
    var item = new ItemUpgradeData();
    unit.ItemNewAbilRandomUpgrade(item, 3);
    Check(random.Ranges.SequenceEqual([25, 11, 13, 13, 13, 13, 13]),
        "single-select mode rolls index 0..24, then rate, then max-limit trials");
    Check(settings.NewAbilityQueries.SequenceEqual(new[] { (3, 25) }) &&
          settings.LimitQueries.SequenceEqual(new[] { (3, true) }),
        "single-select mode reads only table slot 25 and marks index 7 as attack damage");
    Check(item.NewValues[7] == 5 && item.NewValues.Where((_, index) => index != 7).All(value => value == 0),
        "single-select mode writes only the chosen new-affix slot");

    for (int target = 0; target < 25; target++)
    {
        var loopSettings = new RecordingSettings
        {
            AddRate = 11,
            ValueRate = 13,
            MaxLimit = 5,
            NewAbilitySelector = (_, index) => index == target
        };
        var loopRandom = new RecordingRandom();
        var loopUnit = new TItemUnit(loopSettings, new RecordingHost(), loopRandom);
        var loopItem = new ItemUpgradeData();
        loopUnit.ItemNewAbilRandomUpgrade(loopItem, 24);

        var expectedQueries = new List<(int Where, int Index)> { (24, 25) };
        for (int index = 0; index < 25; index++)
            expectedQueries.Add((24, index));
        bool attackDamage = target is 1 or 7 or 8 or 10 or 22;
        Check(loopSettings.NewAbilityQueries.SequenceEqual(expectedQueries),
            $"loop mode queries slot 25 first, then every 0..24 slot for target {target}");
        Check(loopRandom.Ranges.SequenceEqual([11, 13, 13, 13, 13, 13]),
            $"loop mode rolls Random(AddRate) only for enabled index {target}");
        Check(loopSettings.LimitQueries.SequenceEqual(new[] { (24, attackDamage) }),
            $"new-affix index {target} passes attackDamage={attackDamage}");
        Check(loopItem.NewValues[target] == 5 &&
              loopItem.NewValues.Where((_, index) => index != target).All(value => value == 0),
            $"loop mode writes only enabled index {target}");
    }

    var multiSettings = new RecordingSettings
    {
        AddRate = 11,
        ValueRate = 13,
        MaxLimit = 2,
        NewAbilitySelector = (_, index) => index is 1 or 4 or 7
    };
    int addRateCalls = 0;
    var multiRandom = new RecordingRandom((_, range) =>
    {
        if (range == 11)
            return addRateCalls++ == 1 ? 1 : 0;
        return 0;
    });
    var multiUnit = new TItemUnit(multiSettings, new RecordingHost(), multiRandom);
    var multiItem = new ItemUpgradeData();
    multiUnit.ItemNewAbilRandomUpgrade(multiItem, 2);
    Check(multiRandom.Ranges.SequenceEqual([11, 13, 13, 11, 11, 13, 13]) &&
          multiItem.NewValues[1] == 2 && multiItem.NewValues[4] == 0 && multiItem.NewValues[7] == 2,
        "loop mode continues after a failed AddRate roll for another enabled slot");
    Check(multiSettings.LimitQueries.SequenceEqual(new[] { (2, true), (2, true) }),
        "failed enabled slots do not invoke NewAbilityMaxLimit");

    foreach (int invalidIndex in new[] { -1, 25 })
    {
        var indexSettings = new RecordingSettings
        {
            AddRate = 11,
            ValueRate = 13,
            MaxLimit = 5,
            NewAbilitySelector = (_, index) => index == 25
        };
        var indexRandom = new RecordingRandom((call, _) => call == 0 ? invalidIndex : 0);
        var indexUnit = new TItemUnit(indexSettings, new RecordingHost(), indexRandom);
        var indexItem = new ItemUpgradeData();
        indexUnit.ItemNewAbilRandomUpgrade(indexItem, 1);
        Check(indexRandom.Ranges.SequenceEqual([25]) && indexSettings.LimitQueries.Count == 0 &&
              indexItem.NewValues.All(value => value == 0),
            $"invalid single-select index {invalidIndex} skips AddRate and value rolls via short-circuit");
    }

    var failSettings = new RecordingSettings
    {
        AddRate = 11,
        ValueRate = 13,
        MaxLimit = 5,
        NewAbilitySelector = (_, index) => index == 25
    };
    var failRandom = new RecordingRandom((call, _) => call == 1 ? 1 : 7);
    var failUnit = new TItemUnit(failSettings, new RecordingHost(), failRandom);
    var failItem = new ItemUpgradeData();
    failUnit.ItemNewAbilRandomUpgrade(failItem, 1);
    Check(failRandom.Ranges.SequenceEqual([25, 11]) && failSettings.LimitQueries.Count == 0 &&
          failItem.NewValues.All(value => value == 0),
        "failed single-select AddRate roll skips value generation");

    var zeroRateSettings = new RecordingSettings
    {
        AddRate = 0,
        ValueRate = 1,
        MaxLimit = 3,
        NewAbilitySelector = (_, index) => index == 25
    };
    var zeroRateRandom = new RecordingRandom();
    var zeroRateUnit = new TItemUnit(zeroRateSettings, new RecordingHost(), zeroRateRandom);
    var zeroRateItem = new ItemUpgradeData();
    zeroRateUnit.ItemNewAbilRandomUpgrade(zeroRateItem, 0);
    Check(zeroRateRandom.Ranges.SequenceEqual([25, 0, 1, 1, 1]) && zeroRateItem.NewValues[0] == 3,
        "new-affix AddRate 0 follows Random(0) == 0 without a positive-rate guard");

    Check(GetNewAbilityBoundary(65535, 1) == 65535,
        "new-affix value at Word.MaxValue is preserved");
    Check(GetNewAbilityBoundary(65536, 1) == 0,
        "new-affix value 65536 narrows to Word 0 after signed capping");
    Check(GetNewAbilityBoundary(0, 0) == 0,
        "new-affix maximum 0 assigns zero");
    Check(GetNewAbilityBoundary(-1, 0) == ushort.MaxValue,
        "negative new-affix maximum -1 narrows to Word 65535");

    var outOfRangeSettings = new RecordingSettings
    {
        NewAbilitySelector = (_, _) => throw new InvalidOperationException("unexpected ability query")
    };
    var outOfRangeRandom = new RecordingRandom(
        (_, _) => throw new InvalidOperationException("unexpected random call"));
    var outOfRangeUnit = new TItemUnit(outOfRangeSettings, new RecordingHost(), outOfRangeRandom);
    var outOfRangeItem = new ItemUpgradeData();
    outOfRangeUnit.ItemNewAbilRandomUpgrade(outOfRangeItem, 25);
    outOfRangeUnit.ItemNewAbilRandomUpgrade(outOfRangeItem, 255);
    Check(outOfRangeSettings.NewAbilityQueries.Count == 0 && outOfRangeRandom.Calls == 0 &&
          outOfRangeItem.NewValues.All(value => value == 0),
        "where values above 24 return before querying settings or random");
}

static void ValidateMysteryFamilies()
{
    var cases = new (string Name, string Prefix, int[] Maxima, int Expected5, int Expected6)[]
    {
        ("UnknowHelmet", "nUnknowHelMet", [2, 0, 0, 0, 0], -1, -1),
        ("UnknowHelmet", "nUnknowHelMet", [5, 0, 0, 0, 0], 1, 40),
        ("UnknowHelmet", "nUnknowHelMet", [4, 0, 2, 0, 0], 1, 43),
        ("UnknowHelmet", "nUnknowHelMet", [0, 0, 1, 2, 0], 2, 22),
        ("UnknowHelmet", "nUnknowHelMet", [0, 0, 0, 1, 2], 3, 22),
        ("UnknowHelmet", "nUnknowHelMet", [1, 1, 1, 0, 0], -1, 24),
        ("UnknowRing", "nUnknowRing", [1, 1, 0, 0, 0], -1, -1),
        ("UnknowRing", "nUnknowRing", [0, 0, 3, 0, 0], 1, 34),
        ("UnknowRing", "nUnknowRing", [0, 0, 2, 3, 0], 2, 24),
        ("UnknowRing", "nUnknowRing", [0, 0, 0, 2, 3], 3, 24),
        ("UnknowRing", "nUnknowRing", [4, 4, 0, 0, 0], -1, 34),
        ("UnknowNecklace", "nUnknowNecklace", [1, 0, 0, 0, 0], -1, -1),
        ("UnknowNecklace", "nUnknowNecklace", [3, 0, 0, 0, 0], 1, 34),
        ("UnknowNecklace", "nUnknowNecklace", [0, 0, 2, 0, 0], 1, 36),
        ("UnknowNecklace", "nUnknowNecklace", [0, 0, 1, 2, 0], 2, 24),
        ("UnknowNecklace", "nUnknowNecklace", [0, 0, 0, 1, 2], 3, 24),
        ("UnknowNecklace", "nUnknowNecklace", [2, 0, 0, 0, 0], -1, 22),
        ("UnknowNecklace", "nUnknowNecklace", [1, 1, 0, 0, 0], -1, 22)
    };

    string[] stats = ["AC", "MAC", "DC", "MC", "SC"];
    foreach (var entry in cases)
    {
        var settings = new RecordingSettings();
        var expectedKeys = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < stats.Length; index++)
        {
            settings.Set(entry.Prefix + stats[index] + "AddValueMaxLimit", entry.Maxima[index]);
            settings.Set(entry.Prefix + stats[index] + "AddRate", 1);
            expectedKeys.Add(entry.Prefix + stats[index] + "AddValueMaxLimit");
            expectedKeys.Add(entry.Prefix + stats[index] + "AddRate");
        }

        var random = new RecordingRandom();
        var unit = new TItemUnit(settings, new RecordingHost(), random);
        var item = new ItemUpgradeData { Durability = 100, MaxDurability = 100 };
        item.Values[5] = -1;
        item.Values[6] = -1;
        switch (entry.Name)
        {
            case "UnknowHelmet": unit.UnknowHelmet(item); break;
            case "UnknowRing": unit.UnknowRing(item); break;
            case "UnknowNecklace": unit.UnknowNecklace(item); break;
            default: throw new InvalidOperationException("unknown mystery case");
        }

        Check(expectedKeys.SetEquals(settings.IntegerKeys),
            $"{entry.Name} reads only its mystery prefix MaxLimit and AddRate keys");
        Check(item.Values[0] == entry.Maxima[0] && item.Values[1] == entry.Maxima[1] &&
              item.Values[2] == entry.Maxima[2] && item.Values[3] == entry.Maxima[3] &&
              item.Values[4] == entry.Maxima[4],
            $"{entry.Name} assigns each positive stat and preserves zero-valued slots");
        Check(item.Values[5] == entry.Expected5 && item.Values[6] == entry.Expected6,
            $"{entry.Name} matches threshold/priority formula for {string.Join(',', entry.Maxima)}");
        Check(item.Values[7] == 1 && item.Values[8] == 1 &&
              item.Durability == 7100 && item.MaxDurability == 7100,
            $"{entry.Name} applies durability (6 + 1) * 1000 and fixed values 7/8");
        Check(random.Ranges.Count == entry.Maxima.Sum() + 7 &&
              random.Ranges.Skip(random.Ranges.Count - 7).All(range => range == 30),
            $"{entry.Name} runs six durability trials and one Random(30) after stat generation");
    }

    var preserveSettings = new RecordingSettings();
    foreach (string stat in stats)
    {
        preserveSettings.Set("nUnknowHelMet" + stat + "AddValueMaxLimit", 0);
        preserveSettings.Set("nUnknowHelMet" + stat + "AddRate", 1);
    }
    var preserveRandom = new RecordingRandom((_, _) => 1);
    var preserveUnit = new TItemUnit(preserveSettings, new RecordingHost(), preserveRandom);
    var preserveItem = new ItemUpgradeData { Durability = 123, MaxDurability = 456 };
    for (int index = 0; index < 5; index++)
        preserveItem.Values[index] = 10 - index;
    preserveItem.Values[5] = 11;
    preserveItem.Values[6] = 12;
    preserveItem.Values[7] = 77;
    preserveItem.Values[8] = 33;
    preserveUnit.UnknowHelmet(preserveItem);
    Check(preserveItem.Values[0] == 10 && preserveItem.Values[1] == 9 &&
          preserveItem.Values[2] == 8 && preserveItem.Values[3] == 7 &&
          preserveItem.Values[4] == 6 && preserveItem.Values[5] == 11 &&
          preserveItem.Values[6] == 12 && preserveItem.Values[7] == 77 &&
          preserveItem.Values[8] == 1 && preserveItem.Durability == 123 &&
          preserveItem.MaxDurability == 456 &&
          preserveRandom.Ranges.SequenceEqual([30, 30, 30, 30, 30, 30, 30]),
        "zero random results preserve pre-existing stats/durability and nonzero Random(30) preserves value 7");

    var capSettings = new RecordingSettings();
    foreach (string stat in stats)
    {
        capSettings.Set("nUnknowRing" + stat + "AddValueMaxLimit", 0);
        capSettings.Set("nUnknowRing" + stat + "AddRate", 1);
    }
    var capUnit = new TItemUnit(capSettings, new RecordingHost(), new RecordingRandom());
    var capItem = new ItemUpgradeData { Durability = 64000, MaxDurability = 65535 };
    capUnit.UnknowRing(capItem);
    Check(capItem.Durability == 65000 && capItem.MaxDurability == 65000,
        "mystery durability addition caps both Word fields at 65000");
}

static void ValidateNullBoundaries()
{
    var settings = new RecordingSettings();
    var host = new RecordingHost();
    ExpectArgumentNullException(() => _ = new TItemUnit(null!, host), "settings",
        "TItemUnit rejects null settings");
    ExpectArgumentNullException(() => _ = new TItemUnit(settings, null!), "host",
        "TItemUnit rejects null host");

    var unit = new TItemUnit(settings, host);
    Action[] itemCalls =
    [
        () => unit.GetItemAddValue(null!, new StandardItemData()),
        () => unit.RandomUpgradeWeapon(null!),
        () => unit.RandomUpgradeDress(null!),
        () => unit.RandomUpgrade19(null!),
        () => unit.RandomUpgrade202124(null!),
        () => unit.RandomUpgrade26(null!),
        () => unit.RandomUpgrade22(null!),
        () => unit.RandomUpgrade23(null!),
        () => unit.RandomUpgradeHelMet(null!),
        () => unit.UnknowHelmet(null!),
        () => unit.UnknowRing(null!),
        () => unit.UnknowNecklace(null!),
        () => unit.RandomUpgradeFashionDress(null!),
        () => unit.RandomUpgradeFashionWeapon(null!),
        () => unit.RandomUpgradeHorse(null!),
        () => unit.RandomUpgradeDrum(null!),
        () => unit.RandomUpgradeShield(null!),
        () => unit.RandomUpgradeBoots(null!),
        () => unit.ItemNewAbilRandomUpgrade(null!, 25)
    ];
    foreach (Action call in itemCalls)
        ExpectArgumentNullException(call, "item", "public item-taking method rejects null item");

    ExpectArgumentNullException(
        () => unit.GetItemAddValue(new ItemUpgradeData(), null!),
        "standard",
        "GetItemAddValue rejects null standard item");
    Check(settings.IntegerKeys.Count == 0 && settings.NewAbilityQueries.Count == 0 &&
          host.Events.Count == 0,
        "null guards fail before settings, random, or host side effects");
}

static ItemUpgradeData MakeValuesItem()
{
    int[] values = [1, 2, 3, 4, 5, 6, 0, 1, 0, 9, 0, 11, 12, 13];
    var item = new ItemUpgradeData();
    for (int index = 0; index < values.Length; index++)
        item.Values[index] = values[index];
    return item;
}

static StandardItemData MakeMappingStandard(int mode) => new()
{
    StdMode = mode,
    Weight = 9,
    Color = 5,
    Looks = 55,
    Shape = 66,
    AC1 = 10,
    AC2 = 10,
    MAC1 = 10,
    Mac2 = 10,
    DC1 = 10,
    DC2 = 10,
    MC1 = 10,
    MC2 = 10,
    SC1 = 10,
    SC2 = 10,
    Need = 77,
    NeedLevel = 88,
    Reserved = 4
};

static int ProjectWeaponDc1(int oldValue, int add)
{
    var unit = new TItemUnit(new RecordingSettings(), new RecordingHost());
    var item = new ItemUpgradeData();
    item.Values[9] = add;
    var standard = new StandardItemData { StdMode = 5, DC1 = oldValue, Color = 5 };
    unit.GetItemAddValue(item, standard);
    return standard.DC1;
}

static int ProjectMac2(int initial, int affix)
{
    var unit = new TItemUnit(new RecordingSettings(), new RecordingHost());
    var item = new ItemUpgradeData();
    item.Values[6] = affix;
    var standard = new StandardItemData { StdMode = 5, Mac2 = initial, Color = 5 };
    unit.GetItemAddValue(item, standard);
    return standard.Mac2;
}

static RecordingSettings CreateRegularPrefixSettings(string prefix, int[] maxima, int valueRate, int addRate)
{
    string[] stats = ["AC", "MAC", "DC", "MC", "SC"];
    var settings = new RecordingSettings();
    for (int index = 0; index < stats.Length; index++)
    {
        settings.Set(prefix + stats[index] + "AddValueMaxLimit", maxima[index]);
        settings.Set(prefix + stats[index] + "AddValueRate", valueRate);
        settings.Set(prefix + stats[index] + "AddRate", addRate);
    }
    return settings;
}

static int GetNewAbilityBoundary(int maximum, int index)
{
    var settings = new RecordingSettings
    {
        AddRate = 11,
        ValueRate = 1,
        MaxLimit = maximum,
        NewAbilitySelector = (_, slot) => slot == 25
    };
    var random = new RecordingRandom((call, _) => call == 0 ? index : 0);
    var unit = new TItemUnit(settings, new RecordingHost(), random);
    var item = new ItemUpgradeData();
    unit.ItemNewAbilRandomUpgrade(item, 2);
    if (maximum < 0)
        Check(random.Ranges.SequenceEqual([25, 11]),
            "negative new-affix maximum performs no value trials");
    else if (maximum == 65536)
        Check(random.Ranges.Count == 2 + 65536 &&
              random.Ranges[0] == 25 && random.Ranges[1] == 11,
            "65536-cap value trials preserve single-select prefix order");
    return item.NewValues[index];
}

static string ReadSource(string fileName) =>
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName));

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

static void ExpectArgumentNullException(Action action, string paramName, string message)
{
    try
    {
        action();
    }
    catch (ArgumentNullException exception)
    {
        Check(exception.ParamName == paramName,
            message + " (expected param " + paramName + ", got " + exception.ParamName + ")");
        return;
    }
    throw new InvalidOperationException("FAILED: " + message + " (no exception thrown)");
}

sealed class RecordingRandom(Func<int, int, int>? responder = null) : IItemUpgradeRandom
{
    public List<int> Ranges { get; } = [];
    public int Calls => Ranges.Count;

    public int Next(int range)
    {
        int call = Ranges.Count;
        Ranges.Add(range);
        return responder is null ? 0 : responder(call, range);
    }
}

sealed class RecordingSettings : IItemUpgradeSettings
{
    private readonly Dictionary<string, int> _values = new(StringComparer.Ordinal);

    public List<string> IntegerKeys { get; } = [];
    public List<(int Where, int Index)> NewAbilityQueries { get; } = [];
    public List<(int Where, bool AttackDamage)> LimitQueries { get; } = [];
    public Func<int, int, bool>? NewAbilitySelector { get; set; }
    public int AddRate { get; set; }
    public int ValueRate { get; set; }
    public int MaxLimit { get; set; }

    public RecordingSettings Set(string key, int value)
    {
        _values[key] = value;
        return this;
    }

    public int GetInteger(string key, int defaultValue = 0)
    {
        IntegerKeys.Add(key);
        return _values.TryGetValue(key, out int value) ? value : defaultValue;
    }

    public bool GetNewAbility(int where, int index)
    {
        NewAbilityQueries.Add((where, index));
        return NewAbilitySelector?.Invoke(where, index) ?? false;
    }

    public int NewAbilityAddRate(int where) => AddRate;

    public int NewAbilityValueRate(int where) => ValueRate;

    public int NewAbilityMaxLimit(int where, bool attackDamage)
    {
        LimitQueries.Add((where, attackDamage));
        return MaxLimit;
    }
}

sealed class RecordingHost : IItemUpgradeHost
{
    public List<string> Events { get; set; } = [];
    public bool OverlapResult { get; set; }
    public int OverlapWeight { get; set; }
    public int WeightCalls { get; private set; }
    public int LastOverlapDurability { get; private set; }
    public int ObservedColorAtWeight { get; set; }
    public int ObservedWeightAtEffect { get; set; }
    public int ObservedColorAtEffect { get; set; }
    public int ObservedDc1AtWeight { get; set; }
    public List<ushort> Effects { get; } = [];
    public Action<StandardItemData>? OnWeight { get; set; }
    public Action<StandardItemData>? OnEffect { get; set; }

    public bool IsOverlapItem(StandardItemData item)
    {
        Events.Add("overlap-check");
        return OverlapResult;
    }

    public int GetOverlapItemWeight(StandardItemData item, int durability)
    {
        Events.Add("overlap-weight");
        WeightCalls++;
        LastOverlapDurability = durability;
        OnWeight?.Invoke(item);
        return OverlapWeight;
    }

    public void ApplyItemEffect(ushort effect, StandardItemData item)
    {
        Effects.Add(effect);
        Events.Add("effect:" + effect);
        ObservedWeightAtEffect = item.Weight;
        ObservedColorAtEffect = item.Color;
        OnEffect?.Invoke(item);
    }
}

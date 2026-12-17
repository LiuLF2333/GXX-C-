using System.Buffers.Binary;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

CheckDelphiSourceAnchors();
CheckEnumsAndNarrowing();
CheckPackedLayout();
CheckDefaultsAndZeroSerialization();
CheckShortStrings();
CheckMarshalRoundTrips();
CheckCloneIsolation();
CheckAddDataTextSlots();

Console.WriteLine("Wave 39/016 GrobalItemRecords packed-layout and record-semantics checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Throws<TException>(Action action, string message) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }

    throw new InvalidOperationException("FAILED: " + message);
}

static void CheckDelphiSourceAnchors()
{
    string output = AppContext.BaseDirectory;
    string grobal = File.ReadAllText(Path.Combine(output, "Grobal2.pas")).Replace("\r\n", "\n");
    string dbserverCfg = File.ReadAllText(Path.Combine(output, "DBServer.cfg"));
    string m2serverCfg = File.ReadAllText(Path.Combine(output, "M2Server.cfg"));

    foreach ((string name, string cfg) in new[] { ("DBServer.cfg", dbserverCfg), ("M2Server.cfg", m2serverCfg) })
    {
        Check(cfg.Contains("-$A8", StringComparison.Ordinal), name + " selects Delphi alignment -$A8");
        Check(cfg.Contains("-$R-", StringComparison.Ordinal), name + " disables range checks");
        Check(cfg.Contains("-$Z1", StringComparison.Ordinal), name + " selects one-byte enums");
    }

    string[] constants =
    [
        "MAP_NAME_LEN = 30;",
        "ITEM_NAME_LEN = 60;",
        "ACTOR_NAME_LEN = 14;",
        "MAX_FLUTE_COUNT = 8;",
        "ITEM_PROP_COUNT = 20;",
        "ITEM_PROP_VALUES_COUNT = 3;",
        "USER_ITEM_ADD_DATA_BYTE_COUNT = 20;",
        "USER_ITEM_ADD_DATA_INT_COUNT = 10;",
        "USER_ITEM_ADD_DATA_TEXT_COUNT = 2;"
    ];
    foreach (string constant in constants)
        Check(grobal.Contains(constant, StringComparison.Ordinal), "Delphi constant anchor: " + constant);

    string[] declarations =
    [
        "TStdItemEffect = packed record",
        "TStdItem = packed record",
        "TUserItemProgress = packed record",
        "TCustomProperty = packed record",
        "TUserItemProperty = packed record",
        "TUserItemFrom = packed record",
        "TFluteInfo = packed record",
        "TUserItem = packed record MakeIndex: Integer;",
        "TItemFormType = (ifUnknow",
        "ifCaptureMon { 捕捉得到 } );",
        "TItemGroup = (igAll",
        "igOther // 其他"
    ];
    foreach (string declaration in declarations)
        Check(grobal.Contains(declaration, StringComparison.Ordinal), "Delphi declaration anchor: " + declaration);

    string[] fields =
    [
        "Name: string[ITEM_NAME_LEN];",
        "Elements: array [0 .. 24] of Word;",
        "Effect: Int64;",
        "sText: string[128];",
        "Properties: array [0 .. ITEM_PROP_COUNT - 1] of TCustomProperty;",
        "nValues: array [0 .. ITEM_PROP_VALUES_COUNT - 1] of Integer;",
        "sMapName: string[MAP_NAME_LEN];",
        "sMonName: string[40];",
        "sMakerName: string[ACTOR_NAME_LEN];",
        "DateTime: TDateTime;",
        "btNewValue: array [0 .. 30 - 1] of Word;",
        "Flutes: array [0 .. MAX_FLUTE_COUNT - 1] of TFluteInfo;",
        "Progress: array [0 .. 1] of TUserItemProgress;",
        "btAddDataByte: array [0 .. USER_ITEM_ADD_DATA_BYTE_COUNT - 1] of Byte;",
        "nAddDataInt: array [0 .. USER_ITEM_ADD_DATA_INT_COUNT - 1] of Integer;",
        "sAddDataText: array [0 .. USER_ITEM_ADD_DATA_TEXT_COUNT - 1] of string[20];"
    ];
    foreach (string field in fields)
        Check(grobal.Contains(field, StringComparison.Ordinal), "Delphi field anchor: " + field);
}

static void CheckEnumsAndNarrowing()
{
    Check(System.Runtime.CompilerServices.Unsafe.SizeOf<TItemFormType>() == 1, "TItemFormType occupies one byte under $Z1");
    Check(System.Runtime.CompilerServices.Unsafe.SizeOf<TItemGroup>() == 1, "TItemGroup occupies one byte under $Z1");
    Check(Enum.GetUnderlyingType(typeof(TItemFormType)) == typeof(byte), "TItemFormType has byte storage");
    Check(Enum.GetUnderlyingType(typeof(TItemGroup)) == typeof(byte), "TItemGroup has byte storage");

    (TItemFormType Value, int Ordinal)[] forms =
    [
        (TItemFormType.Unknown, 0),
        (TItemFormType.GM, 1),
        (TItemFormType.Script, 2),
        (TItemFormType.ShopBuy, 3),
        (TItemFormType.MonsterDrop, 4),
        (TItemFormType.SystemGive, 5),
        (TItemFormType.Mining, 6),
        (TItemFormType.BoxGive, 7),
        (TItemFormType.Butcher, 8),
        (TItemFormType.CaptureMonster, 9)
    ];
    foreach ((TItemFormType value, int ordinal) in forms)
        Check((int)value == ordinal, $"TItemFormType.{value} ordinal is {ordinal}");

    (TItemGroup Value, int Ordinal)[] groups =
    [
        (TItemGroup.All, 0),
        (TItemGroup.Weapon, 1),
        (TItemGroup.Dress, 2),
        (TItemGroup.Helmet, 3),
        (TItemGroup.Necklace, 4),
        (TItemGroup.ArmRing, 5),
        (TItemGroup.Ring, 6),
        (TItemGroup.Belt, 7),
        (TItemGroup.Boots, 8),
        (TItemGroup.Fashion, 9),
        (TItemGroup.Drug, 10),
        (TItemGroup.Special, 11),
        (TItemGroup.Other, 12)
    ];
    foreach ((TItemGroup value, int ordinal) in groups)
        Check((int)value == ordinal, $"TItemGroup.{value} ordinal is {ordinal}");

    int rawForm = 0x1AB;
    int rawGroup = -257;
    TItemFormType narrowedForm = unchecked((TItemFormType)rawForm);
    TItemGroup narrowedGroup = unchecked((TItemGroup)rawGroup);
    Check((byte)narrowedForm == 0xAB, "Delphi-style unchecked narrowing retains the low enum byte");
    Check((byte)narrowedGroup == 0xFF, "negative unchecked enum narrowing retains the low byte");

    var origin = new TUserItemFrom { ItemForm = narrowedForm };
    (byte[] bytes, TUserItemFrom roundTrip) = RoundTrip(origin);
    Check(bytes[0] == 0xAB && roundTrip.ItemForm == narrowedForm,
        "unnamed enum ordinal survives packed marshalling as one byte");

    ushort narrowedWord = unchecked((ushort)0x1_2345);
    int narrowedInteger = unchecked((int)0x1_2345_6789L);
    Check(narrowedWord == 0x2345, "unchecked Word narrowing keeps the low 16 bits");
    Check(narrowedInteger == 0x23456789, "unchecked Integer narrowing keeps the low 32 bits");
}

static void CheckPackedLayout()
{
    Check(Marshal.SizeOf<TStdItemEffect>() == 14, "TStdItemEffect packed size");
    Check(Marshal.SizeOf<TStdItem>() == 329, "TStdItem packed size");
    Check(Marshal.SizeOf<TCustomProperty>() == 17, "TCustomProperty packed size");
    Check(Marshal.SizeOf<TUserItemProgress>() == 42, "TUserItemProgress packed size");
    Check(Marshal.SizeOf<TUserItemProperty>() == 470, "TUserItemProperty packed size");
    Check(Marshal.SizeOf<TUserItemFrom>() == 96, "TUserItemFrom packed size");
    Check(Marshal.SizeOf<TFluteInfo>() == 4, "TFluteInfo packed size");
    Check(Marshal.SizeOf<TUserItem>() == 998, "TUserItem packed size");

    (Type Type, string Field, int Offset)[] offsets =
    [
        (typeof(TStdItemEffect), nameof(TStdItemEffect.FileIndex), 0),
        (typeof(TStdItemEffect), nameof(TStdItemEffect.ImageStart), 2),
        (typeof(TStdItemEffect), nameof(TStdItemEffect.ImageCount), 4),
        (typeof(TStdItemEffect), nameof(TStdItemEffect.IsDrawCenter), 5),
        (typeof(TStdItemEffect), nameof(TStdItemEffect.IsDrawNoBlend), 6),
        (typeof(TStdItemEffect), nameof(TStdItemEffect.IsDrawBelow), 7),
        (typeof(TStdItemEffect), nameof(TStdItemEffect.OffsetX), 8),
        (typeof(TStdItemEffect), nameof(TStdItemEffect.OffsetY), 10),
        (typeof(TStdItemEffect), nameof(TStdItemEffect.Time), 12),

        (typeof(TStdItem), nameof(TStdItem.Name), 0),
        (typeof(TStdItem), nameof(TStdItem.DBName), 61),
        (typeof(TStdItem), nameof(TStdItem.StdMode), 122),
        (typeof(TStdItem), nameof(TStdItem.Shape), 123),
        (typeof(TStdItem), nameof(TStdItem.Weight), 125),
        (typeof(TStdItem), nameof(TStdItem.AniCount), 126),
        (typeof(TStdItem), nameof(TStdItem.Source), 128),
        (typeof(TStdItem), nameof(TStdItem.Reserved), 132),
        (typeof(TStdItem), nameof(TStdItem.NeedIdentify), 133),
        (typeof(TStdItem), nameof(TStdItem.Looks), 134),
        (typeof(TStdItem), nameof(TStdItem.DuraMax), 136),
        (typeof(TStdItem), nameof(TStdItem.Reserved1), 138),
        (typeof(TStdItem), nameof(TStdItem.HP), 140),
        (typeof(TStdItem), nameof(TStdItem.MP), 144),
        (typeof(TStdItem), nameof(TStdItem.AC1), 148),
        (typeof(TStdItem), nameof(TStdItem.AC2), 152),
        (typeof(TStdItem), nameof(TStdItem.MAC1), 156),
        (typeof(TStdItem), nameof(TStdItem.MAC2), 160),
        (typeof(TStdItem), nameof(TStdItem.DC1), 164),
        (typeof(TStdItem), nameof(TStdItem.DC2), 168),
        (typeof(TStdItem), nameof(TStdItem.MC1), 172),
        (typeof(TStdItem), nameof(TStdItem.MC2), 176),
        (typeof(TStdItem), nameof(TStdItem.SC1), 180),
        (typeof(TStdItem), nameof(TStdItem.SC2), 184),
        (typeof(TStdItem), nameof(TStdItem.Need), 188),
        (typeof(TStdItem), nameof(TStdItem.NeedLevel), 192),
        (typeof(TStdItem), nameof(TStdItem.Price), 196),
        (typeof(TStdItem), nameof(TStdItem.OverLap), 200),
        (typeof(TStdItem), nameof(TStdItem.Color), 202),
        (typeof(TStdItem), nameof(TStdItem.Stock), 203),
        (typeof(TStdItem), nameof(TStdItem.Light), 207),
        (typeof(TStdItem), nameof(TStdItem.Horse), 211),
        (typeof(TStdItem), nameof(TStdItem.Expand1), 215),
        (typeof(TStdItem), nameof(TStdItem.Expand2), 219),
        (typeof(TStdItem), nameof(TStdItem.Expand3), 223),
        (typeof(TStdItem), nameof(TStdItem.Expand4), 227),
        (typeof(TStdItem), nameof(TStdItem.Expand5), 231),
        (typeof(TStdItem), nameof(TStdItem.Elements), 235),
        (typeof(TStdItem), nameof(TStdItem.InsuranceCurrency), 285),
        (typeof(TStdItem), nameof(TStdItem.InsuranceGold), 289),
        (typeof(TStdItem), nameof(TStdItem.BagEffect), 293),
        (typeof(TStdItem), nameof(TStdItem.BodyEffect), 307),
        (typeof(TStdItem), nameof(TStdItem.Effect), 321),

        (typeof(TCustomProperty), nameof(TCustomProperty.Color), 0),
        (typeof(TCustomProperty), nameof(TCustomProperty.BindType), 1),
        (typeof(TCustomProperty), nameof(TCustomProperty.ShowFlag), 2),
        (typeof(TCustomProperty), nameof(TCustomProperty.Percent), 3),
        (typeof(TCustomProperty), nameof(TCustomProperty.HintModule), 4),
        (typeof(TCustomProperty), nameof(TCustomProperty.Values), 5),

        (typeof(TUserItemProgress), nameof(TUserItemProgress.Open), 0),
        (typeof(TUserItemProgress), nameof(TUserItemProgress.NameColor), 1),
        (typeof(TUserItemProgress), nameof(TUserItemProgress.Count), 2),
        (typeof(TUserItemProgress), nameof(TUserItemProgress.ShowType), 3),
        (typeof(TUserItemProgress), nameof(TUserItemProgress.Max), 4),
        (typeof(TUserItemProgress), nameof(TUserItemProgress.Value), 6),
        (typeof(TUserItemProgress), nameof(TUserItemProgress.Level), 8),
        (typeof(TUserItemProgress), nameof(TUserItemProgress.Name), 10),

        (typeof(TUserItemProperty), nameof(TUserItemProperty.Text), 0),
        (typeof(TUserItemProperty), nameof(TUserItemProperty.TextColor), 129),
        (typeof(TUserItemProperty), nameof(TUserItemProperty.Properties), 130),

        (typeof(TUserItemFrom), nameof(TUserItemFrom.ItemForm), 0),
        (typeof(TUserItemFrom), nameof(TUserItemFrom.MapName), 1),
        (typeof(TUserItemFrom), nameof(TUserItemFrom.MonsterName), 32),
        (typeof(TUserItemFrom), nameof(TUserItemFrom.MakerName), 73),
        (typeof(TUserItemFrom), nameof(TUserItemFrom.DateTime), 88),

        (typeof(TFluteInfo), nameof(TFluteInfo.GemIndex), 0),
        (typeof(TFluteInfo), nameof(TFluteInfo.GemCount), 2),

        (typeof(TUserItem), nameof(TUserItem.MakeIndex), 0),
        (typeof(TUserItem), nameof(TUserItem.wIndex), 4),
        (typeof(TUserItem), nameof(TUserItem.Name), 6),
        (typeof(TUserItem), nameof(TUserItem.Dura), 67),
        (typeof(TUserItem), nameof(TUserItem.DuraMax), 69),
        (typeof(TUserItem), nameof(TUserItem.btValue), 71),
        (typeof(TUserItem), nameof(TUserItem.dwHeroM2DressEffect), 127),
        (typeof(TUserItem), nameof(TUserItem.btUpgradeCount), 131),
        (typeof(TUserItem), nameof(TUserItem.boStartTime), 132),
        (typeof(TUserItem), nameof(TUserItem.nLimitTime), 133),
        (typeof(TUserItem), nameof(TUserItem.btHeroM2Light), 137),
        (typeof(TUserItem), nameof(TUserItem.btNewValue), 138),
        (typeof(TUserItem), nameof(TUserItem.btColor), 198),
        (typeof(TUserItem), nameof(TUserItem.boIsBind), 199),
        (typeof(TUserItem), nameof(TUserItem.btBindOption), 200),
        (typeof(TUserItem), nameof(TUserItem.wEffect), 201),
        (typeof(TUserItem), nameof(TUserItem.btFluteCount), 203),
        (typeof(TUserItem), nameof(TUserItem.Flutes), 204),
        (typeof(TUserItem), nameof(TUserItem.Progress), 236),
        (typeof(TUserItem), nameof(TUserItem.CustomProperty), 320),
        (typeof(TUserItem), nameof(TUserItem.ItemFrom), 790),
        (typeof(TUserItem), nameof(TUserItem.wInsuranceCount), 886),
        (typeof(TUserItem), nameof(TUserItem.wNewLooks), 888),
        (typeof(TUserItem), nameof(TUserItem.wNewShape), 890),
        (typeof(TUserItem), nameof(TUserItem.wNewExpand3), 892),
        (typeof(TUserItem), nameof(TUserItem.wNewExpand4), 894),
        (typeof(TUserItem), nameof(TUserItem.btAddDataByte), 896),
        (typeof(TUserItem), nameof(TUserItem.nAddDataInt), 916),
        (typeof(TUserItem), nameof(TUserItem.sAddDataText), 956)
    ];
    foreach ((Type type, string field, int expected) in offsets)
    {
        int actual = Marshal.OffsetOf(type, field).ToInt32();
        Check(actual == expected, $"{type.Name}.{field} offset is {expected}, actual {actual}");
    }

    (Type Type, string Field, int Size)[] arrays =
    [
        (typeof(TStdItem), nameof(TStdItem.Name), 61),
        (typeof(TStdItem), nameof(TStdItem.DBName), 61),
        (typeof(TStdItem), nameof(TStdItem.Elements), 25),
        (typeof(TCustomProperty), nameof(TCustomProperty.Values), 3),
        (typeof(TUserItemProgress), nameof(TUserItemProgress.Name), 32),
        (typeof(TUserItemProperty), nameof(TUserItemProperty.Text), 129),
        (typeof(TUserItemProperty), nameof(TUserItemProperty.Properties), 20),
        (typeof(TUserItemFrom), nameof(TUserItemFrom.MapName), 31),
        (typeof(TUserItemFrom), nameof(TUserItemFrom.MonsterName), 41),
        (typeof(TUserItemFrom), nameof(TUserItemFrom.MakerName), 15),
        (typeof(TUserItem), nameof(TUserItem.Name), 61),
        (typeof(TUserItem), nameof(TUserItem.btValue), 14),
        (typeof(TUserItem), nameof(TUserItem.btNewValue), 30),
        (typeof(TUserItem), nameof(TUserItem.Flutes), 8),
        (typeof(TUserItem), nameof(TUserItem.Progress), 2),
        (typeof(TUserItem), nameof(TUserItem.btAddDataByte), 20),
        (typeof(TUserItem), nameof(TUserItem.nAddDataInt), 10),
        (typeof(TUserItem), nameof(TUserItem.sAddDataText), 42)
    ];
    foreach ((Type type, string field, int expected) in arrays)
    {
        FieldInfo member = type.GetField(field, BindingFlags.Public | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"Missing field {type.Name}.{field}.");
        MarshalAsAttribute? attribute = member.GetCustomAttribute<MarshalAsAttribute>();
        Check(attribute is { Value: UnmanagedType.ByValArray } && attribute.SizeConst == expected,
            $"{type.Name}.{field} is an inline ByValArray of {expected} elements");
    }

    (Type Type, string Field)[] oneByteBooleans =
    [
        (typeof(TStdItemEffect), nameof(TStdItemEffect.IsDrawCenter)),
        (typeof(TStdItemEffect), nameof(TStdItemEffect.IsDrawNoBlend)),
        (typeof(TStdItemEffect), nameof(TStdItemEffect.IsDrawBelow)),
        (typeof(TUserItemProgress), nameof(TUserItemProgress.Open)),
        (typeof(TUserItem), nameof(TUserItem.boStartTime)),
        (typeof(TUserItem), nameof(TUserItem.boIsBind))
    ];
    foreach ((Type type, string field) in oneByteBooleans)
    {
        FieldInfo member = type.GetField(field, BindingFlags.Public | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"Missing field {type.Name}.{field}.");
        MarshalAsAttribute? attribute = member.GetCustomAttribute<MarshalAsAttribute>();
        Check(attribute?.Value == UnmanagedType.I1, $"{type.Name}.{field} marshals as a one-byte Boolean");
    }
}

static void CheckDefaultsAndZeroSerialization()
{
    TUserItem item = default;
    TStdItem standard = default;
    TUserItemProgress progress = default;
    TUserItemFrom origin = default;

    Check(item.MakeIndex == 0 && item.wIndex == 0 && item.Dura == 0 && item.nLimitTime == 0 &&
          !item.boStartTime && !item.boIsBind && item.btFluteCount == 0,
        "default TUserItem scalar fields are zero");
    Check(standard.StdMode == 0 && standard.Shape == 0 && standard.Source == 0 &&
          standard.Effect == 0 && !standard.BagEffect.IsDrawCenter,
        "default TStdItem scalar fields are zero");
    Check(!progress.Open && progress.Max == 0 && progress.Value == 0 && progress.Level == 0,
        "default TUserItemProgress fields are zero");
    Check(origin.ItemForm == TItemFormType.Unknown && origin.DateTime == 0,
        "default TUserItemFrom uses Unknown and zero TDateTime");
    Check(default(TItemGroup) == TItemGroup.All, "default TItemGroup is igAll");

    Check(item.Name is null && item.btValue is null && item.sAddDataText is null,
        "managed TUserItem default keeps unallocated array fields null");

    byte[] zeroItemBytes = SerializeWithPrefill(item, 0xA5);
    Check(zeroItemBytes.Length == 998 && zeroItemBytes.All(value => value == 0),
        "marshalling a default TUserItem writes the complete 998-byte zero image");

    TUserItem decoded = Deserialize<TUserItem>(new byte[998]);
    Check(decoded.Name is { Length: 61 } && decoded.Name.All(value => value == 0) &&
          decoded.btValue is { Length: 14 } && decoded.btValue.All(value => value == 0) &&
          decoded.btNewValue is { Length: 30 } && decoded.btNewValue.All(value => value == 0) &&
          decoded.Flutes is { Length: 8 } && decoded.Progress is { Length: 2 } &&
          decoded.Progress.All(value => value.Name is { Length: 32 } && value.Name.All(itemByte => itemByte == 0)) &&
          decoded.CustomProperty.Text is { Length: 129 } &&
          decoded.CustomProperty.Properties is { Length: 20 } &&
          decoded.CustomProperty.Properties.All(value => value.Values is { Length: 3 } && value.Values.All(itemByte => itemByte == 0)) &&
          decoded.ItemFrom.MapName is { Length: 31 } &&
          decoded.ItemFrom.MonsterName is { Length: 41 } &&
          decoded.ItemFrom.MakerName is { Length: 15 } &&
          decoded.btAddDataByte is { Length: 20 } &&
          decoded.nAddDataInt is { Length: 10 } &&
          decoded.sAddDataText is { Length: 42 },
        "zero-filled TUserItem image materializes every fixed array at its Delphi length");

    TStdItem decodedStandard = Deserialize<TStdItem>(new byte[329]);
    Check(decodedStandard.Name is { Length: 61 } && decodedStandard.Name.All(value => value == 0) &&
          decodedStandard.DBName is { Length: 61 } && decodedStandard.DBName.All(value => value == 0) &&
          decodedStandard.Elements is { Length: 25 } && decodedStandard.Elements.All(value => value == 0),
        "zero-filled TStdItem image materializes both names and all 25 element slots");
}

static void CheckShortStrings()
{
    Encoding ascii = Encoding.ASCII;
    byte[] field = Enumerable.Repeat((byte)0xA5, 61).ToArray();
    GrobalShortString.Write("SWORD", field, ascii);
    Check(field[0] == 5 && ascii.GetString(field, 1, 5) == "SWORD" &&
          field.AsSpan(6).IndexOfAnyExcept((byte)0) < 0,
        "ShortString[60] writes length and payload then clears the fixed tail");
    Check(GrobalShortString.Read(field, ascii) == "SWORD", "ShortString[60] reads its declared byte length");

    byte[] oversized = Enumerable.Repeat((byte)0x7F, 300).ToArray();
    GrobalShortString.Write(new string('x', 300), oversized, ascii);
    Check(oversized[0] == byte.MaxValue &&
          ascii.GetString(oversized, 1, byte.MaxValue) == new string('x', byte.MaxValue) &&
          oversized.AsSpan(256).IndexOfAnyExcept((byte)0) < 0,
        "a ShortString length byte caps even an oversized destination at 255 payload bytes");

    byte[] malformed = Enumerable.Repeat((byte)'a', 61).ToArray();
    malformed[0] = 200;
    Check(GrobalShortString.Read(malformed, ascii).Length == 60,
        "a corrupt ShortString length is clamped to the supplied packed field boundary");

    byte[] utf8Field = new byte[4];
    GrobalShortString.Write("A中", utf8Field, Encoding.UTF8);
    Check(utf8Field.SequenceEqual(new byte[] { 3, 0x41, 0xE4, 0xB8 }),
        "ShortString truncation is raw payload-byte truncation even through a multibyte boundary");

    Throws<ArgumentException>(() =>
    {
        byte[] empty = Array.Empty<byte>();
        GrobalShortString.Write("x", empty, ascii);
    }, "ShortString writer requires the one-byte length prefix");
    Throws<ArgumentNullException>(() => GrobalShortString.Write("x", new byte[4], null!),
        "ShortString writer rejects a null encoding");
    Check(GrobalShortString.Read(ReadOnlySpan<byte>.Empty, ascii) == string.Empty,
        "empty source maps to an empty ShortString");
}

static void CheckMarshalRoundTrips()
{
    Check(BitConverter.IsLittleEndian, "Delphi Win32 packed integers are little-endian");

    TStdItemEffect effect = new()
    {
        FileIndex = -2,
        ImageStart = 0x1234,
        ImageCount = 0x7F,
        IsDrawCenter = true,
        IsDrawNoBlend = true,
        IsDrawBelow = true,
        OffsetX = -3,
        OffsetY = 4,
        Time = 0xBEEF
    };
    (byte[] effectBytes, TStdItemEffect effectBack) = RoundTrip(effect);
    Check(effectBack.Equals(effect) && ReadInt16(effectBytes, 0) == -2 &&
          ReadUInt16(effectBytes, 2) == 0x1234 &&
          effectBytes[5] == 1 && effectBytes[6] == 1 && effectBytes[7] == 1,
        "TStdItemEffect scalar and one-byte Boolean fields serialize at packed offsets");

    TFluteInfo flute = new() { GemIndex = 0x1234, GemCount = 0xBEEF };
    (byte[] fluteBytes, TFluteInfo fluteBack) = RoundTrip(flute);
    Check(fluteBack.Equals(flute) && ReadUInt16(fluteBytes, 0) == 0x1234 &&
          ReadUInt16(fluteBytes, 2) == 0xBEEF,
        "TFluteInfo preserves both packed Word fields");

    TCustomProperty property = new()
    {
        Color = 1,
        BindType = 2,
        ShowFlag = 3,
        Percent = 4,
        HintModule = 5,
        Values = [-1, 0x12345678, int.MaxValue]
    };
    (byte[] propertyBytes, TCustomProperty propertyBack) = RoundTrip(property);
    Check(propertyBack.Values.SequenceEqual(property.Values) &&
          ReadInt32(propertyBytes, 5) == -1 && ReadInt32(propertyBytes, 9) == 0x12345678 &&
          ReadInt32(propertyBytes, 13) == int.MaxValue,
        "TCustomProperty writes its three Integer values at offsets 5, 9, and 13");

    TUserItemProgress progress = CreateProgress(1);
    (byte[] progressBytes, TUserItemProgress progressBack) = RoundTrip(progress);
    Check(ProgressEqual(progressBack, progress) && progressBytes[0] == 1 &&
          ReadUInt16(progressBytes, 4) == progress.Max &&
          progressBytes[10] == 2 && progressBytes[41] == progress.Name![31],
        "TUserItemProgress preserves the Word trio and ShortString[31] bounds");

    TUserItemProperty custom = CreateCustomProperty();
    (byte[] customBytes, TUserItemProperty customBack) = RoundTrip(custom);
    Check(CustomPropertyEqual(customBack, custom) && customBytes[0] == 4 &&
          customBytes[129] == 0x7F && customBytes[130] == 0 && customBytes[131] == 1 &&
          ReadInt32(customBytes, 130 + 19 * 17 + 5 + 8) == 1019,
        $"TUserItemProperty preserves its ShortString[128], color, and 20 properties; " +
        $"equal={CustomPropertyEqual(customBack, custom)}, length={customBytes[0]}, " +
        $"color={customBytes[129]}, first={customBytes[130]}/{customBytes[131]}, " +
        $"last={ReadInt32(customBytes, 130 + 19 * 17 + 5 + 8)}");

    TUserItemFrom origin = CreateOrigin();
    (byte[] originBytes, TUserItemFrom originBack) = RoundTrip(origin);
    Check(OriginEqual(originBack, origin) && originBytes[0] == (byte)TItemFormType.CaptureMonster &&
          originBytes[1] == 3 && originBytes[32] == 7 && originBytes[73] == 5 &&
          BitConverter.Int64BitsToDouble(ReadInt64(originBytes, 88)) == 45123.5,
        "TUserItemFrom preserves one-byte enum, three ShortStrings, and packed TDateTime");

    TStdItem standard = CreateStandardItem();
    (byte[] standardBytes, TStdItem standardBack) = RoundTrip(standard);
    Check(StandardEqual(standardBack, standard), "TStdItem round-trips every packed field");
    Check(standardBytes[0] == 5 && standardBytes[61] == 6 &&
          ReadUInt16(standardBytes, 123) == 0x1234 &&
          ReadInt32(standardBytes, 128) == int.MinValue &&
          ReadUInt16(standardBytes, 200) == 0xBEEF && standardBytes[202] == 0x7F &&
          ReadInt32(standardBytes, 203) == 0x01020304 &&
          ReadUInt16(standardBytes, 235) == 0x1111 &&
          ReadUInt16(standardBytes, 283) == 0x9999 &&
          ReadInt32(standardBytes, 285) == int.MinValue &&
          ReadInt32(standardBytes, 289) == int.MaxValue &&
          ReadInt16(standardBytes, 293) == -2 && standardBytes[298] == 1 &&
          ReadUInt16(standardBytes, 293 + 12) == 0xCAFE &&
          ReadInt64(standardBytes, 321) == 0x0102030405060708L,
        "TStdItem raw bytes pin unaligned scalar fields, 25 elements, effects, and Int64");

    TUserItem item = CreateUserItem();
    (byte[] itemBytes, TUserItem itemBack) = RoundTrip(item);
    Check(UserItemEqual(itemBack, item), "TUserItem round-trips all scalar and nested array fields");
    Check(ReadInt32(itemBytes, 0) == 0x12345678 && ReadUInt16(itemBytes, 4) == 0xABCD &&
          itemBytes[6] == 8 && ReadUInt16(itemBytes, 67) == 0x1234 &&
          ReadUInt16(itemBytes, 69) == 0x5678 && ReadInt32(itemBytes, 71) == -7 &&
          ReadInt32(itemBytes, 123) == 6 && ReadUInt32(itemBytes, 127) == 0x89ABCDEF &&
          itemBytes[131] == 0x7E && itemBytes[132] == 1 &&
          ReadInt32(itemBytes, 133) == int.MinValue && itemBytes[137] == 0x5A &&
          ReadUInt16(itemBytes, 138) == 0x1000 && ReadUInt16(itemBytes, 196) == 0x101D &&
          itemBytes[198] == 0x6B && itemBytes[199] == 1 && itemBytes[200] == 0x3C &&
          ReadUInt16(itemBytes, 201) == 0xBEEF && itemBytes[203] == 8 &&
          ReadUInt16(itemBytes, 204) == 0x2000 && ReadUInt16(itemBytes, 234) == 8 &&
          itemBytes[236] == 0 && itemBytes[237] == 0x10 && itemBytes[236 + 10] == 2 &&
          itemBytes[236 + 42] == 1 && itemBytes[236 + 42 + 1] == 0x11 &&
          itemBytes[236 + 42 + 10] == 2 &&
          itemBytes[236 + 42 + 41] == 0 &&
          itemBytes[320] == 4 && itemBytes[449] == 0x7F &&
          ReadInt32(itemBytes, 450 + 19 * 17 + 5 + 8) == 1019 &&
          itemBytes[790] == (byte)TItemFormType.CaptureMonster &&
          itemBytes[791] == 3 && itemBytes[822] == 7 && itemBytes[863] == 5 &&
          BitConverter.Int64BitsToDouble(ReadInt64(itemBytes, 878)) == 45123.5 &&
          ReadUInt16(itemBytes, 886) == 0x1111 && ReadUInt16(itemBytes, 888) == 0x2222 &&
          ReadUInt16(itemBytes, 890) == 0x3333 && ReadUInt16(itemBytes, 892) == 0x4444 &&
          ReadUInt16(itemBytes, 894) == 0x5555 &&
          itemBytes[896] == 0 && itemBytes[915] == 19 &&
          ReadInt32(itemBytes, 916) == -10 && ReadInt32(itemBytes, 952) == -1 &&
          itemBytes[956] == 4 && itemBytes[977] == 5 &&
          itemBytes[998 - 1] == 0,
        "TUserItem raw bytes pin every boundary between scalar, nested, and ShortString fields");
}

static void CheckCloneIsolation()
{
    TStdItem standard = CreateStandardItem();
    TStdItem standardClone = standard.Clone();
    Check(!ReferenceEquals(standard.Name, standardClone.Name) &&
          !ReferenceEquals(standard.DBName, standardClone.DBName) &&
          !ReferenceEquals(standard.Elements, standardClone.Elements) &&
          StandardEqual(standardClone, standard),
        "TStdItem.Clone copies all three managed arrays");
    standard.Name![0] = 99;
    standard.DBName![0] = 98;
    standard.Elements![0] = 0x7777;
    Check(standardClone.Name![0] == 5 && standardClone.DBName![0] == 6 &&
          standardClone.Elements![0] == 0x1111,
        "TStdItem.Clone isolates source mutations");

    TUserItem item = CreateUserItem();
    TUserItem clone = item.Clone();
    TUserItem snapshot = item.Clone();
    Check(!ReferenceEquals(item.Name, clone.Name) &&
          !ReferenceEquals(item.btValue, clone.btValue) &&
          !ReferenceEquals(item.btNewValue, clone.btNewValue) &&
          !ReferenceEquals(item.Flutes, clone.Flutes) &&
          !ReferenceEquals(item.Progress, clone.Progress) &&
          !ReferenceEquals(item.Progress![0].Name, clone.Progress![0].Name) &&
          !ReferenceEquals(item.CustomProperty.Text, clone.CustomProperty.Text) &&
          !ReferenceEquals(item.CustomProperty.Properties, clone.CustomProperty.Properties) &&
          !ReferenceEquals(item.CustomProperty.Properties![0].Values, clone.CustomProperty.Properties![0].Values) &&
          !ReferenceEquals(item.ItemFrom.MapName, clone.ItemFrom.MapName) &&
          !ReferenceEquals(item.ItemFrom.MonsterName, clone.ItemFrom.MonsterName) &&
          !ReferenceEquals(item.ItemFrom.MakerName, clone.ItemFrom.MakerName) &&
          !ReferenceEquals(item.btAddDataByte, clone.btAddDataByte) &&
          !ReferenceEquals(item.nAddDataInt, clone.nAddDataInt) &&
          !ReferenceEquals(item.sAddDataText, clone.sAddDataText) &&
          UserItemEqual(clone, item),
        "TUserItem.Clone isolates every direct and nested managed array");

    item.Name![0] = 99;
    item.btValue![0] = 999;
    item.btNewValue![0] = 999;
    item.Flutes![0].GemIndex = 999;
    item.Progress![0].Name![0] = 99;
    item.CustomProperty.Text![0] = 99;
    item.CustomProperty.Properties![0].Values![0] = 999;
    item.ItemFrom.MapName![0] = 99;
    item.ItemFrom.MonsterName![0] = 99;
    item.ItemFrom.MakerName![0] = 99;
    item.btAddDataByte![0] = 99;
    item.nAddDataInt![0] = 999;
    item.sAddDataText![0] = 99;
    Check(UserItemEqual(clone, snapshot), "TUserItem.Clone stays unchanged after every source array is mutated");

    TCustomProperty property = CreateCustomProperty().Properties![0];
    TCustomProperty propertyClone = property.Clone();
    Check(!ReferenceEquals(property.Values, propertyClone.Values) &&
          propertyClone.Values.SequenceEqual(property.Values),
        "TCustomProperty.Clone isolates Values");
    property.Values![0] = 999;
    Check(propertyClone.Values![0] == 0, "TCustomProperty.Clone survives source mutation");

    TUserItemProgress progress = CreateProgress(1);
    TUserItemProgress progressClone = progress.Clone();
    Check(!ReferenceEquals(progress.Name, progressClone.Name) && ProgressEqual(progressClone, progress),
        "TUserItemProgress.Clone isolates Name");
    progress.Name![0] = 99;
    Check(progressClone.Name![0] == 2, "TUserItemProgress.Clone survives source mutation");

    TUserItemProperty custom = CreateCustomProperty();
    TUserItemProperty customClone = custom.Clone();
    Check(!ReferenceEquals(custom.Properties![0].Values, customClone.Properties![0].Values) &&
          CustomPropertyEqual(customClone, custom),
        "TUserItemProperty.Clone clones both the property array and each Values array");
    custom.Properties![0].Values![0] = 999;
    Check(customClone.Properties![0].Values![0] == 0, "nested custom-property clone is isolated");

    TUserItemFrom origin = CreateOrigin();
    TUserItemFrom originClone = origin.Clone();
    Check(!ReferenceEquals(origin.MapName, originClone.MapName) &&
          !ReferenceEquals(origin.MonsterName, originClone.MonsterName) &&
          !ReferenceEquals(origin.MakerName, originClone.MakerName) &&
          OriginEqual(originClone, origin),
        "TUserItemFrom.Clone copies all three origin strings");

    TUserItem wrapperSource = CreateUserItem();
    var userWrapper = new PTUserItem(wrapperSource);
    TUserItem wrapperSnapshot = userWrapper.Value.Clone();
    Check(!ReferenceEquals(userWrapper.Value.Name, wrapperSource.Name) &&
          !ReferenceEquals(userWrapper.Value.CustomProperty.Properties![0].Values,
              wrapperSource.CustomProperty.Properties![0].Values),
        "PTUserItem snapshots managed arrays instead of sharing them with the value argument");
    wrapperSource.btValue![0] = 777;
    wrapperSource.Progress![0].Name![0] = 77;
    wrapperSource.sAddDataText![0] = 77;
    Check(UserItemEqual(userWrapper.Value, wrapperSnapshot),
        "PTUserItem hides source array mutations from its stored value");

    TStdItem standardSource = CreateStandardItem();
    var standardWrapper = new PTStdItem(standardSource);
    Check(!ReferenceEquals(standardWrapper.Value.Name, standardSource.Name) &&
          !ReferenceEquals(standardWrapper.Value.Elements, standardSource.Elements),
        "PTStdItem snapshots managed arrays instead of sharing them with the value argument");
    standardSource.Name![0] = 88;
    standardSource.Elements![0] = 0x8888;
    Check(standardWrapper.Value.Name![0] == 5 && standardWrapper.Value.Elements![0] == 0x1111,
        "PTStdItem hides source array mutations from its stored value");

    TUserItem empty = default;
    TStdItem emptyStandard = default;
    Check(empty.Clone().Name is null && emptyStandard.Clone().Name is null,
        "Clone preserves unallocated null arrays without inventing payloads");
}

static void CheckAddDataTextSlots()
{
    Encoding ascii = Encoding.ASCII;
    TUserItem item = default;
    Check(item.GetAddDataText(0, ascii) == string.Empty &&
          item.GetAddDataText(1, ascii) == string.Empty,
        "unallocated add-data slots read as empty Delphi ShortStrings");

    item.SetAddDataText(0, "LEFT", ascii);
    item.SetAddDataText(1, "RIGHT", ascii);
    Check(item.sAddDataText is { Length: 42 } &&
          item.sAddDataText[0] == 4 && ascii.GetString(item.sAddDataText, 1, 4) == "LEFT" &&
          item.sAddDataText[21] == 5 && ascii.GetString(item.sAddDataText, 22, 5) == "RIGHT",
        "SetAddDataText addresses independent 21-byte slots at indices zero and one");
    Check(item.GetAddDataText(0, ascii) == "LEFT" && item.GetAddDataText(1, ascii) == "RIGHT",
        "GetAddDataText reads the bounded two-slot array");

    item.SetAddDataText(0, new string('x', 25), ascii);
    Check(item.sAddDataText![0] == 20 &&
          item.sAddDataText.AsSpan(1, 20).IndexOfAnyExcept((byte)'x') < 0 &&
          item.sAddDataText[21] == 5 &&
          item.GetAddDataText(1, ascii) == "RIGHT",
        "slot zero truncates to ShortString[20] without touching slot one");

    item.SetAddDataText(0, null, ascii);
    Check(item.GetAddDataText(0, ascii) == string.Empty &&
          item.sAddDataText!.AsSpan(0, 21).IndexOfAnyExcept((byte)0) < 0 &&
          item.sAddDataText[21] == 5,
        "clearing one slot zeroes only its 21 bytes");

    Throws<ArgumentOutOfRangeException>(() => item.GetAddDataText(-1, ascii),
        "GetAddDataText rejects index -1");
    Throws<ArgumentOutOfRangeException>(() => item.GetAddDataText(2, ascii),
        "GetAddDataText rejects index 2");
    Throws<ArgumentOutOfRangeException>(() => item.SetAddDataText(-1, "x", ascii),
        "SetAddDataText rejects index -1");
    Throws<ArgumentOutOfRangeException>(() => item.SetAddDataText(2, "x", ascii),
        "SetAddDataText rejects index 2");
    Throws<ArgumentNullException>(() => item.GetAddDataText(0, null!),
        "GetAddDataText rejects null encoding");
    Throws<ArgumentNullException>(() => item.SetAddDataText(0, "x", null!),
        "SetAddDataText rejects null encoding");

    TUserItem malformed = default;
    malformed.sAddDataText = new byte[41];
    Throws<InvalidOperationException>(() => malformed.GetAddDataText(0, ascii),
        "GetAddDataText rejects a non-42-byte backing array");
    Throws<InvalidOperationException>(() => malformed.SetAddDataText(0, "x", ascii),
        "SetAddDataText rejects a non-42-byte backing array");
}

static TStdItem CreateStandardItem()
{
    Encoding ascii = Encoding.ASCII;
    var item = new TStdItem
    {
        Name = new byte[61],
        DBName = new byte[61],
        StdMode = 0xFE,
        Shape = 0x1234,
        Weight = 0x7F,
        AniCount = 0x2345,
        Source = int.MinValue,
        Reserved = 0x11,
        NeedIdentify = 0x22,
        Looks = 0x3456,
        DuraMax = 0x4567,
        Reserved1 = 0x5678,
        HP = -1,
        MP = 2,
        AC1 = -3,
        AC2 = 4,
        MAC1 = -5,
        MAC2 = 6,
        DC1 = -7,
        DC2 = 8,
        MC1 = -9,
        MC2 = 10,
        SC1 = -11,
        SC2 = 12,
        Need = 13,
        NeedLevel = 14,
        Price = int.MaxValue,
        OverLap = 0xBEEF,
        Color = 0x7F,
        Stock = 0x01020304,
        Light = -2,
        Horse = 3,
        Expand1 = 11,
        Expand2 = 22,
        Expand3 = 33,
        Expand4 = 44,
        Expand5 = 55,
        Elements = new ushort[25],
        InsuranceCurrency = int.MinValue,
        InsuranceGold = int.MaxValue,
        BagEffect = new TStdItemEffect
        {
            FileIndex = -2,
            ImageStart = 0x1234,
            ImageCount = 0x7F,
            IsDrawCenter = true,
            IsDrawNoBlend = false,
            IsDrawBelow = true,
            OffsetX = -3,
            OffsetY = 4,
            Time = 0xCAFE
        },
        BodyEffect = new TStdItemEffect
        {
            FileIndex = 2,
            ImageStart = 0x4321,
            ImageCount = 1,
            IsDrawCenter = false,
            IsDrawNoBlend = true,
            IsDrawBelow = false,
            OffsetX = 5,
            OffsetY = -6,
            Time = 0xBEEF
        },
        Effect = 0x0102030405060708L
    };
    GrobalShortString.Write("SWORD", item.Name, ascii);
    GrobalShortString.Write("DBNAME", item.DBName, ascii);
    item.Elements[0] = 0x1111;
    for (int i = 1; i < item.Elements.Length - 1; i++) item.Elements[i] = (ushort)(i + 1);
    item.Elements[24] = 0x9999;
    return item;
}

static TUserItem CreateUserItem()
{
    Encoding ascii = Encoding.ASCII;
    var item = new TUserItem
    {
        MakeIndex = 0x12345678,
        wIndex = 0xABCD,
        Name = new byte[61],
        Dura = 0x1234,
        DuraMax = 0x5678,
        btValue = new int[14],
        dwHeroM2DressEffect = 0x89ABCDEF,
        btUpgradeCount = 0x7E,
        boStartTime = true,
        nLimitTime = int.MinValue,
        btHeroM2Light = 0x5A,
        btNewValue = new ushort[30],
        btColor = 0x6B,
        boIsBind = true,
        btBindOption = 0x3C,
        wEffect = 0xBEEF,
        btFluteCount = 8,
        Flutes = new TFluteInfo[8],
        Progress = new TUserItemProgress[2],
        CustomProperty = new TUserItemProperty
        {
            Text = new byte[129],
            TextColor = 0x7F,
            Properties = Enumerable.Range(0, 20)
                .Select(index => new TCustomProperty
                {
                    Color = (byte)index,
                    BindType = (byte)(index + 1),
                    ShowFlag = (byte)(index + 2),
                    Percent = (byte)(index + 3),
                    HintModule = (byte)(index + 4),
                    Values = [index, -index, 1000 + index]
                })
                .ToArray()
        },
        ItemFrom = CreateOrigin(),
        wInsuranceCount = 0x1111,
        wNewLooks = 0x2222,
        wNewShape = 0x3333,
        wNewExpand3 = 0x4444,
        wNewExpand4 = 0x5555,
        btAddDataByte = new byte[20],
        nAddDataInt = new int[10]
    };
    GrobalShortString.Write("USERITEM", item.Name, ascii);
    for (int i = 0; i < item.btValue.Length; i++) item.btValue[i] = i - 7;
    for (int i = 0; i < item.btNewValue.Length; i++) item.btNewValue[i] = (ushort)(0x1000 + i);
    for (int i = 0; i < item.Flutes.Length; i++)
        item.Flutes[i] = new TFluteInfo { GemIndex = (ushort)(0x2000 + i), GemCount = (ushort)(i + 1) };
    item.Progress[0] = CreateProgress(0);
    item.Progress[1] = CreateProgress(1);
    GrobalShortString.Write("PROP", item.CustomProperty.Text, ascii);
    for (int i = 0; i < item.btAddDataByte.Length; i++) item.btAddDataByte[i] = (byte)i;
    for (int i = 0; i < item.nAddDataInt.Length; i++) item.nAddDataInt[i] = i - 10;
    item.SetAddDataText(0, "LEFT", ascii);
    item.SetAddDataText(1, "RIGHT", ascii);
    return item;
}

static TUserItemProgress CreateProgress(int index)
{
    Encoding ascii = Encoding.ASCII;
    var progress = new TUserItemProgress
    {
        Open = index == 1,
        NameColor = (byte)(0x10 + index),
        Count = (byte)(1 + index),
        ShowType = (byte)(2 + index),
        Max = (ushort)(0x3000 + index),
        Value = (ushort)(0x4000 + index),
        Level = (ushort)(0x5000 + index),
        Name = new byte[32]
    };
    GrobalShortString.Write(index == 0 ? "P0" : "P1", progress.Name, ascii);
    return progress;
}

static TUserItemProperty CreateCustomProperty()
{
    Encoding ascii = Encoding.ASCII;
    var custom = new TUserItemProperty
    {
        Text = new byte[129],
        TextColor = 0x7F,
        Properties = Enumerable.Range(0, 20)
            .Select(index => new TCustomProperty
            {
                Color = (byte)index,
                BindType = (byte)(index + 1),
                ShowFlag = (byte)(index + 2),
                Percent = (byte)(index + 3),
                HintModule = (byte)(index + 4),
                Values = [index, -index, 1000 + index]
            })
            .ToArray()
    };
    GrobalShortString.Write("PROP", custom.Text, ascii);
    return custom;
}

static TUserItemFrom CreateOrigin()
{
    Encoding ascii = Encoding.ASCII;
    var origin = new TUserItemFrom
    {
        ItemForm = TItemFormType.CaptureMonster,
        MapName = new byte[31],
        MonsterName = new byte[41],
        MakerName = new byte[15],
        DateTime = 45123.5
    };
    GrobalShortString.Write("MAP", origin.MapName, ascii);
    GrobalShortString.Write("MONSTER", origin.MonsterName, ascii);
    GrobalShortString.Write("MAKER", origin.MakerName, ascii);
    return origin;
}

static bool StandardEqual(TStdItem left, TStdItem right) =>
    left.StdMode == right.StdMode &&
    left.Shape == right.Shape &&
    left.Weight == right.Weight &&
    left.AniCount == right.AniCount &&
    left.Source == right.Source &&
    left.Reserved == right.Reserved &&
    left.NeedIdentify == right.NeedIdentify &&
    left.Looks == right.Looks &&
    left.DuraMax == right.DuraMax &&
    left.Reserved1 == right.Reserved1 &&
    left.HP == right.HP &&
    left.MP == right.MP &&
    left.AC1 == right.AC1 &&
    left.AC2 == right.AC2 &&
    left.MAC1 == right.MAC1 &&
    left.MAC2 == right.MAC2 &&
    left.DC1 == right.DC1 &&
    left.DC2 == right.DC2 &&
    left.MC1 == right.MC1 &&
    left.MC2 == right.MC2 &&
    left.SC1 == right.SC1 &&
    left.SC2 == right.SC2 &&
    left.Need == right.Need &&
    left.NeedLevel == right.NeedLevel &&
    left.Price == right.Price &&
    left.OverLap == right.OverLap &&
    left.Color == right.Color &&
    left.Stock == right.Stock &&
    left.Light == right.Light &&
    left.Horse == right.Horse &&
    left.Expand1 == right.Expand1 &&
    left.Expand2 == right.Expand2 &&
    left.Expand3 == right.Expand3 &&
    left.Expand4 == right.Expand4 &&
    left.Expand5 == right.Expand5 &&
    left.InsuranceCurrency == right.InsuranceCurrency &&
    left.InsuranceGold == right.InsuranceGold &&
    left.BagEffect.Equals(right.BagEffect) &&
    left.BodyEffect.Equals(right.BodyEffect) &&
    left.Effect == right.Effect &&
    BytesEqual(left.Name, right.Name) &&
    BytesEqual(left.DBName, right.DBName) &&
    left.Elements is not null && right.Elements is not null &&
    left.Elements.SequenceEqual(right.Elements);

static bool UserItemEqual(TUserItem left, TUserItem right) =>
    left.MakeIndex == right.MakeIndex &&
    left.wIndex == right.wIndex &&
    left.Dura == right.Dura &&
    left.DuraMax == right.DuraMax &&
    left.dwHeroM2DressEffect == right.dwHeroM2DressEffect &&
    left.btUpgradeCount == right.btUpgradeCount &&
    left.boStartTime == right.boStartTime &&
    left.nLimitTime == right.nLimitTime &&
    left.btHeroM2Light == right.btHeroM2Light &&
    left.btColor == right.btColor &&
    left.boIsBind == right.boIsBind &&
    left.btBindOption == right.btBindOption &&
    left.wEffect == right.wEffect &&
    left.btFluteCount == right.btFluteCount &&
    left.wInsuranceCount == right.wInsuranceCount &&
    left.wNewLooks == right.wNewLooks &&
    left.wNewShape == right.wNewShape &&
    left.wNewExpand3 == right.wNewExpand3 &&
    left.wNewExpand4 == right.wNewExpand4 &&
    BytesEqual(left.Name, right.Name) &&
    IntsEqual(left.btValue, right.btValue) &&
    WordsEqual(left.btNewValue, right.btNewValue) &&
    left.Flutes is not null && right.Flutes is not null && left.Flutes.SequenceEqual(right.Flutes) &&
    left.Progress is not null && right.Progress is not null &&
    left.Progress.Length == right.Progress.Length &&
    left.Progress.Zip(right.Progress).All(pair => ProgressEqual(pair.First, pair.Second)) &&
    CustomPropertyEqual(left.CustomProperty, right.CustomProperty) &&
    OriginEqual(left.ItemFrom, right.ItemFrom) &&
    BytesEqual(left.btAddDataByte, right.btAddDataByte) &&
    IntsEqual(left.nAddDataInt, right.nAddDataInt) &&
    BytesEqual(left.sAddDataText, right.sAddDataText);

static bool ProgressEqual(TUserItemProgress left, TUserItemProgress right) =>
    left.Open == right.Open &&
    left.NameColor == right.NameColor &&
    left.Count == right.Count &&
    left.ShowType == right.ShowType &&
    left.Max == right.Max &&
    left.Value == right.Value &&
    left.Level == right.Level &&
    BytesEqual(left.Name, right.Name);

static bool CustomPropertyEqual(TUserItemProperty left, TUserItemProperty right) =>
    left.TextColor == right.TextColor &&
    BytesEqual(left.Text, right.Text) &&
    left.Properties is not null && right.Properties is not null &&
    left.Properties.Length == right.Properties.Length &&
    left.Properties.Zip(right.Properties).All(pair => PropertyEqual(pair.First, pair.Second));

static bool PropertyEqual(TCustomProperty left, TCustomProperty right) =>
    left.Color == right.Color &&
    left.BindType == right.BindType &&
    left.ShowFlag == right.ShowFlag &&
    left.Percent == right.Percent &&
    left.HintModule == right.HintModule &&
    IntsEqual(left.Values, right.Values);

static bool OriginEqual(TUserItemFrom left, TUserItemFrom right) =>
    left.ItemForm == right.ItemForm &&
    BytesEqual(left.MapName, right.MapName) &&
    BytesEqual(left.MonsterName, right.MonsterName) &&
    BytesEqual(left.MakerName, right.MakerName) &&
    left.DateTime == right.DateTime;

static bool BytesEqual(byte[]? left, byte[]? right) =>
    left is null ? right is null : right is not null && left.SequenceEqual(right);

static bool IntsEqual(int[]? left, int[]? right) =>
    left is null ? right is null : right is not null && left.SequenceEqual(right);

static bool WordsEqual(ushort[]? left, ushort[]? right) =>
    left is null ? right is null : right is not null && left.SequenceEqual(right);

static (byte[] Bytes, T Value) RoundTrip<T>(T value) where T : struct
{
    int size = Marshal.SizeOf<T>();
    IntPtr pointer = Marshal.AllocHGlobal(size);
    try
    {
        Marshal.StructureToPtr(value, pointer, false);
        byte[] bytes = new byte[size];
        Marshal.Copy(pointer, bytes, 0, size);
        T result = Marshal.PtrToStructure<T>(pointer)!;
        return (bytes, result);
    }
    finally
    {
        Marshal.FreeHGlobal(pointer);
    }
}

static byte[] SerializeWithPrefill<T>(T value, byte fill) where T : struct
{
    int size = Marshal.SizeOf<T>();
    IntPtr pointer = Marshal.AllocHGlobal(size);
    try
    {
        byte[] bytes = new byte[size];
        bytes.AsSpan().Fill(fill);
        Marshal.Copy(bytes, 0, pointer, size);
        Marshal.StructureToPtr(value, pointer, false);
        Marshal.Copy(pointer, bytes, 0, size);
        return bytes;
    }
    finally
    {
        Marshal.FreeHGlobal(pointer);
    }
}

static T Deserialize<T>(byte[] bytes) where T : struct
{
    Check(bytes.Length == Marshal.SizeOf<T>(), $"{typeof(T).Name} serialized length");
    IntPtr pointer = Marshal.AllocHGlobal(bytes.Length);
    try
    {
        Marshal.Copy(bytes, 0, pointer, bytes.Length);
        return Marshal.PtrToStructure<T>(pointer)!;
    }
    finally
    {
        Marshal.FreeHGlobal(pointer);
    }
}

static short ReadInt16(byte[] bytes, int offset) =>
    BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(offset, sizeof(short)));

static ushort ReadUInt16(byte[] bytes, int offset) =>
    BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset, sizeof(ushort)));

static int ReadInt32(byte[] bytes, int offset) =>
    BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, sizeof(int)));

static uint ReadUInt32(byte[] bytes, int offset) =>
    BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, sizeof(uint)));

static long ReadInt64(byte[] bytes, int offset) =>
    BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(offset, sizeof(long)));

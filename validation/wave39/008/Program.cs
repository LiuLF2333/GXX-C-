using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

int checks = 0;
CultureInfo fixedCulture = CreateFixedCulture();
string tempRoot = Path.Combine(Path.GetTempPath(),
    "wave39-008-castle-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempRoot);
try
{
    CheckSourceAnchors();
    CheckDateAndConfigParsing(fixedCulture);
    CheckConfigSavingAndFailureGates(fixedCulture);
    CheckAttackerParsingAndFormatting(fixedCulture);
    CheckEncodingAndNewlines(fixedCulture);
    CheckRepositoryRoundTrip(Path.Combine(tempRoot, "roundtrip"), fixedCulture);
    CheckRepositoryLoadFailures(Path.Combine(tempRoot, "loads"), fixedCulture);
    CheckRepositoryAtomicSaves(Path.Combine(tempRoot, "atomic"), fixedCulture);
    CheckUserCastleIntegration(Path.Combine(tempRoot, "integration"), fixedCulture);
    CheckUserCastleConfigFailureApplication(Path.Combine(tempRoot, "config-failures"), fixedCulture);
    Check(EnumerateTempFiles(tempRoot).Count == 0,
        "atomic writers leave no temporary files behind");
}
finally
{
    if (Directory.Exists(tempRoot))
        Directory.Delete(tempRoot, recursive: true);
}

Console.WriteLine($"Wave 39 / 008 Castle file persistence checks passed ({checks} checks).");

void Check(bool condition, string message)
{
    checks++;
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

void Equal<T>(T expected, T actual, string message)
{
    checks++;
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException(
            $"FAILED: {message}; expected <{expected}>, got <{actual}>");
}

void LinesEqual(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    checks++;
    string[] expectedArray = expected.ToArray();
    string[] actualArray = actual.ToArray();
    if (!expectedArray.SequenceEqual(actualArray))
        throw new InvalidOperationException(
            $"FAILED: {message}; expected [{string.Join("|", expectedArray)}], " +
            $"got [{string.Join("|", actualArray)}]");
}

void ContainsText(string text, string expected, string message)
{
    checks++;
    if (!text.Contains(expected, StringComparison.Ordinal))
        throw new InvalidOperationException($"FAILED: {message}; missing <{expected}>");
}

TException ExpectThrows<TException>(Action action, string message)
    where TException : Exception
{
    checks++;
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
            $"FAILED: {message}; expected {typeof(TException).Name}, " +
            $"got {exception.GetType().Name}: {exception.Message}", exception);
    }
    throw new InvalidOperationException($"FAILED: {message}; no exception was thrown");
}

void CheckSourceAnchors()
{
    string castlePas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Castle.pas"));
    string hutilPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HUtil32.pas"));
    string iniPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "IniFilesEx.pas"));
    string stringListPas = File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "StringListHelper.pas"));

    ContainsText(castlePas, "tmpDataStr := CastleConf.ReadString('Setup', 'ChangeDate', '');",
        "Delphi reads ChangeDate through TIniFile");
    ContainsText(castlePas, "if AnsiContainsText(tmpDataStr, '-') then",
        "Delphi branches date loading on the hyphen test");
    ContainsText(castlePas, "m_ChangeDate := CastleConf.ReadDateTime('Setup', 'ChangeDate', Now)",
        "Delphi hyphen dates use ReadDateTime with Now as default");
    ContainsText(castlePas, "m_ChangeDate := StrToDateTime(tmpDataStr.Replace('/', '-'));",
        "Delphi slash dates use the strict slash-to-hyphen StrToDateTime path");
    ContainsText(castlePas, "m_WarDate := CastleConf.ReadDateTime('Setup', 'WarDate', Now)",
        "Delphi WarDate uses the tolerant hyphen branch");
    ContainsText(castlePas, "m_IncomeToday := StrToDateTime(tmpDataStr.Replace('/', '-'));",
        "Delphi IncomeToday uses the strict slash-to-hyphen branch");
    ContainsText(castlePas, "m_nTotalGold := CastleConf.ReadInteger('Setup', 'TotalGold', 0);",
        "Delphi reads TotalGold through TIniFile.ReadInteger");
    ContainsText(castlePas, "m_nTodayIncome := CastleConf.ReadInteger('Setup', 'TodayIncome', 0);",
        "Delphi reads TodayIncome through TIniFile.ReadInteger");
    ContainsText(castlePas, "sMapList := CastleConf.ReadString('Defense', 'CastleMapList', '');",
        "Delphi reads CastleMapList from Defense");
    ContainsText(castlePas, "CompareText(m_EnvirList.Strings[I], m_EnvirList.Strings[II]) = 0",
        "Delphi removes earlier duplicate map names case-insensitively");
    ContainsText(castlePas, "m_sPalaceMap := CastleConf.ReadString('Defense', 'CastlePlaceMap', m_sPalaceMap);",
        "Delphi keeps the CastlePlaceMap spelling");
    ContainsText(castlePas, "if m_MainDoor.nHP <= 0 then",
        "Delphi resets non-positive MainDoor HP to 2000");
    ContainsText(castlePas, "if m_LeftWall.nHP <= 0 then",
        "Delphi resets non-positive LeftWall HP to 2000");
    ContainsText(castlePas, "CastleConf.WriteDateTime('Setup', 'ChangeDate', m_ChangeDate);",
        "Delphi writes ChangeDate with WriteDateTime");
    ContainsText(castlePas, "if m_nTotalGold <> 0 then",
        "Delphi skips writing zero TotalGold");
    ContainsText(castlePas, "sMapList := sMapList + m_EnvirList.Strings[I] + ',';",
        "Delphi appends a trailing comma after each map");
    ContainsText(castlePas, "if m_MainDoor.BaseObj <> nil then",
        "Delphi gates MainDoorOpen and MainDoorHP on a live BaseObj");
    ContainsText(castlePas, "CastleConf.WriteBool('Defense', 'MainDoorOpen', m_MainDoor.nStatus);",
        "Delphi writes MainDoorOpen only inside the live-object gate");
    ContainsText(castlePas, "CastleConf.WriteInteger('Defense', 'Archer_' + IntToStr(I + 1) + '_HP', 0);",
        "Delphi writes zero archer HP when no live BaseObj exists");
    ContainsText(castlePas, "LoadList.LoadFromFile(sFileName);",
        "Delphi loads AttackSabukWall.txt through TStringList");
    ContainsText(castlePas, "s20 := GetValidStr3(sData, sGuildName, [' ', #9]);",
        "Delphi splits attacker guild names on spaces and tabs");
    ContainsText(castlePas, "ArrestStringEx(s20, '\"', '\"', s20);",
        "Delphi extracts the first double-quoted attacker date");
    ContainsText(castlePas, "AttackerInfo.AttackDate := StrToDate(s20);",
        "Delphi parses attacker dates with StrToDate");
    ContainsText(castlePas, "AttackerInfo.AttackDate := Now();",
        "Delphi falls back to Now for an invalid attacker date");
    ContainsText(castlePas,
        "LoadList.Add(AttackerInfo.sGuildName + '       \"' + DateToStr(AttackerInfo.AttackDate) + '\"');",
        "Delphi writes seven spaces and a quoted DateToStr value per attacker");
    ContainsText(castlePas, "LoadList.SaveToFile(sFileName);",
        "Delphi saves the attacker list through TStringList.SaveToFile");
    ContainsText(hutilPas, "function GetValidStr3(Str: string; var Dest: string; const Divider: array of Char): string;",
        "HUtil32 defines GetValidStr3");
    ContainsText(hutilPas,
        "function ArrestStringEx(const Source: WideString; const SearchStart, SearchEnd: WideChar; var ArrestStr: string): WideString;",
        "HUtil32 defines ArrestStringEx");
    ContainsText(iniPas,
        "if (Length(IntStr) > 2) and (IntStr[1] = '0') and",
        "IniFilesEx converts 0x prefixes before StrToIntDef");
    ContainsText(iniPas, "Result := StrToIntDef(IntStr, Default);",
        "IniFilesEx reads integers through StrToIntDef");
    ContainsText(iniPas, "Result := ReadInteger(Section, Ident, Ord(Default)) <> 0;",
        "IniFilesEx reads booleans as nonzero integers");
    ContainsText(iniPas, "WriteString(Section, Name, DateTimeToStr(Value));",
        "IniFilesEx writes DateTime values through DateTimeToStr");
    ContainsText(iniPas, "WriteString(Section, Ident, Values[Value]);",
        "IniFilesEx writes booleans as 0 or 1 strings");
    ContainsText(stringListPas,
        "Size := TEncoding.GetBufferEncoding(Buffer, Encoding, DefaultEncoding);",
        "StringListHelper selects a BOM/UTF-8/fallback encoding");
    ContainsText(stringListPas,
        "SetTextStr(Encoding.GetString(Buffer, Size, Length(Buffer) - Size));",
        "StringListHelper decodes the remaining buffer through the selected encoding");

    int saveIndex = castlePas.IndexOf("procedure TUserCastle.Save;", StringComparison.Ordinal);
    int configSaveIndex = saveIndex < 0
        ? -1
        : castlePas.IndexOf("SaveConfigFile();", saveIndex, StringComparison.Ordinal);
    int attackerSaveIndex = configSaveIndex < 0
        ? -1
        : castlePas.IndexOf("SaveAttackSabukWall();", configSaveIndex, StringComparison.Ordinal);
    Check(saveIndex >= 0 && configSaveIndex > saveIndex && attackerSaveIndex > configSaveIndex,
        "TUserCastle.Save writes SabukW.txt before AttackSabukWall.txt");
}

void CheckDateAndConfigParsing(CultureInfo culture)
{
    var options = new CastleFileOptions
    {
        Culture = culture,
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        NewLine = "\r\n",
        Now = static () => new DateTime(2026, 7, 8, 9, 10, 11)
    };
    var now = new DateTime(2026, 7, 8, 9, 10, 11);

    string fullConfig = """
[Setup]
ChangeDate=2026-12-15 13:45:00
WarDate=2026-12-16 00:00:00
IncomeToday=2026-12-15
CastleName=FullCastle
OwnGuild=FullGuild
TotalGold=123456
TodayIncome=789
[Defense]
CastleMapList=map1,MAP1,map2,map2,map3,
CastleMap=3
CastleHomeMap=home
CastleHomeX=644
CastleHomeY=290
CastleWarRangeX=100
CastleWarRangeY=101
CastlePlaceMap=0150
CastleSecretMap=D701
CastlePalaceDoorX=632
CastlePalaceDoorY=275
MainDoorX=670
MainDoorY=331
MainDoorName=Gate
MainDoorOpen=0
MainDoorHP=0
LeftWallX=620
LeftWallY=279
LeftWallName=Left
LeftWallHP=-5
CenterWallX=627
CenterWallY=278
CenterWallName=Center
CenterWallHP=-1
RightWallX=634
RightWallY=271
RightWallName=Right
RightWallHP=1
Archer_1_X=10
Archer_1_Y=20
Archer_1_Name=ArcherOne
Archer_1_HP=-5
Archer_2_X=11
Archer_2_Y=21
Archer_2_Name=ArcherTwo
Archer_2_HP=0
Guard_1_X=30
Guard_1_Y=40
Guard_1_Name=GuardOne
Guard_1_HP=0
Guard_2_X=31
Guard_2_Y=41
Guard_2_Name=GuardTwo
Guard_2_HP=-2
""";
    CastleConfigParseResult full = CastleFileCodec.ParseSabukW(fullConfig, now, options);
    Check(full.Succeeded, "complete SabukW.txt parses without error");
    CastlePersistedState state = full.State;
    Equal(new DateTime(2026, 12, 15, 13, 45, 0), state.ChangeDate, "ChangeDate with time");
    Equal(new DateTime(2026, 12, 16), state.WarDate, "WarDate keeps zero time");
    Equal(new DateTime(2026, 12, 15), state.IncomeDate, "IncomeToday date");
    Equal("FullCastle", state.Rules.Name, "CastleName");
    Equal("FullGuild", state.OwnGuildName, "OwnGuild");
    Equal(123456, state.TotalGold, "TotalGold");
    Equal(789, state.TodayIncome, "TodayIncome");
    LinesEqual(["MAP1", "map2", "map3"], state.MapNames,
        "CastleMapList removes earlier case-insensitive duplicates and keeps later entries");
    Equal("3", state.Rules.MapName, "CastleMap");
    Equal("home", state.Rules.HomeMapName, "CastleHomeMap");
    Equal(644, state.Rules.HomeX, "CastleHomeX");
    Equal(290, state.Rules.HomeY, "CastleHomeY");
    Equal(100, state.Rules.WarRangeX, "CastleWarRangeX");
    Equal(101, state.Rules.WarRangeY, "CastleWarRangeY");
    Equal("0150", state.Rules.PalaceMapName, "CastlePlaceMap spelling");
    Equal("D701", state.Rules.SecretMapName, "CastleSecretMap");
    Equal(632, state.Rules.PalaceDoorX, "CastlePalaceDoorX");
    Equal(275, state.Rules.PalaceDoorY, "CastlePalaceDoorY");
    Equal(670, state.MainDoor.X, "MainDoorX");
    Equal(331, state.MainDoor.Y, "MainDoorY");
    Equal("Gate", state.MainDoor.Name, "MainDoorName");
    Check(!state.MainDoor.Open, "MainDoorOpen=0 is false");
    Equal(2000, state.MainDoor.HitPoints, "MainDoorHP=0 resets to 2000");
    Equal(2000, state.LeftWall.HitPoints, "LeftWallHP=-5 resets to 2000");
    Equal(2000, state.CenterWall.HitPoints, "CenterWallHP=-1 resets to 2000");
    Equal(1, state.RightWall.HitPoints, "RightWallHP=1 is retained");
    Equal(10, state.Archers[0].X, "Archer_1_X");
    Equal(20, state.Archers[0].Y, "Archer_1_Y");
    Equal("ArcherOne", state.Archers[0].Name, "Archer_1_Name");
    Equal(-5, state.Archers[0].HitPoints, "archer non-positive HP is retained");
    Equal(0, state.Archers[1].HitPoints, "Archer_2_HP=0 is retained");
    Equal(30, state.Guards[0].X, "Guard_1_X");
    Equal(-2, state.Guards[1].HitPoints, "guard negative HP is retained");
    Equal("弓箭手", state.Archers[2].Name, "missing archer name uses the Delphi default");
    Equal(2000, state.Archers[2].HitPoints, "missing archer HP uses 2000");
    Equal("守卫", state.Guards[2].Name, "missing guard name uses the Delphi default");
    Equal(2000, state.Guards[2].HitPoints, "missing guard HP uses 2000");
    Check(state.GetType() == typeof(CastlePersistedState) &&
          !state.MainDoor.HasLiveObject && !state.LeftWall.HasLiveObject,
        "loaded slots start without a live BaseObj");

    var defaults = CastlePersistedState.CreateDefault(new DateTime(2000, 1, 1));
    defaults.IncomeDate = new DateTime(2001, 2, 3, 4, 5, 6);
    string fallbackAndFatal = """
[Setup]
ChangeDate=bad-date
WarDate=2026/12/17 05:06:07
IncomeToday=bad/date
[Defense]
CastleName=MustNotApply
""";
    CastleConfigParseResult fatal =
        CastleFileCodec.ParseSabukW(fallbackAndFatal, now, options, defaults);
    string? fatalError = fatal.Error;
    Check(fatalError is not null && fatalError.Contains("IncomeToday", StringComparison.Ordinal),
        "a no-hyphen malformed date raises a fatal configuration error");
    Equal(now, fatal.State.ChangeDate,
        "a hyphenated malformed date uses Now and continues to later dates");
    Equal(new DateTime(2026, 12, 17, 5, 6, 7), fatal.State.WarDate,
        "slash dates are normalized to hyphens before parsing");
    Equal(new DateTime(2001, 2, 3, 4, 5, 6), fatal.State.IncomeDate,
        "the failing Strict StrToDateTime assignment does not overwrite the prior value");
    Equal(defaults.Rules.Name, fatal.State.Rules.Name,
        "a fatal date error skips all remaining LoadConfig fields");

    string hyphenContinue = """
[Setup]
ChangeDate=2026-12-15 13:45:00
WarDate=not-a-date
IncomeToday=2026-12-14
CastleName=Continued
""";
    CastleConfigParseResult continued = CastleFileCodec.ParseSabukW(hyphenContinue, now, options);
    Check(continued.Succeeded, "ReadDateTime failures do not abort LoadConfig");
    Equal(now, continued.State.WarDate, "hyphenated invalid WarDate falls back to Now");
    Equal("Continued", continued.State.Rules.Name,
        "fields after a tolerant invalid date continue loading");

    CastleConfigParseResult missingDate = CastleFileCodec.ParseSabukW(
        "[Setup]\r\nCastleName=Nope\r\n", now, options, defaults);
    Check(!missingDate.Succeeded, "an empty ChangeDate uses the fatal no-hyphen branch");
    Equal(defaults.ChangeDate, missingDate.State.ChangeDate,
        "a fatal first date preserves the caller default");
    Equal(defaults.Rules.Name, missingDate.State.Rules.Name,
        "a fatal first date never reaches CastleName");

    string messyConfig = "; leading comment\r\n" +
        "[ setup ]\r\n" +
        "  ChangeDate = 2026-01-02 03:04:05\r\n" +
        "garbled line without equals\r\n" +
        "ChangeDate=bad-date\r\n" +
        "WarDate=2026-01-03\r\n" +
        "IncomeToday=2026-01-04\r\n" +
        "CastleName=CaseTest\r\n" +
        "[Defense]\r\n" +
        "CastleMapList=M1,M2,\r\n" +
        "CastlePlaceMap=PLACE\r\n" +
        "MainDoorHP=abc\r\n" +
        "LeftWallHP=0\r\n" +
        "Archer_1_HP=bogus\r\n" +
        "Archer_2_HP=-9\r\n" +
        "[Other]\r\n" +
        "CastleName=Wrong\r\n";
    CastleConfigParseResult messy = CastleFileCodec.ParseSabukW(messyConfig, now, options);
    Check(messy.Succeeded, "comments, malformed lines, and whitespace do not break INI parsing");
    Equal(new DateTime(2026, 1, 2, 3, 4, 5), messy.State.ChangeDate,
        "section/key matching is ASCII case-insensitive and first duplicate wins");
    Equal(new DateTime(2026, 1, 3), messy.State.WarDate, "WarDate after malformed line");
    Equal("CaseTest", messy.State.Rules.Name, "the first matching section supplies CastleName");
    Equal("PLACE", messy.State.Rules.PalaceMapName, "CastlePlaceMap with mixed case section");
    Equal(2000, messy.State.MainDoor.HitPoints, "malformed MainDoorHP falls back to 2000");
    Equal(2000, messy.State.LeftWall.HitPoints, "LeftWallHP=0 resets to 2000");
    Equal(2000, messy.State.Archers[0].HitPoints, "malformed archer HP falls back to 2000");
    Equal(-9, messy.State.Archers[1].HitPoints, "negative archer HP is retained");

    string integerConfig = "[Setup]\r\n" +
        "ChangeDate=2026-01-01\r\nWarDate=2026-01-01\r\nIncomeToday=2026-01-01\r\n" +
        "TotalGold=0x10\r\nTodayIncome=-$10\r\n" +
        "[Defense]\r\n" +
        "CastleHomeX=$0FFFFFFFF\r\nCastleHomeY=0000000001\r\n" +
        "CastleWarRangeX=+2147483647\r\nCastleWarRangeY=-2147483648\r\n" +
        "MainDoorOpen=0x2\r\nMainDoorHP=$7D1\r\n" +
        "Archer_1_HP=$100000000\r\nArcher_2_HP=0x\r\n" +
        "Archer_3_HP=2147483648\r\nArcher_4_HP=-2147483649\r\n";
    CastleConfigParseResult integers = CastleFileCodec.ParseSabukW(integerConfig, now, options);
    Check(integers.Succeeded, "integer edge values parse through SabukW.txt");
    Equal(16, integers.State.TotalGold, "ReadInteger accepts 0x hexadecimal");
    Equal(-16, integers.State.TodayIncome, "ReadInteger accepts signed dollar hexadecimal");
    Equal(-1, integers.State.Rules.HomeX, "hexadecimal uses the 32-bit bit pattern");
    Equal(1, integers.State.Rules.HomeY, "leading zeroes do not trigger hex overflow");
    Equal(int.MaxValue, integers.State.Rules.WarRangeX, "signed Int32 maximum");
    Equal(int.MinValue, integers.State.Rules.WarRangeY, "signed Int32 minimum");
    Check(integers.State.MainDoor.Open, "ReadBool treats nonzero integers as true");
    Equal(2001, integers.State.MainDoor.HitPoints, "dollar-hex MainDoorHP");
    Equal(2000, integers.State.Archers[0].HitPoints, "hex overflow uses the HP default");
    Equal(2000, integers.State.Archers[1].HitPoints, "empty hex uses the HP default");
    Equal(2000, integers.State.Archers[2].HitPoints, "decimal overflow uses the HP default");
    Equal(2000, integers.State.Archers[3].HitPoints, "negative overflow uses the HP default");

    string nulConfig = "[Setup]\r\n" +
        "ChangeDate=2026-01-01\r\nWarDate=2026-01-01\r\nIncomeToday=2026-01-01\r\n" +
        "TotalGold=12\0ignored\r\nTodayIncome=\0ignored\r\n";
    CastleConfigParseResult nuls = CastleFileCodec.ParseSabukW(nulConfig, now, options);
    Check(nuls.Succeeded, "NUL-terminated integer text still parses");
    Equal(12, nuls.State.TotalGold, "NUL after digits terminates StrToIntDef successfully");
    Equal(0, nuls.State.TodayIncome, "NUL before digits keeps the integer default");

    string mixedNewlines = "[Setup]\rChangeDate=2026-01-02\n" +
        "WarDate=2026-01-03\r\nIncomeToday=2026-01-04\r";
    CastleConfigParseResult mixed = CastleFileCodec.ParseSabukW(mixedNewlines, now, options);
    Check(mixed.Succeeded, "CR, LF, and CRLF line endings are all accepted");
    Equal(new DateTime(2026, 1, 2), mixed.State.ChangeDate, "mixed newline ChangeDate");
    Equal(new DateTime(2026, 1, 3), mixed.State.WarDate, "mixed newline WarDate");
    Equal(new DateTime(2026, 1, 4), mixed.State.IncomeDate, "mixed newline IncomeToday");
}

void CheckConfigSavingAndFailureGates(CultureInfo culture)
{
    var options = new CastleFileOptions
    {
        Culture = culture,
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        NewLine = "\r\n"
    };
    var state = CastlePersistedState.CreateDefault(new DateTime(2026, 12, 16, 13, 45, 6));
    state.Rules.Name = "SavedCastle";
    state.Rules.MapName = "3";
    state.Rules.HomeMapName = "home";
    state.Rules.HomeX = 645;
    state.Rules.HomeY = 291;
    state.Rules.WarRangeX = 102;
    state.Rules.WarRangeY = 103;
    state.Rules.PalaceMapName = "palace";
    state.Rules.SecretMapName = "secret";
    state.Rules.PalaceDoorX = 633;
    state.Rules.PalaceDoorY = 276;
    state.OwnGuildName = "OwnGuild";
    state.WarDate = new DateTime(2026, 12, 17);
    state.IncomeDate = new DateTime(2026, 12, 15, 23, 59, 59);
    state.TotalGold = 1234;
    state.TodayIncome = 567;
    state.MapNames.Add("m1");
    state.MapNames.Add("m2");
    state.MainDoor = new CastleDefenseSlotState
    {
        X = 670, Y = 331, Name = "Gate", Open = false, HitPoints = 1234, HasLiveObject = true
    };
    state.LeftWall.X = 620;
    state.LeftWall.Y = 279;
    state.LeftWall.Name = "Left";
    state.LeftWall.HitPoints = 888;
    state.LeftWall.HasLiveObject = true;
    state.CenterWall.X = 627;
    state.CenterWall.Y = 278;
    state.CenterWall.Name = "Center";
    state.CenterWall.HitPoints = 999;
    state.CenterWall.HasLiveObject = false;
    state.RightWall.X = 634;
    state.RightWall.Y = 271;
    state.RightWall.Name = "Right";
    state.RightWall.HitPoints = 777;
    state.RightWall.HasLiveObject = true;
    state.Archers[0] = new CastleDefenseSlotState
    {
        X = 12, Y = 34, Name = "A1", HitPoints = 321, HasLiveObject = true
    };
    state.Archers[1] = new CastleDefenseSlotState
    {
        X = 0, Y = 0, Name = "A2", HitPoints = 999, HasLiveObject = false
    };
    state.Guards[0] = new CastleDefenseSlotState
    {
        X = 56, Y = 78, Name = "G1", HitPoints = 654, HasLiveObject = true
    };

    string output = CastleFileCodec.UpdateSabukW(null, state, options);
    Equal("CastleName=SavedCastle", FindLine(output, "CastleName"), "saved CastleName");
    Equal("OwnGuild=OwnGuild", FindLine(output, "OwnGuild"), "saved OwnGuild");
    Equal("ChangeDate=2026-12-16 13:45:06", FindLine(output, "ChangeDate"),
        "nonzero time is written as short date plus long time");
    Equal("WarDate=2026-12-17", FindLine(output, "WarDate"), "zero time omits the time part");
    Equal("IncomeToday=2026-12-15 23:59:59", FindLine(output, "IncomeToday"),
        "IncomeToday keeps its time when nonzero");
    Equal("TotalGold=1234", FindLine(output, "TotalGold"), "nonzero TotalGold is written");
    Equal("TodayIncome=567", FindLine(output, "TodayIncome"), "nonzero TodayIncome is written");
    Equal("CastleMapList=m1,m2,", FindLine(output, "CastleMapList"),
        "map list appends a trailing comma");
    Equal("CastleMap=3", FindLine(output, "CastleMap"), "CastleMap is written");
    Equal("CastleHomeMap=home", FindLine(output, "CastleHomeMap"), "CastleHomeMap is written");
    Equal("CastleHomeX=645", FindLine(output, "CastleHomeX"), "CastleHomeX is written");
    Equal("CastleHomeY=291", FindLine(output, "CastleHomeY"), "CastleHomeY is written");
    Equal("CastleWarRangeX=102", FindLine(output, "CastleWarRangeX"), "CastleWarRangeX is written");
    Equal("CastleWarRangeY=103", FindLine(output, "CastleWarRangeY"), "CastleWarRangeY is written");
    Equal("CastlePlaceMap=palace", FindLine(output, "CastlePlaceMap"),
        "writer keeps the CastlePlaceMap spelling");
    Equal("CastleSecretMap=secret", FindLine(output, "CastleSecretMap"), "CastleSecretMap is written");
    Equal("CastlePalaceDoorX=633", FindLine(output, "CastlePalaceDoorX"),
        "CastlePalaceDoorX is written");
    Equal("CastlePalaceDoorY=276", FindLine(output, "CastlePalaceDoorY"),
        "CastlePalaceDoorY is written");
    Equal("MainDoorX=670", FindLine(output, "MainDoorX"), "MainDoorX is written");
    Equal("MainDoorOpen=0", FindLine(output, "MainDoorOpen"),
        "live MainDoor writes Open as 0/1");
    Equal("MainDoorHP=1234", FindLine(output, "MainDoorHP"),
        "live MainDoor writes its live HP");
    Equal("LeftWallHP=888", FindLine(output, "LeftWallHP"), "live LeftWall writes HP");
    Check(FindLine(output, "CenterWallHP") is null,
        "wall without a live BaseObj leaves its HP key untouched");
    Equal("RightWallHP=777", FindLine(output, "RightWallHP"), "live RightWall writes HP");
    Equal("Archer_1_X=12", FindLine(output, "Archer_1_X"), "Archer_1_X");
    Equal("Archer_1_Y=34", FindLine(output, "Archer_1_Y"), "Archer_1_Y");
    Equal("Archer_1_Name=A1", FindLine(output, "Archer_1_Name"), "Archer_1_Name");
    Equal("Archer_1_HP=321", FindLine(output, "Archer_1_HP"), "live archer HP");
    Equal("Archer_2_HP=0", FindLine(output, "Archer_2_HP"),
        "archer without a live BaseObj always writes zero HP");
    Check(FindLine(output, "Archer_2_X") is null && FindLine(output, "Archer_2_Y") is null,
        "zero defender coordinates are omitted");
    Equal("Guard_1_HP=654", FindLine(output, "Guard_1_HP"), "live guard HP");
    Check(output.EndsWith("\r\n", StringComparison.Ordinal), "new config ends with CRLF");
    string withoutCrlf = output.Replace("\r\n", string.Empty, StringComparison.Ordinal);
    Check(!withoutCrlf.Contains('\n') && !withoutCrlf.Contains('\r'),
        "default output uses only CRLF line endings");
    Check(!output.Contains("\r\n\r\n", StringComparison.Ordinal),
        "new sections are appended without an extra blank separator line");

    string existing = "; keep comment\r\n" +
        "[Setup]\r\n" +
        "CastleName=OldName\r\n" +
        "OwnGuild=KeepOwner\r\n" +
        "ChangeDate=old\r\n" +
        "ExtraSetup=KeepMe\r\n" +
        "TotalGold=555\r\n" +
        "TodayIncome=666\r\n" +
        "[Defense]\r\n" +
        "CastleMapList=legacy,\r\n" +
        "MainDoorX=9\r\n" +
        "MainDoorY=8\r\n" +
        "MainDoorName=OldDoor\r\n" +
        "MainDoorOpen=0\r\n" +
        "MainDoorHP=444\r\n" +
        "LeftWallHP=333\r\n" +
        "Archer_1_HP=222\r\n" +
        "ExtraDefense=Keep\r\n" +
        "[Other]\r\n" +
        "K=V\r\n";
    var sparse = CastlePersistedState.CreateDefault(new DateTime(2026, 12, 20, 1, 2, 3));
    sparse.Rules.Name = string.Empty;
    sparse.OwnGuildName = string.Empty;
    sparse.TotalGold = 0;
    sparse.TodayIncome = 0;
    sparse.Rules.MapName = "3";
    sparse.MainDoor = new CastleDefenseSlotState
    {
        X = 0, Y = 0, Name = string.Empty, Open = true, HitPoints = 999, HasLiveObject = false
    };
    sparse.LeftWall.HasLiveObject = false;
    sparse.LeftWall.HitPoints = 999;
    sparse.Archers[0] = new CastleDefenseSlotState
    {
        X = 0, Y = 0, Name = string.Empty, HitPoints = 999, HasLiveObject = false
    };
    string incremental = CastleFileCodec.UpdateSabukW(existing, sparse, options);
    ContainsText(incremental, "; keep comment\r\n", "existing comment is preserved");
    Equal("CastleName=OldName", FindLine(incremental, "CastleName"),
        "empty CastleName preserves the old INI value");
    Equal("OwnGuild=KeepOwner", FindLine(incremental, "OwnGuild"),
        "empty OwnGuild preserves the old INI value");
    Equal("TotalGold=555", FindLine(incremental, "TotalGold"),
        "zero TotalGold preserves the old INI value");
    Equal("TodayIncome=666", FindLine(incremental, "TodayIncome"),
        "zero TodayIncome preserves the old INI value");
    Equal("CastleMapList=legacy,", FindLine(incremental, "CastleMapList"),
        "empty map list preserves the old INI value");
    Equal("MainDoorX=9", FindLine(incremental, "MainDoorX"),
        "zero MainDoorX preserves the old INI value");
    Equal("MainDoorOpen=0", FindLine(incremental, "MainDoorOpen"),
        "door without a live BaseObj preserves old Open");
    Equal("MainDoorHP=444", FindLine(incremental, "MainDoorHP"),
        "door without a live BaseObj preserves old HP");
    Equal("LeftWallHP=333", FindLine(incremental, "LeftWallHP"),
        "wall without a live BaseObj preserves old HP");
    Equal("Archer_1_HP=0", FindLine(incremental, "Archer_1_HP"),
        "defender without a live BaseObj still overwrites HP with zero");
    Equal("ExtraSetup=KeepMe", FindLine(incremental, "ExtraSetup"),
        "unknown Setup key is preserved");
    Equal("ExtraDefense=Keep", FindLine(incremental, "ExtraDefense"),
        "unknown Defense key is preserved");
    ContainsText(incremental, "[Other]\r\nK=V\r\n", "unknown section is preserved");
    Equal("CastleMap=3", FindLine(incremental, "CastleMap"),
        "missing key is inserted into the existing section");
    Equal("ChangeDate=2026-12-20 01:02:03", FindLine(incremental, "ChangeDate"),
        "dates are always updated");

    sparse.Rules.Name = "NewName";
    sparse.OwnGuildName = "NewGuild";
    sparse.TotalGold = 777;
    sparse.TodayIncome = 888;
    sparse.MapNames.Add("m9");
    sparse.MainDoor = new CastleDefenseSlotState
    {
        X = 670, Y = 331, Name = "NewGate", Open = true, HitPoints = 432, HasLiveObject = true
    };
    string overwritten = CastleFileCodec.UpdateSabukW(incremental, sparse, options);
    Equal("CastleName=NewName", FindLine(overwritten, "CastleName"), "nonempty CastleName overwrites");
    Equal("OwnGuild=NewGuild", FindLine(overwritten, "OwnGuild"), "nonempty OwnGuild overwrites");
    Equal("TotalGold=777", FindLine(overwritten, "TotalGold"), "nonzero TotalGold overwrites");
    Equal("TodayIncome=888", FindLine(overwritten, "TodayIncome"), "nonzero TodayIncome overwrites");
    Equal("CastleMapList=m9,", FindLine(overwritten, "CastleMapList"), "nonempty map list overwrites");
    Equal("MainDoorOpen=1", FindLine(overwritten, "MainDoorOpen"), "live door overwrites Open");
    Equal("MainDoorHP=432", FindLine(overwritten, "MainDoorHP"), "live door overwrites HP");
    Equal("ExtraSetup=KeepMe", FindLine(overwritten, "ExtraSetup"), "extra key survives a second update");

    CultureInfo enUs = CultureInfo.GetCultureInfo("en-US");
    var enUsOptions = new CastleFileOptions
    {
        Culture = enUs,
        Encoding = new UTF8Encoding(false),
        DateFormat = "d",
        TimeFormat = "T",
        NewLine = "\r\n"
    };
    var formatState = CastlePersistedState.CreateDefault(new DateTime(2026, 12, 16, 13, 45, 6));
    formatState.WarDate = new DateTime(2026, 12, 16);
    string enUsOutput = CastleFileCodec.UpdateSabukW(null, formatState, enUsOptions);
    Equal("ChangeDate=" + formatState.ChangeDate.ToString("d", enUs) + " " +
          formatState.ChangeDate.ToString("T", enUs),
        FindLine(enUsOutput, "ChangeDate"), "DateTimeToStr maps to short date plus long time");
    Equal("WarDate=" + formatState.WarDate.ToString("d", enUs),
        FindLine(enUsOutput, "WarDate"), "midnight writes short date only");

    var customOptions = new CastleFileOptions
    {
        Culture = culture,
        Encoding = new UTF8Encoding(false),
        DateFormat = "yyyyMMdd",
        TimeFormat = "HH:mm",
        NewLine = "\n"
    };
    string customOutput = CastleFileCodec.UpdateSabukW(null, formatState, customOptions);
    Equal("ChangeDate=20261216 13:45", FindLine(customOutput, "ChangeDate"),
        "custom date/time format strings are honored");
    Check(customOutput.EndsWith("\n", StringComparison.Ordinal) &&
          !customOutput.Contains('\r'),
        "NewLine option controls rendered line endings");
}

void CheckAttackerParsingAndFormatting(CultureInfo culture)
{
    var options = new CastleFileOptions
    {
        Culture = culture,
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        NewLine = "\r\n"
    };
    var now = new DateTime(2026, 7, 8, 9, 10, 11);
    string text = string.Join("\r\n",
    [
        "Alpha       \"2026-12-16\"",
        "Beta\t\"2026-12-17\"",
        "  Gamma \t \"2026-12-18\"",
        "Delta \"not-a-date\"",
        "Epsilon",
        "   \t  ",
        "",
        "Eta \"\"",
        "Alpha \"2026-12-20\""
    ]) + "\n";

    IReadOnlyList<CastleAttackerRecord> parsed =
        CastleFileCodec.ParseAttackers(text, now, options);
    Equal(7, parsed.Count, "blank and whitespace-only attacker lines are skipped");
    LinesEqual(["Alpha", "Beta", "Gamma", "Delta", "Epsilon", "Eta", "Alpha"],
        parsed.Select(static attacker => attacker.GuildName),
        "attacker guild order and duplicate guilds are preserved");
    Equal(new DateTime(2026, 12, 16), parsed[0].AttackDate, "Alpha date");
    Equal(new DateTime(2026, 12, 17), parsed[1].AttackDate, "tab-delimited date");
    Equal(new DateTime(2026, 12, 18), parsed[2].AttackDate,
        "leading spaces and multiple delimiters before date");
    Equal(now, parsed[3].AttackDate, "invalid quoted date falls back to Now including time");
    Equal(now, parsed[4].AttackDate, "unquoted single-token line has no date and falls back to Now");
    Equal(now, parsed[5].AttackDate, "empty quoted date falls back to Now");
    Equal(new DateTime(2026, 12, 20), parsed[6].AttackDate, "duplicate guild retains its own date");

    IReadOnlyList<CastleAttackerRecord> filtered = CastleFileCodec.ParseAttackers(
        text, now, options, static guild => guild is "Alpha" or "Gamma");
    LinesEqual(["Alpha", "Gamma", "Alpha"], filtered.Select(static attacker => attacker.GuildName),
        "guild lookup filters unknown guilds");

    string malformedQuotes = "Guild \"abc\" \"2026-12-16\"\r\n" +
        "Guild \"2026-12-16\r\n" +
        "Guild two   \"2026-12-16\"\r\n";
    IReadOnlyList<CastleAttackerRecord> malformed =
        CastleFileCodec.ParseAttackers(malformedQuotes, now, options);
    Equal(3, malformed.Count, "malformed quote lines are still considered when a guild exists");
    Equal("Guild", malformed[0].GuildName, "first quoted token guild");
    Equal(now, malformed[0].AttackDate, "ArrestStringEx captures only the first quoted token");
    Equal(now, malformed[1].AttackDate, "unterminated quote produces an empty date");
    Equal("Guild", malformed[2].GuildName, "guild is cut at the first delimiter");
    Equal(new DateTime(2026, 12, 16), malformed[2].AttackDate, "trailing spaces before date");

    CastleAttackerRecord[] records =
    [
        new("Alpha", new DateTime(2026, 12, 16, 23, 59, 0)),
        new("中文行会", new DateTime(2026, 12, 17))
    ];
    string formatted = CastleFileCodec.FormatAttackers(records, options);
    Equal("Alpha       \"2026-12-16\"\r\n中文行会       \"2026-12-17\"\r\n", formatted,
        "attacker format uses seven spaces, quoted DateToStr, and trailing CRLF");
    Equal(string.Empty, CastleFileCodec.FormatAttackers(Array.Empty<CastleAttackerRecord>(), options),
        "empty attacker list formats to empty text");

    var lfOptions = new CastleFileOptions
    {
        Culture = culture,
        Encoding = new UTF8Encoding(false),
        NewLine = "\n"
    };
    string lfFormatted = CastleFileCodec.FormatAttackers(records, lfOptions);
    Check(lfFormatted.EndsWith("\n", StringComparison.Ordinal) && !lfFormatted.Contains('\r'),
        "attacker NewLine option controls the separator");
}

void CheckEncodingAndNewlines(CultureInfo culture)
{
    var latin1 = new CastleFileOptions
    {
        Culture = culture,
        Encoding = Encoding.Latin1,
        DetectUtf8WithoutBom = true
    };
    string utf8Text = "[Setup]\r\nCastleName=沙巴克\r\n";
    byte[] utf8Bytes = Encoding.UTF8.GetBytes(utf8Text);
    Equal(utf8Text, CastleFileEncoding.Decode(utf8Bytes, latin1),
        "valid BOM-less UTF-8 is detected instead of using Latin-1");

    var noProbe = new CastleFileOptions
    {
        Culture = culture,
        Encoding = Encoding.Latin1,
        DetectUtf8WithoutBom = false
    };
    Equal(Encoding.Latin1.GetString(utf8Bytes), CastleFileEncoding.Decode(utf8Bytes, noProbe),
        "DetectUtf8WithoutBom=false forces the configured fallback encoding");
    Equal("é", CastleFileEncoding.Decode([0xE9], noProbe), "configured single-byte decoding");
    Equal(Encoding.Latin1.GetString([0xC3, 0x28]),
        CastleFileEncoding.Decode([0xC3, 0x28], latin1),
        "syntactically malformed BOM-less UTF-8 falls back to the configured encoding");

    byte[] utf8BomBytes = JoinBytes(Encoding.UTF8.GetPreamble(), Encoding.UTF8.GetBytes(utf8Text));
    Equal(utf8Text, CastleFileEncoding.Decode(utf8BomBytes, latin1),
        "UTF-8 BOM is stripped and decoded strictly");
    ExpectThrows<DecoderFallbackException>(
        () => CastleFileEncoding.Decode(
            JoinBytes(Encoding.UTF8.GetPreamble(), [0xC3, 0x28]), latin1),
        "invalid bytes after a UTF-8 BOM raise a decode error");
    ExpectThrows<DecoderFallbackException>(
        () => CastleFileEncoding.Decode([0xC0, 0xAF], latin1),
        "overlong UTF-8 passes the legacy probe but fails strict decoding");

    string utf16Text = "A\r\nB";
    byte[] utf16Le = JoinBytes(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes(utf16Text));
    byte[] utf16Be = JoinBytes(Encoding.BigEndianUnicode.GetPreamble(),
        Encoding.BigEndianUnicode.GetBytes(utf16Text));
    Equal(utf16Text, CastleFileEncoding.Decode(utf16Le, latin1), "UTF-16LE BOM decode");
    Equal(utf16Text, CastleFileEncoding.Decode(utf16Be, latin1), "UTF-16BE BOM decode");
    ExpectThrows<DecoderFallbackException>(
        () => CastleFileEncoding.Decode([0xFF, 0xFE, 0x41], latin1),
        "a one-byte UTF-16 payload raises a decode error");
    Equal("\uD800", CastleFileEncoding.Decode([0xFF, 0xFE, 0x00, 0xD8], latin1),
        "UTF-16 decoding preserves unpaired surrogate code units");

    var bomWriter = new CastleFileOptions
    {
        Culture = culture,
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)
    };
    byte[] withPreamble = CastleFileEncoding.Encode("x", bomWriter);
    Check(HasPrefix(withPreamble, Encoding.UTF8.GetPreamble()),
        "Encode emits the configured encoding preamble");
    var noBomWriter = new CastleFileOptions
    {
        Culture = culture,
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
    };
    byte[] withoutPreamble = CastleFileEncoding.Encode("x", noBomWriter);
    Equal(1, withoutPreamble.Length, "no-BOM encoding emits only payload bytes");
    Equal((byte)'x', withoutPreamble[0], "no-BOM payload content");
    Equal(0, CastleFileEncoding.Encode(string.Empty, new CastleFileOptions
    {
        Culture = culture,
        Encoding = Encoding.Latin1
    }).Length, "empty text with a no-preamble encoding produces zero bytes");

    if (OperatingSystem.IsWindows())
    {
        int acp = checked((int)GetACP());
        int selected = new CastleFileOptions().Encoding.CodePage;
        Check(acp == Encoding.UTF8.CodePage ? selected == Encoding.UTF8.CodePage : selected == acp,
            "default ANSI encoding follows the process ACP");
    }

    var state = CastlePersistedState.CreateDefault(new DateTime(2026, 1, 2, 3, 4, 5));
    var crOptions = new CastleFileOptions
    {
        Culture = culture,
        Encoding = Encoding.Latin1,
        NewLine = "\r"
    };
    string crOutput = CastleFileCodec.UpdateSabukW(null, state, crOptions);
    Check(crOutput.EndsWith("\r", StringComparison.Ordinal) && !crOutput.Contains('\n'),
        "CR-only output normalizes every rendered line ending");
}

void CheckRepositoryRoundTrip(string root, CultureInfo culture)
{
    var now = new DateTime(2026, 12, 16, 10, 20, 30);
    var options = new CastleFileOptions
    {
        Culture = culture,
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        NewLine = "\r\n",
        Now = () => now
    };
    var repository = new CastleFileRepository(root, options);
    string configPath = repository.GetConfigPath("0");
    string attackerPath = repository.GetAttackerPath("0");
    Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);

    string configText = """
[Setup]
ChangeDate=2026-12-15 13:45:00
WarDate=2026-12-16 00:00:00
IncomeToday=2026-12-15 01:02:03
CastleName=RepoCastle
OwnGuild=OwnerGuild
TotalGold=1000
TodayIncome=200
KeepSetup=Yes
[Defense]
CastleMapList=m1,m2,
CastleMap=3
CastleHomeMap=home
CastleHomeX=644
CastleHomeY=290
CastleWarRangeX=100
CastleWarRangeY=101
CastlePlaceMap=palace
CastleSecretMap=secret
CastlePalaceDoorX=631
CastlePalaceDoorY=274
MainDoorX=670
MainDoorY=331
MainDoorName=Gate
MainDoorOpen=1
MainDoorHP=1500
LeftWallHP=1400
CenterWallHP=1300
RightWallHP=1200
Archer_1_X=10
Archer_1_Y=11
Archer_1_Name=ArcherA
Archer_1_HP=100
Archer_2_HP=0
Guard_1_X=20
Guard_1_Y=21
Guard_1_Name=GuardA
Guard_1_HP=200
KeepDefense=Yes
[ExtraSection]
Foo=Bar
""";
    File.WriteAllBytes(configPath,
        JoinBytes(Encoding.UTF8.GetPreamble(), Encoding.UTF8.GetBytes(configText)));
    string attackerText = "OwnerGuild       \"2026-12-16\"\r\n" +
        "FoeGuild       \"not-a-date\"\r\n" +
        "FoeGuild       \"2026-12-18\"\r\n";
    File.WriteAllBytes(attackerPath,
        JoinBytes(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes(attackerText)));

    CastleLoadResult load = repository.LoadCastleState("0", now);
    Check(load.Succeeded, "repository load succeeds for BOM UTF-8 config and UTF-16LE attackers");
    Check(load.ConfigExists && load.ConfigRead && load.AttackersExists && load.AttackersLoaded,
        "repository reports existing and decoded files");
    CastlePersistedState state = load.State;
    Equal("RepoCastle", state.Rules.Name, "repository CastleName");
    Equal("OwnerGuild", state.OwnGuildName, "repository OwnGuild");
    Equal("palace", state.Rules.PalaceMapName, "repository PalaceMapName");
    Equal(1500, state.MainDoor.HitPoints, "repository MainDoorHP");
    Check(state.MainDoor.Open, "repository MainDoorOpen");
    LinesEqual(["m1", "m2"], state.MapNames, "repository map list");
    Equal(3, state.Attackers.Count, "repository load retains duplicate attackers");
    Equal("FoeGuild", state.Attackers[1].GuildName, "repository attacker guild");
    Equal(now, state.Attackers[1].AttackDate, "repository invalid attacker date uses supplied Now");
    Equal(new DateTime(2026, 12, 18), state.Attackers[2].AttackDate,
        "repository valid attacker date after invalid date");

    state.OwnGuildName = "UpdatedGuild";
    state.ChangeDate = new DateTime(2026, 12, 19, 8, 0, 0);
    state.WarDate = new DateTime(2026, 12, 20);
    state.IncomeDate = new DateTime(2026, 12, 18, 12, 34, 56);
    state.TotalGold = 2222;
    state.TodayIncome = 333;
    state.MapNames.Add("m3");
    state.MainDoor.HasLiveObject = true;
    state.MainDoor.Open = false;
    state.MainDoor.HitPoints = 1450;
    state.LeftWall.HasLiveObject = true;
    state.LeftWall.HitPoints = 1490;
    state.Archers[0].HasLiveObject = true;
    state.Archers[0].HitPoints = 111;
    state.Archers[1].HasLiveObject = false;
    state.Archers[1].HitPoints = 999;
    state.Attackers.Clear();
    state.Attackers.Add(new CastleAttackerRecord("UpdatedGuild",
        new DateTime(2026, 12, 20, 15, 0, 0)));
    state.Attackers.Add(new CastleAttackerRecord("中文行会", new DateTime(2026, 12, 21)));

    CastleSaveResult save = repository.SaveCastleState("0", state);
    Check(save.Succeeded, "repository save succeeds");
    byte[] savedConfigBytes = File.ReadAllBytes(configPath);
    Check(!HasPrefix(savedConfigBytes, Encoding.UTF8.GetPreamble()),
        "save uses the configured no-BOM encoding rather than preserving the input BOM");
    string savedConfig = Encoding.UTF8.GetString(savedConfigBytes);
    ContainedKey(savedConfig, "KeepSetup", "Yes", "unknown Setup key survives repository update");
    ContainedKey(savedConfig, "KeepDefense", "Yes", "unknown Defense key survives repository update");
    Equal("CastleMapList=m1,m2,m3,", FindLine(savedConfig, "CastleMapList"),
        "repository map list update keeps trailing comma");
    Equal("OwnGuild=UpdatedGuild", FindLine(savedConfig, "OwnGuild"), "repository OwnGuild update");
    Equal("TotalGold=2222", FindLine(savedConfig, "TotalGold"), "repository TotalGold update");
    Equal("ChangeDate=2026-12-19 08:00:00", FindLine(savedConfig, "ChangeDate"),
        "repository date update");
    Equal("MainDoorHP=1450", FindLine(savedConfig, "MainDoorHP"), "repository live door HP");
    Equal("Archer_2_HP=0", FindLine(savedConfig, "Archer_2_HP"),
        "repository unreferenced defender writes zero HP");
    ContainsText(savedConfig, "[ExtraSection]\r\nFoo=Bar\r\n",
        "repository preserves unknown sections");
    string savedAttackers = Encoding.UTF8.GetString(File.ReadAllBytes(attackerPath));
    Equal("UpdatedGuild       \"2026-12-20\"\r\n中文行会       \"2026-12-21\"\r\n",
        savedAttackers, "repository writes attacker list with DateToStr");

    CastleLoadResult reload = repository.LoadCastleState("0", now);
    Check(reload.Succeeded, "repository reload succeeds");
    Equal("UpdatedGuild", reload.State.OwnGuildName, "reloaded OwnGuild");
    Equal(2222, reload.State.TotalGold, "reloaded TotalGold");
    Equal(2, reload.State.Attackers.Count, "reloaded attacker count");
    Equal(new DateTime(2026, 12, 20), reload.State.Attackers[0].AttackDate,
        "reloaded attacker stores date without time");
    Check(EnumerateTempFiles(root).Count == 0, "round-trip save cleans temporary files");

    string inside = repository.GetCastleDirectory("nested/0");
    Check(inside.StartsWith(root + Path.DirectorySeparatorChar,
            OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal),
        "nested castle key resolves inside the repository root");
    ExpectThrows<ArgumentException>(() => repository.GetConfigPath("../escape"),
        "parent traversal key is rejected");
    ExpectThrows<ArgumentException>(() => repository.GetConfigPath(Path.GetFullPath(root)),
        "rooted castle key is rejected");
    ExpectThrows<ArgumentException>(() => repository.GetConfigPath(string.Empty),
        "empty castle key is rejected");
}

void CheckRepositoryLoadFailures(string root, CultureInfo culture)
{
    var now = new DateTime(2026, 7, 8, 9, 10, 11);
    var options = new CastleFileOptions
    {
        Culture = culture,
        Encoding = Encoding.Latin1,
        Now = () => now
    };
    var repository = new CastleFileRepository(root, options);
    string configPath = repository.GetConfigPath("0");
    string attackerPath = repository.GetAttackerPath("0");

    CastleLoadResult missing = repository.LoadCastleState("0", now);
    Check(missing.Succeeded, "missing files are not read errors");
    Check(!missing.ConfigExists && !missing.ConfigRead &&
          !missing.AttackersExists && !missing.AttackersLoaded,
        "missing files report neither existence nor successful loads");
    Equal(now, missing.State.ChangeDate, "missing config returns default dates using Now");
    Equal(0, missing.State.MapNames.Count, "missing config has no extra maps");
    Equal(0, missing.State.Attackers.Count, "missing attacker file has no attackers");

    Directory.CreateDirectory(Path.GetDirectoryName(attackerPath)!);
    File.WriteAllBytes(attackerPath, Array.Empty<byte>());
    CastleLoadResult emptyAttackers = repository.LoadCastleState("0", now);
    Check(emptyAttackers.Succeeded && emptyAttackers.AttackersExists &&
          emptyAttackers.AttackersLoaded && emptyAttackers.State.Attackers.Count == 0,
        "an existing empty attacker file loads successfully and clears the parsed list");

    File.WriteAllBytes(configPath, Array.Empty<byte>());
    CastleLoadResult emptyConfig = repository.LoadCastleState("0", now);
    Check(emptyConfig.ConfigExists && emptyConfig.ConfigRead &&
          emptyConfig.ConfigError is FormatException &&
          emptyConfig.AttackersLoaded,
        "an existing empty SabukW.txt is a read-attempted date parse error");

    string malformed = "[Setup]\r\nChangeDate=2026-12-01 01:02:03\r\n" +
        "[Defense]\r\nCastleName=ShouldNotLoad\r\n";
    File.WriteAllBytes(configPath, Encoding.Latin1.GetBytes(malformed));
    CastleLoadResult partial = repository.LoadCastleState("0", now);
    Check(partial.ConfigExists && partial.ConfigRead && partial.ConfigError is not null,
        "a fatal later date error is surfaced while retaining ConfigRead");
    Equal(new DateTime(2026, 12, 1, 1, 2, 3), partial.State.ChangeDate,
        "partial config before a fatal date is preserved");
    Equal(new CastleRules().Name, partial.State.Rules.Name,
        "config after a fatal date is not applied");

    File.WriteAllBytes(configPath,
        JoinBytes(Encoding.UTF8.GetPreamble(), [0xC3, 0x28]));
    CastleLoadResult badConfigDecode = repository.LoadCastleState("0", now);
    Check(badConfigDecode.ConfigExists && !badConfigDecode.ConfigRead &&
          badConfigDecode.ConfigError is DecoderFallbackException,
        "invalid UTF-8 after a config BOM is surfaced without ConfigRead");

    File.WriteAllBytes(attackerPath,
        JoinBytes(Encoding.UTF8.GetPreamble(), [0xC3, 0x28]));
    CastleLoadResult badAttackerDecode = repository.LoadCastleState("0", now);
    Check(badAttackerDecode.AttackersExists && !badAttackerDecode.AttackersLoaded &&
          badAttackerDecode.AttackersError is DecoderFallbackException,
        "invalid UTF-8 after an attacker BOM is surfaced as not loaded");

    string validConfig = "[Setup]\r\nChangeDate=2026-12-01\r\nWarDate=2026-12-02\r\n" +
        "IncomeToday=2026-12-03\r\n";
    File.WriteAllBytes(configPath, Encoding.Latin1.GetBytes(validConfig));
    string attackerText = "OwnerGuild       \"2026-12-16\"\r\n";
    File.WriteAllBytes(attackerPath, Encoding.Latin1.GetBytes(attackerText));
    using (var locked = new FileStream(attackerPath, FileMode.Open, FileAccess.Read, FileShare.None))
    {
        CastleLoadResult lockedLoad = repository.LoadCastleState("0", now);
        Check(lockedLoad.ConfigRead && lockedLoad.ConfigError is null &&
              lockedLoad.AttackersExists && !lockedLoad.AttackersLoaded &&
              lockedLoad.AttackersError is IOException,
            "a locked attacker file fails independently while the config still loads");
    }
    CastleLoadResult unlockedLoad = repository.LoadCastleState("0", now);
    Check(unlockedLoad.Succeeded && unlockedLoad.AttackersLoaded &&
          unlockedLoad.State.Attackers.Count == 1,
        "attacker file loads after the lock is released");
}

void CheckRepositoryAtomicSaves(string root, CultureInfo culture)
{
    var now = new DateTime(2026, 12, 16, 10, 20, 30);
    var options = new CastleFileOptions
    {
        Culture = culture,
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        NewLine = "\r\n",
        Now = () => now
    };
    var repository = new CastleFileRepository(root, options);
    string configPath = repository.GetConfigPath("0");
    string attackerPath = repository.GetAttackerPath("0");
    Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
    string oldConfig = "[Setup]\r\nChangeDate=2026-12-01\r\nWarDate=2026-12-02\r\n" +
        "IncomeToday=2026-12-03\r\nCastleName=Original\r\n";
    string oldAttackers = "Alpha       \"2026-12-16\"\r\n";
    File.WriteAllBytes(configPath, Encoding.UTF8.GetBytes(oldConfig));
    File.WriteAllBytes(attackerPath, Encoding.UTF8.GetBytes(oldAttackers));

    var state = CastlePersistedState.CreateDefault(now);
    state.Rules.Name = "Replacement";
    state.OwnGuildName = "Alpha";
    state.TotalGold = 42;
    state.Attackers.Add(new CastleAttackerRecord("Alpha", new DateTime(2026, 12, 16)));

    if (OperatingSystem.IsWindows())
    {
        byte[] oldConfigBytes = File.ReadAllBytes(configPath);
        CastleSaveResult configFailure;
        using (var lockedConfig = new FileStream(configPath, FileMode.Open,
                   FileAccess.Read, FileShare.Read))
        {
            configFailure = repository.SaveCastleState("0", state);
        }
        Check(!configFailure.ConfigSaved && configFailure.ConfigError is not null,
            "failed config replacement reports ConfigSaved=false");
        Check(configFailure.AttackersSaved && configFailure.AttackersError is null,
            "attacker save is still attempted after a config save failure");
        Check(File.ReadAllBytes(configPath).SequenceEqual(oldConfigBytes),
            "failed config replacement preserves the original bytes");
        Check(EnumerateTempFiles(root).Count == 0,
            "failed config replacement removes its temporary file");

        state.TotalGold = 99;
        state.Attackers.Add(new CastleAttackerRecord("Beta", new DateTime(2026, 12, 17)));
        byte[] oldAttackerBytes = File.ReadAllBytes(attackerPath);
        CastleSaveResult attackerFailure;
        using (var lockedAttackers = new FileStream(attackerPath, FileMode.Open,
                   FileAccess.Read, FileShare.Read))
        {
            attackerFailure = repository.SaveCastleState("0", state);
        }
        Check(attackerFailure.ConfigSaved && attackerFailure.ConfigError is null,
            "config save succeeds while the attacker target is locked");
        Check(!attackerFailure.AttackersSaved && attackerFailure.AttackersError is not null,
            "failed attacker replacement reports AttackersSaved=false");
        Check(File.ReadAllBytes(attackerPath).SequenceEqual(oldAttackerBytes),
            "failed attacker replacement preserves the original bytes");
        string updatedConfig = Encoding.UTF8.GetString(File.ReadAllBytes(configPath));
        Equal("TotalGold=99", FindLine(updatedConfig, "TotalGold"),
            "the successful config half of a partial save retains its update");
        Check(EnumerateTempFiles(root).Count == 0,
            "failed attacker replacement removes its temporary file");
    }
    else
    {
        Directory.Delete(attackerPath);
        Directory.CreateDirectory(attackerPath);
        CastleSaveResult attackerFailure = repository.SaveCastleState("0", state);
        Check(attackerFailure.ConfigSaved && !attackerFailure.AttackersSaved &&
              attackerFailure.AttackersError is not null,
            "a directory at the attacker target fails the independent attacker save");
        Check(Directory.Exists(attackerPath), "failed non-Windows attacker target remains intact");
        Check(EnumerateTempFiles(root).Count == 0,
            "failed non-Windows replacement removes its temporary file");
    }

    string emptyRoot = Path.Combine(root, "empty-list");
    var emptyOptions = new CastleFileOptions
    {
        Culture = culture,
        Encoding = Encoding.Latin1,
        NewLine = "\r\n",
        Now = () => now
    };
    var emptyRepository = new CastleFileRepository(emptyRoot, emptyOptions);
    CastleSaveResult emptySave = emptyRepository.SaveCastleState(
        "0", CastlePersistedState.CreateDefault(now));
    Check(emptySave.Succeeded, "empty attacker list saves successfully");
    Equal(0L, new FileInfo(emptyRepository.GetAttackerPath("0")).Length,
        "empty attacker list writes a zero-byte file with a no-preamble encoding");
}

void CheckUserCastleIntegration(string root, CultureInfo culture)
{
    var now = new DateTime(2026, 12, 16, 10, 0, 0);
    var options = new CastleFileOptions
    {
        Culture = culture,
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        NewLine = "\r\n",
        Now = () => now
    };
    var repository = new CastleFileRepository(root, options);
    string configPath = repository.GetConfigPath("0");
    string attackerPath = repository.GetAttackerPath("0");
    Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
    string configText = "[Setup]\r\n" +
        "ChangeDate=2026-12-15 12:00:00\r\n" +
        "WarDate=2026-12-16 00:00:00\r\n" +
        "IncomeToday=2026-12-15\r\n" +
        "CastleName=Integration\r\n" +
        "OwnGuild=OwnerGuild\r\n" +
        "TotalGold=1234\r\n" +
        "TodayIncome=56\r\n" +
        "[Defense]\r\n" +
        "CastleMapList=m1,m2,\r\n" +
        "CastleMap=3\r\n" +
        "CastleHomeMap=home\r\n" +
        "CastlePlaceMap=palace\r\n" +
        "CastleSecretMap=secret\r\n" +
        "MainDoorOpen=1\r\n" +
        "MainDoorHP=1600\r\n" +
        "LeftWallHP=1500\r\n" +
        "Archer_1_X=10\r\n" +
        "Archer_1_Y=11\r\n" +
        "Archer_1_HP=100\r\n" +
        "Archer_2_HP=0\r\n" +
        "Guard_1_HP=200\r\n";
    File.WriteAllBytes(configPath, Encoding.UTF8.GetBytes(configText));
    string attackerText = "OwnerGuild       \"2026-12-16\"\r\n" +
        "UnknownGuild       \"2026-12-16\"\r\n" +
        "FoeGuild       \"not-a-date\"\r\n";
    File.WriteAllBytes(attackerPath, Encoding.UTF8.GetBytes(attackerText));

    var runtime = new FakeCastleRuntime { Now = now };
    foreach (string map in new[] { "3", "palace", "secret", "home", "m1", "m2", "m3" })
        runtime.AddMap(map);
    foreach (string guild in new[] { "OwnerGuild", "FoeGuild", "UpdatedGuild", "Alpha", "Gamma" })
        runtime.AddGuild(guild);

    var castle = new UserCastle("0", new CastleRules(), runtime, repository);
    castle.Initialize();
    Equal("Integration", castle.Rules.Name, "UserCastle loads CastleName");
    Equal("OwnerGuild", castle.OwnGuildName, "UserCastle loads OwnGuild");
    Check(ReferenceEquals(castle.MasterGuild, runtime.GetGuild("OwnerGuild")),
        "UserCastle resolves MasterGuild after loading config");
    Equal(1234, castle.TotalGold, "UserCastle loads TotalGold");
    Equal(56, castle.TodayIncome, "UserCastle loads TodayIncome");
    Equal(new DateTime(2026, 12, 15, 12, 0, 0), castle.ChangeDate, "UserCastle ChangeDate");
    Equal("palace", castle.Rules.PalaceMapName, "UserCastle loads CastlePlaceMap");
    Equal("secret", castle.Rules.SecretMapName, "UserCastle loads CastleSecretMap");
    Check(castle.IsInWarArea(runtime.GetMap("m1"), 0, 0) &&
          castle.IsInWarArea(runtime.GetMap("m2"), 0, 0) &&
          !castle.IsInWarArea(runtime.GetMap("m3"), 0, 0),
        "UserCastle applies the persisted additional map list");
    Equal(1600, castle.MainDoor.HitPoints, "UserCastle loads MainDoorHP");
    Check(castle.MainDoor.Object is FakeCastleDoor door && door.IsOpen && door.HitPoints == 1600,
        "UserCastle spawns an open door when persisted MainDoorOpen is true");
    Check(castle.LeftWall.Object is FakeDefenseObject left && left.HitPoints == 1500,
        "UserCastle applies LeftWallHP to the spawned object");
    Check(castle.Archers[0].Object is FakeDefenseObject archer && archer.HitPoints == 100,
        "positive defender HP spawns an archer");
    Check(castle.Archers[1].Object is null, "zero defender HP skips spawning");
    Check(castle.Guards[0].Object is not null && castle.Guards[1].Object is not null,
        "guard defaults still spawn when HP keys are absent");
    Equal(2, castle.Attackers.Count, "UserCastle skips unknown guilds while loading attackers");
    Equal("OwnerGuild", castle.Attackers[0].GuildName, "first loaded attacker");
    Equal("FoeGuild", castle.Attackers[1].GuildName, "second loaded attacker");
    Equal(now, castle.Attackers[1].AttackDate, "invalid attacker date survives as Now");

    File.Delete(attackerPath);
    castle.Initialize();
    Equal(2, castle.Attackers.Count, "missing attacker file preserves the in-memory list");

    File.WriteAllBytes(attackerPath, Array.Empty<byte>());
    castle.Initialize();
    Equal(0, castle.Attackers.Count, "existing empty attacker file clears the in-memory list");

    FakeCastleGuild ownerGuild = runtime.GetGuild("OwnerGuild")
        ?? throw new InvalidOperationException("OwnerGuild fixture missing");
    Check(castle.AddAttacker(ownerGuild, now), "adding an attacker saves through the repository");
    runtime.Logs.Clear();
    using (var lockedAttackers = new FileStream(attackerPath, FileMode.Open,
               FileAccess.Read, FileShare.None))
    {
        castle.Initialize();
    }
    Equal(1, castle.Attackers.Count, "attacker read failure preserves the in-memory list");
    Check(runtime.Logs.Any(static line => line.Contains("读取攻城列表失败", StringComparison.Ordinal)),
        "UserCastle.Initialize logs attacker read failures");

    runtime.Logs.Clear();
    using (var lockedConfig = new FileStream(configPath, FileMode.Open,
               FileAccess.Read, FileShare.None))
    {
        castle.Initialize();
    }
    Equal("Integration", castle.Rules.Name, "config read failure preserves existing rules");
    Equal(1234, castle.TotalGold, "config read failure preserves existing treasury values");
    Check(runtime.Logs.Any(static line => line.Contains("读取城堡配置失败", StringComparison.Ordinal)),
        "UserCastle.Initialize logs config read failures");

    File.Delete(configPath);
    castle.Initialize();
    Equal("Integration", castle.Rules.Name, "missing config preserves existing in-memory rules");
    Check(castle.IsInWarArea(runtime.GetMap("m1"), 0, 0),
        "missing config preserves the currently attached additional maps");
    Equal(1, castle.Attackers.Count, "valid attacker file still loads when config is missing");

    FakeDefenseObject mainObject = castle.MainDoor.Object as FakeDefenseObject
        ?? throw new InvalidOperationException("MainDoor was not spawned");
    FakeDefenseObject leftObject = castle.LeftWall.Object as FakeDefenseObject
        ?? throw new InvalidOperationException("LeftWall was not spawned");
    FakeDefenseObject archerObject = castle.Archers[0].Object as FakeDefenseObject
        ?? throw new InvalidOperationException("Archer_1 was not spawned");
    mainObject.HitPoints = 1375;
    leftObject.HitPoints = 1280;
    archerObject.HitPoints = 88;
    castle.Save();

    var runtime2 = new FakeCastleRuntime { Now = now };
    foreach (string map in new[] { "3", "palace", "secret", "home", "m1", "m2", "m3" })
        runtime2.AddMap(map);
    foreach (string guild in new[] { "OwnerGuild", "FoeGuild", "UpdatedGuild", "Alpha", "Gamma" })
        runtime2.AddGuild(guild);
    var reloaded = new UserCastle("0", new CastleRules(), runtime2, repository);
    reloaded.Initialize();
    Equal("Integration", reloaded.Rules.Name, "reloaded UserCastle rules");
    Equal(1234, reloaded.TotalGold, "reloaded UserCastle treasury");
    Equal(1375, reloaded.MainDoor.HitPoints, "live MainDoor HP round-trips through Save");
    Equal(1280, reloaded.LeftWall.HitPoints, "live LeftWall HP round-trips through Save");
    Equal(88, reloaded.Archers[0].HitPoints, "live archer HP round-trips through Save");
    Equal(1, reloaded.Attackers.Count, "attackers round-trip through Save");

    runtime.Logs.Clear();
    using (var lockedConfig = new FileStream(configPath, FileMode.Open,
               FileAccess.Read, FileShare.None))
    {
        castle.Save();
    }
    Check(runtime.Logs.Any(static line => line.Contains("保存城堡配置失败", StringComparison.Ordinal)),
        "UserCastle.Save logs repository config failures without throwing");
    Check(EnumerateTempFiles(root).Count == 0, "integration saves leave no temporary files");
}

void CheckUserCastleConfigFailureApplication(string root, CultureInfo culture)
{
    var now = new DateTime(2026, 12, 16, 10, 0, 0);
    var options = new CastleFileOptions
    {
        Culture = culture,
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        NewLine = "\r\n",
        Now = () => now
    };
    var repository = new CastleFileRepository(root, options);
    string configPath = repository.GetConfigPath("0");
    Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
    string BuildConfig(string? changeDate, string? warDate, string? incomeToday,
        string castleName, string mapList, int totalGold)
    {
        var text = new StringBuilder();
        text.Append("[Setup]\r\n");
        if (changeDate is not null) text.Append("ChangeDate=").Append(changeDate).Append("\r\n");
        if (warDate is not null) text.Append("WarDate=").Append(warDate).Append("\r\n");
        if (incomeToday is not null) text.Append("IncomeToday=").Append(incomeToday).Append("\r\n");
        text.Append("CastleName=").Append(castleName).Append("\r\n");
        text.Append("OwnGuild=OwnerGuild\r\n");
        text.Append("TotalGold=").Append(totalGold).Append("\r\n");
        text.Append("TodayIncome=56\r\n");
        text.Append("[Defense]\r\n");
        text.Append("CastleMapList=").Append(mapList).Append("\r\n");
        text.Append("CastlePlaceMap=palace\r\n");
        text.Append("CastleSecretMap=secret\r\n");
        text.Append("MainDoorHP=1600\r\n");
        text.Append("LeftWallHP=1500\r\n");
        return text.ToString();
    }

    var baselineChange = new DateTime(2026, 12, 15, 12, 0, 0);
    var baselineWar = new DateTime(2026, 12, 16);
    var baselineIncome = new DateTime(2026, 12, 15, 1, 2, 3);
    File.WriteAllBytes(configPath, Encoding.UTF8.GetBytes(BuildConfig(
        "2026-12-15 12:00:00", "2026-12-16 00:00:00", "2026-12-15 01:02:03",
        "Integration", "m1,m2,", 1234)));

    var runtime = new FakeCastleRuntime { Now = now };
    foreach (string map in new[] { "3", "palace", "secret", "home", "m1", "m2", "m9" })
        runtime.AddMap(map);
    runtime.AddGuild("OwnerGuild");

    var castle = new UserCastle("0", new CastleRules(), runtime, repository);
    castle.Initialize();
    Equal("Integration", castle.Rules.Name, "failure fixtures start with loaded rules");
    Equal(baselineChange, castle.ChangeDate, "failure fixtures start with loaded ChangeDate");
    Equal(baselineWar, castle.WarDate, "failure fixtures start with loaded WarDate");
    Equal(baselineIncome, castle.IncomeDate, "failure fixtures start with loaded IncomeToday");
    Equal(1234, castle.TotalGold, "failure fixtures start with loaded TotalGold");

    File.WriteAllBytes(configPath, Array.Empty<byte>());
    runtime.Logs.Clear();
    castle.Initialize();
    Check(runtime.Logs.Any(static line => line.Contains("读取城堡配置失败", StringComparison.Ordinal)),
        "an empty config logs the parse failure");
    Equal("Integration", castle.Rules.Name, "an empty config does not reset CastleName");
    Equal(baselineChange, castle.ChangeDate, "an empty config does not reset ChangeDate");
    Equal(baselineWar, castle.WarDate, "an empty config does not reset WarDate");
    Equal(baselineIncome, castle.IncomeDate, "an empty config does not reset IncomeToday");
    Equal(1234, castle.TotalGold, "an empty config does not reset TotalGold");
    Check(castle.IsInWarArea(runtime.GetMap("m1"), 0, 0) &&
          castle.IsInWarArea(runtime.GetMap("m2"), 0, 0),
        "an empty config preserves the loaded additional maps");

    File.WriteAllBytes(configPath, Encoding.UTF8.GetBytes(BuildConfig(
        "2026-12-18 03:04:05", null, "2026-12-18", "Wrong", "m9,", 9999)));
    castle.Initialize();
    Equal(new DateTime(2026, 12, 18, 3, 4, 5), castle.ChangeDate,
        "ChangeDate completed before a WarDate failure is applied");
    Equal(baselineWar, castle.WarDate, "a failed WarDate does not overwrite the prior value");
    Equal(baselineIncome, castle.IncomeDate, "fields after a WarDate failure are not read");
    Equal("Integration", castle.Rules.Name, "CastleName after a WarDate failure is not applied");
    Equal(1234, castle.TotalGold, "TotalGold after a WarDate failure is not applied");
    Check(castle.IsInWarArea(runtime.GetMap("m1"), 0, 0) &&
          !castle.IsInWarArea(runtime.GetMap("m9"), 0, 0),
        "maps after a WarDate failure are not applied");

    File.WriteAllBytes(configPath, Encoding.UTF8.GetBytes(BuildConfig(
        "2026-12-19 05:06:07", "2026-12-20", null, "Wrong", "m9,", 9999)));
    castle.Initialize();
    Equal(new DateTime(2026, 12, 19, 5, 6, 7), castle.ChangeDate,
        "ChangeDate completed before an IncomeToday failure is applied");
    Equal(new DateTime(2026, 12, 20), castle.WarDate,
        "WarDate completed before an IncomeToday failure is applied");
    Equal(baselineIncome, castle.IncomeDate,
        "a failed IncomeToday does not overwrite the prior value");
    Equal("Integration", castle.Rules.Name, "rules after an IncomeToday failure are not applied");
    Equal(1234, castle.TotalGold, "gold after an IncomeToday failure is not applied");

    File.WriteAllBytes(configPath, Encoding.UTF8.GetBytes(BuildConfig(
        "2026-12-21 01:02:03", "2026-12-22", "2026-12-21",
        "Reloaded", string.Empty, 4321)));
    castle.Initialize();
    Equal("Reloaded", castle.Rules.Name, "a complete config applies after partial failures");
    Equal(4321, castle.TotalGold, "a complete config updates gold after partial failures");
    Check(castle.IsInWarArea(runtime.GetMap("m1"), 0, 0) &&
          castle.IsInWarArea(runtime.GetMap("m2"), 0, 0),
        "an empty configured CastleMapList preserves existing maps");

    File.WriteAllBytes(configPath, Encoding.UTF8.GetBytes(BuildConfig(
        "2026-12-21 01:02:03", "2026-12-22", "2026-12-21",
        "Reloaded", "m2,m9,m-unknown,", 4321)));
    castle.Initialize();
    Check(castle.IsInWarArea(runtime.GetMap("m1"), 0, 0) &&
          castle.IsInWarArea(runtime.GetMap("m2"), 0, 0) &&
          castle.IsInWarArea(runtime.GetMap("m9"), 0, 0),
        "reloading appends map names and removes earlier case-insensitive duplicates");
    castle.Save();
    Equal("CastleMapList=m1,m2,m9,m-unknown,", FindLine(File.ReadAllText(configPath), "CastleMapList"),
        "saving preserves unknown configured map names and the later duplicate spelling");
    Check(EnumerateTempFiles(root).Count == 0,
        "failed config initialization leaves no temporary files");
}

string? FindLine(string? text, string key)
{
    if (text is null) return null;
    foreach (string rawLine in text.Split('\n'))
    {
        string line = rawLine.TrimEnd('\r');
        if (line.StartsWith(key + "=", StringComparison.Ordinal))
            return line;
    }
    return null;
}

void ContainedKey(string text, string key, string expectedValue, string message)
{
    string? line = FindLine(text, key);
    checks++;
    if (line != key + "=" + expectedValue)
        throw new InvalidOperationException($"FAILED: {message}; got <{line ?? "<missing>"}>");
}

static CultureInfo CreateFixedCulture()
{
    var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
    culture.DateTimeFormat.ShortDatePattern = "yyyy-MM-dd";
    culture.DateTimeFormat.LongTimePattern = "HH:mm:ss";
    culture.DateTimeFormat.ShortTimePattern = "HH:mm";
    culture.DateTimeFormat.DateSeparator = "-";
    culture.DateTimeFormat.TimeSeparator = ":";
    return culture;
}

static byte[] JoinBytes(params byte[][] parts)
{
    int length = parts.Sum(static part => part.Length);
    var result = new byte[length];
    int offset = 0;
    foreach (byte[] part in parts)
    {
        part.CopyTo(result, offset);
        offset += part.Length;
    }
    return result;
}

static bool HasPrefix(byte[] bytes, byte[] prefix)
{
    if (bytes.Length < prefix.Length) return false;
    for (int i = 0; i < prefix.Length; i++)
        if (bytes[i] != prefix[i]) return false;
    return true;
}

IReadOnlyList<string> EnumerateTempFiles(string directory)
{
    if (!Directory.Exists(directory)) return Array.Empty<string>();
    return Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
        .Where(static path => path.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
        .ToArray();
}

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();

sealed class FakeCastleGuild : ICastleGuild
{
    public FakeCastleGuild(string name) => Name = name;
    public string Name { get; }
    public bool IsAllyGuild(ICastleGuild? other) => false;
}

sealed class FakeCastleMap : ICastleMap
{
    public FakeCastleMap(string name) => Name = name;
    public string Name { get; }
}

class FakeDefenseObject : ICastleDefenseObject
{
    public FakeDefenseObject(int x, int y)
    {
        X = x;
        Y = y;
    }

    public bool IsGhost => false;
    public bool IsDead { get; set; }
    public int X { get; }
    public int Y { get; }
    public int HitPoints { get; set; }
    public int MaximumHitPoints => 2000;
    public uint LastStruckTick => 0;
    public bool StoneMode { get; set; }
    public void RefreshStatus() { }
}

sealed class FakeCastleDoor : FakeDefenseObject, ICastleDoor
{
    public FakeCastleDoor(int x, int y) : base(x, y) { }
    public bool IsOpen { get; private set; }
    public void Open() => IsOpen = true;
    public void Close() => IsOpen = false;
}

sealed class FakeCastleRuntime : ICastleRuntime
{
    private readonly Dictionary<string, FakeCastleMap> _maps = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FakeCastleGuild> _guilds = new(StringComparer.Ordinal);

    public DateTime Now { get; set; }
    public uint TickCount { get; set; } = 100;
    public int LocalServerIndex => 0;
    public List<string> Logs { get; } = new();
    public List<string> Broadcasts { get; } = new();
    public List<(string MapName, string SlotName, ICastleDefenseObject Object)> Spawns { get; } = new();

    public void AddMap(string name) => _maps[name] = new FakeCastleMap(name);
    public void AddGuild(string name) => _guilds[name] = new FakeCastleGuild(name);
    public FakeCastleMap? GetMap(string name) => _maps.GetValueOrDefault(name);
    public FakeCastleGuild? GetGuild(string name) => _guilds.GetValueOrDefault(name);
    public int GetMapServerIndex(string mapName) => mapName == "3" ? 0 : 1;
    public ICastleMap? FindMap(string mapName) => GetMap(mapName);
    public ICastleGuild? FindGuild(string name) => GetGuild(name);

    public IReadOnlyList<ICastlePlayer> GetPlayersInMap(ICastleMap? map, int x, int y, int radius) =>
        Array.Empty<ICastlePlayer>();

    public ICastleDefenseObject? SpawnDefenseObject(string mapName, CastleDefenseSlot slot)
    {
        FakeDefenseObject created = slot.Name == "MainDoor"
            ? new FakeCastleDoor(slot.X, slot.Y)
            : new FakeDefenseObject(slot.X, slot.Y);
        Spawns.Add((mapName, slot.Name, created));
        return created;
    }

    public void Broadcast(string message) => Broadcasts.Add(message);
    public void Log(string message) => Logs.Add(message);
    public void RefreshName(ICastlePlayer player) { }
    public void RefreshHeroName(ICastlePlayer player) { }
    public void ExecuteGuildScript(ICastleGuild guild, string label) { }
}

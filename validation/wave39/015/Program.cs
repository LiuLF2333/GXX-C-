using System.Buffers.Binary;
using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine.MapEnvironment;

CheckSourceAnchors();
VerifyHeaderAndFormatDispatch();
VerifyEiDetectionAndLayout();
VerifyCoordinatesBoundsAndLimits();
VerifyDoorsAndCollectionSemantics();
VerifyMalformedInputRecoveryAndSlices();
VerifyHostIsolationImmutabilityAndConcurrency();
Console.WriteLine("Wave 39/015 Envir map decoder parity checks passed (Release, warnings as errors).");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

static void ExpectInvalidData(Action action, string message)
{
    try
    {
        action();
    }
    catch (InvalidDataException)
    {
        return;
    }
    catch (Exception exception)
    {
        throw new InvalidOperationException(
            $"FAILED: {message} (expected InvalidDataException, got {exception.GetType().Name}: {exception.Message})",
            exception);
    }

    throw new InvalidOperationException($"FAILED: {message} (expected InvalidDataException)");
}

static string Normalize(string source) =>
    string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

static void CheckSourceAnchors()
{
    string path = Path.Combine(AppContext.BaseDirectory, "Envir.pas");
    Check(File.Exists(path), "the Delphi Envir.pas source anchor was copied to the validator output");
    string source = Normalize(File.ReadAllText(path));

    Check(source.Contains("TEIMapHeader = packed record", StringComparison.Ordinal) &&
          source.Contains("(EIMapHeader.Desc[0] = 0)", StringComparison.Ordinal) &&
          source.Contains("(EIMapHeader.Desc[4] = 0)", StringComparison.Ordinal),
        "Delphi EI probing inspects the five-Integer Desc prefix");
    Check(source.Contains(
              "Len = Sizeof(TEIMapHeader) + (EIMapHeader.Width * EIMapHeader.Height * Sizeof(TEIMapTileInfo) div 4) + (EIMapHeader.Width * EIMapHeader.Height * Sizeof(TEIMapInfo))",
              StringComparison.Ordinal) &&
          source.Contains(
              "if IsEIMap then Result := LoadEIMapData(nHandle) else Result := LoadMapData(nHandle);",
              StringComparison.Ordinal),
        "Delphi selects EI by exact total file length before ordinary map loading");
    Check(source.Contains(
              "FileSeek(nHandle, Sizeof(TEIMapHeader) + m_nWidth * m_nHeight div 4 * Sizeof(TEIMapTileInfo), 0);",
              StringComparison.Ordinal),
        "Delphi EI loading uses the source's distinct floor-divide seek offset");
    Check(source.Contains("boENMap := (ENMapHeader.Title = NEWMAPTITLE);", StringComparison.Ordinal) &&
          source.Contains("(ENMapBuffer[n24 + nH].BkImgNot xor $AA38) = $2000", StringComparison.Ordinal) &&
          source.Contains(
              "(Header.sTitle[14] = #13) and (Header.sTitle[15] = #10) and (Header.btVersion = 6)",
              StringComparison.Ordinal),
        "Delphi header dispatch checks the EN title, XOR marker, and CRLF/version ordering");
    Check(source.Contains("MapCellInfo := @MapCellArray[nX * m_nHeight + nY];", StringComparison.Ordinal) &&
          source.Contains("(nX >= 0) and (nX < m_nWidth) and (nY >= 0) and (nY < m_nHeight)",
              StringComparison.Ordinal),
        "Delphi map cells are column-major and bounds checked");
    Check(source.Contains("if (nWidth > 1) and (nHeight > 1) then", StringComparison.Ordinal) &&
          source.Contains("m_DoorList.Add(DoorObject);", StringComparison.Ordinal),
        "Delphi initialization has the narrow-dimension guard and ordered door collection");
    Check(source.Contains("m_nMapX - DoorObject.m_nMapX) <= 10", StringComparison.Ordinal) &&
          source.Contains("m_nMapY - DoorObject.m_nMapY) <= 10", StringComparison.Ordinal) &&
          source.Contains("m_n08 = Point", StringComparison.Ordinal),
        "Delphi door state sharing scans earlier doors inside the inclusive 10-cell square");
}

static void VerifyHeaderAndFormatDispatch()
{
    byte[] legacy = MapFixtures.LegacyMap(2, 1, MapFixtures.LegacyUnitSize, crlf: false, version: 6);
    MapFixtures.WriteLegacyCell(MapFixtures.LegacyUnit(legacy, 0, 0, 1, MapFixtures.LegacyUnitSize),
        background: 0x8000, door: 0x81);
    MapFixtures.WriteLegacyCell(MapFixtures.LegacyUnit(legacy, 1, 0, 1, MapFixtures.LegacyUnitSize),
        foreground: 0x8000, door: 0x82);
    DecodedMapFile decodedLegacy = EnvirMapDecoder.Decode(legacy);
    Check(decodedLegacy.Format == MapFileFormat.Legacy, "version 6 without CRLF remains Legacy");
    Check(decodedLegacy.Width == 2 && decodedLegacy.Height == 1, "Legacy dimensions");
    Check(decodedLegacy.GetCellFlag(0, 0) == 1 && decodedLegacy.GetCellFlag(1, 0) == 2,
        "Legacy 12-byte record background/foreground offsets and precedence");
    Check(decodedLegacy.Doors.Select(door => door.Index).SequenceEqual(new byte[] { 1, 2 }),
        "Legacy 12-byte record door offset");

    byte[] newMap = MapFixtures.LegacyMap(2, 1, MapFixtures.NewUnitSize, crlf: true, version: 5);
    MapFixtures.WriteLegacyCell(MapFixtures.LegacyUnit(newMap, 0, 0, 1, MapFixtures.NewUnitSize),
        background: 0x8000, door: 0x83);
    MapFixtures.WriteLegacyCell(MapFixtures.LegacyUnit(newMap, 1, 0, 1, MapFixtures.NewUnitSize),
        foreground: 0x8000, door: 0x84);
    DecodedMapFile decodedNew = EnvirMapDecoder.Decode(newMap);
    Check(decodedNew.Format == MapFileFormat.NewMap, "CRLF with non-6 version selects NewMap");
    Check(decodedNew.GetCellFlag(0, 0) == 1 && decodedNew.GetCellFlag(1, 0) == 2 &&
          decodedNew.Doors.Select(door => door.Index).SequenceEqual(new byte[] { 3, 4 }),
        "NewMap 14-byte record offsets");

    byte[] returned = MapFixtures.LegacyMap(1, 1, MapFixtures.ReturnUnitSize, crlf: true, version: 6);
    MapFixtures.WriteLegacyCell(MapFixtures.LegacyUnit(returned, 0, 0, 1, MapFixtures.ReturnUnitSize),
        background: 0x8000, foreground: 0x8000, door: 0x85);
    DecodedMapFile decodedReturn = EnvirMapDecoder.Decode(returned);
    Check(decodedReturn.Format == MapFileFormat.ReturnInternational,
        "CRLF with version 6 selects ReturnInternational before NewMap");
    Check(decodedReturn.GetCellFlag(0, 0) == 2 &&
          decodedReturn.Doors.Single().Index == 5,
        "ReturnInternational 36-byte record offsets and foreground precedence");

    byte[] crOnly = MapFixtures.LegacyMap(1, 1, MapFixtures.LegacyUnitSize, crlf: false, version: 6);
    crOnly[18] = 13;
    Check(EnvirMapDecoder.Decode(crOnly).Format == MapFileFormat.Legacy,
        "CR without LF does not select Return/New format");
    byte[] lfOnly = MapFixtures.LegacyMap(1, 1, MapFixtures.LegacyUnitSize, crlf: false, version: 6);
    lfOnly[19] = 10;
    Check(EnvirMapDecoder.Decode(lfOnly).Format == MapFileFormat.Legacy,
        "LF without CR does not select Return/New format");

    byte[] en = MapFixtures.EnMap(4, 1);
    en[18] = 13;
    en[19] = 10;
    en[28] = 6;
    MapFixtures.WriteEnCell(MapFixtures.EnUnit(en, 0, 0, 1),
        background: 0x8000, backgroundNot: 0, mid: 0xFFFF, foreground: 0, door: 0xFF);
    MapFixtures.WriteEnCell(MapFixtures.EnUnit(en, 1, 0, 1),
        background: 0, backgroundNot: 0x2000, mid: 0x1234, foreground: 0, door: 0);
    MapFixtures.WriteEnCell(MapFixtures.EnUnit(en, 2, 0, 1),
        background: 0, backgroundNot: 0x2001, foreground: 0, door: 0);
    MapFixtures.WriteEnCell(MapFixtures.EnUnit(en, 3, 0, 1),
        background: 0x8000, foreground: 0x8000, mid: 0xABCD, door: 0x80);
    DecodedMapFile decodedEn = EnvirMapDecoder.Decode(en);
    Check(decodedEn.Format == MapFileFormat.EnMap2010, "EN title takes priority over CRLF/version bytes");
    Check(decodedEn.Width == 4 && decodedEn.Height == 1, "EN XOR-decoded dimensions");
    Check(decodedEn.GetCellFlag(0, 0) == 1, "EN background high bit blocks");
    Check(decodedEn.GetCellFlag(1, 0) == 1,
        "EN BkImgNot xor AA38 equal to 2000 sets the background high bit");
    Check(decodedEn.GetCellFlag(2, 0) == 0,
        "EN BkImgNot near-miss 2001 does not block");
    Check(decodedEn.GetCellFlag(3, 0) == 2, "EN foreground high bit overrides background");
    Check(decodedEn.Doors.Count == 1 &&
          decodedEn.Doors[0] == new MapDoorMarker(0, 0, 127, 1),
        "EN door index uses byte offset 8, accepts FF, and ignores 80");

    byte[] wrongTitleLength = MapFixtures.EnMap(1, 1);
    wrongTitleLength[0] = 15;
    ExpectInvalidData(() => EnvirMapDecoder.Decode(wrongTitleLength),
        "EN title length byte must equal 16 before falling back to ordinary headers");
    byte[] wrongTitleByte = MapFixtures.EnMap(1, 1);
    wrongTitleByte[16] ^= 0x01;
    ExpectInvalidData(() => EnvirMapDecoder.Decode(wrongTitleByte),
        "EN title bytes 1..16 must match exactly");
}

static void VerifyEiDetectionAndLayout()
{
    byte[] shortEi = MapFixtures.EiMap(1, 1);
    Check(shortEi.Length == 42, "a 1x1 EI file is 42 bytes, shorter than an ordinary 52-byte header");
    MapFixtures.WriteEiCell(MapFixtures.EiUnit(shortEi, 1, 1, 0, 0), flag: 1, door: 0);
    DecodedMapFile decodedShortEi = EnvirMapDecoder.Decode(shortEi);
    Check(decodedShortEi.Format == MapFileFormat.EiMap && decodedShortEi.Width == 1 &&
          decodedShortEi.Height == 1 && decodedShortEi.GetCellFlag(0, 0) == 0,
        "EI probing precedes the ordinary header length gate");

    byte[] eiWide = MapFixtures.EiMap(0x0102, 1);
    MapFixtures.WriteEiCell(MapFixtures.EiUnit(eiWide, 0x0102, 1, 0x0101, 0), flag: 1, door: 0);
    DecodedMapFile decodedWideEi = EnvirMapDecoder.Decode(eiWide);
    Check(decodedWideEi.Format == MapFileFormat.EiMap && decodedWideEi.Width == 258 &&
          decodedWideEi.Height == 1 && decodedWideEi.GetCellFlag(257, 0) == 0,
        "EI Width/Height are little-endian Word values at offsets 22 and 24");

    byte[] ei = MapFixtures.EiMap(2, 2);
    MapFixtures.WriteEiCell(MapFixtures.EiUnit(ei, 2, 2, 0, 0), flag: 0xFE, door: 0x80);
    MapFixtures.WriteEiCell(MapFixtures.EiUnit(ei, 2, 2, 0, 1), flag: 0x01, door: 0xFF);
    MapFixtures.WriteEiCell(MapFixtures.EiUnit(ei, 2, 2, 1, 0), flag: 0x00, door: 0x07);
    MapFixtures.WriteEiCell(MapFixtures.EiUnit(ei, 2, 2, 1, 1), flag: 0x03, door: 0x83);
    DecodedMapFile decodedEi = EnvirMapDecoder.Decode(ei);
    Check(decodedEi.Format == MapFileFormat.EiMap && decodedEi.Width == 2 && decodedEi.Height == 2,
        "EI format and dimensions");
    Check(decodedEi.GetCellFlag(0, 0) == 1 && decodedEi.GetCellFlag(0, 1) == 0 &&
          decodedEi.GetCellFlag(1, 0) == 1 && decodedEi.GetCellFlag(1, 1) == 0,
        "EI bit-0 flag semantics and 14-byte record stride");
    Check(decodedEi.Doors.SequenceEqual(new[]
          {
              new MapDoorMarker(0, 1, 127, 1),
              new MapDoorMarker(1, 1, 3, 2)
          }),
        "EI door byte offset 9, marker filtering, and scan order");

    byte[] oddEi = MapFixtures.EiMap(2, 1);
    Check(oddEi.Length == 57, "2-cell EI total uses 3*n/4 validation bytes");
    MapFixtures.WriteEiCell(MapFixtures.EiUnit(oddEi, 2, 1, 0, 0), flag: 1, door: 0);
    MapFixtures.WriteEiCell(MapFixtures.EiUnit(oddEi, 2, 1, 1, 0), flag: 0, door: 0x83);
    DecodedMapFile decodedOddEi = EnvirMapDecoder.Decode(oddEi);
    Check(decodedOddEi.GetCellFlag(0, 0) == 0 && decodedOddEi.GetCellFlag(1, 0) == 1 &&
          decodedOddEi.Doors.Single() == new MapDoorMarker(1, 0, 3, 1),
        "EI loader preserves Delphi's floor(n/4)*3 seek instead of the validation formula");

    for (int prefixIndex = 0; prefixIndex < 20; prefixIndex++)
    {
        byte[] nonzeroDesc = MapFixtures.EiMap(2, 2);
        nonzeroDesc[prefixIndex] = 1;
        ExpectInvalidData(() => EnvirMapDecoder.Decode(nonzeroDesc),
            $"a nonzero byte at Desc prefix offset {prefixIndex} prevents EI detection");
    }

    byte[] eiWithAttribute = MapFixtures.EiMap(1, 1);
    eiWithAttribute[20] = 0xA5;
    eiWithAttribute[21] = 0x5A;
    MapFixtures.WriteEiCell(MapFixtures.EiUnit(eiWithAttribute, 1, 1, 0, 0), flag: 1, door: 0);
    Check(EnvirMapDecoder.Decode(eiWithAttribute).Format == MapFileFormat.EiMap,
        "wAttr at offset 20 is outside the required all-zero Desc prefix");

    byte[] extraEi = MapFixtures.EiMap(1, 1).Concat(new byte[] { 0 }).ToArray();
    ExpectInvalidData(() => EnvirMapDecoder.Decode(extraEi),
        "EI detection requires an exact file length and rejects trailing bytes");
    byte[] missingEiByte = MapFixtures.EiMap(1, 1)[..^1];
    ExpectInvalidData(() => EnvirMapDecoder.Decode(missingEiByte),
        "truncated EI data is not accepted");

    byte[] zeroEi = new byte[MapFixtures.EiHeaderSize];
    ExpectInvalidData(() => EnvirMapDecoder.Decode(zeroEi),
        "an exact-length 0x0 EI header is rejected safely");
    byte[] halfZeroEi = new byte[MapFixtures.EiHeaderSize];
    BinaryPrimitives.WriteUInt16LittleEndian(halfZeroEi.AsSpan(24), 5);
    ExpectInvalidData(() => EnvirMapDecoder.Decode(halfZeroEi),
        "an exact-length 0x5 EI header is rejected safely");

    byte[] hugeEi = new byte[64];
    BinaryPrimitives.WriteUInt16LittleEndian(hugeEi.AsSpan(22), ushort.MaxValue);
    BinaryPrimitives.WriteUInt16LittleEndian(hugeEi.AsSpan(24), ushort.MaxValue);
    ExpectInvalidData(() => EnvirMapDecoder.Decode(hugeEi),
        "huge EI dimensions do not overflow the exact-length calculation");

    byte[] largeEi = MapFixtures.EiMap(1001, 1000);
    MapFixtures.WriteEiCell(MapFixtures.EiUnit(largeEi, 1001, 1000, 1000, 999), flag: 1, door: 0);
    DecodedMapFile decodedLargeEi = EnvirMapDecoder.Decode(largeEi);
    Check(decodedLargeEi.Format == MapFileFormat.EiMap && decodedLargeEi.Width == 1001 &&
          decodedLargeEi.Height == 1000 && decodedLargeEi.GetCellFlag(1000, 999) == 0,
        "EI is dynamically sized and is not capped at the fixed ordinary-map 1,000,000 cells");
}

static void VerifyCoordinatesBoundsAndLimits()
{
    byte[] columnMajor = MapFixtures.LegacyMap(3, 2, MapFixtures.LegacyUnitSize);
    MapFixtures.WriteLegacyCell(MapFixtures.LegacyUnit(columnMajor, 0, 0, 2, MapFixtures.LegacyUnitSize),
        background: 0x8000);
    MapFixtures.WriteLegacyCell(MapFixtures.LegacyUnit(columnMajor, 0, 1, 2, MapFixtures.LegacyUnitSize),
        foreground: 0x8000);
    MapFixtures.WriteLegacyCell(MapFixtures.LegacyUnit(columnMajor, 1, 1, 2, MapFixtures.LegacyUnitSize),
        background: 0x8000);
    MapFixtures.WriteLegacyCell(MapFixtures.LegacyUnit(columnMajor, 2, 0, 2, MapFixtures.LegacyUnitSize),
        foreground: 0x8000);
    DecodedMapFile decoded = EnvirMapDecoder.Decode(columnMajor);
    Check(decoded.CellFlags.Span.SequenceEqual(new byte[] { 1, 2, 0, 1, 2, 0 }),
        "CellFlags are stored column-major at x * Height + y");
    Check(decoded.GetCellFlag(0, 0) == 1 && decoded.GetCellFlag(0, 1) == 2 &&
          decoded.GetCellFlag(1, 0) == 0 && decoded.GetCellFlag(1, 1) == 1 &&
          decoded.GetCellFlag(2, 0) == 2 && decoded.GetCellFlag(2, 1) == 0,
        "GetCellFlag uses the same column-major coordinates");

    (int X, int Y, string Parameter)[] invalidCoordinates =
    [
        (-1, 0, "x"),
        (3, 0, "x"),
        (0, -1, "y"),
        (0, 2, "y"),
        (int.MinValue, 0, "x"),
        (0, int.MaxValue, "y")
    ];
    foreach ((int x, int y, string parameter) in invalidCoordinates)
    {
        bool threw = false;
        try
        {
            _ = decoded.GetCellFlag(x, y);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            threw = true;
            Check(exception.ParamName == parameter,
                $"GetCellFlag({x}, {y}) reports parameter {parameter}");
        }
        Check(threw, $"GetCellFlag({x}, {y}) rejects out-of-range coordinates");
    }

    byte[] elongated = MapFixtures.LegacyMap(1001, 2, MapFixtures.LegacyUnitSize);
    MapFixtures.WriteLegacyCell(
        MapFixtures.LegacyUnit(elongated, 1000, 1, 2, MapFixtures.LegacyUnitSize),
        foreground: 0x8000);
    DecodedMapFile decodedElongated = EnvirMapDecoder.Decode(elongated);
    Check(decodedElongated.Width == 1001 && decodedElongated.Height == 2 &&
          decodedElongated.GetCellFlag(1000, 1) == 2,
        "ordinary fixed-map formats have a total-cell limit, not a per-axis 1,000 limit");

    byte[] atLimit = MapFixtures.LegacyMap(1000, 1000, MapFixtures.LegacyUnitSize);
    MapFixtures.WriteLegacyCell(
        MapFixtures.LegacyUnit(atLimit, 999, 999, 1000, MapFixtures.LegacyUnitSize),
        background: 0x8000);
    DecodedMapFile decodedLimit = EnvirMapDecoder.Decode(atLimit);
    Check(decodedLimit.Width == 1000 && decodedLimit.Height == 1000 &&
          decodedLimit.GetCellFlag(999, 999) == 1,
        "1,000,000 ordinary map cells is the inclusive valid upper bound");

    byte[] overLimit = new byte[MapFixtures.LegacyHeaderSize];
    BinaryPrimitives.WriteUInt16LittleEndian(overLimit.AsSpan(0), 1001);
    BinaryPrimitives.WriteUInt16LittleEndian(overLimit.AsSpan(2), 1000);
    ExpectInvalidData(() => EnvirMapDecoder.Decode(overLimit),
        "ordinary map cell count 1,000,001 is rejected before payload allocation");

    byte[] hugeOrdinary = new byte[64];
    BinaryPrimitives.WriteUInt16LittleEndian(hugeOrdinary.AsSpan(0), ushort.MaxValue);
    BinaryPrimitives.WriteUInt16LittleEndian(hugeOrdinary.AsSpan(2), ushort.MaxValue);
    ExpectInvalidData(() => EnvirMapDecoder.Decode(hugeOrdinary),
        "65,535x65,535 ordinary dimensions are rejected without multiplication overflow");

    byte[] zeroWidth = new byte[64];
    BinaryPrimitives.WriteUInt16LittleEndian(zeroWidth.AsSpan(2), 1);
    ExpectInvalidData(() => EnvirMapDecoder.Decode(zeroWidth), "zero width is rejected");
    byte[] zeroHeight = new byte[64];
    BinaryPrimitives.WriteUInt16LittleEndian(zeroHeight.AsSpan(0), 1);
    ExpectInvalidData(() => EnvirMapDecoder.Decode(zeroHeight), "zero height is rejected");
}

static void VerifyDoorsAndCollectionSemantics()
{
    byte[] firstMatch = MapFixtures.LegacyMap(6, 21, MapFixtures.LegacyUnitSize);
    SetLegacyDoor(firstMatch, 0, 0, 21, 0x81);
    SetLegacyDoor(firstMatch, 0, 20, 21, 0x81);
    SetLegacyDoor(firstMatch, 5, 10, 21, 0x81);
    DecodedMapFile firstMatchMap = EnvirMapDecoder.Decode(firstMatch);
    Check(firstMatchMap.Doors.SequenceEqual(new[]
          {
              new MapDoorMarker(0, 0, 1, 1),
              new MapDoorMarker(0, 20, 1, 2),
              new MapDoorMarker(5, 10, 1, 1)
          }),
        "doors are appended in x-then-y order and reuse the first earlier matching status group");

    byte[] dxTen = MapFixtures.LegacyMap(11, 1, MapFixtures.LegacyUnitSize);
    SetLegacyDoor(dxTen, 0, 0, 1, 0x85);
    SetLegacyDoor(dxTen, 10, 0, 1, 0x85);
    Check(EnvirMapDecoder.Decode(dxTen).Doors.Select(door => door.SharedStateGroup).Distinct().Count() == 1,
        "door group sharing includes |dx| == 10");
    byte[] dxEleven = MapFixtures.LegacyMap(12, 1, MapFixtures.LegacyUnitSize);
    SetLegacyDoor(dxEleven, 0, 0, 1, 0x85);
    SetLegacyDoor(dxEleven, 11, 0, 1, 0x85);
    Check(EnvirMapDecoder.Decode(dxEleven).Doors.Select(door => door.SharedStateGroup).Distinct().Count() == 2,
        "door group sharing excludes |dx| == 11");
    byte[] dyTen = MapFixtures.LegacyMap(1, 11, MapFixtures.LegacyUnitSize);
    SetLegacyDoor(dyTen, 0, 0, 11, 0x85);
    SetLegacyDoor(dyTen, 0, 10, 11, 0x85);
    Check(EnvirMapDecoder.Decode(dyTen).Doors.Select(door => door.SharedStateGroup).Distinct().Count() == 1,
        "door group sharing includes |dy| == 10");
    byte[] dyEleven = MapFixtures.LegacyMap(1, 12, MapFixtures.LegacyUnitSize);
    SetLegacyDoor(dyEleven, 0, 0, 12, 0x85);
    SetLegacyDoor(dyEleven, 0, 11, 12, 0x85);
    Check(EnvirMapDecoder.Decode(dyEleven).Doors.Select(door => door.SharedStateGroup).Distinct().Count() == 2,
        "door group sharing excludes |dy| == 11");

    byte[] differentIds = MapFixtures.LegacyMap(2, 1, MapFixtures.LegacyUnitSize);
    SetLegacyDoor(differentIds, 0, 0, 1, 0x81);
    SetLegacyDoor(differentIds, 1, 0, 1, 0x82);
    DecodedMapFile differentIdMap = EnvirMapDecoder.Decode(differentIds);
    Check(differentIdMap.Doors[0].SharedStateGroup != differentIdMap.Doors[1].SharedStateGroup,
        "door status is shared only for equal low-seven-bit IDs");

    byte[] markers = MapFixtures.LegacyMap(4, 1, MapFixtures.LegacyUnitSize);
    byte[] markerValues = [0x00, 0x07, 0x80, 0xFF];
    for (int x = 0; x < markerValues.Length; x++)
        SetLegacyDoor(markers, x, 0, 1, markerValues[x]);
    DecodedMapFile markerMap = EnvirMapDecoder.Decode(markers);
    Check(markerMap.Doors.SequenceEqual(new[] { new MapDoorMarker(3, 0, 127, 1) }),
        "door markers require high bit set and nonzero low seven bits; FF is valid");

    ICollection<MapDoorMarker>? doors = markerMap.Doors as ICollection<MapDoorMarker>;
    Check(doors is not null && doors.IsReadOnly, "decoded Doors is a read-only collection view");
    if (doors is not null)
    {
        bool addRejected = false;
        try
        {
            doors.Add(new MapDoorMarker(0, 0, 1, 1));
        }
        catch (NotSupportedException)
        {
            addRejected = true;
        }
        Check(addRejected, "decoded Doors cannot be mutated through ICollection<T>");
    }
}

static void VerifyMalformedInputRecoveryAndSlices()
{
    ExpectInvalidData(() => EnvirMapDecoder.Decode(Array.Empty<byte>()), "empty input is rejected");
    ExpectInvalidData(() => EnvirMapDecoder.Decode(new byte[27]), "input shorter than the EI header is rejected");

    byte[] truncatedLegacy = new byte[MapFixtures.LegacyHeaderSize];
    BinaryPrimitives.WriteUInt16LittleEndian(truncatedLegacy.AsSpan(0), 1);
    BinaryPrimitives.WriteUInt16LittleEndian(truncatedLegacy.AsSpan(2), 1);
    ExpectInvalidData(() => EnvirMapDecoder.Decode(truncatedLegacy),
        "ordinary header without its 12-byte cell payload is rejected");

    byte[] newMap = MapFixtures.LegacyMap(1, 1, MapFixtures.NewUnitSize, crlf: true, version: 1);
    ExpectInvalidData(() => EnvirMapDecoder.Decode(newMap[..^1]), "truncated NewMap payload is rejected");
    Check(EnvirMapDecoder.Decode(newMap).Format == MapFileFormat.NewMap, "complete NewMap recovers after failure");

    byte[] returned = MapFixtures.LegacyMap(1, 1, MapFixtures.ReturnUnitSize, crlf: true, version: 6);
    ExpectInvalidData(() => EnvirMapDecoder.Decode(returned[..^1]),
        "truncated ReturnInternational payload is rejected");
    Check(EnvirMapDecoder.Decode(returned).Format == MapFileFormat.ReturnInternational,
        "complete ReturnInternational recovers after failure");

    byte[] en = MapFixtures.EnMap(1, 1);
    ExpectInvalidData(() => EnvirMapDecoder.Decode(en[..^1]), "truncated EN payload is rejected");
    Check(EnvirMapDecoder.Decode(en).Format == MapFileFormat.EnMap2010, "complete EN map recovers after failure");

    byte[] legacyTrailing = MapFixtures.LegacyMap(1, 1, MapFixtures.LegacyUnitSize, trailingBytes: 3);
    Check(EnvirMapDecoder.Decode(legacyTrailing).Format == MapFileFormat.Legacy,
        "Legacy ignores trailing bytes after its payload like Delphi");
    byte[] newTrailing = MapFixtures.LegacyMap(1, 1, MapFixtures.NewUnitSize, crlf: true, trailingBytes: 2);
    Check(EnvirMapDecoder.Decode(newTrailing).Format == MapFileFormat.NewMap,
        "NewMap ignores trailing bytes after its payload");
    byte[] returnTrailing = MapFixtures.LegacyMap(1, 1, MapFixtures.ReturnUnitSize, crlf: true,
        version: 6, trailingBytes: 1);
    Check(EnvirMapDecoder.Decode(returnTrailing).Format == MapFileFormat.ReturnInternational,
        "ReturnInternational ignores trailing bytes after its payload");
    byte[] enTrailing = MapFixtures.EnMap(1, 1, trailingBytes: 1);
    Check(EnvirMapDecoder.Decode(enTrailing).Format == MapFileFormat.EnMap2010,
        "EN ignores trailing bytes after its payload");

    byte[] ei = MapFixtures.EiMap(1, 1);
    MapFixtures.WriteEiCell(MapFixtures.EiUnit(ei, 1, 1, 0, 0), flag: 1, door: 0x81);
    byte[] externalTrailing = new byte[ei.Length + 8];
    ei.CopyTo(externalTrailing, 0);
    externalTrailing[ei.Length] = 0xFF;
    DecodedMapFile slicedEi = EnvirMapDecoder.Decode(externalTrailing.AsSpan(0, ei.Length));
    Check(slicedEi.Format == MapFileFormat.EiMap && slicedEi.Doors.Single().Index == 1,
        "Decode uses the ReadOnlySpan length, not the underlying array length");

    byte[] shiftedStorage = new byte[5 + legacyTrailing.Length];
    legacyTrailing.CopyTo(shiftedStorage, 5);
    Check(EnvirMapDecoder.Decode(shiftedStorage.AsSpan(5, legacyTrailing.Length)).Format == MapFileFormat.Legacy,
        "Decode handles a non-zero-based span slice");

    byte[] finalRecovery = MapFixtures.LegacyMap(2, 1, MapFixtures.LegacyUnitSize);
    MapFixtures.WriteLegacyCell(MapFixtures.LegacyUnit(finalRecovery, 1, 0, 1, MapFixtures.LegacyUnitSize),
        background: 0x8000, door: 0x87);
    DecodedMapFile recovered = EnvirMapDecoder.Decode(finalRecovery);
    Check(recovered.GetCellFlag(1, 0) == 1 && recovered.Doors.Single().Index == 7,
        "a valid decode still works after malformed inputs");
}

static void VerifyHostIsolationImmutabilityAndConcurrency()
{
    Type decoderType = typeof(EnvirMapDecoder);
    Check(decoderType.IsAbstract && decoderType.IsSealed, "EnvirMapDecoder remains a static class");
    FieldInfo[] staticFields = decoderType.GetFields(
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
    Check(staticFields.All(field => field.IsLiteral),
        "EnvirMapDecoder has only compile-time constant static fields and no mutable shared state");
    MethodInfo[] publicStaticMethods = decoderType.GetMethods(
        BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
    Check(publicStaticMethods.Length == 1 && publicStaticMethods[0].Name == "Decode",
        "the decoder exposes a single host-independent Decode entry point");
    ParameterInfo[] decodeParameters = publicStaticMethods[0].GetParameters();
    Check(decodeParameters.Length == 1 &&
          decodeParameters[0].ParameterType == typeof(ReadOnlySpan<byte>) &&
          publicStaticMethods[0].ReturnType == typeof(DecodedMapFile),
        "Decode accepts only ReadOnlySpan<byte> and returns DecodedMapFile");
    Check(decoderType.GetFields(BindingFlags.Public | BindingFlags.Static).Length == 0,
        "the decoder exposes no public static state");

    Type mapType = typeof(DecodedMapFile);
    Check(mapType.IsSealed && !mapType.IsAbstract, "DecodedMapFile is a sealed value holder");
    Check(mapType.GetConstructors(BindingFlags.Public | BindingFlags.Instance).Length == 0,
        "DecodedMapFile cannot be constructed independently of decoding");
    PropertyInfo[] mapProperties = mapType.GetProperties(
        BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
    string[] propertyNames = mapProperties.Select(property => property.Name).Order().ToArray();
    Check(propertyNames.SequenceEqual(new[] { "CellFlags", "Doors", "Format", "Height", "Width" }),
        "DecodedMapFile public surface contains only the five decoded properties");
    Check(mapProperties.All(property => property.SetMethod is null),
        "DecodedMapFile exposes no public property setters");
    Check(mapType.GetProperty(nameof(DecodedMapFile.CellFlags))?.PropertyType == typeof(ReadOnlyMemory<byte>) &&
          mapType.GetProperty(nameof(DecodedMapFile.Doors))?.PropertyType ==
          typeof(IReadOnlyList<MapDoorMarker>),
        "DecodedMapFile exposes read-only views for flags and doors");

    byte[] input = MapFixtures.LegacyMap(2, 1, MapFixtures.LegacyUnitSize);
    MapFixtures.WriteLegacyCell(MapFixtures.LegacyUnit(input, 0, 0, 1, MapFixtures.LegacyUnitSize), door: 0x81);
    byte[] snapshot = input.ToArray();
    DecodedMapFile first = EnvirMapDecoder.Decode(input);
    DecodedMapFile second = EnvirMapDecoder.Decode(input);
    Check(input.AsSpan().SequenceEqual(snapshot), "decoding does not modify the caller's input bytes");
    Check(!ReferenceEquals(first, second), "each decode returns an independent result object");
    Check(first.CellFlags.Span.SequenceEqual(second.CellFlags.Span) &&
          first.Doors.SequenceEqual(second.Doors),
        "independent decodes of the same bytes have equal contents");

    BinaryPrimitives.WriteUInt16LittleEndian(input.AsSpan(MapFixtures.LegacyHeaderSize), 0x8000);
    input[MapFixtures.LegacyHeaderSize + 6] = 0;
    Check(first.GetCellFlag(0, 0) == 0 && first.Doors.Count == 1 && first.Doors[0].Index == 1 &&
          second.GetCellFlag(0, 0) == 0 && second.Doors.Count == 1,
        "decoded flags and doors do not alias the input buffer");

    byte[][] concurrentInputs =
    [
        MapFixtures.LegacyMap(1, 1, MapFixtures.LegacyUnitSize),
        MapFixtures.LegacyMap(1, 1, MapFixtures.NewUnitSize, crlf: true),
        MapFixtures.LegacyMap(1, 1, MapFixtures.ReturnUnitSize, crlf: true, version: 6),
        MapFixtures.EnMap(1, 1),
        MapFixtures.EiMap(1, 1)
    ];
    MapFileFormat[] concurrentFormats =
    [
        MapFileFormat.Legacy,
        MapFileFormat.NewMap,
        MapFileFormat.ReturnInternational,
        MapFileFormat.EnMap2010,
        MapFileFormat.EiMap
    ];
    Parallel.For(0, 250, iteration =>
    {
        int slot = iteration % concurrentInputs.Length;
        DecodedMapFile decoded = EnvirMapDecoder.Decode(concurrentInputs[slot]);
        Check(decoded.Format == concurrentFormats[slot] &&
              decoded.Width == 1 && decoded.Height == 1,
            $"parallel decode iteration {iteration} remains isolated");
    });
}

static void SetLegacyDoor(byte[] map, int x, int y, int height, byte marker)
{
    Span<byte> cell = MapFixtures.LegacyUnit(map, x, y, height, MapFixtures.LegacyUnitSize);
    cell[6] = marker;
}

static class MapFixtures
{
    public const ushort XorWord = 0xAA38;
    public const int LegacyHeaderSize = 52;
    public const int EnHeaderSize = 54;
    public const int EiHeaderSize = 28;
    public const int LegacyUnitSize = 12;
    public const int NewUnitSize = 14;
    public const int ReturnUnitSize = 36;
    public const int EnUnitSize = 15;
    public const int EiUnitSize = 14;

    public static byte[] LegacyMap(ushort width, ushort height, int unitSize, bool crlf = false,
        byte version = 0, int trailingBytes = 0)
    {
        long totalLength = LegacyHeaderSize + checked((long)width * height * unitSize) + trailingBytes;
        if (totalLength > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(width), "test fixture exceeds addressable length");

        var data = new byte[(int)totalLength];
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0), width);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(2), height);
        if (crlf)
        {
            data[18] = 13;
            data[19] = 10;
        }
        data[28] = version;
        return data;
    }

    public static byte[] EnMap(ushort width, ushort height, int trailingBytes = 0)
    {
        long totalLength = EnHeaderSize + checked((long)width * height * EnUnitSize) + trailingBytes;
        if (totalLength > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(width), "test fixture exceeds addressable length");

        var data = new byte[(int)totalLength];
        data[0] = 16;
        _ = Encoding.ASCII.GetBytes("Map 2010 Ver 1.0".AsSpan(), data.AsSpan(1, 16));
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(21), (ushort)(width ^ XorWord));
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(25), (ushort)(height ^ XorWord));
        return data;
    }

    public static byte[] EiMap(ushort width, ushort height)
    {
        long cells = (long)width * height;
        long totalLength = EiHeaderSize + cells * 3 / 4 + cells * EiUnitSize;
        if (totalLength > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(width), "test fixture exceeds addressable length");

        var data = new byte[(int)totalLength];
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(22), width);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(24), height);
        return data;
    }

    public static Span<byte> LegacyUnit(byte[] map, int x, int y, int height, int unitSize) =>
        map.AsSpan(LegacyHeaderSize + (x * height + y) * unitSize, unitSize);

    public static Span<byte> EnUnit(byte[] map, int x, int y, int height) =>
        map.AsSpan(EnHeaderSize + (x * height + y) * EnUnitSize, EnUnitSize);

    public static Span<byte> EiUnit(byte[] map, int width, int height, int x, int y)
    {
        int cellCount = checked(width * height);
        int payloadOffset = checked(EiHeaderSize + cellCount / 4 * 3);
        return map.AsSpan(payloadOffset + (x * height + y) * EiUnitSize, EiUnitSize);
    }

    public static void WriteLegacyCell(Span<byte> unit, ushort background = 0, ushort foreground = 0,
        byte door = 0)
    {
        unit.Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(unit[0..], background);
        BinaryPrimitives.WriteUInt16LittleEndian(unit[4..], foreground);
        unit[6] = door;
    }

    public static void WriteEnCell(Span<byte> unit, ushort background = 0, ushort backgroundNot = 0,
        ushort mid = 0, ushort foreground = 0, byte door = 0)
    {
        unit.Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(unit[0..], (ushort)(background ^ XorWord));
        BinaryPrimitives.WriteUInt16LittleEndian(unit[2..], (ushort)(backgroundNot ^ XorWord));
        BinaryPrimitives.WriteUInt16LittleEndian(unit[4..], (ushort)(mid ^ XorWord));
        BinaryPrimitives.WriteUInt16LittleEndian(unit[6..], (ushort)(foreground ^ XorWord));
        unit[8] = door;
    }

    public static void WriteEiCell(Span<byte> unit, byte flag, byte door)
    {
        unit.Fill(0xA5);
        unit[0] = flag;
        unit[9] = door;
    }
}

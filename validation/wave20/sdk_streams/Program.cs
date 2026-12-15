using System.Buffers.Binary;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static MemoryStream MakePe(uint timestamp)
{
    byte[] image = new byte[0x100 + 248];
    image[0] = (byte)'M'; image[1] = (byte)'Z';
    BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(0x3c, 4), 0x100);
    // SDK.ReadBuildTime reads TImageDosHeader._lfanew, then a complete TImageNtHeaders;
    // it doesn't validate either signature before using FileHeader.TimeDateStamp.
    BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x108, 4), timestamp);
    return new MemoryStream(image);
}

static double DelphiExpected(uint timestamp)
{
    int usec = unchecked((int)timestamp);
    return unchecked(usec + 28_800) / 86_400.0 + 25569.0;
}

using (var image = MakePe(1_700_000_000))
    Check(ClientSdkReadBuildTime.FromPeStream(image) == DelphiExpected(1_700_000_000),
        "PE COFF timestamp is converted with fixed UTC+8 and Delphi TDateTime epoch");

using (var image = MakePe(uint.MaxValue))
    Check(ClientSdkReadBuildTime.FromPeStream(image) == DelphiExpected(uint.MaxValue),
        "Delphi LongInt timestamp keeps signed high-bit and unchecked pre-division addition");

using (var nonPe = MakePe(1234))
{
    nonPe.Position = 0;
    nonPe.WriteByte(0); // DOS magic isn't checked by the Delphi routine.
    Check(ClientSdkReadBuildTime.FromPeStream(nonPe) == DelphiExpected(1234),
        "source behavior reads timestamp without validating DOS/PE signatures");
}

using (var malformed = new MemoryStream(new byte[] { 1, 2, 3 }))
    Check(ClientSdkReadBuildTime.FromPeStream(malformed) == DelphiExpected(0),
        "short/invalid executable returns zero-timestamp UTC+8 date");

Check(ClientSdkReadBuildTime.FromTimestamp(0) == new DateTime(1970, 1, 1, 8, 0, 0).ToOADate(),
    "zero timestamp fallback is 1970-01-01 08:00:00 in Delphi date units");

byte[] truncatedNt = new byte[64 + 24];
BinaryPrimitives.WriteInt32LittleEndian(truncatedNt.AsSpan(0x3c, 4), 64);
BinaryPrimitives.WriteUInt32LittleEndian(truncatedNt.AsSpan(72, 4), 9876);
using (var truncated = new MemoryStream(truncatedNt))
    Check(ClientSdkReadBuildTime.FromPeStream(truncated) == DelphiExpected(0),
        "partial TImageNtHeaders leaves the initialized timestamp at zero");

string sourcePath = Path.Combine(AppContext.BaseDirectory, "SDK.pas");
if (File.Exists(sourcePath))
{
    string pas = File.ReadAllText(sourcePath);
    Check(pas.Contains("nUsec := ntHeader.FileHeader.TimeDateStamp", StringComparison.Ordinal) &&
          pas.Contains("((nUSec + (3600 * 8)) / 86400) + UnixStartDate", StringComparison.Ordinal),
        "candidate is anchored to the active Delphi ReadBuildTime timestamp and UTC+8 formula");
}

Console.WriteLine("Client SDK PE build-time checks passed.");

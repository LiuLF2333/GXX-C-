using System.Buffers.Binary;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

DirectoryInfo? workspaceDirectory = new(AppContext.BaseDirectory);
while (workspaceDirectory is not null && !File.Exists(Path.Combine(workspaceDirectory.FullName, "GameOfGeeM2/Client-HGE/MapUnit.pas")))
    workspaceDirectory = workspaceDirectory.Parent;
string workspace = workspaceDirectory?.FullName
    ?? throw new DirectoryNotFoundException("Could not locate GameOfGeeM2/Client-HGE/MapUnit.pas from validator output.");
string pascal = File.ReadAllText(Path.Combine(workspace, "GameOfGeeM2/Client-HGE/MapUnit.pas"));
string project = File.ReadAllText(Path.Combine(workspace, "GameOfGeeM2/Client-HGE/Client.dproj"));
Check(project.Contains("<ProjectVersion>19.2</ProjectVersion>", StringComparison.Ordinal),
    "source project identifies Delphi 10.3 Rio Unicode Char semantics");
Check(pascal.Contains("TEIMapHeader = packed record", StringComparison.Ordinal) &&
      pascal.Contains("EventFileIdx:Char;", StringComparison.Ordinal) &&
      pascal.Contains("FogColor:Char;", StringComparison.Ordinal),
    "source header contains two Unicode Char fields");
Check(MapHeaderInfo.Legend3Size == 30, "Delphi packed Legend3 header size includes two 2-byte Char values");
Check(pascal.Contains("SizeOf(TEIMapHeader) + (EIMapHeader.Width * EIMapHeader.Height * SizeOf(TEIMapTileInfo) div 4)", StringComparison.Ordinal),
    "source uses packed header size when recognizing Legend3 files");

byte[] file = new byte[30 + 4 * 3 / 4 + 4 * 14];
BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(22), 2);
BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(24), 2);
MapHeaderInfo header = MapFileCodec.ReadHeader(new MemoryStream(file));
Check(header.Format == MapFormat.Legend3 && header.DataOffset == 30 && header.Width == 2 && header.Height == 2,
    "30-byte Legend3 header recognized at source-derived offsets");

byte[] old28 = new byte[28 + 3 + 56];
BinaryPrimitives.WriteUInt16LittleEndian(old28.AsSpan(22), 2);
BinaryPrimitives.WriteUInt16LittleEndian(old28.AsSpan(24), 2);
MapHeaderInfo oldHeader = MapFileCodec.ReadHeader(new MemoryStream(old28));
Check(oldHeader.Format != MapFormat.Legend3, "28-byte non-Delphi-Unicode header is not accepted as Legend3");

Console.WriteLine("MapUnit Delphi 10.3 Legend3 header ABI checks passed.");

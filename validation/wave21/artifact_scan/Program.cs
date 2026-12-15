using System.Buffers.Binary;
using System.Security.Cryptography;

// This check is deliberately a file-format inspection. It never loads, maps,
// invokes, or otherwise executes any DLL. ClientBass/BASS artifacts and the
// quarantined ProjectAudit checker are outside the migration and are skipped.
string root = FindWorkspaceRoot();
string port = Path.Combine(root, "GameOfGeeM2", "CSharpPort");
var outputRoots = new List<string>();
AddIfDirectory(outputRoots, Path.Combine(port, "bin", "Release"));
string validation = Path.Combine(port, "validation");
if (Directory.Exists(validation))
{
    foreach (string dir in Directory.EnumerateDirectories(validation, "*", SearchOption.AllDirectories))
    {
        if (Path.GetFileName(dir).Equals("Release", StringComparison.OrdinalIgnoreCase) &&
            Path.GetFileName(Path.GetDirectoryName(dir) ?? string.Empty).Equals("bin", StringComparison.OrdinalIgnoreCase))
            outputRoots.Add(dir);
    }
}

int inspected = 0;
int skipped = 0;
foreach (string outputRoot in outputRoots.Distinct(StringComparer.OrdinalIgnoreCase))
{
    foreach (string path in Directory.EnumerateFiles(outputRoot, "*.dll", SearchOption.AllDirectories))
    {
        if (IsExcluded(path))
        {
            skipped++;
            continue;
        }

        ushort machine = InspectPe(path);
        inspected++;
        byte[] hash;
        using (FileStream stream = File.OpenRead(path))
            hash = SHA256.HashData(stream);
        Console.WriteLine($"OK PE=0x{machine:x4} {Path.GetRelativePath(port, path)} {Convert.ToHexString(hash).ToLowerInvariant()}");
    }
}

if (inspected == 0)
    throw new InvalidOperationException("No Release/Debug managed DLL artifacts were found to inspect.");

Console.WriteLine($"Artifact safety checks passed: {inspected} inspected, {skipped} excluded ClientBass/BASS artifacts.");

static bool IsExcluded(string path)
{
    string normalized = path.Replace('\\', '/');
    string file = Path.GetFileName(path);
    return file.Equals("ClientBass.ProjectAudit.Check.dll", StringComparison.OrdinalIgnoreCase) ||
           normalized.Contains("ClientBass", StringComparison.OrdinalIgnoreCase) ||
           normalized.Contains("/BASS/", StringComparison.OrdinalIgnoreCase) ||
           normalized.Contains("bass.dll", StringComparison.OrdinalIgnoreCase);
}

static ushort InspectPe(string path)
{
    using FileStream stream = File.OpenRead(path);
    if (stream.Length < 64) throw new InvalidDataException($"DLL too small: {path}");
    Span<byte> dos = stackalloc byte[64];
    ReadExactly(stream, dos);
    if (dos[0] != (byte)'M' || dos[1] != (byte)'Z') throw new InvalidDataException($"Missing MZ header: {path}");
    int peOffset = BinaryPrimitives.ReadInt32LittleEndian(dos[0x3c..]);
    if (peOffset < 64 || peOffset > stream.Length - 24) throw new InvalidDataException($"Invalid PE offset: {path}");
    stream.Position = peOffset;
    Span<byte> pe = stackalloc byte[24];
    ReadExactly(stream, pe);
    if (pe[0] != (byte)'P' || pe[1] != (byte)'E' || pe[2] != 0 || pe[3] != 0)
        throw new InvalidDataException($"Missing PE signature: {path}");
    ushort machine = BinaryPrimitives.ReadUInt16LittleEndian(pe[4..]);
    if (machine == 0)
        throw new InvalidDataException($"Missing PE machine metadata: {path}");
    return machine;
}

static void ReadExactly(Stream stream, Span<byte> buffer)
{
    int offset = 0;
    while (offset < buffer.Length)
    {
        int read = stream.Read(buffer[offset..]);
        if (read == 0) throw new EndOfStreamException();
        offset += read;
    }
}

static void AddIfDirectory(List<string> roots, string path)
{
    if (Directory.Exists(path)) roots.Add(path);
}

static string FindWorkspaceRoot()
{
    for (DirectoryInfo? dir = new(Environment.CurrentDirectory); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "GameOfGeeM2", "CSharpPort", "README.md")))
            return dir.FullName;
    throw new DirectoryNotFoundException("Could not find workspace root.");
}


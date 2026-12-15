using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;

string gameRoot = FindGameRoot();
ValidateDelphiRegistrations(gameRoot);
ValidateProjectCompileSet(gameRoot);
ValidateOwnershipManifest(gameRoot);
ValidateManagedLoaderBoundary(gameRoot);
ValidatePayloadSourceManifest(gameRoot);
Console.WriteLine("Wave14 ClientBass project audit checks passed.");

static string FindGameRoot()
{
    // Normal runs start under bin/, while CI/audit harnesses may redirect output
    // to a temporary directory. Include the current working directory as a
    // fallback so relocating the checker output does not change what it audits.
    IEnumerable<DirectoryInfo> starts =
    [
        new DirectoryInfo(AppContext.BaseDirectory),
        new DirectoryInfo(Environment.CurrentDirectory)
    ];
    foreach (DirectoryInfo start in starts.DistinctBy(directory => directory.FullName, StringComparer.OrdinalIgnoreCase))
    {
        for (DirectoryInfo? directory = start; directory is not null; directory = directory.Parent)
        {
            foreach (string candidate in new[]
            {
                directory.FullName,
                Path.Combine(directory.FullName, "GameOfGeeM2")
            })
            {
                if (File.Exists(Path.Combine(candidate, "Client-HGE", "Client.dpr")) &&
                    File.Exists(Path.Combine(candidate, "CSharpPort", "ClientBass.Port.csproj")))
                    return candidate;
            }
        }
    }

    throw new DirectoryNotFoundException("Could not locate the GameOfGeeM2 source root.");
}

static string Read(string root, string relativePath) => File.ReadAllText(Path.Combine(root, relativePath));

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void ValidateDelphiRegistrations(string root)
{
    string client = Read(root, "Client-HGE/Client.dpr");
    string bassSound = Read(root, "Client-HGE/Bass/BassSound.pas");
    string bass = Read(root, "Client-HGE/Bass/Bass.pas");

    Check(client.Contains("BassSound in 'Bass\\BassSound.pas'", StringComparison.Ordinal),
        "Client.dpr registers BassSound.pas");
    Check(bassSound.Contains("Bass;", StringComparison.Ordinal),
        "BassSound.pas directly uses Bass");
    Check(bass.Contains("Classes, SysUtils, BassDllFiles, DLLLoader", StringComparison.Ordinal),
        "Bass.pas uses both embedded resource and PE loader units");
}

static void ValidateProjectCompileSet(string root)
{
    string projectPath = Path.Combine(root, "CSharpPort", "ClientBass.Port.csproj");
    XDocument project = XDocument.Load(projectPath);
    string[] sources = project.Descendants("Compile")
        .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
        .Select(path => path.Replace('/', '\\'))
        .Order(StringComparer.OrdinalIgnoreCase)
        .ToArray();
    string[] expected =
    [
        @"staged\Client-HGE\Bass\Bass.cs",
        @"staged\Client-HGE\Bass\BassSound.cs",
        @"staged\Client-HGE\Bass\BassDllFiles.cs",
        @"staged\Client-HGE\SoundUtil.cs",
        @"staged\M2Engine\GrobalItemRecords.cs"
    ];
    Array.Sort(expected, StringComparer.OrdinalIgnoreCase);
    Check(sources.SequenceEqual(expected, StringComparer.OrdinalIgnoreCase),
        "ClientBass project Compile items match its five explicit production sources");

    XElement? properties = project.Root?.Element("PropertyGroup");
    Check((string?)properties?.Element("TargetFramework") == "net10.0-windows" &&
          (string?)properties?.Element("PlatformTarget") is null,
        "ClientBass targets Windows without restricting callers to x86");
}

static void ValidateOwnershipManifest(string root)
{
    using JsonDocument manifest = JsonDocument.Parse(Read(root, "CSharpPort/validation/wave11/audit-assignments.json"));
    var candidates = manifest.RootElement.GetProperty("tasks").EnumerateArray()
        .SelectMany(task => task.GetProperty("files").EnumerateArray())
        .Where(file => file.GetProperty("source").GetString() is string source &&
            source.StartsWith("Client-HGE\\Bass\\", StringComparison.Ordinal))
        .ToDictionary(file => file.GetProperty("source").GetString()!, file => file, StringComparer.OrdinalIgnoreCase);

    Check(candidates.Count == 4, "wave11 ownership manifest has the four client Bass Pascal units");
    Check(candidates["Client-HGE\\Bass\\Bass.pas"].GetProperty("stagedCandidates").EnumerateArray()
              .Any(path => path.GetString() == "CSharpPort\\staged\\Client-HGE\\Bass\\Bass.cs") &&
          candidates["Client-HGE\\Bass\\BassSound.pas"].GetProperty("stagedCandidates").EnumerateArray()
              .Any(path => path.GetString() == "CSharpPort\\staged\\Client-HGE\\Bass\\BassSound.cs") &&
          candidates["Client-HGE\\Bass\\BassDllFiles.pas"].GetProperty("stagedCandidates").EnumerateArray()
              .Any(path => path.GetString() == "CSharpPort\\staged\\Client-HGE\\Bass\\BassDllFiles.cs") &&
          candidates["Client-HGE\\Bass\\DLLLoader.pas"].GetProperty("stagedCandidates").EnumerateArray()
              .Any(path => path.GetString() == "CSharpPort\\staged\\Client-HGE\\Bass\\DLLLoader.cs"),
        "all four Pascal units have matching owned staged candidates");
}

static void ValidateManagedLoaderBoundary(string root)
{
    string bass = Read(root, "CSharpPort/staged/Client-HGE/Bass/Bass.cs");
    string loader = Read(root, "CSharpPort/staged/Client-HGE/Bass/DLLLoader.cs");
    string project = Read(root, "CSharpPort/ClientBass.Port.csproj");

    Check(bass.Contains("NativeLibrary.Load(\"bass.dll\")", StringComparison.Ordinal) &&
          !bass.Contains("BassDllFiles.GetDllStream(", StringComparison.Ordinal) &&
          !bass.Contains("new DllLoader(", StringComparison.Ordinal) &&
          !bass.Contains(".Load(stream)", StringComparison.Ordinal),
        "managed Bass resolves exports from the OS-loaded bass.dll and does not invoke the embedded loader");
    Check(loader.Contains("if (!OperatingSystem.IsWindows())", StringComparison.Ordinal) &&
          loader.Contains("if (Environment.Is64BitProcess)", StringComparison.Ordinal) &&
          loader.Contains("requires an x86 process", StringComparison.Ordinal),
        "staged PE loader rejects non-Windows and non-x86 processes");
    Check(!project.Contains("staged\\Client-HGE\\Bass\\DLLLoader.cs", StringComparison.Ordinal),
        "the unreferenced PE loader is not added as a production Compile item");
}

static void ValidatePayloadSourceManifest(string root)
{
    // Keep the compressed native fixture out of this audit assembly.  Embedding an
    // opaque PE blob in a checker DLL is a common heuristic trigger.  This check
    // records encoded-byte provenance only; it never inflates, loads, or executes native code.
    string source = Read(root, "CSharpPort/staged/Client-HGE/Bass/BassDllFiles.cs");
    string manifestPath = Path.Combine(root, "CSharpPort/validation/wave14/project_clientbass/payload-manifest.json");
    using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
    JsonElement payload = manifest.RootElement.GetProperty("bassPayload");
    int expectedCompressedLength = payload.GetProperty("compressedLength").GetInt32();
    string expectedCompressedSha256 = payload.GetProperty("compressedSha256").GetString() ?? string.Empty;
    Check(payload.GetProperty("uncompressedLength").GetInt32() == 100408 &&
          payload.GetProperty("uncompressedSha256").GetString() ==
              "5CE72179B327B79AF31A1824430AB6F86E3A6ED46D858E0A799B6B65999D5E0E" &&
          payload.GetProperty("peMachine").GetString() == "I386",
        "payload manifest preserves the reviewed BASS fixture metadata");
    const string marker = "private const string CompressedPayload =";
    int markerStart = source.IndexOf(marker, StringComparison.Ordinal);
    Check(markerStart >= 0, "BassDllFiles.cs declares CompressedPayload");
    int initializerEnd = source.IndexOf(';', markerStart);
    Check(initializerEnd > markerStart, "CompressedPayload initializer is complete");
    string initializer = source[markerStart..initializerEnd];
    string encoded = string.Concat(
        System.Text.RegularExpressions.Regex.Matches(initializer, "\\\"([A-Za-z0-9+/=]+)\\\"")
            .Select(match => match.Groups[1].Value));
    Check(encoded.Length > 0 && encoded.Length % 4 == 0, "CompressedPayload contains valid base64 data");
    byte[] compressed = Convert.FromBase64String(encoded);
    Check(compressed.Length == expectedCompressedLength &&
          Convert.ToHexString(SHA256.HashData(compressed)) == expectedCompressedSha256,
        "CompressedPayload source bytes match the reviewed fixture manifest");
}


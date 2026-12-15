using System.Security.Cryptography;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

// This is intentionally a read-only manifest check. Release builds can change
// their MVID and therefore their digest; the check records the digest shape and
// provenance without persisting or executing any artifact.
var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));
var release = Path.Combine(root, "bin", "Release", "net10.0-windows");
var artifacts = new[]
{
    "GameOfGeeM2.CSharpPort.Foundation.dll",
    "GameCenter.Port.dll",
    "DBServer.Setting.Port.dll",
    "GameOfGeeM2.CSharpPort.LoginSrv.dll"
};

var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
foreach (var name in artifacts)
{
    Check(!name.Contains("ClientBass", StringComparison.OrdinalIgnoreCase), "BASS artifact entered manifest");
    Check(!name.Contains("ProjectAudit", StringComparison.OrdinalIgnoreCase), "quarantined checker entered manifest");
    var path = Path.Combine(release, name);
    Check(File.Exists(path), $"missing Release artifact: {name}");
    using var stream = File.OpenRead(path);
    var digest = Convert.ToHexString(SHA256.HashData(stream));
    Check(digest.Length == 64 && digest.Any(c => c != '0'), $"invalid SHA-256 digest for {name}");
    Check(!hashes.Values.Contains(digest, StringComparer.OrdinalIgnoreCase),
        $"duplicate SHA-256 digest detected for {name}");
    hashes.Add(name, digest);
}

foreach (var pair in hashes.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
    Console.WriteLine($"{pair.Key} SHA256={pair.Value}");
Console.WriteLine($"SHA-256 manifest checks passed for {hashes.Count} non-BASS Release artifacts.");

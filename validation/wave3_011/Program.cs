using System.Security.Cryptography;
using GameOfGeeM2.CSharp.ClientHge;

var api = new FakeProcessApi();
api.DecryptedOverrides["ZpVaIgHPDgXBaaXcUekY"] = "Acme Trusted Publisher";
var checker = new TCheckProcessModules(api);
Check(api.Decrypted.Count == 60 && api.Decrypted[0] == "cQHSXsW?PoUSQfMRTsbJ", "embedded copyright list decrypted on init");
Check(checker.System32Path == "c:\\windows\\system32\\" && checker.SysWOW64Path == "c:\\windows\\syswow64\\", "system directory normalization");
Check(checker.GetSpecialFolderDir(SpecialFolderIds.Personal) == "special:5", "CSIDL adapter forwarding");

checker.ReplaceServerModuleMd5(new[] { "SERVER-HASH" });
checker.ReplaceBlackModuleMd5(new[] { "BLOCKED-HASH" });
api.Md5["C:\\mods\\black.dll"] = "BLOCKED-HASH";
api.Md5["C:\\mods\\trusted.dll"] = "SERVER-HASH";
api.Md5["C:\\mods\\vendor.dll"] = "other-hash";
api.Md5["C:\\mods\\copyright.dll"] = "other-hash";
api.Copyrights["C:\\mods\\copyright.dll"] = "Acme Trusted Publisher, Inc.";

Check(!checker.CheckProcessModule("C:\\mods\\black.dll"), "blacklisted module md5 has precedence over copyright");
Check(checker.BlackModuleList.SequenceEqual(new[] { "C:\\mods\\black.dll" }), "blacklisted module path is recorded");
Check(checker.CheckProcessModule("C:\\mods\\trusted.dll"), "server-known module hash accepted");
Check(checker.CheckProcessModule("C:\\mods\\copyright.dll"), "copyright substring whitelist accepted before known hash comparison");
Check(!checker.CheckProcessModule("C:\\mods\\vendor.dll"), "unrecognized module rejected");
var md5Reads = api.FileHashReads;
Check(!checker.CheckProcessModule("C:\\mods\\vendor.dll") && api.FileHashReads == md5Reads, "unknown module cache avoids repeat file hashing");
Check(!checker.CheckProcessModule("C:\\mods\\VENDOR.dll") && api.FileHashReads == md5Reads + 1, "THashList path keys remain case-sensitive");

api.Modules[10] = new[] { "C:\\Windows\\system32\\a.dll", "D:\\Client\\Client.exe" };
api.Modules[20] = new[] { "D:\\Client\\client.exe", "D:\\Client\\unknown.dll" };
api.Processes = new[] { new ProcessDescriptor(10, "first"), new ProcessDescriptor(20, "second") };
var current = checker.FindProcessContainingExecutable("D:\\Client\\Client.exe");
Check(current?.Process.ProcessId == 20, "source scan keeps last process whose module list contains executable");
Check(current!.Modules.SequenceEqual(new[] { "d:\\client\\client.exe", "d:\\client\\unknown.dll" }), "the selected process returns its normalized module list in traversal order");

api.ImagePaths["20"] = "D:\\Client\\Client.exe";
api.ImagePaths["30"] = "C:\\Tools\\blocked.exe";
api.Md5["D:\\Client\\Client.exe"] = "good-process";
api.Md5["C:\\Tools\\blocked.exe"] = "PROCESS-BLOCK-HASH";
api.Processes = new[] { new ProcessDescriptor(0, "idle"), new ProcessDescriptor(20, "client"), new ProcessDescriptor(30, "blocked") };
var blocked = checker.FindBlacklistedProcess(new[] { "PROCESS-BLOCK-HASH" });
Check(blocked is { ProcessId: 30, ProcessName: "blocked", Md5: "PROCESS-BLOCK-HASH" }, "process scan ignores pid zero and returns first executable md5 hit");
Check(checker.FindBlacklistedProcess(new[] { "process-block-hash" })?.ProcessId == 30, "THashedStringList process blacklist lookup is case-insensitive");

api.Modules[40] = new[] { "C:\\mods\\black.dll", "C:\\mods\\known.dll" };
api.Md5["c:\\mods\\known.dll"] = "SERVER-HASH";
api.Md5["c:\\mods\\black.dll"] = "BLOCKED-HASH";
var untrusted = checker.FindUntrustedModules(40);
Check(untrusted.SequenceEqual(new[] { "c:\\mods\\black.dll" }), "enumerated module scanner reports only untrusted modules");

var temp = Path.Combine(Path.GetTempPath(), "gxx-checkprocessmodules-" + Guid.NewGuid().ToString("N") + ".tmp");
try
{
    File.WriteAllText(temp, "md5-compat");
    var md5Api = new WindowsProcessModuleApi(value => value);
    Check(md5Api.GetFileMd5(temp) == Convert.ToHexString(MD5.HashData(File.ReadAllBytes(temp))).ToLowerInvariant(), "Windows implementation computes lowercase RivestFile-compatible MD5");
}
finally { File.Delete(temp); }

Console.WriteLine("wave3_011 module trust, enumeration, blacklist, and MD5 checks passed");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"check failed: {message}");
}

sealed class FakeProcessApi : IProcessModuleApi
{
    public Dictionary<string, string> Md5 { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> Copyrights { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> ImagePaths { get; } = new(StringComparer.Ordinal);
    public Dictionary<int, string[]> Modules { get; } = new();
    public Dictionary<string, string> DecryptedOverrides { get; } = new(StringComparer.Ordinal);
    public List<string> Decrypted { get; } = new();
    public IReadOnlyList<ProcessDescriptor> Processes { get; set; } = Array.Empty<ProcessDescriptor>();
    public int FileHashReads { get; private set; }
    public string GetSpecialFolderPath(int csidl) => csidl switch
    {
        SpecialFolderIds.System => "C:\\Windows\\System32",
        SpecialFolderIds.SystemX86 => "C:\\Windows\\SysWOW64",
        _ => $"special:{csidl}"
    };
    public IReadOnlyList<ProcessDescriptor> EnumerateProcesses() => Processes;
    public IReadOnlyList<string> EnumerateModules(int processId) => Modules.GetValueOrDefault(processId) ?? Array.Empty<string>();
    public string? GetProcessImagePath(int processId) => ImagePaths.GetValueOrDefault(processId.ToString());
    public string GetFileMd5(string fileName)
    {
        FileHashReads++;
        return Md5.GetValueOrDefault(fileName, string.Empty);
    }
    public string GetLegalCopyright(string fileName) => Copyrights.GetValueOrDefault(fileName, string.Empty);
    public string DecryptCopyrightString(string encryptedText)
    {
        Decrypted.Add(encryptedText);
        return DecryptedOverrides.GetValueOrDefault(encryptedText, string.Empty);
    }
}

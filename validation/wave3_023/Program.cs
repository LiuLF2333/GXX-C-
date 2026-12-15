using System.Security.Cryptography;
using GameOfGeeM2.CSharp.ClientHge;

var api = new FakeProcessApi();
api.Copyrights["C:\\mods\\black.dll"] = "Trusted Publisher";
api.Copyrights["C:\\mods\\copyright.dll"] = "trusted publisher, inc.";
api.DecryptedOverrides["cQHSXsW?PoUSQfMRTsbJ"] = "Trusted Publisher";
api.Md5["C:\\mods\\black.dll"] = "blocked-hash";
api.Md5["C:\\mods\\known.dll"] = "known-hash";
api.Md5["C:\\mods\\unknown.dll"] = "unknown-hash";
api.Md5["d:\\client\\client.exe"] = "known-hash";

var checker = new TCheckProcessModules(api);
Require(api.Decrypted.Count == 60, "copyright allow-list decrypted on initialization");
checker.ReplaceServerModuleMd5(new[] { "known-hash" });
checker.ReplaceBlackModuleMd5(new[] { "blocked-hash" });

Require(!checker.CheckProcessModule("C:\\mods\\black.dll"), "blacklist hash takes precedence over trusted copyright");
Require(checker.BlackModuleList.Contains("C:\\mods\\black.dll"), "blacklisted module path remembered");
Require(checker.CheckProcessModule("C:\\mods\\copyright.dll"), "copyright substring is trusted before hash allow-list check");
Require(checker.CheckProcessModule("C:\\mods\\known.dll"), "server hash is trusted");
Require(!checker.CheckProcessModule("C:\\mods\\unknown.dll"), "unknown module rejected");
int hashReads = api.HashReads;
Require(!checker.CheckProcessModule("C:\\mods\\unknown.dll") && api.HashReads == hashReads,
    "unknown path cache suppresses later hash and metadata reads");
Require(!checker.CheckProcessModule("C:\\mods\\UNKNOWN.dll") && api.HashReads == hashReads + 1,
    "module path cache uses case-sensitive Delphi hash-list keys");

api.Processes = new[] { new ProcessDescriptor(11, "first"), new ProcessDescriptor(22, "last") };
api.Modules[11] = new[] { "D:\\Client\\Client.exe", "D:\\Client\\a.dll" };
api.Modules[22] = new[] { "d:\\client\\CLIENT.EXE", "D:\\Client\\b.dll" };
var found = checker.FindProcessContainingExecutable("D:\\Client\\Client.exe");
Require(found?.Process.ProcessId == 22, "last process containing normalized executable is retained");
Require(found!.Modules.SequenceEqual(new[] { "d:\\client\\client.exe", "d:\\client\\b.dll" }),
    "module traversal order preserved after path normalization");
Require(checker.GetModulesForProcess(22).SequenceEqual(found.Modules), "module enumeration API forwarded");
Require(checker.FindUntrustedModules(22).SequenceEqual(new[] { "d:\\client\\b.dll" }),
    "untrusted enumerated modules are returned");

api.Processes = new[] { new ProcessDescriptor(0, "idle"), new ProcessDescriptor(22, "client"), new ProcessDescriptor(33, "blocked") };
api.ImagePaths[22] = "D:\\Client\\Client.exe";
api.ImagePaths[33] = "C:\\Tools\\blocked.exe";
api.Md5["C:\\Tools\\blocked.exe"] = "process-blacklist";
api.Md5["D:\\Client\\Client.exe"] = "allowed-process";
api.Md5["C:\\Tools\\blocked.exe"] = "process-blacklist";
var blacklisted = checker.FindBlacklistedProcess(new[] { "process-blacklist" });
Require(blacklisted is { ProcessId: 33, ProcessName: "blocked", Md5: "process-blacklist" },
    "process scan skips PID zero and returns first executable hash hit");
Require(checker.FindBlacklistedProcess(new[] { "PROCESS-BLACKLIST" })?.ProcessId == 33,
    "process hash list follows TStringList's default case-insensitive IndexOf");

string tempFile = Path.Combine(Path.GetTempPath(), "wave3-023-md5-" + Guid.NewGuid().ToString("N"));
try
{
    File.WriteAllText(tempFile, "md5-compatibility");
    var windowsApi = new WindowsProcessModuleApi(value => value);
    string expectedLower = Convert.ToHexStringLower(MD5.HashData(File.ReadAllBytes(tempFile)));
    Require(windowsApi.GetFileMd5(tempFile) == expectedLower, "RivestFile output is lowercase hexadecimal");
    Require(windowsApi.GetFileMd5(tempFile + ".missing") == "d41d8cd98f00b204e9800998ecf8427e",
        "source MD5File returns empty-content digest on open failure");
}
finally { File.Delete(tempFile); }

Require(SpecialFolderIds.MyDocuments == SpecialFolderIds.Personal && SpecialFolderIds.FlagCreate == 0x8000 &&
        SpecialFolderIds.FlagMask == 0xFF00, "CSIDL aliases and flags retained");

Console.WriteLine("wave3_023 process/module checks passed");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeProcessApi : IProcessModuleApi
{
    public Dictionary<string, string> Md5 { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> Copyrights { get; } = new(StringComparer.Ordinal);
    public Dictionary<int, string> ImagePaths { get; } = new();
    public Dictionary<int, string[]> Modules { get; } = new();
    public Dictionary<string, string> DecryptedOverrides { get; } = new(StringComparer.Ordinal);
    public List<string> Decrypted { get; } = new();
    public IReadOnlyList<ProcessDescriptor> Processes { get; set; } = Array.Empty<ProcessDescriptor>();
    public int HashReads { get; private set; }

    public string GetSpecialFolderPath(int csidl) => csidl switch
    {
        SpecialFolderIds.System => "C:\\Windows\\System32",
        SpecialFolderIds.SystemX86 => "C:\\Windows\\SysWOW64",
        _ => $"folder:{csidl}"
    };

    public IReadOnlyList<ProcessDescriptor> EnumerateProcesses() => Processes;
    public IReadOnlyList<string> EnumerateModules(int processId) => Modules.GetValueOrDefault(processId) ?? Array.Empty<string>();
    public string? GetProcessImagePath(int processId) => ImagePaths.GetValueOrDefault(processId);

    public string GetFileMd5(string fileName)
    {
        HashReads++;
        return Md5.GetValueOrDefault(fileName, string.Empty);
    }

    public string GetLegalCopyright(string fileName) => Copyrights.GetValueOrDefault(fileName, string.Empty);

    public string DecryptCopyrightString(string encryptedText)
    {
        Decrypted.Add(encryptedText);
        return DecryptedOverrides.GetValueOrDefault(encryptedText, string.Empty);
    }
}

using System.Security.Cryptography;
using GameOfGeeM2.CSharp.ClientHge;

var api = new FakeProcessModuleApi();
api.DecryptedOverrides["ZpVaIgHPDgXBaaXcUekY"] = "Acme Trusted Publisher";
var checker = new TCheckProcessModules(api);

Check(api.Decrypted.Count == 60 && api.Decrypted[0] == "cQHSXsW?PoUSQfMRTsbJ",
    "all embedded copyright strings decrypt in source order");
Check(checker.System32Path == "c:\\windows\\system32\\" && checker.SysWOW64Path == "c:\\windows\\syswow64\\",
    "system directories are lowercased and terminated with a separator");
Check(checker.GetSpecialFolderDir(SpecialFolderIds.Personal) == "special:5",
    "special-folder lookups forward the legacy CSIDL unchanged");
Check(SpecialFolderIds.MyDocuments == 5 && SpecialFolderIds.System == 0x25 &&
      SpecialFolderIds.SystemX86 == 0x29 && SpecialFolderIds.FlagMask == 0xFF00,
    "legacy CSIDL aliases and flags retain their values");

api.GetFolders[SpecialFolderIds.SystemX86] = "C:\\Windows\\System32\\";
var sameSystemDirectoryChecker = new TCheckProcessModules(api);
Check(sameSystemDirectoryChecker.SysWOW64Path == string.Empty,
    "SystemX86 is omitted when it resolves to System");

checker.ReplaceServerModuleMd5(["SERVER-HASH"]);
checker.ReplaceBlackModuleMd5(["BLOCKED-HASH"]);
api.Md5["C:\\mods\\black.dll"] = "BLOCKED-HASH";
api.Copyrights["C:\\mods\\black.dll"] = "Acme Trusted Publisher";
api.Md5["C:\\mods\\trusted.dll"] = "SERVER-HASH";
api.Md5["C:\\mods\\copyright.dll"] = "OTHER-HASH";
api.Copyrights["C:\\mods\\copyright.dll"] = "Copyright Acme Trusted Publisher, Inc.";
api.Md5["C:\\mods\\unknown.dll"] = "OTHER-HASH";

Check(!checker.CheckProcessModule("C:\\mods\\black.dll"),
    "blacklisted hash takes precedence over whitelisted copyright text");
Check(checker.BlackModuleList.Contains("C:\\mods\\black.dll") &&
      !checker.UnknownModuleFileList.Contains("C:\\mods\\black.dll"),
    "blacklisted path is recorded separately from unknown paths");
Check(checker.CheckProcessModule("C:\\mods\\trusted.dll"), "server-known MD5 is trusted");
Check(checker.CheckProcessModule("C:\\mods\\copyright.dll"),
    "copyright containing a decrypted vendor substring is trusted");
int beforeTrustedCache = api.HashReads;
Check(checker.CheckProcessModule("C:\\mods\\copyright.dll") && api.HashReads == beforeTrustedCache,
    "accepted module paths are cached before hashing");
Check(!checker.CheckProcessModule("C:\\mods\\unknown.dll"), "unknown module is rejected");
int unknownHashReads = api.HashReads;
int unknownCopyrightReads = api.CopyrightReads;
Check(!checker.CheckProcessModule("C:\\mods\\unknown.dll") && api.HashReads == unknownHashReads &&
      api.CopyrightReads == unknownCopyrightReads,
    "unknown module cache avoids repeated hash and version-info reads");
Check(!checker.CheckProcessModule("C:\\mods\\UNKNOWN.dll") && api.HashReads == unknownHashReads + 1,
    "module trust and unknown caches preserve case-sensitive Delphi hash-list keys");

checker.AddTrustedModulePath("C:\\mods\\pretrusted.dll");
int beforePretrusted = api.HashReads;
Check(checker.CheckProcessModule("C:\\mods\\pretrusted.dll") && api.HashReads == beforePretrusted,
    "explicit trusted paths bypass file inspection");

checker.AddServerModuleMd5("OLD-HASH");
checker.ReplaceServerModuleMd5(["NEW-HASH"]);
Check(checker.ServerModuleMD5List.SequenceEqual(["NEW-HASH"]), "server hash replacement clears prior entries");
checker.AddBlackModuleMd5("OLD-BLOCKED");
checker.ReplaceBlackModuleMd5(["NEW-BLOCKED"]);
Check(checker.BlackModuleMD5List.SequenceEqual(["NEW-BLOCKED"]), "blacklist replacement clears prior entries");
checker.AddAddedModuleMd5("ADDED-HASH");
checker.ClearAddedModuleMd5();
Check(checker.AddedModuleMD5List.Count == 0, "uploaded module hash set can be cleared");

api.Modules[10] = ["C:\\Windows\\system32\\a.dll", "D:\\Client\\Client.exe", "", "D:\\Client\\a.dll"];
api.Modules[20] = ["d:\\client\\CLIENT.EXE", "D:\\Client\\unknown.dll"];
api.Processes = [new ProcessDescriptor(10, "first"), new ProcessDescriptor(20, "last")];
var selected = checker.FindProcessContainingExecutable("D:\\Client\\Client.exe");
Check(selected?.Process.ProcessId == 20, "last process whose modules contain the executable is retained");
Check(selected!.Modules.SequenceEqual(["d:\\client\\client.exe", "d:\\client\\unknown.dll"]),
    "module paths are expanded, lowercased, empty entries filtered, and traversal order retained");
Check(checker.GetModulesForProcess(10).SequenceEqual([
        "c:\\windows\\system32\\a.dll", "d:\\client\\client.exe", "d:\\client\\a.dll"]),
    "per-process enumeration normalizes each path and filters empty paths");
Check(checker.FindProcessContainingExecutable("E:\\missing.exe") is null,
    "no matching executable returns no process");

api.Processes = [new ProcessDescriptor(0, "idle"), new ProcessDescriptor(20, "client"),
    new ProcessDescriptor(30, "blocked"), new ProcessDescriptor(40, "no-path")];
api.ImagePaths[20] = "D:\\Client\\Client.exe";
api.ImagePaths[30] = "C:\\Tools\\blocked.exe";
api.ImagePaths[40] = "";
api.Md5["D:\\Client\\Client.exe"] = "allowed-process";
api.Md5["C:\\Tools\\blocked.exe"] = "PROCESS-BLOCK-HASH";
var blocked = checker.FindBlacklistedProcess(["process-block-hash"]);
Check(blocked is { ProcessId: 30, ProcessName: "blocked", ImagePath: "C:\\Tools\\blocked.exe", Md5: "PROCESS-BLOCK-HASH" },
    "process scan skips invalid PIDs and empty paths, then returns the first case-insensitive MD5 match");
Check(checker.FindBlacklistedProcess(["not-present"]) is null,
    "process scan returns null when no executable matches the MD5 blacklist");

api.Modules[50] = ["C:\\mods\\trusted.dll", "C:\\mods\\unknown.dll"];
checker.AddServerModuleMd5("SERVER-HASH");
api.Md5["c:\\mods\\unknown.dll"] = "UNKNOWN-ENUMERATED";
var enumeratedUntrusted = checker.FindUntrustedModules(50);
Check(enumeratedUntrusted.SequenceEqual(["c:\\mods\\unknown.dll"]),
    "module scanner returns normalized untrusted paths only");

string tempFile = Path.Combine(Path.GetTempPath(), "wave9-074-md5-" + Guid.NewGuid().ToString("N"));
try
{
    File.WriteAllText(tempFile, "legacy-md5-check");
    var windowsApi = new WindowsProcessModuleApi(value => value);
    string expected = Convert.ToHexStringLower(MD5.HashData(File.ReadAllBytes(tempFile)));
    Check(windowsApi.GetFileMd5(tempFile) == expected, "file hashing returns lowercase legacy MD5");
    Check(windowsApi.GetFileMd5(tempFile + ".missing") == "d41d8cd98f00b204e9800998ecf8427e",
        "failed legacy file opens hash as the empty stream");
}
finally
{
    File.Delete(tempFile);
}

Console.WriteLine("Wave9/074 CheckProcessModules production checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeProcessModuleApi : IProcessModuleApi
{
    public Dictionary<int, string> GetFolders { get; } = new();
    public Dictionary<string, string> Md5 { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Copyrights { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<int, string[]> Modules { get; } = new();
    public Dictionary<int, string> ImagePaths { get; } = new();
    public Dictionary<string, string> DecryptedOverrides { get; } = new(StringComparer.Ordinal);
    public List<string> Decrypted { get; } = new();
    public IReadOnlyList<ProcessDescriptor> Processes { get; set; } = Array.Empty<ProcessDescriptor>();
    public int HashReads { get; private set; }
    public int CopyrightReads { get; private set; }

    public string GetSpecialFolderPath(int csidl) => GetFolders.GetValueOrDefault(csidl) ?? csidl switch
    {
        SpecialFolderIds.System => "C:\\Windows\\System32",
        SpecialFolderIds.SystemX86 => "C:\\Windows\\SysWOW64",
        _ => $"special:{csidl}"
    };

    public IReadOnlyList<ProcessDescriptor> EnumerateProcesses() => Processes;
    public IReadOnlyList<string> EnumerateModules(int processId) => Modules.GetValueOrDefault(processId) ?? Array.Empty<string>();
    public string? GetProcessImagePath(int processId) => ImagePaths.GetValueOrDefault(processId);

    public string GetFileMd5(string fileName)
    {
        HashReads++;
        return Md5.GetValueOrDefault(fileName, string.Empty);
    }

    public string GetLegalCopyright(string fileName)
    {
        CopyrightReads++;
        return Copyrights.GetValueOrDefault(fileName, string.Empty);
    }

    public string DecryptCopyrightString(string encryptedText)
    {
        Decrypted.Add(encryptedText);
        return DecryptedOverrides.GetValueOrDefault(encryptedText, string.Empty);
    }
}

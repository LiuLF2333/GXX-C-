using System.Diagnostics;
using System.Security.Cryptography;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Subset of legacy CSIDL folder identifiers used by the client.</summary>
public static class SpecialFolderIds
{
    public const int Desktop = 0x00, Internet = 0x01, Programs = 0x02, Controls = 0x03,
        Printers = 0x04, Personal = 0x05, Favorites = 0x06, Startup = 0x07,
        Recent = 0x08, SendTo = 0x09, BitBucket = 0x0A, StartMenu = 0x0B,
        MyMusic = 0x0D, MyVideo = 0x0E, DesktopDirectory = 0x10, Drives = 0x11,
        Network = 0x12, NetHood = 0x13, Fonts = 0x14, Templates = 0x15,
        CommonStartMenu = 0x16, CommonPrograms = 0x17, CommonStartup = 0x18,
        CommonDesktopDirectory = 0x19, AppData = 0x1A, PrintHood = 0x1B,
        LocalAppData = 0x1C, AltStartup = 0x1D, CommonAltStartup = 0x1E,
        CommonFavorites = 0x1F, InternetCache = 0x20, Cookies = 0x21, History = 0x22,
        CommonAppData = 0x23, Windows = 0x24, System = 0x25, ProgramFiles = 0x26,
        MyPictures = 0x27, Profile = 0x28, SystemX86 = 0x29, ProgramFilesX86 = 0x2A,
        ProgramFilesCommon = 0x2B, ProgramFilesCommonX86 = 0x2C, CommonTemplates = 0x2D,
        CommonDocuments = 0x2E, CommonAdminTools = 0x2F, AdminTools = 0x30,
        Connections = 0x31, CommonMusic = 0x35, CommonPictures = 0x36, CommonVideo = 0x37,
        Resources = 0x38, ResourcesLocalized = 0x39, CommonOemLinks = 0x3A,
        CdBurnArea = 0x3B, ComputersNearMe = 0x3D,
        MyDocuments = Personal;

    public const int FlagCreate = 0x8000;
    public const int FlagDontVerify = 0x4000;
    public const int FlagDontUnexpand = 0x2000;
    public const int FlagNoAlias = 0x1000;
    public const int FlagPerUserInit = 0x0800;
    public const int FlagMask = 0xFF00;
}

public sealed record ProcessDescriptor(int ProcessId, string ProcessName);
public sealed record BlacklistedProcess(int ProcessId, string ProcessName, string ImagePath, string Md5);
public sealed record CurrentProcessModuleSet(ProcessDescriptor Process, IReadOnlyList<string> Modules);

/// <summary>
/// Platform boundary for ToolHelp/PSAPI, registry-independent file metadata,
/// MD5 and the legacy string codec. Keeping it injectable allows deterministic
/// tests and lets a host choose its own process/module enumeration privileges.
/// </summary>
public interface IProcessModuleApi
{
    string GetSpecialFolderPath(int csidl);
    IReadOnlyList<ProcessDescriptor> EnumerateProcesses();
    IReadOnlyList<string> EnumerateModules(int processId);
    string? GetProcessImagePath(int processId);
    string GetFileMd5(string fileName);
    string GetLegalCopyright(string fileName);
    string DecryptCopyrightString(string encryptedText);
}

/// <summary>Windows implementation backed by .NET process and file metadata APIs.</summary>
public sealed class WindowsProcessModuleApi : IProcessModuleApi
{
    private readonly Func<string, string> _decryptCopyright;

    public WindowsProcessModuleApi(Func<string, string> decryptCopyright) =>
        _decryptCopyright = decryptCopyright ?? throw new ArgumentNullException(nameof(decryptCopyright));

    public string GetSpecialFolderPath(int csidl)
    {
        try { return Environment.GetFolderPath((Environment.SpecialFolder)csidl); }
        catch (ArgumentException) { return string.Empty; }
    }

    public IReadOnlyList<ProcessDescriptor> EnumerateProcesses()
    {
        var result = new List<ProcessDescriptor>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try { result.Add(new ProcessDescriptor(process.Id, process.ProcessName)); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }
        return result;
    }

    public IReadOnlyList<string> EnumerateModules(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return process.Modules.Cast<ProcessModule>()
                .Select(module => module.FileName)
                .Where(path => !string.IsNullOrEmpty(path))
                .ToArray();
        }
        catch (ArgumentException) { return Array.Empty<string>(); }
        catch (InvalidOperationException) { return Array.Empty<string>(); }
        catch (System.ComponentModel.Win32Exception) { return Array.Empty<string>(); }
        catch (NotSupportedException) { return Array.Empty<string>(); }
    }

    public string? GetProcessImagePath(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return process.MainModule?.FileName;
        }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (System.ComponentModel.Win32Exception) { return null; }
        catch (NotSupportedException) { return null; }
    }

    public string GetFileMd5(string fileName)
    {
        try
        {
            // MD5File in the Delphi source opens with FILE_SHARE_READ | FILE_SHARE_WRITE.
            // Preserve that sharing mode so a module being updated can still be hashed.
            using var stream = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            // MD5File in the Delphi unit passes GetFileSize's low DWORD to
            // MD5Update and formats the digest with lowercase hex digits.
            using var algorithm = MD5.Create();
            byte[] buffer = new byte[128 * 1024];
            // GetFileSize(..., nil) in the source returns the low DWORD; large
            // files therefore hash that many initial bytes rather than clamping.
            long remaining = unchecked((uint)stream.Length);
            while (remaining > 0)
            {
                int count = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                if (count == 0) break;
                algorithm.TransformBlock(buffer, 0, count, buffer, 0);
                remaining -= count;
            }
            algorithm.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return Convert.ToHexStringLower(algorithm.Hash!);
        }
        catch (IOException) { return EmptyFileMd5; }
        catch (UnauthorizedAccessException) { return EmptyFileMd5; }
        catch (ArgumentException) { return EmptyFileMd5; }
        catch (NotSupportedException) { return EmptyFileMd5; }
        catch (System.Security.SecurityException) { return EmptyFileMd5; }
    }

    private static string EmptyFileMd5 => "d41d8cd98f00b204e9800998ecf8427e";

    public string GetLegalCopyright(string fileName)
    {
        try { return FileVersionInfo.GetVersionInfo(fileName).LegalCopyright?.Trim() ?? string.Empty; }
        catch (ArgumentException) { return string.Empty; }
        catch (FileNotFoundException) { return string.Empty; }
        catch (DirectoryNotFoundException) { return string.Empty; }
        catch (UnauthorizedAccessException) { return string.Empty; }
        catch (IOException) { return string.Empty; }
        catch (NotSupportedException) { return string.Empty; }
        catch (System.Security.SecurityException) { return string.Empty; }
        catch (System.ComponentModel.Win32Exception) { return string.Empty; }
    }

    public string DecryptCopyrightString(string encryptedText) => _decryptCopyright(encryptedText);
}

/// <summary>
/// Compatibility port of CheckProcessModules.pas plus the process/module scan
/// used by the client. The source unit's hash-list keys are case-sensitive;
/// its module enumeration normalizes file paths to full lowercase paths first.
/// </summary>
public sealed class TCheckProcessModules
{
    private static readonly string[] EncryptedCopyrights =
    {
        "cQHSXsW?PoUSQfMRTsbJ", "ZpVaIgHPDgXBaaXcUekY", "OwFri=XQYnNbU]UopyK@", "UnUpmRZbeJJPqaYopytb",
        "veW@ydP_MRNpHsa", "pPOa]sZaUCWraTMp@yVi", "gaUBQrLoAfZ@ESOSTnwN", "czHbEmYPmPYCH<L",
        "mIWbqmZ^yLI`IjQ?<yW>", "xCJ?=NRQduWny]QOIdFsXyKLxw", "WCFr]aXrUVQPpqMSXyeg", "XtIa=RZcdpTopLk",
        "GTU@icUsAcKOpxv", "kaUsdoNPAqNOpdO", "kuW_PlTPyIPBabMOLyAc", "y[PCa@ZaQCJ?plG",
        "ZiYbQ>JSYpYPPHk", "VINSajUbuMKOpvU", "iRRA]KI@qNHQQEUQMoGrQ=KLZA", "@lMqerIp]lMRpkYopyxm",
        "uPJ?USLReINB]GQsDkX_]fYOQqPBduUopyjZ", "rmTRMqZcAcV@hOz", "PSPS=aTc]dJ@EvN?YdI@yLUoUKTc@kLOpywT",
        "TxI@Q_WBEuVa]nRRxyxb", "NtOs=RNsErIRApNBtpWrQvUoMcKOpgR", "nnIbMGYCAlZ_EVPOpysW", "C>YPygXRiSZBpVZ",
        "epWBxnXrMnNOpKh", "JrGrygLQ]^YpYgPOpyI<", "WNTNypYbaMKOpHj", "dWWQXoLo=DRcaLJ@miIrXyKL=G",
        "CBVcaSW_=qWqXUG", "ciY@a]N`dpGq=TLOXuI`ynJLqh", "BAPs<gIRa]OQXrTNxuHpxsX?UmNCHpOp`yHI",
        "hOWcUsMA=gMOpLU", "OZIaaIGrenY_=LYopy[I", "L<XPiKHSQQJ?p=C", "fPIoYKJButTpLuPOpygW",
        "CaOAesHS]MKOpUa", "cpQCIoZBQ=ZRILUrupIA<oYNhgM?`qYSDtIF", "ErZaacQbUtVBlkYopyRl", "bnRbAFRBtmRQYoM@@yQa",
        "gnMC]NTaEsKOpnj", "OKMryVTOY^PSTlMo<yjZ", "eGWrMiVoLrTsEjP?HtCw", "mHPQ]]IrAuZA]cPOpyjT",
        "ujW_=vYbPuRRxix", "UPN_PrXaekYqEBPOpyoa", "ASTbyoIbYfFoL[k", "KeM@MQNoIqNpusTbuoFnxoUoMaTcHQH",
        "dRNRyaJOAhJ@HoOp@yxO", "fjQoLoQpEMKOpsC", "WXMAetIbaVPO@ef", "fdYQXqUceSNPtms",
        "YAROYQPoAfJPxrn", "wHMpaBPRqsKOpKP", "XHURhkR_YsKOpt<", "QLOsaDXC]>PC]mQPPyXh",
        "BQHbdsR@AsWSA?NBXyyp", "m[TrYdWs]?IPy@Q@pyuS"
    };

    private readonly object _sync = new();
    private readonly IProcessModuleApi _api;
    private readonly string[] _copyrights;
    private readonly HashSet<string> _modulePaths = new(StringComparer.Ordinal);
    private readonly HashSet<string> _moduleMd5 = new(StringComparer.Ordinal);
    private readonly HashSet<string> _serverModuleMd5 = new(StringComparer.Ordinal);
    private readonly HashSet<string> _unknownModulePaths = new(StringComparer.Ordinal);
    private readonly HashSet<string> _addedModuleMd5 = new(StringComparer.Ordinal);
    private readonly HashSet<string> _blackModuleMd5 = new(StringComparer.Ordinal);
    private readonly HashSet<string> _blackModulePaths = new(StringComparer.Ordinal);
    private readonly HashSet<string> _systemDlls = new(StringComparer.Ordinal);
    private readonly HashSet<string> _modulePathsCache = new(StringComparer.Ordinal);

    public TCheckProcessModules(IProcessModuleApi api)
    {
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _copyrights = EncryptedCopyrights.Select(api.DecryptCopyrightString).ToArray();

        var system32 = NormalizeFolder(api.GetSpecialFolderPath(SpecialFolderIds.System));
        var systemX86 = NormalizeFolder(api.GetSpecialFolderPath(SpecialFolderIds.SystemX86));
        System32Path = system32;
        SysWOW64Path = string.Equals(systemX86, system32, StringComparison.Ordinal) ? string.Empty : systemX86;
    }

    public string System32Path { get; }
    public string SysWOW64Path { get; }
    public IReadOnlyCollection<string> ModuleFileList { get { lock (_sync) return _modulePaths.ToArray(); } }
    public IReadOnlyCollection<string> ModuleMD5List { get { lock (_sync) return _moduleMd5.ToArray(); } }
    public IReadOnlyCollection<string> ServerModuleMD5List { get { lock (_sync) return _serverModuleMd5.ToArray(); } }
    public IReadOnlyCollection<string> UnknownModuleFileList { get { lock (_sync) return _unknownModulePaths.ToArray(); } }
    public IReadOnlyCollection<string> AddedModuleMD5List { get { lock (_sync) return _addedModuleMd5.ToArray(); } }
    public IReadOnlyCollection<string> BlackModuleMD5List { get { lock (_sync) return _blackModuleMd5.ToArray(); } }
    public IReadOnlyCollection<string> BlackModuleList { get { lock (_sync) return _blackModulePaths.ToArray(); } }
    public IReadOnlyCollection<string> SystemDllList { get { lock (_sync) return _systemDlls.ToArray(); } }
    public IReadOnlyCollection<string> ModulePathList { get { lock (_sync) return _modulePathsCache.ToArray(); } }

    public string GetSpecialFolderDir(int folder) => _api.GetSpecialFolderPath(folder);

    public void AddServerModuleMd5(string md5) => Add(_serverModuleMd5, md5);
    public void AddBlackModuleMd5(string md5) => Add(_blackModuleMd5, md5);
    public void AddAddedModuleMd5(string md5) => Add(_addedModuleMd5, md5);
    public void AddTrustedModulePath(string path) => Add(_modulePaths, path);
    public void AddSystemDll(string path) => Add(_systemDlls, path);
    public void AddModulePath(string path) => Add(_modulePathsCache, path);
    public void ClearServerModuleMd5() => Clear(_serverModuleMd5);
    public void ClearBlackModuleMd5() => Clear(_blackModuleMd5);
    public void ClearAddedModuleMd5() => Clear(_addedModuleMd5);

    /// <summary>Returns true for a known/trusted module and false for unknown or blacklisted files.</summary>
    public bool CheckProcessModule(string modulePath)
    {
        ArgumentNullException.ThrowIfNull(modulePath);
        lock (_sync)
        {
            if (_modulePaths.Contains(modulePath)) return true;
            if (_unknownModulePaths.Contains(modulePath)) return false;

            var md5 = _api.GetFileMd5(modulePath);
            if (_blackModuleMd5.Contains(md5))
            {
                _blackModulePaths.Add(modulePath);
                return false;
            }

            var copyright = _api.GetLegalCopyright(modulePath);
            if (!string.IsNullOrEmpty(copyright) && _copyrights.Any(known =>
                    !string.IsNullOrEmpty(known) && copyright.Contains(known, StringComparison.OrdinalIgnoreCase)))
            {
                _modulePaths.Add(modulePath);
                return true;
            }

            if (!string.IsNullOrEmpty(md5) && (_moduleMd5.Contains(md5) || _serverModuleMd5.Contains(md5)))
            {
                _modulePaths.Add(modulePath);
                return true;
            }

            _unknownModulePaths.Add(modulePath);
            return false;
        }
    }

    public void ReplaceServerModuleMd5(IEnumerable<string> values) => Replace(_serverModuleMd5, values);
    public void ReplaceBlackModuleMd5(IEnumerable<string> values) => Replace(_blackModuleMd5, values);

    /// <summary>Collects normalized module paths for every process, preserving ToolHelp traversal order.</summary>
    public IReadOnlyList<string> GetModulesForProcess(int processId) => NormalizeModules(_api.EnumerateModules(processId));

    /// <summary>
    /// Mirrors GetSelfProcesses: inspect each process' modules and select the last process
    /// whose module list contains the normalized client executable path.
    /// </summary>
    public CurrentProcessModuleSet? FindProcessContainingExecutable(string executablePath)
    {
        var normalizedExe = NormalizeModulePath(executablePath);
        CurrentProcessModuleSet? found = null;
        foreach (var process in _api.EnumerateProcesses())
        {
            var modules = GetModulesForProcess(process.ProcessId);
            if (modules.Any(module => string.Equals(module, normalizedExe, StringComparison.OrdinalIgnoreCase)))
                found = new CurrentProcessModuleSet(process, modules);
        }
        return found;
    }

    /// <summary>
    /// Checks an enumerated system process list against the legacy MD5 blacklist.
    /// Returns the first matching executable; the caller owns stopping/reporting the client.
    /// </summary>
    public BlacklistedProcess? FindBlacklistedProcess(IEnumerable<string> processMd5Blacklist)
    {
        ArgumentNullException.ThrowIfNull(processMd5Blacklist);
        // The caller's g_ProcessBlackList is a THashedStringList and IndexOf
        // follows TStringList's default CaseSensitive=False comparison.
        var blockedHashes = new HashSet<string>(processMd5Blacklist, StringComparer.OrdinalIgnoreCase);
        foreach (var process in _api.EnumerateProcesses())
        {
            if (process.ProcessId <= 0) continue;
            var path = _api.GetProcessImagePath(process.ProcessId);
            if (string.IsNullOrEmpty(path)) continue;
            var md5 = _api.GetFileMd5(path);
            if (blockedHashes.Contains(md5))
                return new BlacklistedProcess(process.ProcessId, process.ProcessName, path, md5);
        }
        return null;
    }

    /// <summary>Applies CheckProcessModule to normalized process modules and returns untrusted paths.</summary>
    public IReadOnlyList<string> FindUntrustedModules(int processId) =>
        GetModulesForProcess(processId).Where(path => !CheckProcessModule(path)).ToArray();

    public static string NormalizeModulePath(string path)
    {
        if (string.IsNullOrEmpty(path)) return string.Empty;
        try { return Path.GetFullPath(path).ToLowerInvariant(); }
        catch (ArgumentException) { return path.ToLowerInvariant(); }
        catch (NotSupportedException) { return path.ToLowerInvariant(); }
        catch (PathTooLongException) { return path.ToLowerInvariant(); }
    }

    private static string NormalizeFolder(string path)
    {
        if (string.IsNullOrEmpty(path)) return string.Empty;
        var normalized = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToLowerInvariant();
        return normalized.Length == 0 ? string.Empty : normalized + Path.DirectorySeparatorChar;
    }

    private static IReadOnlyList<string> NormalizeModules(IEnumerable<string> modules) =>
        modules.Select(NormalizeModulePath).Where(path => path.Length > 0).ToArray();

    private void Replace(HashSet<string> target, IEnumerable<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        lock (_sync)
        {
            target.Clear();
            foreach (var value in values) target.Add(value);
        }
    }

    private void Add(HashSet<string> target, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        lock (_sync) target.Add(value);
    }

    private void Clear(HashSet<string> target)
    {
        lock (_sync) target.Clear();
    }
}

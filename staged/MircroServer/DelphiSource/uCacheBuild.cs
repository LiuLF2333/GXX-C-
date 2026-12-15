using System;
using System.Collections.Generic;
using System.IO;

namespace GameOfGeeM2.CSharp.MircroServer;

/// <summary>Produces resource cache files from the eleven resource-tree scans used by uCacheBuild.pas.</summary>
/// <remarks>
/// This unit's traversal, filtering, ordering, lowercase candidate names, counters, and log text are
/// ported here. The raw cache codec (uCacheFile) and encrypted archive cache codec (uPakPwd) are
/// separate Delphi units, so their exact implementations are supplied through explicit backend
/// interfaces. This keeps the port buildable without substituting a guessed archive format.
/// </remarks>
public static class CacheBuild
{
    public enum CacheKind { Raw, Wzl, Pak }
    public enum ShareKind { Pak = 0, Wzl = 1, Wav = 2, Map = 3, Other = 4 }

    public readonly record struct CacheStats(int Total, int Failed, int Generated, int Existed);
    public readonly record struct SharedResource(string Path, ShareKind Kind);

    public interface ICacheLog { void Line(string message); }
    public interface ICacheProgress { void Step(string fileName, int done, int total); }
    public interface ICacheKeySource { string PasswordOf(string archivePath); }

    /// <summary>Adapter for the byte-exact uCacheFile and uPakPwd operations.</summary>
    public interface ICacheBackend
    {
        bool IsRawCacheUpToDate(string sourcePath, string cachePath);
        void WriteRawCache(string sourcePath, string cachePath);
        bool IsPakCacheUpToDate(string sourcePath, string cachePath);
        bool BuildPakCache(string sourcePath, string cachePath, string password, out string diagnostic);
    }

    private readonly record struct WalkSpec(string RelativeDirectory, string Display, bool Recursive);
    private readonly record struct Candidate(string Path, CacheKind Kind);

    /// <summary>Whether an extension belongs to the five raw-cache extension types.</summary>
    public static bool IsRawCacheExtension(string extension) =>
        extension.Equals(".map", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".mmap", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".uib", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".wav", StringComparison.OrdinalIgnoreCase) ||
        extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Scans MirClientPath and its configured resource subdirectory, adds discovered files to the
    /// optional shared-resource collection, and creates or validates their cache files.
    /// </summary>
    public static CacheStats Build(
        string? mirClientPath,
        string? resourcesDirectory,
        ICacheLog? log,
        ICacheProgress? progress,
        ICollection<SharedResource>? sharedResources,
        ICacheKeySource? keys,
        ICacheBackend? backend)
    {
        if (string.IsNullOrEmpty(mirClientPath))
            return default;

        string root = Path.GetFullPath(mirClientPath);
        string resource = (resourcesDirectory ?? string.Empty).Trim().TrimEnd('\\', '/');
        string displayResource = resource.Length == 0 ? string.Empty : resource + "\\";
        var specs = new[]
        {
            new WalkSpec("Data\\", "Data\\", false),
            new WalkSpec("Data\\ui\\", string.Empty, true),
            new WalkSpec("Data\\books\\", string.Empty, true),
            new WalkSpec("Data\\minimap\\", string.Empty, false),
            new WalkSpec("Map\\", "Map\\", false),
            new WalkSpec("Wav\\", "Wav\\", false),
            new WalkSpec(resource + "\\Data\\", displayResource + "Data\\", false),
            new WalkSpec(resource + "\\Map\\", displayResource + "Map\\", false),
            new WalkSpec(resource + "\\Graphics\\", displayResource + "Graphics\\", false),
            new WalkSpec(resource + "\\HMapData\\", displayResource + "HMapData\\", false),
            new WalkSpec(resource + "\\Mir3MapData\\", displayResource + "Mir3MapData\\", false)
        };

        var candidates = new List<Candidate>();
        for (int scan = 0; scan < specs.Length; scan++)
        {
            WalkSpec spec = specs[scan];
            if (spec.Display.Length != 0)
                log?.Line("正在加载" + spec.Display + "...");

            string directory = CombineResourcePath(root, spec.RelativeDirectory);
            WalkFiles(directory, spec.Recursive, fullPath =>
            {
                if (!TryGetKind(fullPath, scan, out CacheKind kind))
                    return;

                // The Delphi task queue lowercases the source path before creating the cache name.
                string loweredPath = fullPath.ToLowerInvariant();
                candidates.Add(new Candidate(loweredPath, kind));
                sharedResources?.Add(new SharedResource(loweredPath, GetShareKind(fullPath, kind)));
            });
        }

        int failed = 0, generated = 0, existed = 0;
        int total = candidates.Count;
        log?.Line($"正在缓存资源文件 [{total}]...");

        for (int index = 0; index < candidates.Count; index++)
        {
            Candidate candidate = candidates[index];
            string sourcePath = candidate.Path;
            string cachePath = sourcePath + ".cache";
            int done = index + 1;
            progress?.Step(sourcePath, done, total);

            if (candidate.Kind == CacheKind.Raw)
            {
                if (backend is null)
                {
                    if (File.Exists(cachePath))
                        existed++; // Keep user data intact when the codec adapter is unavailable.
                    else
                    {
                        failed++;
                        log?.Line($"缓存文件失败: {sourcePath.ToLowerInvariant()}, 原样缓存后端未接入(uCacheFile)");
                    }
                    continue;
                }
                if (backend.IsRawCacheUpToDate(sourcePath, cachePath))
                {
                    existed++;
                    continue;
                }

                if (File.Exists(cachePath) && !TryDelete(cachePath))
                {
                    failed++;
                    log?.Line($"删除缓存文件失败: {cachePath.ToLowerInvariant()}");
                    continue;
                }

                try
                {
                    backend.WriteRawCache(sourcePath, cachePath);
                    generated++;
                }
                catch (Exception ex)
                {
                    failed++;
                    log?.Line($"缓存文件失败: {sourcePath.ToLowerInvariant()}, {ex.Message}");
                }
                continue;
            }

            // WZL cache production is intentionally not attempted by the original ported unit;
            // an existing WZL cache is left alone, and a missing one still counts as "existing".
            if (candidate.Kind == CacheKind.Pak && File.Exists(cachePath) && backend is not null)
            {
                bool valid;
                try { valid = backend.IsPakCacheUpToDate(sourcePath, cachePath); }
                catch { valid = false; }
                if (!valid && !TryDelete(cachePath))
                {
                    failed++;
                    log?.Line($"删除缓存文件失败: {cachePath.ToLowerInvariant()}");
                    continue;
                }
            }

            if (File.Exists(cachePath))
            {
                existed++;
                continue;
            }
            if (candidate.Kind == CacheKind.Wzl)
            {
                existed++;
                continue;
            }

            string password = keys?.PasswordOf(sourcePath) ?? string.Empty;
            if (password.Length == 0)
            {
                failed++;
                log?.Line($"缓存文件失败: {sourcePath.ToLowerInvariant()}, 没有这个 .pak 的密语(需先在「查看文件」里载入 pak 密码)");
                continue;
            }
            if (backend is null)
            {
                failed++;
                log?.Line($"缓存文件失败: {sourcePath.ToLowerInvariant()}, 归档缓存未实现(uPakPwd)");
                continue;
            }

            try
            {
                if (backend.BuildPakCache(sourcePath, cachePath, password, out string diagnostic))
                {
                    generated++;
                    log?.Line($"缓存文件: {sourcePath.ToLowerInvariant()}");
                }
                else
                {
                    failed++;
                    log?.Line($"缓存文件失败: {sourcePath.ToLowerInvariant()}, {diagnostic}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                log?.Line($"缓存文件失败: {sourcePath.ToLowerInvariant()}, {ex.Message}");
            }
        }

        return new CacheStats(total, failed, generated, existed);
    }

    private static string CombineResourcePath(string root, string relativeDirectory)
    {
        string normalized = relativeDirectory.Replace('\\', Path.DirectorySeparatorChar)
                                             .Replace('/', Path.DirectorySeparatorChar)
                                             .Trim(Path.DirectorySeparatorChar);
        return normalized.Length == 0 ? root : Path.Combine(root, normalized);
    }

    private static void WalkFiles(string directory, bool recursive, Action<string> accept)
    {
        if (!Directory.Exists(directory))
            return;

        IEnumerable<string> entries;
        try { entries = Directory.EnumerateFileSystemEntries(directory, "*.*", SearchOption.TopDirectoryOnly); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        { return; }

        try
        {
            foreach (string entry in entries)
            {
                FileAttributes attributes;
                try { attributes = File.GetAttributes(entry); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                { continue; }

                if ((attributes & FileAttributes.Directory) != 0)
                {
                    if (recursive)
                        WalkFiles(entry, recursive, accept);
                }
                else
                {
                    accept(entry);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // FindFirst/FindNext in the Delphi walker silently stops when directory enumeration fails.
        }
    }

    private static bool TryGetKind(string path, int scan, out CacheKind kind)
    {
        string extension = Path.GetExtension(path);
        string fileName = Path.GetFileName(path);
        bool Is(string value) => extension.Equals(value, StringComparison.OrdinalIgnoreCase);
        switch (scan)
        {
            case 0:
                if (Is(".wzl")) { kind = CacheKind.Wzl; return true; }
                if (IsRawCacheExtension(extension)) { kind = CacheKind.Raw; return true; }
                break;
            case 1: case 2:
                if (Is(".uib")) { kind = CacheKind.Raw; return true; }
                break;
            case 3:
                if (Is(".mmap")) { kind = CacheKind.Raw; return true; }
                break;
            case 4: case 7:
                if (Is(".map")) { kind = CacheKind.Raw; return true; }
                break;
            case 5:
                if (Is(".wav") || (Is(".lst") && fileName.Equals("sound.lst", StringComparison.OrdinalIgnoreCase)))
                { kind = CacheKind.Raw; return true; }
                break;
            case 6: case 10:
                if (Is(".pak")) { kind = CacheKind.Pak; return true; }
                break;
            case 8:
                if (Is(".wzl")) { kind = CacheKind.Wzl; return true; }
                if (Is(".pak")) { kind = CacheKind.Pak; return true; }
                break;
            case 9:
                if (Is(".wzl")) { kind = CacheKind.Wzl; return true; }
                break;
        }
        kind = CacheKind.Raw;
        return false;
    }

    private static ShareKind GetShareKind(string path, CacheKind kind)
    {
        if (kind == CacheKind.Pak) return ShareKind.Pak;
        if (kind == CacheKind.Wzl) return ShareKind.Wzl;
        string extension = Path.GetExtension(path);
        string name = Path.GetFileName(path);
        if (extension.Equals(".wav", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("sound.lst", StringComparison.OrdinalIgnoreCase)) return ShareKind.Wav;
        if (extension.Equals(".map", StringComparison.OrdinalIgnoreCase)) return ShareKind.Map;
        return ShareKind.Other;
    }

    private static bool TryDelete(string path)
    {
        try { File.Delete(path); return !File.Exists(path); }
        catch { return false; }
    }
}

namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required TStrings-like operations used by the recovered cache cleanup handler.</summary>
public interface IWave7CachePathList
{
    int Count { get; }
    string this[int index] { get; }
    void Add(string value);
    void Clear();
    void Free();
}

/// <summary>
/// Required external calls from TFrmMain.miClearCacheClick: VCL strings/paths, directory
/// enumeration, progress logging, message pumping, and file deletion remain owned by host.
/// </summary>
public interface IWave7CacheClearHost
{
    string MirClientPath { get; }
    string ResourcesDir { get; }
    string IncludeTrailingPathDelimiter(string path);
    IWave7CachePathList CreateStringList();
    void Log(string message, int level, bool includeTime);
    void ProcessMessages();
    void Enumerate(string directory, string mask, bool recursive, IWave7CachePathList destination);
    string ExtractFileExt(string path);
    int CompareText(string left, string right);
    bool DeleteFile(string path);
}

/// <summary>
/// Behavioral port of TFrmMain.miClearCacheClick. Call order and the original normal-path
/// cleanup are explicit. The Delphi source has no proven try/finally around the lists, so an
/// exception from an external callback propagates immediately and skips later frees/logging.
/// </summary>
public static class Wave7ClearCacheClick
{
    public const int LogLevel = 0;
    public const bool IncludeTime = true;
    public const string CacheExtension = ".cache";

    public static void Execute(IWave7CacheClearHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        string resourcePath = host.IncludeTrailingPathDelimiter(host.ResourcesDir);
        IWave7CachePathList cacheFiles = host.CreateStringList();
        IWave7CachePathList found = host.CreateStringList();

        host.Log("正在搜索Data\\...", LogLevel, IncludeTime);
        host.ProcessMessages();
        host.Enumerate(host.MirClientPath + "Data\\", "*.cache", false, cacheFiles);

        found.Clear();
        host.ProcessMessages();
        host.Enumerate(host.MirClientPath + "Data\\ui\\", "*.*", true, found);
        AppendOnlyCacheFiles(host, found, cacheFiles);

        found.Clear();
        host.ProcessMessages();
        host.Enumerate(host.MirClientPath + "Data\\books\\", "*.*", true, found);
        AppendOnlyCacheFiles(host, found, cacheFiles);

        found.Clear();
        host.ProcessMessages();
        host.Enumerate(host.MirClientPath + "Data\\minimap\\", "*.*", false, found);
        AppendOnlyCacheFiles(host, found, cacheFiles);

        host.Log("正在搜索Map\\...", LogLevel, IncludeTime);
        host.ProcessMessages();
        host.Enumerate(host.MirClientPath + "Map\\", "*.cache", false, cacheFiles);

        host.Log("正在搜索Wav\\...", LogLevel, IncludeTime);
        host.ProcessMessages();
        host.Enumerate(host.MirClientPath + "Wav\\", "*.cache", false, cacheFiles);

        host.Log("正在搜索" + resourcePath + "Data\\...", LogLevel, IncludeTime);
        host.ProcessMessages();
        host.Enumerate(host.MirClientPath + resourcePath + "Data\\", "*.cache", false, cacheFiles);

        host.Log("正在搜索" + resourcePath + "Map\\...", LogLevel, IncludeTime);
        host.ProcessMessages();
        host.Enumerate(host.MirClientPath + resourcePath + "Map\\", "*.cache", false, cacheFiles);

        host.Log("正在搜索" + resourcePath + "Graphics\\...", LogLevel, IncludeTime);
        host.ProcessMessages();
        host.Enumerate(host.MirClientPath + resourcePath + "Graphics\\", "*.cache", false, cacheFiles);
        found.Clear();

        host.Log("正在搜索" + resourcePath + "HMapData\\...", LogLevel, IncludeTime);
        host.ProcessMessages();
        host.Enumerate(host.MirClientPath + resourcePath + "HMapData\\", "*.*", true, found);
        AppendOnlyCacheFiles(host, found, cacheFiles);
        found.Clear();

        host.Log("正在搜索" + resourcePath + "Mir3MapData\\...", LogLevel, IncludeTime);
        host.ProcessMessages();
        host.Enumerate(host.MirClientPath + resourcePath + "Mir3MapData\\", "*.*", true, found);
        AppendOnlyCacheFiles(host, found, cacheFiles);

        host.Log("正在删除缓存文件...", LogLevel, IncludeTime);
        int deleteCount = 0;
        int lastCacheIndex = cacheFiles.Count - 1;
        for (int index = 0; index <= lastCacheIndex; index++)
        {
            host.ProcessMessages();
            string fileName = cacheFiles[index];
            if (host.DeleteFile(fileName))
                deleteCount = unchecked(deleteCount + 1);
        }

        host.Log(string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "删除缓存文件完成 [{0}个文件; {1}已删除]",
            cacheFiles.Count,
            deleteCount), LogLevel, IncludeTime);

        found.Free();
        cacheFiles.Free();
    }

    private static void AppendOnlyCacheFiles(
        IWave7CacheClearHost host,
        IWave7CachePathList found,
        IWave7CachePathList cacheFiles)
    {
        int lastFoundIndex = found.Count - 1;
        for (int index = 0; index <= lastFoundIndex; index++)
        {
            string fileName = found[index];
            string extension = host.ExtractFileExt(fileName);
            if (host.CompareText(extension, CacheExtension) == 0)
                cacheFiles.Add(fileName);
        }
    }
}

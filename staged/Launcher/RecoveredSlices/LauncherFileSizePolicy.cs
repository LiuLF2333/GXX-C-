namespace GameOfGeeM2.CSharp.Launcher.RecoveredSlices;

/// <summary>File operations used by Delphi uConfigMain.GetFileSizeOf.</summary>
public interface ILauncherFileSizeHost
{
    bool FileExists(string fileName);

    /// <summary>Opens for read while allowing other processes to read, write, and delete.</summary>
    Stream OpenReadShared(string fileName);
}

/// <summary>Preserves the check/open/size/dispose sequence of GetFileSizeOf.</summary>
public static class LauncherFileSizePolicy
{
    public static long GetFileSize(string fileName, ILauncherFileSizeHost host)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(host);

        if (!host.FileExists(fileName))
            return 0;

        using Stream source = host.OpenReadShared(fileName);
        return source.Length;
    }
}

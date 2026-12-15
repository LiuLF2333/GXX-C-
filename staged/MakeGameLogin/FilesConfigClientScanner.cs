namespace GameOfGeeM2.CSharp.MakeGameLogin;

/// <summary>
/// Incremental, per-directory traversal used by FilesConfigForm. A failure while
/// enumerating one directory ends that directory only, allowing its parent to
/// continue with the remaining siblings just like Delphi's recursive FindFirst loop.
/// </summary>
public static class FilesConfigClientScanner
{
    public readonly record struct Entry(string Path, bool IsDirectory);

    /// <returns>False only when the host requests cancellation.</returns>
    public static bool Collect(
        string path,
        bool recurse,
        Func<string, IEnumerable<Entry>> enumerateDirectory,
        Func<bool> processEntry,
        Action<string> addFile)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(enumerateDirectory);
        ArgumentNullException.ThrowIfNull(processEntry);
        ArgumentNullException.ThrowIfNull(addFile);
        if (path.Length == 0) return true;

        IEnumerator<Entry> entries;
        try
        {
            entries = enumerateDirectory(path).GetEnumerator();
        }
        catch (UnauthorizedAccessException) { return true; }
        catch (IOException) { return true; }

        using (entries)
        {
            while (true)
            {
                Entry entry;
                try
                {
                    if (!entries.MoveNext()) return true;
                    entry = entries.Current;
                }
                catch (UnauthorizedAccessException) { return true; }
                catch (IOException) { return true; }

                if (!processEntry()) return false;
                if (entry.IsDirectory)
                {
                    if (recurse && !Collect(entry.Path, true, enumerateDirectory, processEntry, addFile))
                        return false;
                }
                else
                {
                    addFile(entry.Path);
                }
            }
        }
    }
}

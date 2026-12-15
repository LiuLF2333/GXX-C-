namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public readonly record struct LocalDbAdminEntry(int Level, string CharacterName, string IpAddress);

public interface ILocalDbAdminListHost
{
    bool FileExists(string fileName);
    IReadOnlyList<string> ReadAnsiLines(string fileName);
    void LockWrite(int reason);
    void ClearEntries();
    void AddEntry(LocalDbAdminEntry entry);
    void UnlockWrite();
}

/// <summary>Text loader for TFrmDB.LoadAdminList.</summary>
public static class Wave6LocalDbAdminListPolicy
{
    public static bool Load(string environmentDirectory, ILocalDbAdminListHost host)
    {
        ArgumentNullException.ThrowIfNull(environmentDirectory);
        ArgumentNullException.ThrowIfNull(host);
        string fileName = string.Concat(environmentDirectory, "AdminList.txt");
        if (!host.FileExists(fileName)) return false;

        host.LockWrite(1);
        try
        {
            host.ClearEntries();
            foreach (string raw in host.ReadAnsiLines(fileName))
            {
                string line = raw ?? string.Empty;
                if (line.Length == 0 || line[0] == ';') continue;
                int level = LevelFromPrefix(line[0]);
                if (level <= 0) continue;

                string remainder = line;
                TakeField(ref remainder, out _, '/', '\\', ' ', '\t');
                TakeField(ref remainder, out string characterName, '/', '\\', ' ', '\t');
                TakeField(ref remainder, out string ipAddress, '/', '\\', ' ', '\t');
                host.AddEntry(new LocalDbAdminEntry(level, characterName, ipAddress));
            }
            return true;
        }
        finally
        {
            host.UnlockWrite();
        }
    }

    private static int LevelFromPrefix(char prefix) => prefix switch
    {
        '*' => 10,
        >= '1' and <= '9' => 10 - (prefix - '0'),
        _ => -1
    };

    /// <summary>Equivalent to GetValidStrCap: trim left, then quoted or delimiter field.</summary>
    private static string TakeField(ref string source, out string destination, params char[] dividers)
    {
        source = source.TrimStart();
        if (source.Length == 0)
        {
            destination = string.Empty;
            return string.Empty;
        }
        if (source[0] == '"')
        {
            int close = source.IndexOf('"', 1);
            if (close < 0) close = source.Length;
            destination = source.Substring(1, close - 1);
            source = close < source.Length ? source[(close + 1)..] : string.Empty;
            return source;
        }

        int start = 0;
        while (start < source.Length && dividers.Contains(source[start])) start++;
        int end = start;
        while (end < source.Length && !dividers.Contains(source[end])) end++;
        destination = source.Substring(start, end - start);
        source = end < source.Length ? source[(end + 1)..] : string.Empty;
        return source;
    }
}

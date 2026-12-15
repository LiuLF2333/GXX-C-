namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

using GameCenter = GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// The three path lists persisted by the GameCenter <c>ClearServer</c> INI section.
/// Delphi keeps these lists in the main form; this value object lets a host load and
/// migrate them without depending on WinForms controls.
/// </summary>
public sealed class GameCenterClearServerPathLists
{
    public List<string> TextFiles { get; } = new();
    public List<string> Files { get; } = new();
    public List<string> Directories { get; } = new();
}

/// <summary>
/// Adapter for the ClearServer portion of Delphi's <c>GenBackupConfig</c>.
/// Each entry is read with the same fallback text, rebased only when its old-game
/// directory is a case-insensitive prefix, and written back under its original key.
/// </summary>
public static class GameCenterClearServerConfigAdapter
{
    public const string MissingEntryText = "读取配置文件错误";

    /// <summary>
    /// Persists all three ClearServer lists using the same count-before-items
    /// order as Delphi's <c>Clear_SaveConfig</c>. Like Delphi, this leaves any
    /// stale indexed keys beyond the new count untouched; readers ignore them.
    /// </summary>
    public static void Save(GameCenter.IGameCenterMainIni ini, GameCenterClearServerPathLists lists)
    {
        ArgumentNullException.ThrowIfNull(ini);
        ArgumentNullException.ThrowIfNull(lists);

        WriteList(ini, "MyGetTxtNum", "MyGetTxt", lists.TextFiles);
        WriteList(ini, "MyGetFileNum", "MyGetFile", lists.Files);
        WriteList(ini, "MyGetDirNum", "MyGetDir", lists.Directories);
    }

    public static GameCenterClearServerPathLists Read(GameCenter.IGameCenterMainIni ini)
    {
        ArgumentNullException.ThrowIfNull(ini);
        var lists = new GameCenterClearServerPathLists();
        ReadList(ini, "MyGetTxtNum", "MyGetTxt", lists.TextFiles);
        ReadList(ini, "MyGetFileNum", "MyGetFile", lists.Files);
        ReadList(ini, "MyGetDirNum", "MyGetDir", lists.Directories);
        return lists;
    }

    /// <summary>
    /// Reads, rebases and persists all ClearServer entries.  Non-matching entries
    /// are intentionally preserved, matching Delphi's per-entry behavior.
    /// </summary>
    public static GameCenterClearServerPathLists RebaseAndPersist(
        GameCenter.IGameCenterMainIni ini,
        string oldGameDirectory,
        string newGameDirectory)
    {
        ArgumentNullException.ThrowIfNull(ini);
        ArgumentNullException.ThrowIfNull(oldGameDirectory);
        ArgumentNullException.ThrowIfNull(newGameDirectory);

        var lists = Read(ini);
        RebaseAndWrite(ini, "MyGetTxt", lists.TextFiles, oldGameDirectory, newGameDirectory);
        RebaseAndWrite(ini, "MyGetFile", lists.Files, oldGameDirectory, newGameDirectory);
        RebaseAndWrite(ini, "MyGetDir", lists.Directories, oldGameDirectory, newGameDirectory);
        return lists;
    }

    private static void ReadList(
        GameCenter.IGameCenterMainIni ini,
        string countKey,
        string itemKey,
        ICollection<string> target)
    {
        int count = ini.ReadInteger("ClearServer", countKey, 0);
        if (count <= 0) return;
        for (int i = 0; i < count; i++)
            target.Add(ini.ReadString("ClearServer", itemKey + i, MissingEntryText));
    }

    private static void WriteList(
        GameCenter.IGameCenterMainIni ini,
        string countKey,
        string itemKey,
        IReadOnlyList<string> entries)
    {
        ini.WriteInteger("ClearServer", countKey, entries.Count);
        for (int i = 0; i < entries.Count; i++)
            ini.WriteString("ClearServer", itemKey + i, entries[i]);
    }

    private static void RebaseAndWrite(
        GameCenter.IGameCenterMainIni ini,
        string itemKey,
        IList<string> entries,
        string oldGameDirectory,
        string newGameDirectory)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            entries[i] = GameCenterBackupPathRebasePolicy.RebaseClearServerEntry(
                entries[i], oldGameDirectory, newGameDirectory);

            ini.WriteString("ClearServer", itemKey + i, entries[i]);
        }
    }
}

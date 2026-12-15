namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Boundaries used by the recovered FilesConfig save handler. File operations must preserve the
/// application's TStringList.SaveToFile encoding/newline policy; Pak validation delegates to the
/// same header/password checker used by the launcher.
/// </summary>
public interface ITFrmFilesDlgButtonSaveClickHost
{
    /// <summary>RuleDir as stored by the host; this handler concatenates filenames verbatim.</summary>
    string RuleDirectoryPrefix { get; }

    IList<string> MemoWilLines { get; }
    IList<string> MemoWzlLines { get; }
    IList<string> MemoDataLines { get; }
    IList<string> MemoMapLines { get; }
    IList<string> MemoWavLines { get; }

    /// <summary>Returns StringGridPak.RowCount, including the header at row zero.</summary>
    int PakGridRowCount { get; }
    string GetPakGridCell(int column, int row);
    void SetPakGridCell(int column, int row, string value);

    /// <summary>Returns one of the shared client-file buffers (2 is the Pak list).</summary>
    IList<string> ClientFileList(int index);

    bool FileExists(string fileName);
    bool IsPakFile(string fileName, string password);
    void SaveLines(string fileName, IReadOnlyList<string> lines);
    void SaveExtraConfig();
    void ShowMessage(string message);
}

/// <summary>
/// Translation of TFrmFilesDlg.ButtonSaveClick. The order is observable: each memo is pruned
/// and saved in turn; Pak row statuses and the shared Pak list are updated before Pak.txt is
/// written; SaveExtraConfig runs only after that write succeeds; Data/Map/Wav and the success
/// message follow. Exceptions propagate and stop later work, matching the Delphi handler.
/// </summary>
public static class TFrmFilesDlg_ButtonSaveClick
{
    private const string PakDefaultPassword = "GEEM2";

    public static void Execute(ITFrmFilesDlgButtonSaveClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        var buffer = new List<string>();
        SaveMemo(host, host.MemoWilLines, "Wil.txt", buffer);
        SaveMemo(host, host.MemoWzlLines, "Wzl.txt", buffer);

        var pakLines = new List<string>();
        for (int row = 1; row < host.PakGridRowCount; row++)
        {
            string fileName = host.GetPakGridCell(1, row);
            if (fileName.Length == 0) continue;

            string originalPassword = host.GetPakGridCell(2, row);
            string passwordToCheck = originalPassword.Length == 0 ? PakDefaultPassword : originalPassword;
            string savedLine;
            if (host.FileExists(fileName))
            {
                if (host.IsPakFile(fileName, passwordToCheck))
                {
                    host.SetPakGridCell(3, row, "√密码正确");
                    savedLine = fileName + "|" + passwordToCheck;
                }
                else
                {
                    host.SetPakGridCell(3, row, "×密码错误！！");
                    // Failed checks preserve the user's original password, including empty.
                    savedLine = fileName + "|" + originalPassword;
                }
            }
            else
            {
                host.SetPakGridCell(3, row, "×文件不存在");
                savedLine = fileName + "|" + originalPassword;
            }
            pakLines.Add(savedLine);
        }

        IList<string> sharedPakList = host.ClientFileList(2);
        sharedPakList.Clear();
        foreach (string line in pakLines) sharedPakList.Add(line);
        host.SaveLines(host.RuleDirectoryPrefix + "Pak.txt", pakLines);
        host.SaveExtraConfig();

        SaveMemo(host, host.MemoDataLines, "Data.txt", buffer);
        SaveMemo(host, host.MemoMapLines, "Map.txt", buffer);
        SaveMemo(host, host.MemoWavLines, "Wav.txt", buffer);
        host.ShowMessage("保存成功！");
    }

    private static void SaveMemo(ITFrmFilesDlgButtonSaveClickHost host, IList<string> lines,
        string fileName, List<string> buffer)
    {
        RemoveBlankLines(lines);
        buffer.Clear();
        foreach (string line in lines) buffer.Add(line);
        host.SaveLines(host.RuleDirectoryPrefix + fileName, buffer);
    }

    /// <summary>Delphi SysUtils.Trim removes leading/trailing characters whose code is at most 0x20.</summary>
    private static void RemoveBlankLines(IList<string> lines)
    {
        for (int index = lines.Count - 1; index >= 0; index--)
        {
            string line = lines[index] ?? string.Empty;
            int first = 0;
            int last = line.Length - 1;
            while (first <= last && line[first] <= '\x20') first++;
            while (last >= first && line[last] <= '\x20') last--;
            if (first > last) lines.RemoveAt(index);
        }
    }
}

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Narrow TStringList surface required by the recovered ButtonEncryListClick
/// handler. A host adapter supplies Delphi-compatible file encoding and storage.
/// </summary>
public interface IDelphiStringList
{
    int Count { get; }
    string this[int index] { get; set; }
    void LoadFromFile(string fileName);
    void Insert(int index, string value);
    void SaveToFile(string fileName);
    void Free();
}

/// <summary>Adapters for the open dialog, TStringList factory and line cipher.</summary>
public interface IEncryptListHandlerHost
{
    string OpenDialogFileName { get; }
    void SetOpenDialogFilter(string filter);
    bool ExecuteOpenDialog();
    IDelphiStringList CreateStringList();
    string EncryptListLine(string value);
}

/// <summary>
/// Exact operation sequence of TFrmMain.ButtonEncryListClick.
/// Deliberately has no catch/finally: Delphi exceptions escape at the same
/// point, and the original code only frees its TStringList on two branches.
/// </summary>
public static class TFrmMainButtonEncryListClick
{
    public const string Marker = ";++++++++++++++++++++";
    public const string DialogFilter = "*.txt|*.txt";

    public static void Execute(IEncryptListHandlerHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SetOpenDialogFilter(DialogFilter);
        if (!host.ExecuteOpenDialog()) return;

        var lines = host.CreateStringList();
        lines.LoadFromFile(host.OpenDialogFileName);

        if (lines.Count > 0)
        {
            if (CopyFirstCharacters(lines[0], Marker.Length) == Marker)
            {
                lines.Free();
            }
            else
            {
                for (var i = 0; i < lines.Count; i++)
                {
                    var trimmed = DelphiTrim(lines[i]);
                    lines[i] = host.EncryptListLine(trimmed);
                }

                lines.Insert(0, Marker);
                lines.SaveToFile(host.OpenDialogFileName);
                lines.Free();
            }
        }
    }

    /// <summary>Delphi Copy(S, 1, Count), expressed with zero-based indexing.</summary>
    private static string CopyFirstCharacters(string value, int count) =>
        value.Length <= count ? value : value[..count];

    /// <summary>
    /// Delphi SysUtils.Trim removes leading/trailing characters whose ordinal
    /// is at most ASCII space; .NET's Unicode whitespace set is broader.
    /// </summary>
    public static string DelphiTrim(string value)
    {
        var start = 0;
        var end = value.Length;
        while (start < end && value[start] <= ' ') start++;
        while (end > start && value[end - 1] <= ' ') end--;
        return value.Substring(start, end - start);
    }
}

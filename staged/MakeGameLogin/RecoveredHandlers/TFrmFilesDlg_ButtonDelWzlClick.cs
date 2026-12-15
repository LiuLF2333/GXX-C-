using System.Globalization;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Form boundary for the two memo line collections touched by ButtonDelWzlClick.</summary>
public interface IFilesConfigDelWzlClickHost
{
    IReadOnlyList<string> ReadWzlMemoLines();
    IReadOnlyList<string> ReadWilMemoLines();
    void AssignWzlMemoLines(IReadOnlyList<string> lines);
}

/// <summary>
/// Focused translation of FilesConfig.TFrmFilesDlg.ButtonDelWzlClick. Although surrounding
/// comments discuss shared buffers, this handler operates on MemoWzl and MemoWil snapshots.
/// It scans Wzl from last to first, removes each row that matches any Wil row, and always
/// assigns the resulting list back to MemoWzl. Wil is never changed.
/// </summary>
public static class TFrmFilesDlgButtonDelWzlClick
{
    public static void Execute(IFilesConfigDelWzlClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        var wzlList = host.ReadWzlMemoLines().ToList();
        var wilList = host.ReadWilMemoLines().ToList();
        var compareInfo = CultureInfo.CurrentCulture.CompareInfo;

        for (var i = wzlList.Count - 1; i >= 0; i--)
        {
            for (var j = 0; j < wilList.Count; j++)
            {
                if (compareInfo.Compare(wzlList[i], wilList[j], CompareOptions.IgnoreCase) == 0)
                {
                    wzlList.RemoveAt(i);
                    break;
                }
            }
        }

        host.AssignWzlMemoLines(wzlList);
    }
}

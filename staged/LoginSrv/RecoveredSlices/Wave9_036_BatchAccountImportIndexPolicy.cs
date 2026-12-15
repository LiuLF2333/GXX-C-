using System.Globalization;

namespace GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

/// <summary>
/// Models the name lookup performed by TFrmBatchEditAccountInfo.btn2Click.
/// TStringList.IndexOf uses its active text comparison; a default TStringList
/// is case-insensitive and follows Delphi's locale text comparison semantics.
/// The source handler also has the observable quirk that it selects only when
/// IndexOf returns an index greater than zero, leaving the first match unselected.
/// </summary>
public static class Wave9_036_BatchAccountImportIndexPolicy
{
    public static int IndexOf(IReadOnlyList<string> names, string value, CompareInfo compareInfo)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(compareInfo);

        for (int i = 0; i < names.Count; i++)
            if (compareInfo.Compare(names[i], value, CompareOptions.IgnoreCase) == 0)
                return i;
        return -1;
    }

    public static bool ShouldSelectImportMatch(int index) => index > 0;
}

using System.Globalization;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string root = FindRoot(AppContext.BaseDirectory);
string sdk = File.ReadAllText(Path.Combine(root, "Client-HGE", "SDK.pas"));
string caller = File.ReadAllText(Path.Combine(root, "Client-HGE", "GameConfig", "MirJSY", "JSYConfigDlg.pas"));
Check(sdk.Contains("procedure TSortStringList.NumberSort(Flag:Boolean)", StringComparison.Ordinal),
    "source declaration for numeric sort");
Check(sdk.Contains("procedure TSortStringList.DateTimeSort(Flag:Boolean)", StringComparison.Ordinal),
    "source declaration for datetime sort");
Check(sdk.Contains("procedure TSortStringList.StringSort(Flag:Boolean)", StringComparison.Ordinal),
    "source declaration for string sort");
Check(sdk.Contains("CompareStr(List[Index1], List[Index2])", StringComparison.Ordinal),
    "string comparator delegates to CompareStr");
Check(caller.Contains("ProList:TSortStringList", StringComparison.Ordinal) &&
      caller.Contains("ProList.NumberSort(False)", StringComparison.Ordinal),
    "auto-potion caller sorts numeric text ascending");

var numbers = new ClientSdkSortStringList();
numbers.AddObject("$10", "hex-object");
numbers.AddObject("2", "two-object");
numbers.AddObject("+3", "three-object");
numbers.NumberSort(descending: false);
Check(numbers[0] == "2" && numbers[1] == "+3" && numbers[2] == "$10",
    "ascending StrToInt ordering accepts dollar hex and sign");
Check(Equals(numbers.ObjectAt(0), "two-object") && Equals(numbers.ObjectAt(2), "hex-object"),
    "associated object values move with TStringList rows");

numbers.NumberSort(descending: true);
Check(numbers[0] == "$10" && numbers[2] == "2", "descending flag reverses numeric ordering");
Check(ClientSdkSortStringList.CompareDelphiIntegers("0x10", "16", descending: false) == 0,
    "StrToInt error path is swallowed and compares equal");

var strings = new ClientSdkSortStringList();
strings.Add("b"); strings.Add("A"); strings.Add("a");
strings.StringSort(descending: false);
Check(strings[0] == "A" && strings[1] == "a" && strings[2] == "b",
    "CompareStr uses ordinal, case-sensitive ascending order");
strings.StringSort(descending: true);
Check(strings[0] == "b" && strings[2] == "A", "CompareStr descending order");

var dates = new ClientSdkSortStringList();
dates.Add("2024-12-01"); dates.Add("2024-01-02");
dates.DateTimeSort(descending: false);
Check(dates[0] == "2024-01-02" && dates[1] == "2024-12-01", "localized DateTime ascending");
Check(ClientSdkSortStringList.CompareDelphiDateTimes("bad", "2024-01-01", false,
    CultureInfo.InvariantCulture) == 0, "StrToDateTime error path is swallowed");

Console.WriteLine("Client-HGE SDK TSortStringList checks passed.");

static string FindRoot(string start)
{
    DirectoryInfo? current = new(start);
    while (current is not null)
    {
        if (Directory.Exists(Path.Combine(current.FullName, "Client-HGE"))) return current.FullName;
        current = current.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

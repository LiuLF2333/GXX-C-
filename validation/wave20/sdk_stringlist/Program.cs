using System.Globalization;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Client SDK TStringList check failed: " + message);
}

string sdk = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SDK.pas"));
Check(sdk.Contains("TGStringList = class(TStringList)", StringComparison.Ordinal), "source TGStringList declaration");
Check(sdk.Contains("TGHashStringList = class(THashedStringList)", StringComparison.Ordinal), "source TGHashStringList declaration");
Check(sdk.Contains("Value1 := StrToInt(List[Index1])", StringComparison.Ordinal), "numeric sort source conversion");
Check(sdk.Contains("Value1 := StrToDateTime(List[Index1])", StringComparison.Ordinal), "date sort source conversion");
Check(sdk.Contains("Result := -CompareStr(List[Index1], List[Index2])", StringComparison.Ordinal), "descending string comparator source");

var list = new ClientSdkStringList();
var marker = new object();
Check(list.TryLock(), "TryLock acquires an available critical section");
list.UnLock();
list.Lock();
try
{
    list.AddObject("alpha", marker);
    list.Add("beta");
    Check(list.Count == 2 && list[0] == "alpha", "locked indexed text access");
    Check(ReferenceEquals(list.ObjectAt(0), marker) && list.IndexOfObject(marker) == 0,
        "associated object retains reference identity");
    Check(list.IndexOf("ALPHA") == 0, "default TStringList lookup ignores ASCII case");
    Check(list.IndexOf("ÉCOLE") == -1, "Delphi ordinal CompareText does not fold non-ASCII case");
}
finally { list.UnLock(); }

var secondMarker = new object();
list.SetObject(1, secondMarker);
Check(list.IndexOfObject(secondMarker) == 1, "SetObject changes the association");
list.Up(secondMarker);
Check(list[0] == "beta" && ReferenceEquals(list.ObjectAt(0), secondMarker),
    "Up keeps text/object pair together");
list.Down(secondMarker);
Check(list[1] == "beta" && ReferenceEquals(list.ObjectAt(1), secondMarker),
    "Down keeps text/object pair together");

list.Insert(1, "gamma", marker);
Check(list.Count == 3 && list[1] == "gamma" && list.IndexOfObject(marker) == 0,
    "insert preserves object association without changing first identity match");
list.Delete(1);
Check(list.Count == 2 && list[1] == "beta", "delete shifts rows");
list.Clear();
Check(list.Count == 0 && list.IndexOfObject(marker) == -1, "clear removes string/object pairs");
list.Dispose();

var hashList = new ClientSdkHashStringList();
hashList.AddObject("hash-key", marker);
Check(hashList.IndexOf("HASH-KEY") == 0 && ReferenceEquals(hashList.ObjectAt(0), marker),
    "hashed list inherited text/object behavior");
hashList.Dispose();

Console.WriteLine("Client SDK TStringList and sort checks passed.");

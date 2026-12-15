using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        string delphiSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiForm.pas"));
        Check(delphiSource.Contains("SameText(lstUsers.Items[I], edtUser.Text)", StringComparison.Ordinal),
            "Delphi search uses exact SameText");

        CultureInfo turkish = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo invariant = CultureInfo.InvariantCulture;
        string[] users = ["Ipek", "ıPEK", "Alice"];
        Check(!Wave9_025_StorageUserSearchPolicy.SameText("I", "ı"),
            "Delphi SameText does not apply Turkish casing to ASCII I and dotless i");
        Check(Wave9_025_StorageUserSearchPolicy.SameText("I", "i"),
            "Delphi SameText folds ordinary ASCII letters");
        Check(!Wave9_025_StorageUserSearchPolicy.SameText("É", "é"),
            "Delphi SameText only folds ASCII letters");
        Check(Wave9_025_StorageUserSearchPolicy.FindFirst(users, "ıPEK") == 1,
            "dotless-I name matches literally without Turkish-I equivalence");
        Check(Wave9_025_StorageUserSearchPolicy.FindFirst(users, "ipek") == 0,
            "ASCII case-insensitive lookup selects the first match");
        Check(Wave9_025_StorageUserSearchPolicy.FindFirst(users, "ali") == -1,
            "search is exact rather than substring matching");
        Check(Wave9_025_StorageUserSearchPolicy.FindFirst(users, string.Empty) == -1,
            "empty search remains a no-op");
        Check(Wave9_025_StorageUserSearchPolicy.FindFirst(["first", "FIRST"], "First") == 0,
            "duplicate matches select the first list item");

        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try
        {
            using var form = new TFrmStorageItemsView(new StubStorageItemsViewHost(users));
            CultureInfo.CurrentCulture = turkish;
            Check(form.SearchUser("ıPEK") == 1,
                "production storage form keeps Turkish dotless I distinct from ASCII I");
            Check(form.SearchUser("ipek") == 0,
                "production storage form matches ASCII case variants under Turkish culture");

            CultureInfo.CurrentCulture = invariant;
            Check(form.SearchUser("ıPEK") == 1,
                "production storage form keeps dotless I distinct under invariant culture too");
            Check(form.SearchUser("ipek") == 0,
                "production storage form matches ASCII case variants under invariant culture");
            Check(form.SearchUser("ali") == -1,
                "production storage form does not perform substring matching");
            Check(form.SearchUser(string.Empty) == -1,
                "production storage form leaves empty searches as no-ops");
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        Console.WriteLine("Wave9/025 storage user search policy checks passed.");
    }
}

internal sealed class StubStorageItemsViewHost(IReadOnlyList<string> users) : IStorageItemsViewHost
{
    public IReadOnlyList<string> GetAllHumanNames() => users;
    public IList<StorageUserItem>? GetOnlineStorageItems(string userName) => [];

    public IReadOnlyList<StorageUserItem> LoadOfflineStorageItems(string userName, out int storageId)
    {
        storageId = 0;
        return Array.Empty<StorageUserItem>();
    }

    public string? GetStandardItemName(int itemIndex) => null;
    public bool DeleteStorageItem(int storageId, string userName, int makeIndex, int databaseItemIndex) => false;
    public bool ClearStorageItems(int storageId, string userName) => false;
    public bool ConfirmDeleteAll(string text, string caption, IWin32Window owner) => false;
}

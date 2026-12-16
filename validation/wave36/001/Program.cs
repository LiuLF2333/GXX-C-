using System.Globalization;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ConfigMerchant.pas"));
Check(pas.Contains("IntToStr(Merchant.m_nCurrX)", StringComparison.Ordinal) &&
      pas.Contains("IntToStr(Merchant.m_nCurrY)", StringComparison.Ordinal) &&
      pas.Contains("IntToStr(Merchant.m_nFlag)", StringComparison.Ordinal) &&
      pas.Contains("IntToStr(Merchant.m_wAppr)", StringComparison.Ordinal) &&
      pas.Contains("IntToStr(Merchant.m_dwMoveTime)", StringComparison.Ordinal) &&
      pas.Contains("'%' + IntToStr(SelMerchant.m_nPriceRate)", StringComparison.Ordinal) &&
      pas.Contains("'+' + IntToStr(Integer(SelMerchant.m_ItemTypeList.Items[I]))", StringComparison.Ordinal),
    "the reviewed coordinates, serialized fields, and script numbers use Delphi IntToStr");

string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ConfigMerchant.dfm"));
Check(dfm.Contains("object EditX: TSpinEditEx", StringComparison.Ordinal) &&
      dfm.Contains("object EditY: TSpinEditEx", StringComparison.Ordinal),
    "the checked numeric fields are present in the DFM");

string root = Path.Combine(Path.GetTempPath(), "wave36-merchant-format-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(root, "Market_Def"));
CultureInfo previousCulture = CultureInfo.CurrentCulture;
CultureInfo previousUiCulture = CultureInfo.CurrentUICulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fa-IR");
    CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fa-IR");
    var merchant = new Merchant
    {
        ScriptName = "merchant",
        MapName = "town",
        X = -12,
        Y = 5,
        DisplayName = "Vendor",
        Direction = 3,
        Appearance = -7,
        CanMove = true,
        MoveTime = uint.MaxValue,
        PriceRate = 123
    };
    merchant.ItemTypes.Add(-9);
    var host = new Host(root, merchant);
    using var form = new ConfigMerchantForm(host);

    Invoke(form, "RefreshMerchantList");
    ListBox list = (ListBox)GetField(form, "_merchantList");
    Check(list.Items[0]?.ToString() == "Vendor - town (-12:5)",
        "merchant list coordinates use Delphi's ASCII IntToStr format under fa-IR");

    list.SelectedIndex = 0;
    string[] scriptLines = ((TextBox)GetField(form, "_script")).Lines;
    Check(scriptLines.Contains("%123") && scriptLines.Contains("+-9"),
        "generated script numeric values use invariant Delphi-compatible formatting");

    Invoke(form, "SaveMerchantList");
    string[] rows = File.ReadAllLines(Path.Combine(root, "Merchant.txt"), Encoding.UTF8);
    Check(rows.Length == 1 && rows[0].Split('\t').SequenceEqual(
        ["merchant", "town", "-12", "5", "Vendor", "3", "-7", "0", "1", "4294967295"]),
        "Merchant.txt integers retain Delphi's locale-independent IntToStr output");
}
finally
{
    CultureInfo.CurrentCulture = previousCulture;
    CultureInfo.CurrentUICulture = previousUiCulture;
    Directory.Delete(root, recursive: true);
}

Console.WriteLine("ConfigMerchant Delphi integer-format checks passed.");

static object GetField(object target, string name) =>
    target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target)
    ?? throw new InvalidOperationException($"Missing field {name}.");

static void Invoke(object target, string name)
{
    MethodInfo method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"Could not find {name}.");
    method.Invoke(target, null);
}

sealed class Host(string root, Merchant merchant) : IMerchantConfigHost
{
    public IReadOnlyList<IMerchantConfigTarget> Merchants { get; } = [merchant];
    public string EnvironmentDirectory => root;
    public Encoding TextEncoding => Encoding.UTF8;
    public IDisposable AcquireMerchantReadLock(int reason) => new NoopLock();
    public bool ConfirmClearTemporaryData(IWin32Window owner) => false;
}

sealed class Merchant : IMerchantConfigTarget
{
    public string ScriptName { get; set; } = "";
    public string MapName { get; set; } = "";
    public string MapDescription => "";
    public int X { get; set; }
    public int Y { get; set; }
    public string DisplayName { get; set; } = "";
    public int Direction { get; set; }
    public int Appearance { get; set; }
    public bool IsCastle { get; set; }
    public bool CanMove { get; set; }
    public uint MoveTime { get; set; }
    public bool DenyRefreshStatus { get; set; }
    public bool Buy { get; set; }
    public bool Sell { get; set; }
    public bool MakeDrug { get; set; }
    public bool Storage { get; set; }
    public bool GetBack { get; set; }
    public bool UpgradeNow { get; set; }
    public bool GetBackupNow { get; set; }
    public bool Repair { get; set; }
    public bool SuperRepair { get; set; }
    public bool SendMessage { get; set; }
    public bool CreateHero { get; set; }
    public bool BuyHero { get; set; }
    public bool ArmRemoveStone { get; set; }
    public int PriceRate { get; set; }
    public IList<int> ItemTypes { get; } = new List<int>();
    public void ClearTemporaryData() { }
    public void ClearScript() { }
    public void LoadNpcScript() { }
}

sealed class NoopLock : IDisposable
{
    public void Dispose() { }
}

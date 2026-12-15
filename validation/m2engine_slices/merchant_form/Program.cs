using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var host = new TestHost();
        var form = new ConfigMerchantForm(host) { ShowInTaskbar = false };
        form.Shown += (_, _) => form.Close();

        form.OpenEditor();
        CheckListCount(form, 3, "first open should omit only map 0 at 0,0");

        form.OpenEditor();
        CheckListCount(form, 6, "second open should append the source merchant entries");

        Console.WriteLine("ConfigMerchantForm list refresh checks passed.");
    }

    private static void CheckListCount(ConfigMerchantForm form, int expected, string message)
    {
        var field = typeof(ConfigMerchantForm).GetField("_merchantList", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Merchant list control was not found.");
        var list = (ListBox)(field.GetValue(form) ?? throw new InvalidOperationException("Merchant list control was null."));
        if (list.Items.Count != expected)
            throw new InvalidOperationException($"{message}: expected {expected}, got {list.Items.Count}.");
    }

    private sealed class TestHost : IMerchantConfigHost
    {
        public IReadOnlyList<IMerchantConfigTarget> Merchants { get; } = new IMerchantConfigTarget[]
        {
            new TestMerchant { MapName = "0", X = 0, Y = 0 },
            new TestMerchant { MapName = "0", X = 12, Y = 0 },
            new TestMerchant { MapName = "0", X = 0, Y = 8 },
            new TestMerchant { MapName = "town", X = 0, Y = 0 }
        };

        public string EnvironmentDirectory => Path.GetTempPath();
        public Encoding TextEncoding => Encoding.UTF8;
        public IDisposable AcquireMerchantReadLock(int reason) => NoopDisposable.Instance;
        public bool ConfirmClearTemporaryData(IWin32Window owner) => false;
    }

    private sealed class TestMerchant : IMerchantConfigTarget
    {
        public string ScriptName { get; set; } = "merchant";
        public string MapName { get; set; } = "";
        public string MapDescription => "";
        public int X { get; set; }
        public int Y { get; set; }
        public string DisplayName { get; set; } = "Merchant";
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

    private sealed class NoopDisposable : IDisposable
    {
        public static NoopDisposable Instance { get; } = new();
        public void Dispose() { }
    }
}

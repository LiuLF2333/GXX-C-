using GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SerialWindowsDlg.pas"));
int showStart = delphi.IndexOf("procedure TSerialWindows.ShowMDlg(", StringComparison.Ordinal);
int showEnd = delphi.IndexOf("\nend;", showStart, StringComparison.Ordinal);
Check(showStart >= 0 && showEnd > showStart, "Delphi ShowMDlg implementation is present");
string showBody = delphi[showStart..showEnd];
Check(showBody.Contains("DHeroStateDlg185.Left := DMerchantDlg.Width", StringComparison.Ordinal) &&
      showBody.Contains("DHeroStateDlg.Left := DMerchantDlg.Width", StringComparison.Ordinal),
    "Delphi moves both visible hero-state dialogs");

foreach (bool oldWindows in new[] { false, true })
{
    var host = new Host { UseOldSerialWindows = oldWindows };
    var legacy = new Control { Visible = true, Left = 1 };
    var current = new Control { Visible = true, Left = 2 };
    host.HeroStateDialog185 = legacy;
    host.HeroStateDialog = current;
    new MirNewUI205Windows(host).ShowMerchantDialog(0, "merchant", "message", setBagItemPosition: false);
    Check(legacy.Left == host.MerchantDialog.Width && current.Left == host.MerchantDialog.Width,
        $"both visible dialogs move for UseOldSerialWindows={oldWindows}");

    host = new Host { UseOldSerialWindows = oldWindows };
    legacy = new Control { Visible = true, Left = 11 };
    current = new Control { Visible = false, Left = 22 };
    host.HeroStateDialog185 = legacy;
    host.HeroStateDialog = current;
    new MirNewUI205Windows(host).ShowMerchantDialog(0, "merchant", "message", setBagItemPosition: false);
    Check(legacy.Left == host.MerchantDialog.Width && current.Left == 22,
        "only visible dialogs move");

    host = new Host { UseOldSerialWindows = oldWindows, HeroStateDialogNoMove = true };
    legacy = new Control { Visible = true, Left = 31 };
    current = new Control { Visible = true, Left = 42 };
    host.HeroStateDialog185 = legacy;
    host.HeroStateDialog = current;
    new MirNewUI205Windows(host).ShowMerchantDialog(0, "merchant", "message", setBagItemPosition: false);
    Check(legacy.Left == 31 && current.Left == 42, "no-move setting preserves both positions");
}

Console.WriteLine("Wave28/007 MirNewUI205 hero-state dialog checks passed.");

class Control : IUiControl
{
    public bool Visible { get; set; }
    public bool Floating { get; set; }
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; } = 100;
    public int Height { get; set; } = 40;
    public UiRect ClientRect => new(0, 0, Width, Height);
    public int BringCount { get; private set; }
    public void BringToFront() => BringCount++;
}

sealed class TextControl : Control, ITextControl
{
    public string Caption { get; set; } = string.Empty;
}

sealed class ItemBag : Control, IItemBagControl
{
    public ITextControl GoldValue { get; } = new TextControl();
}

sealed class Host : IMirNewUi205Host
{
    public int ScreenWidth => 1024;
    public IUiControl MerchantDialog { get; } = new Control { Width = 320 };
    public IUiControl MerchantDialogClose { get; } = new Control();
    public IUiControl ItemBag { get; } = new Control();
    public IUiControl? HeroStateDialog { get; set; }
    public IUiControl? HeroStateDialog185 { get; set; }
    public IUiControl LoginNew { get; } = new Control();
    public IUiControl LoginChangePassword { get; } = new Control();
    public IUiControl MenuDialog { get; } = new Control();
    public IUiControl SellDialog { get; } = new Control();
    public ITextControl ItemBagGoldIcon { get; } = new TextControl();
    public ITextControl ItemBagGoldLabel { get; } = new TextControl();
    public ITextControl ItemBagGirdIcon { get; } = new TextControl();
    public ITextControl ItemBagGirdLabel { get; } = new TextControl();
    public ITextControl ItemBagDiamondIcon { get; } = new TextControl();
    public ITextControl ItemBagDiamondLabel { get; } = new TextControl();
    public bool UseOldSerialWindows { get; set; }
    public bool NpcDialogCanMove => false;
    public bool MainFormAllowsNpcDialogMove => false;
    public bool HeroStateDialogNoMove { get; set; }
    public bool ShowBagGameInfo => false;
    public bool ShowBagGameGoldSeparator => false;
    public bool IsNormalLoginMode => false;
    public int NpcMessageTextOffsetX => 0;
    public int NpcMessageTextOffsetY => 0;
    public int MerchantFace { get; set; }
    public string MerchantName { get; set; } = string.Empty;
    public string MerchantMessage { get; set; } = string.Empty;
    public bool RequireAddPoints { get; set; }
    public uint LatestClickTime { get; set; }
    public bool ItemBagGoldIconVisible => false;
    public bool ItemBagGoldLabelVisible => false;
    public bool ItemBagGirdIconVisible => false;
    public bool ItemBagGirdLabelVisible => false;
    public bool ItemBagDiamondIconVisible => false;
    public bool ItemBagDiamondLabelVisible => false;
    public string ItemBagGameGoldTemplate => string.Empty;
    public string ItemBagGirdTemplate => string.Empty;
    public string ItemBagDiamondTemplate => string.Empty;
    public string GameGoldName => string.Empty;
    public string GameGirdName => string.Empty;
    public string GameDiamondName => string.Empty;
    public long GameGold => 0;
    public long GameGird => 0;
    public long GameDiamond => 0;
    public long? PlayerGold => null;
    public UiRect MerchantImageClientRect { get; set; }
    public void CopyMerchantImageIndexFromDialog() { }
    public void AddNpcMemo(IUiControl dialog, int x, int y, Action click, string text) { }
    public void MerchantDialogClick() { }
    public string FormatGold(long amount) => amount.ToString();
    public uint GetTickCount() => 1;
    public void BaseLoadFromStream(Stream stream) { }
    public void BaseCloseChangePasswordDialog() { }
    public void BaseCloseNewAccountDialog() { }
    public void BaseCloseLoginDialog() { }
    public void BaseOpenMenuDialog(bool isTrading) { }
    public void BaseOpenSellDialog(int page) { }
    public void BringGuildNavigationControlsToFront() { }
}

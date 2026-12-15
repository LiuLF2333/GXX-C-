using System;
using System.IO;

namespace GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

/// <summary>
/// Runtime boundary for the legacy MirNewUI205 dialog layer. The Delphi unit is a
/// controller for custom DirectX controls, rather than a self-contained VCL form;
/// the host supplies those controls and the inherited SerialWindows operations.
/// </summary>
public interface IMirNewUi205Host
{
    int ScreenWidth { get; }
    IUiControl MerchantDialog { get; }
    IUiControl MerchantDialogClose { get; }
    IUiControl ItemBag { get; }
    IUiControl? HeroStateDialog { get; }
    IUiControl? HeroStateDialog185 { get; }
    IUiControl LoginNew { get; }
    IUiControl LoginChangePassword { get; }
    IUiControl MenuDialog { get; }
    IUiControl SellDialog { get; }

    ITextControl ItemBagGoldIcon { get; }
    ITextControl ItemBagGoldLabel { get; }
    ITextControl ItemBagGirdIcon { get; }
    ITextControl ItemBagGirdLabel { get; }
    ITextControl ItemBagDiamondIcon { get; }
    ITextControl ItemBagDiamondLabel { get; }

    bool UseOldSerialWindows { get; }
    bool NpcDialogCanMove { get; }
    bool MainFormAllowsNpcDialogMove { get; }
    bool HeroStateDialogNoMove { get; }
    bool ShowBagGameInfo { get; }
    bool ShowBagGameGoldSeparator { get; }
    bool IsNormalLoginMode { get; }

    int NpcMessageTextOffsetX { get; }
    int NpcMessageTextOffsetY { get; }
    int MerchantFace { get; set; }
    string MerchantName { get; set; }
    string MerchantMessage { get; set; }
    bool RequireAddPoints { get; set; }
    uint LatestClickTime { get; set; }

    bool ItemBagGoldIconVisible { get; }
    bool ItemBagGoldLabelVisible { get; }
    bool ItemBagGirdIconVisible { get; }
    bool ItemBagGirdLabelVisible { get; }
    bool ItemBagDiamondIconVisible { get; }
    bool ItemBagDiamondLabelVisible { get; }
    string ItemBagGameGoldTemplate { get; }
    string ItemBagGirdTemplate { get; }
    string ItemBagDiamondTemplate { get; }
    string GameGoldName { get; }
    string GameGirdName { get; }
    string GameDiamondName { get; }
    long GameGold { get; }
    long GameGird { get; }
    long GameDiamond { get; }
    long? PlayerGold { get; }

    UiRect MerchantImageClientRect { get; set; }
    void CopyMerchantImageIndexFromDialog();
    void AddNpcMemo(IUiControl dialog, int x, int y, Action click, string text);
    void MerchantDialogClick();
    string FormatGold(long amount);
    uint GetTickCount();

    void BaseLoadFromStream(Stream stream);
    void BaseCloseChangePasswordDialog();
    void BaseCloseNewAccountDialog();
    void BaseCloseLoginDialog();
    void BaseOpenMenuDialog(bool isTrading);
    void BaseOpenSellDialog(int page);
    void BringGuildNavigationControlsToFront();
}

public interface IUiControl
{
    bool Visible { get; set; }
    bool Floating { get; set; }
    int Left { get; set; }
    int Top { get; set; }
    int Width { get; set; }
    int Height { get; set; }
    UiRect ClientRect { get; }
    void BringToFront();
}

public interface ITextControl : IUiControl
{
    string Caption { get; set; }
}

public interface IItemBagControl : IUiControl
{
    ITextControl GoldValue { get; }
}

public readonly record struct UiRect(int Left, int Top, int Right, int Bottom);

/// <summary>
/// C# port of the active behavior in TNewUI205Windows. The large painting and
/// message-box routines in the Pascal source are commented out and are not runtime
/// behavior. Textures and Dx* controls remain host adapters for the game's renderer.
/// </summary>
public sealed class MirNewUI205Windows
{
    private readonly IMirNewUi205Host host;

    public MirNewUI205Windows(IMirNewUi205Host host)
    {
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        ClientVersion = "cvMirNewUI205";
    }

    public string ClientVersion { get; }

    public void LoadFromStream(Stream memoryStream)
    {
        ArgumentNullException.ThrowIfNull(memoryStream);
        host.BaseLoadFromStream(memoryStream);
        host.CopyMerchantImageIndexFromDialog();
        host.MerchantImageClientRect = host.MerchantDialogClose.ClientRect;
        // These are the two overlapping guild-navigation controls in the original DFM.
        host.BringGuildNavigationControlsToFront();
    }

    public void ShowMerchantDialog(
        int face,
        string merchantName,
        string message,
        bool setBagItemPosition = true,
        bool isDesigning = false)
    {
        _ = isDesigning; // The legacy override accepted this flag but did not inspect it.
        host.MerchantFace = face;
        host.MerchantName = merchantName ?? string.Empty;
        host.MerchantMessage = message ?? string.Empty;

        int offsetX = host.NpcMessageTextOffsetX;
        int offsetY = host.NpcMessageTextOffsetY;
        int memoX = (setBagItemPosition ? 38 : 20) + offsetX;
        int memoY = (setBagItemPosition ? 43 : 16) + offsetY;
        host.AddNpcMemo(host.MerchantDialog, memoX, memoY, host.MerchantDialogClick, host.MerchantMessage);

        if (host.MerchantDialogClose.Visible)
            host.MerchantDialogClose.BringToFront();

        host.MerchantDialog.Floating = host.NpcDialogCanMove || host.MainFormAllowsNpcDialogMove;
        host.MerchantDialog.Visible = true;

        if (setBagItemPosition)
        {
            host.ItemBag.Left = GetScreenWidth() - host.ItemBag.Width - 10;
            host.ItemBag.Top = 90;
        }

        if (!host.HeroStateDialogNoMove)
        {
            if (host.HeroStateDialog185 is { Visible: true } heroState185)
                heroState185.Left = host.MerchantDialog.Width;
            if (host.HeroStateDialog is { Visible: true } heroState)
                heroState.Left = host.MerchantDialog.Width;
        }

        host.RequireAddPoints = true;
        host.LatestClickTime = host.GetTickCount();
    }

    public void ItemBagDirectPaint(object? sender)
    {
        if (host.PlayerGold is not long playerGold)
            return;
        if (sender is not IItemBagControl itemBag)
            throw new ArgumentException("Sender must implement IItemBagControl.", nameof(sender));

        itemBag.GoldValue.Caption = host.FormatGold(playerGold);
        if (!host.ShowBagGameInfo)
        {
            host.ItemBagGoldIcon.Visible = false;
            host.ItemBagGoldLabel.Visible = false;
            host.ItemBagGirdIcon.Visible = false;
            host.ItemBagGirdLabel.Visible = false;
            host.ItemBagDiamondIcon.Visible = false;
            host.ItemBagDiamondLabel.Visible = false;
            return;
        }

        host.ItemBagGoldIcon.Visible = host.ItemBagGoldIconVisible;
        host.ItemBagGoldLabel.Visible = host.ItemBagGoldLabelVisible;
        if (host.ItemBagGoldLabelVisible)
        {
            string value = FormatGameCurrency(host.GameGold);
            host.ItemBagGoldLabel.Caption = ReplaceTokens(host.ItemBagGameGoldTemplate, host.GameGoldName, value);
        }

        host.ItemBagGirdIcon.Visible = host.ItemBagGirdIconVisible;
        host.ItemBagGirdLabel.Visible = host.ItemBagGirdLabelVisible;
        if (host.ItemBagGirdLabelVisible)
        {
            string value = FormatGameCurrency(host.GameGird);
            host.ItemBagGirdLabel.Caption = ReplaceTokens(host.ItemBagGirdTemplate, host.GameGirdName, value);
        }

        host.ItemBagDiamondIcon.Visible = host.ItemBagDiamondIconVisible;
        host.ItemBagDiamondLabel.Visible = host.ItemBagDiamondLabelVisible;
        if (host.ItemBagDiamondLabelVisible)
        {
            string value = FormatGameCurrency(host.GameDiamond);
            host.ItemBagDiamondLabel.Caption = ReplaceTokens(host.ItemBagDiamondTemplate, host.GameDiamondName, value);
        }
    }

    public void CloseChangePasswordDialog()
    {
        host.BaseCloseChangePasswordDialog();
        RestoreLoginDialogsAndFrontOrder();
    }

    public void CloseNewAccountDialog()
    {
        host.BaseCloseNewAccountDialog();
        RestoreLoginDialogsAndFrontOrder();
    }

    public void CloseLoginDialog()
    {
        host.BaseCloseLoginDialog();
        host.LoginNew.Visible = false;
        host.LoginChangePassword.Visible = false;
    }

    public void OpenMenuDialog(bool isTrading)
    {
        host.BaseOpenMenuDialog(isTrading);
        host.MenuDialog.Left = 4;
        host.MenuDialog.Top = 216;
    }

    public void OpenSellDialog(int page)
    {
        host.BaseOpenSellDialog(page);
        host.SellDialog.Top = 214;
    }

    private void RestoreLoginDialogsAndFrontOrder()
    {
        if (host.IsNormalLoginMode)
        {
            host.LoginNew.Visible = true;
            host.LoginChangePassword.Visible = true;
        }
        host.LoginNew.BringToFront();
        host.LoginChangePassword.BringToFront();
    }

    private string FormatGameCurrency(long amount) =>
        host.ShowBagGameGoldSeparator ? host.FormatGold(amount) : amount.ToString(System.Globalization.CultureInfo.InvariantCulture);

    internal static string ReplaceTokens(string template, string name, string value) =>
        ReplaceFirstIgnoreCase(ReplaceFirstIgnoreCase(template, "<$name>", name), "<$value>", value);

    private static string ReplaceFirstIgnoreCase(string template, string token, string replacement)
    {
        int index = template.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        return index < 0
            ? template
            : string.Concat(template.AsSpan(0, index), replacement, template.AsSpan(index + token.Length));
    }

    private int GetScreenWidth() => host.ScreenWidth;
}

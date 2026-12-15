namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Lottery tier fields in the shared M2 configuration (tiers are 1-based, 1..6).</summary>
public interface IFunctionConfigWinLotterySettings
{
    int Rate { get; set; }
    int GetMinimum(int tier);
    int GetMaximum(int tier);
    int GetGold(int tier);
    void SetMinimum(int tier, int value);
    void SetMaximum(int tier, int value);
    void SetGold(int tier, int value);
}

/// <summary>
/// Control projection for RefWinLottery. Separate assignments retain the source order and
/// allow the concrete control adapter to preserve native scrollbar event behavior.
/// </summary>
public interface IFunctionConfigWinLotteryControls
{
    void SetRateMaximum(int value);
    void SetRatePosition(int value);
    void SetTierMaximum(int tier, int value);
    void SetTierMinimum(int tier, int value);
    void SetRateMinimum(int value);
    void SetTierPosition(int tier, int value);
    void SetTierGold(int tier, int value);
}

/// <summary>Confirmation and control boundary used by the lottery-default button.</summary>
public interface IFunctionConfigWinLotteryHost
{
    IFunctionConfigWinLotterySettings Settings { get; }
    IFunctionConfigWinLotteryControls Controls { get; }

    /// <summary>
    /// Maps to Application.MessageBox(message, caption, MB_YESNO + MB_ICONQUESTION);
    /// return true only for IDYES.
    /// </summary>
    bool ConfirmRestoreDefaults(string message, string caption);
}

/// <summary>
/// Missing DoOpen auxiliary slice from FunctionConfig.pas: the lottery range/amount
/// projection and ButtonWinLotteryDefaultClick. It keeps the unusual descending source
/// assignment order of tier defaults and the dependent scrollbar bounds verbatim.
/// </summary>
public static class FunctionConfigAuxOpen
{
    public const string RestoreDefaultsMessage = "是否确认恢复默认设置？";
    public const string RestoreDefaultsCaption = "确认信息";

    /// <summary>Ports RefWinLottery's ordered config-to-control projection.</summary>
    public static void ProjectWinLottery(
        IFunctionConfigWinLotterySettings settings,
        IFunctionConfigWinLotteryControls controls)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(controls);

        controls.SetRateMaximum(100_000);
        controls.SetRatePosition(settings.Rate);

        controls.SetTierMaximum(1, settings.Rate);
        controls.SetTierMinimum(1, settings.GetMinimum(1));
        controls.SetTierMaximum(2, settings.GetMaximum(1));
        controls.SetTierMinimum(2, settings.GetMinimum(2));
        controls.SetTierMaximum(3, settings.GetMaximum(2));
        controls.SetTierMinimum(3, settings.GetMinimum(3));
        controls.SetTierMaximum(4, settings.GetMaximum(3));
        controls.SetTierMinimum(4, settings.GetMinimum(4));
        controls.SetTierMaximum(5, settings.GetMaximum(4));
        controls.SetTierMinimum(5, settings.GetMinimum(5));
        controls.SetTierMaximum(6, settings.GetMaximum(5));
        controls.SetTierMinimum(6, settings.GetMinimum(6));
        controls.SetRateMinimum(settings.GetMaximum(1));

        for (int tier = 1; tier <= 6; tier++)
            controls.SetTierPosition(tier, settings.GetMaximum(tier));

        for (int tier = 1; tier <= 6; tier++)
            controls.SetTierGold(tier, settings.GetGold(tier));
    }

    /// <summary>
    /// Ports ButtonWinLotteryDefaultClick. Cancel performs no config writes or projection;
    /// confirmation assigns every field in the original order, then calls RefWinLottery.
    /// </summary>
    public static bool RestoreWinLotteryDefaults(IFunctionConfigWinLotteryHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!host.ConfirmRestoreDefaults(RestoreDefaultsMessage, RestoreDefaultsCaption))
            return false;

        IFunctionConfigWinLotterySettings settings = host.Settings ??
            throw new InvalidOperationException("WinLottery settings adapter is required.");

        settings.SetGold(1, 1_000_000);
        settings.SetGold(2, 200_000);
        settings.SetGold(3, 100_000);
        settings.SetGold(4, 10_000);
        settings.SetGold(5, 1_000);
        settings.SetGold(6, 500);
        settings.SetMinimum(6, 1);
        settings.SetMaximum(6, 4_999);
        settings.SetMinimum(5, 14_000);
        settings.SetMaximum(5, 15_999);
        settings.SetMinimum(4, 16_000);
        settings.SetMaximum(4, 16_149);
        settings.SetMinimum(3, 16_150);
        settings.SetMaximum(3, 16_169);
        settings.SetMinimum(2, 16_170);
        settings.SetMaximum(2, 16_179);
        settings.SetMinimum(1, 16_180);
        settings.SetMaximum(1, 16_185);
        settings.Rate = 30_000;

        ProjectWinLottery(settings, host.Controls ??
            throw new InvalidOperationException("WinLottery controls adapter is required."));
        return true;
    }
}

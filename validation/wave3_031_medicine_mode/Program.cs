using GameOfGeeM2.CSharp.ClientHge.GameConfig.Mir;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new Host
{
    IsInitialized = true,
    CheckItemSectionLineTop = 100,
    SuperMedicaItemNames = ["A", "", "C", "D", "", "", "", "", ""]
};
var controller = new MirConfigMedicineModeViewController(host);

var normalClassic = controller.Click(MirConfigMedicineModeButton.Mode0)!;
Check(normalClassic.Mode == 0 && normalClassic.ButtonChecked.SequenceEqual([true, false, false, false, false]), "mode 0 button state");
Check(normalClassic.HpUseCaption == "时使用" && normalClassic.MpUseCaption == "时使用" && normalClassic.HpValueComboVisible, "normal-mode captions and combo visibility");
Check(normalClassic.CommonProtectControlsVisible == true && normalClassic.CommonSectionTop == 189, "classic section start uses visible item count");
Check(normalClassic.ControlTop["AutoPercent"] == 189 && normalClassic.ControlTop["ComboCheckHPValue"] == 233, "classic common control positions");
Check(normalClassic.ControlTop["Label5"] == 287 && normalClassic.ControlTop["LabelHint2"] == 381, "classic lower controls follow the block start");

host.CloseBookProtect = true;
host.CloseLogoutProtect = true;
var normalClosed = controller.RefreshCurrentMode()!;
Check(normalClosed.CommonProtectControlsVisible == false && normalClosed.CommonSectionTop == 91, "normal-mode protection collapse subtracts 98 pixels");
Check(!normalClosed.ControlTop.ContainsKey("AutoPercent") && normalClosed.ControlTop["Label5"] == 189, "collapsed common controls are not repositioned but lower controls are");
Check(normalClosed.HpValueComboVisible && normalClosed.MpValueComboVisible, "mode 0 always shows potion combos, even when controls are collapsed");

host.CloseBookProtect = false;
host.CloseLogoutProtect = true;
var heroClosed = controller.Click(MirConfigMedicineModeButton.Mode3)!;
Check(heroClosed.Mode == 3 && heroClosed.ButtonChecked.SequenceEqual([false, false, false, true, false]), "mode 3 button state");
Check(heroClosed.HpUseCaption == "收英雄" && !heroClosed.HpValueComboVisible && !heroClosed.MpValueComboVisible, "hero modes hide normal HP/MP use combos");
Check(heroClosed.CommonProtectControlsVisible == false, "hero-mode common block depends on close-logout protection");

host.CloseLogoutProtect = false;
var heroOpen = controller.SelectMode(4)!;
Check(heroOpen.Mode == 4 && heroOpen.CommonProtectControlsVisible == true, "mode 4 shows common fields when logout protection is open");
Check(heroOpen.ControlTop["EditCheckHPPercent"] == 234 && host.AppliedModes.SequenceEqual([0, 0, 3, 4]), "each initialized selection applies its mode values");
Check(host.LastView == heroOpen, "computed mode view is applied through host boundary");

host.IsMirNewUi205 = true;
var newUi205 = controller.Click(MirConfigMedicineModeButton.Mode1)!;
Check(newUi205.CommonSectionTop == 195 && newUi205.ControlTop["CheckMPIsAuto"] == 270, "205 client uses its larger row spacing and offsets");
Check(newUi205.ControlTop["LabelHint2"] == 415, "205 lower warning label offset");

host.CloseLogoutProtect = true;
host.CloseBookProtect = false;
var hero205Closed = controller.SelectMode(2)!;
Check(hero205Closed.CommonSectionTop == 85 && hero205Closed.CommonProtectControlsVisible == false, "205 hero closed branch subtracts 110 pixels");

host.HasCustomUi = true;
host.HasCustomConfigDialog = true;
host.CloseBookProtect = false;
host.CloseLogoutProtect = false;
var customLayout = controller.Click(MirConfigMedicineModeButton.Mode0)!;
Check(!customLayout.ReflowLayout && customLayout.CommonProtectControlsVisible is null && customLayout.ControlTop.Count == 0, "custom UI preserves host-defined positions and visibility");
Check(customLayout.HpValueComboVisible && customLayout.HpUseCaption == "时使用", "mode-specific captions and combos still update for custom UI");

host.IsInitialized = false;
int applyCount = host.AppliedModes.Count;
var noInit = controller.Click(MirConfigMedicineModeButton.Mode4);
Check(noInit is null && controller.CurrentMode == 4 && host.AppliedModes.Count == applyCount, "pre-initialization click stores selected mode but RefUseItemConfig does not apply widgets");
Check(host.LastButtonState!.SequenceEqual([false, false, false, false, true]), "button selection still updates before the RefUseItemConfig initialization guard");
host.IsInitialized = true;
var unknownSender = controller.Click(null)!;
Check(unknownSender.Mode == 0 && unknownSender.ButtonChecked[0], "unknown click sender falls back to mode 0");
int beforeInvalid = controller.CurrentMode;
Check(controller.SelectMode(5) is null && controller.CurrentMode == beforeInvalid, "out-of-range direct RefUseItemConfig mode is ignored");

Console.WriteLine("MirConfigDlg medicine mode view checks passed.");

sealed class Host : IMirConfigMedicineModeHost
{
    public bool IsInitialized { get; set; }
    public bool HasCustomUi { get; set; }
    public bool HasCustomConfigDialog { get; set; }
    public bool IsMirNewUi205 { get; set; }
    public bool CloseBookProtect { get; set; }
    public bool CloseLogoutProtect { get; set; }
    public int CheckItemSectionLineTop { get; set; }
    public IReadOnlyList<string> SuperMedicaItemNames { get; set; } = Array.Empty<string>();
    public List<int> AppliedModes { get; } = new();
    public MirConfigMedicineModeView? LastView { get; private set; }
    public IReadOnlyList<bool>? LastButtonState { get; private set; }
    public void ApplyModeButtons(IReadOnlyList<bool> buttonChecked) => LastButtonState = buttonChecked.ToArray();
    public void ApplyModeValues(int mode) => AppliedModes.Add(mode);
    public void ApplyView(MirConfigMedicineModeView view) => LastView = view;
}

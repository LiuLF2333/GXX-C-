using GameOfGeeM2.CSharp.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var host = new Host
        {
            Settings = new PasswordLockSettings(
                PasswordLockSystem: true,
                LockHumanLogin: true,
                LockWalkAction: true,
                LockGetBackItemAction: true,
                PasswordErrorCountLock: 4)
        };

        using var form = new FunctionConfigPasswordLockForm(host);
        Assert(form.IsOpened, "form opens after loading settings");
        Assert(!form.IsModified, "opening does not mark form dirty");
        Assert(form.PasswordChecks[nameof(PasswordLockSettings.LockWalkAction)].Checked, "existing setting is displayed");
        Assert(form.PasswordErrorCountControl.Minimum == 1, "password error count uses the Delphi minimum");
        Assert(form.PasswordErrorCountControl.Maximum == 10, "password error count uses the Delphi maximum");
        Assert(form.PasswordErrorCountControl.Value == 4, "password error count displays the configured value in range");

        form.PasswordChecks[nameof(PasswordLockSettings.PasswordLockSystem)].Checked = false;
        Assert(form.IsModified, "editing marks the form dirty");
        Assert(!host.Settings.PasswordLockSystem, "setting changes update shared runtime state immediately");
        Assert(!form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Checked, "disabling password lock clears login lock");
        Assert(form.PasswordChecks[nameof(PasswordLockSettings.LockWalkAction)].Checked, "master toggle does not invoke the login click handler");
        Assert(!form.TrySwitchPage(confirmDiscard: false), "page switch can be rejected");
        Assert(form.IsModified, "rejected page switch preserves dirty flag");

        form.SavePasswordLockSettings();
        Assert(!form.IsModified, "successful save resets dirty flag");
        Assert(host.BoolWrites.Count == 16, "all boolean settings are persisted");
        Assert(host.BoolWrites[0].Key == "PasswordLockSystem", "boolean save order follows Delphi source");
        Assert(host.IntegerWrites.Single().Key == "PasswordErrorCountLock", "password error count is persisted");
        Assert(host.BoolWrites.Single(x => x.Key == "PasswordLockHumanLogin").Value, "programmatically cleared login checkbox does not mutate global setting");
        Assert(host.ServerConfigCount == 0, "password lock save does not send server config unless flagged");

        form.PasswordChecks[nameof(PasswordLockSettings.PasswordLockSystem)].Checked = true;
        Assert(form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Enabled, "master enable restores login control");
        form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Checked = true;
        form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Checked = false;
        Assert(!form.PasswordChecks[nameof(PasswordLockSettings.LockWalkAction)].Enabled, "disabling login lock disables subordinate controls");
        Assert(!form.PasswordChecks[nameof(PasswordLockSettings.LockWalkAction)].Checked, "subordinate check stays cleared");

        form.TrySwitchPage(confirmDiscard: true);
        Assert(!form.IsModified, "confirmed discard resets dirty state");
        Assert(!host.Settings.LockHumanLogin && host.Settings.LockWalkAction, "discard clears dirty state without rolling back runtime config");

        var outOfRangeHost = new Host
        {
            Settings = new PasswordLockSettings(PasswordErrorCountLock: 0)
        };
        using var outOfRangeForm = new FunctionConfigPasswordLockForm(outOfRangeHost);
        Assert(outOfRangeForm.PasswordErrorCountControl.Value == 1, "loading below-range configuration clamps to the minimum");

        outOfRangeHost.Settings = outOfRangeHost.Settings with { PasswordErrorCountLock = 11 };
        using var aboveRangeForm = new FunctionConfigPasswordLockForm(outOfRangeHost);
        Assert(aboveRangeForm.PasswordErrorCountControl.Value == 10, "loading above-range configuration clamps to the maximum");
        Console.WriteLine("FunctionConfig password-page compatibility checks passed.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class Host : IFunctionConfigHost
    {
        public PasswordLockSettings Settings { get; set; } = new();
        public List<(string Key, bool Value)> BoolWrites { get; } = [];
        public List<(string Key, int Value)> IntegerWrites { get; } = [];
        public int ServerConfigCount { get; private set; }

        public PasswordLockSettings LoadPasswordLockSettings() => Settings;
        public void UpdatePasswordLockSettings(PasswordLockSettings settings) => Settings = settings;
        public void WriteBool(string section, string key, bool value) => BoolWrites.Add((key, value));
        public void WriteInteger(string section, string key, int value) => IntegerWrites.Add((key, value));
        public bool ConfirmDiscardChanges() => true;
        public void SendServerConfig() => ServerConfigCount++;
    }
}

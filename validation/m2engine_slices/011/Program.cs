using System.Windows.Forms;
using GameOfGeeM2.CSharp.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
    Application.EnableVisualStyles();
    foreach (var (controlName, settingName) in new (string Control, string Setting)[]
    {
        ("锁定挑战", nameof(PasswordLockSettings.LockChallenge)),
        ("锁定召唤英雄", nameof(PasswordLockSettings.LockSummonHero)),
        ("锁定商铺", nameof(PasswordLockSettings.LockShop)),
        ("锁定摆摊", nameof(PasswordLockSettings.LockStall))
    })
    {
        foreach (bool value in new[] { false, true })
        {
            var host = new RecordingHost(WithValue(new PasswordLockSettings(PasswordLockSystem: true, LockHumanLogin: true), settingName, !value));
            using var form = new FunctionConfigPasswordLockForm(host);
            var check = form.PasswordChecks[settingName];
            if (!check.Enabled)
                throw new InvalidOperationException($"{controlName} must be enabled when master and login locks default off/on as loaded");
            host.Events.Clear();
            check.Checked = value;

            if (form.CurrentSettings.GetType().GetProperty(settingName)!.GetValue(form.CurrentSettings) is not bool stored || stored != value)
                throw new InvalidOperationException($"{controlName} value did not map into the host-backed config snapshot");
            if (host.Updated is null || host.Updated.GetType().GetProperty(settingName)!.GetValue(host.Updated) is not bool updated || updated != value)
                throw new InvalidOperationException($"{controlName} click did not update the authoritative host config");
            if (!form.IsModified || host.Events.Count != 1 || host.Events[0] != "update")
                throw new InvalidOperationException($"{controlName} click must update global configuration, then mark dirty once");
        }
    }

    foreach (bool value in new[] { false, true })
    {
        var masterInitial = new PasswordLockSettings(
            PasswordLockSystem: !value,
            LockGetBackItemAction: true,
            LockHumanLogin: true,
            LockChallenge: true);
        var host = new RecordingHost(masterInitial);
        using var form = new FunctionConfigPasswordLockForm(host);
        host.Events.Clear();
        form.PasswordChecks[nameof(PasswordLockSettings.PasswordLockSystem)].Checked = value;
        if (form.CurrentSettings.PasswordLockSystem != value || host.Updated?.PasswordLockSystem != value)
            throw new InvalidOperationException("master password-lock checkbox must map true and false to the global config");
        if (!form.IsModified || host.Events.Count != 1 || host.Events[0] != "update")
            throw new InvalidOperationException("master checkbox update must precede dirty-state marking");

        if (value)
        {
            if (!form.PasswordChecks[nameof(PasswordLockSettings.LockGetBackItemAction)].Enabled ||
                !form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Enabled)
                throw new InvalidOperationException("enabling master lock enables its dependent controls");
        }
        else if (form.PasswordChecks[nameof(PasswordLockSettings.LockGetBackItemAction)].Checked ||
                 form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Checked ||
                 form.PasswordChecks[nameof(PasswordLockSettings.LockGetBackItemAction)].Enabled ||
                 form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Enabled ||
                 host.Updated?.LockGetBackItemAction != true || host.Updated.LockHumanLogin != true)
        {
            throw new InvalidOperationException("disabling master clears/disables child controls but does not write those child config fields");
        }
    }

    // Loading an initially false login-lock setting must clear subordinate
    // checkbox values through the source handler while boOpened is false, with
    // no accidental write to global settings and no dirty state.
    var initial = new PasswordLockSettings(
        PasswordLockSystem: true,
        LockHumanLogin: false,
        LockChallenge: true,
        LockSummonHero: true,
        LockShop: true,
        LockStall: true);
    var initHost = new RecordingHost(initial);
    using var initForm = new FunctionConfigPasswordLockForm(initHost);
    foreach (string setting in new[]
    {
        nameof(PasswordLockSettings.LockChallenge), nameof(PasswordLockSettings.LockSummonHero),
        nameof(PasswordLockSettings.LockShop), nameof(PasswordLockSettings.LockStall)
    })
    {
        if ((bool)initForm.PasswordChecks[setting].Checked)
            throw new InvalidOperationException($"loading disabled login lock must clear {setting} as Delphi does");
        if (initForm.PasswordChecks[setting].Enabled)
            throw new InvalidOperationException($"loading disabled login lock must disable {setting}");
    }
    if (initHost.Updated is not null || initHost.Events.Count != 0 || initForm.IsModified)
        throw new InvalidOperationException("initial event normalization must not update globals or mark dirty before open");

    // Turning off the login lock clears the child controls exactly as the
    // Delphi handler does. Programmatic VCL Checked assignments do not invoke
    // each child OnClick handler, so the global child values stay as loaded;
    // only the login field is written after the cascade.
    var disableHost = new RecordingHost(new PasswordLockSettings(
        PasswordLockSystem: true,
        LockHumanLogin: true,
        LockChallenge: true,
        LockSummonHero: true,
        LockShop: true,
        LockStall: true));
    using var disableForm = new FunctionConfigPasswordLockForm(disableHost);
    disableHost.Events.Clear();
    disableForm.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Checked = false;
    if (disableForm.CurrentSettings.LockHumanLogin || !disableForm.CurrentSettings.LockChallenge ||
        !disableForm.CurrentSettings.LockSummonHero || !disableForm.CurrentSettings.LockShop || !disableForm.CurrentSettings.LockStall)
        throw new InvalidOperationException("disabling login lock clears dependent controls without firing child handlers");
    if (disableHost.Updated is null || disableHost.Updated.LockHumanLogin || !disableHost.Updated.LockChallenge ||
        !disableHost.Updated.LockSummonHero || !disableHost.Updated.LockShop || !disableHost.Updated.LockStall ||
        disableHost.Events.Count != 1 || disableHost.Events[0] != "update" || !disableForm.IsModified)
        throw new InvalidOperationException("login-lock disable updates only the master global field then marks dirty");

    Console.WriteLine("FunctionConfig lock-switch true/false/global/dirty checks passed.");

    static PasswordLockSettings WithValue(PasswordLockSettings settings, string name, bool value) => name switch
    {
        nameof(PasswordLockSettings.LockChallenge) => settings with { LockChallenge = value },
        nameof(PasswordLockSettings.LockSummonHero) => settings with { LockSummonHero = value },
        nameof(PasswordLockSettings.LockShop) => settings with { LockShop = value },
        nameof(PasswordLockSettings.LockStall) => settings with { LockStall = value },
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };
    }
}

sealed class RecordingHost(PasswordLockSettings? initial = null) : IFunctionConfigHost
{
    public PasswordLockSettings? Updated { get; private set; }
    public List<string> Events { get; } = [];
    public PasswordLockSettings LoadPasswordLockSettings() => initial ?? new PasswordLockSettings(PasswordLockSystem: true, LockHumanLogin: true);
    public void UpdatePasswordLockSettings(PasswordLockSettings settings)
    {
        Events.Add("update");
        Updated = settings;
    }
    public void WriteBool(string section, string key, bool value) { }
    public void WriteInteger(string section, string key, int value) { }
    public bool ConfirmDiscardChanges() => false;
    public void SendServerConfig() { }
}

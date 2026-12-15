namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>The arguments passed to Delphi CmdChangeAdminMode by ProcessUserLineMsg.</summary>
public sealed record ChangeAdminModeArguments(
    string CommandName,
    int RequiredPermission,
    string? Parameter1,
    bool Enabled);

/// <summary>Game-specific state and localized messages for CmdChangeAdminMode.</summary>
public interface IAdminModeCommandHost
{
    int PermissionLevel { get; }
    string PermissionDeniedMessage { get; }
    string AdminModeEnteredMessage { get; }
    string AdminModeExitedMessage { get; }

    void ShowMessage(string text);
    void ShowUnknownCommandFormat(string commandName, string helpText);
    void SetAdminMode(bool enabled);
}

/// <summary>
/// The `@GAMEMASTER` command policy from HandleCommands.pas. Permission and '?'
/// validation happen before state mutation; the dispatcher supplies the target mode,
/// and the command body emits the corresponding localized status message afterward.
/// </summary>
public static class HandleCommandPolicy
{
    public static void ExecuteChangeAdminMode(ChangeAdminModeArguments arguments, IAdminModeCommandHost host)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(host);

        // Delphi tests `< RequiredPermission`: equality is allowed.
        if (host.PermissionLevel < arguments.RequiredPermission)
        {
            host.ShowMessage(host.PermissionDeniedMessage);
            return;
        }

        // The source only treats a leading '?' as malformed. Empty and all other
        // parameter text are accepted; formatting uses an empty help suffix.
        string parameter = arguments.Parameter1 ?? string.Empty;
        if (parameter.Length != 0 && parameter[0] == '?')
        {
            host.ShowUnknownCommandFormat(arguments.CommandName, string.Empty);
            return;
        }

        host.SetAdminMode(arguments.Enabled);
        host.ShowMessage(arguments.Enabled ? host.AdminModeEnteredMessage : host.AdminModeExitedMessage);
    }
}

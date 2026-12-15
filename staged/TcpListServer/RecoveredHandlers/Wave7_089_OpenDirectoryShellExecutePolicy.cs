namespace GameOfGeeM2.CSharp.TcpListServer.RecoveredHandlers;

/// <summary>The exact six arguments supplied by TcpListServer's Delphi ShellExecuteW call.</summary>
public readonly record struct ShellExecuteWideCall(
    nint WindowHandle,
    string? Operation,
    string File,
    string Parameters,
    string? WorkingDirectory,
    int ShowCommand);

/// <summary>Required operating-system boundary for the original ShellExecuteW import.</summary>
public interface IShellExecuteWideHost
{
    void Execute(ShellExecuteWideCall call);
}

/// <summary>
/// Ports TfrmMain.btnOpenDirClick. The directory is passed as ShellExecuteW lpParameters
/// with no quoting or normalization, matching the original binary's argument placement.
/// </summary>
public static class OpenDirectoryShellExecutePolicy
{
    public static void Open(string? executablePath, string? listDirectory, IShellExecuteWideHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        string executableDirectory = ExtractFilePath(executablePath ?? string.Empty);
        string parameters = string.Concat(executableDirectory, listDirectory);
        host.Execute(new ShellExecuteWideCall(
            WindowHandle: 0,
            Operation: null,
            File: "explorer.exe",
            Parameters: parameters,
            WorkingDirectory: null,
            ShowCommand: 1));
    }

    /// <summary>Delphi SysUtils.ExtractFilePath form: return through the final slash.</summary>
    public static string ExtractFilePath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        int separator = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
        return separator < 0 ? string.Empty : path[..(separator + 1)];
    }
}

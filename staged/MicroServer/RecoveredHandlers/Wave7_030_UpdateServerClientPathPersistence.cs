namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Minimal required operations used by TFrmMain.Method_7EC020.</summary>
public interface IUpdateServerClientPathIni : IDisposable
{
    void WriteString(string section, string key, string value);
}

/// <summary>Supplies the exact globals and TIniFile lifetime required by Delphi.</summary>
public interface IUpdateServerClientPathHost
{
    string ApplicationPath { get; }
    string MirClientPath { get; }
    IUpdateServerClientPathIni CreateIni(string fileName);
}

/// <summary>
/// Source-order port of the recovered Method_7EC020: persist the selected client path
/// to UpdateServer.ini. The application directory is concatenated as-is, then the INI
/// object is created, written once, and freed through finally even when writing fails.
/// </summary>
public static class UpdateServerClientPathPersistence
{
    public static void Save(IUpdateServerClientPathHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        string fileName = string.Concat(host.ApplicationPath, "UpdateServer.ini");
        IUpdateServerClientPathIni ini = host.CreateIni(fileName);
        try
        {
            ini.WriteString("Setup", "MirClientPath", host.MirClientPath);
        }
        finally
        {
            ini.Dispose();
        }
    }
}

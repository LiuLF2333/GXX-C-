using System.ComponentModel;
using GameOfGeeM2.CSharp.LoginSrv;

if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("LoginSrv profile write error check skipped outside Windows.");
    return;
}

string missingDirectory = Path.Combine(Path.GetTempPath(), $"LoginSrvProfileWriteCheck-{Guid.NewGuid():N}", "missing");
string impossibleIniPath = Path.Combine(missingDirectory, LoginSrvConfigLoader.FileName);
try
{
    using var ini = new LoginSrvWindowsIniStore(impossibleIniPath);
    try
    {
        ini.WriteString("Server", "Probe", "value");
        throw new InvalidOperationException("Writing into a missing directory unexpectedly succeeded.");
    }
    catch (IOException exception)
    {
        if (exception.InnerException is not Win32Exception nativeError)
            throw new InvalidOperationException("Profile write failure must preserve its Win32 error as Win32Exception.", exception);
        if (nativeError.NativeErrorCode == 0)
            throw new InvalidOperationException("Profile write failure must report the native error code.", exception);
    }
}
finally
{
    if (Directory.Exists(Path.GetDirectoryName(missingDirectory)))
        Directory.Delete(Path.GetDirectoryName(missingDirectory)!, recursive: true);
}

Console.WriteLine("LoginSrv profile write error checks passed.");

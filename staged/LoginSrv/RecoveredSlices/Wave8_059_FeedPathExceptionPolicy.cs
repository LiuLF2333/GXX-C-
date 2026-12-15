namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>Models the Delphi try/except boundary around feed path lookup and loading.</summary>
public static class Wave8_059_FeedPathExceptionPolicy
{
    public static void LoadIfPresent(
        Func<string> getConfiguredPath,
        Func<string, bool> fileExists,
        Action<string> load,
        Action<string> report,
        string exceptionMessage)
    {
        ArgumentNullException.ThrowIfNull(getConfiguredPath);
        ArgumentNullException.ThrowIfNull(fileExists);
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(report);
        try
        {
            string path = getConfiguredPath();
            if (fileExists(path)) load(path);
        }
        catch
        {
            report(exceptionMessage);
        }
    }
}

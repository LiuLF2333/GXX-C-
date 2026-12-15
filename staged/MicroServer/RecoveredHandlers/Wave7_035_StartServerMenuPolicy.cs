namespace GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

/// <summary>Host binding for the captured VCL tmrBegin.Enabled setter.</summary>
public interface IStartServerMenuTimer
{
    void SetEnabled(bool enabled);
}

/// <summary>Exact behavior of uFrmMain.TFrmMain.miStartServerClick.</summary>
public static class StartServerMenuPolicy
{
    /// <summary>The menu handler only sets the begin timer enabled; startup work is asynchronous.</summary>
    public static void OnClick(IStartServerMenuTimer timer)
    {
        ArgumentNullException.ThrowIfNull(timer);
        timer.SetEnabled(true);
    }
}

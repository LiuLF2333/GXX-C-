namespace GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

/// <summary>Delphi miStopServerClick only enables the stop timer; stopping occurs in its timer event.</summary>
public interface IStopServerMenuTimer
{
    bool Enabled { get; set; }
}

public static class StopServerMenuPolicy
{
    public static void Click(IStopServerMenuTimer timer)
    {
        timer.Enabled = true;
    }
}

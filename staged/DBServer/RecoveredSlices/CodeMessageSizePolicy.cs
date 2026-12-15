namespace GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

/// <summary>Exact port of DBShare.GetCodeMsgSize's Int/Trunc comparison.</summary>
public static class CodeMessageSizePolicy
{
    public static int GetCodeMsgSize(double value)
    {
        // Delphi Int returns the integral floor for negative values, then Trunc
        // truncates toward zero. Keep the source comparison instead of Ceil,
        // since those operations intentionally differ for negative fractions.
        double integralPart = Math.Floor(value);
        double truncated = Math.Truncate(value);
        double result = integralPart < value ? truncated + 1d : truncated;
        return unchecked((int)result);
    }
}

using System.Globalization;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>Values read from one TMirClientContext while refreshing lvOnLine.</summary>
public readonly record struct RunGateOnlineRowInput(
    int ContextId,
    string RemoteAddress,
    int Socket,
    string Account,
    string CharacterName,
    string MachineId,
    string Version,
    long ReceivedBytes,
    int AttackCount,
    int ConnectionCount,
    int? RunGateId,
    uint ClientResponseFileTick,
    int ClientResponseFileIndex,
    int ClientResponseFileCount);

/// <summary>Pure projection of the Delphi list-view row update.</summary>
public readonly record struct RunGateOnlineRow(int ContextId, string[] SubItems);

public static class RunGateOnlineRowPolicy
{
    public static RunGateOnlineRow Project(RunGateOnlineRowInput input, uint currentTick)
    {
        var values = new string[10];
        values[0] = input.RemoteAddress ?? string.Empty;
        values[1] = input.Socket.ToString(CultureInfo.CurrentCulture);
        values[2] = input.Account ?? string.Empty;
        values[3] = input.CharacterName ?? string.Empty;
        values[4] = input.MachineId ?? string.Empty;
        values[5] = input.Version ?? string.Empty;
        values[6] = FormatSize(input.ReceivedBytes);
        values[7] = string.Format(CultureInfo.CurrentCulture, "{0}/{1}", input.AttackCount, input.ConnectionCount);
        values[8] = input.RunGateId?.ToString(CultureInfo.CurrentCulture) ?? string.Empty;
        values[9] = TickDiff(input.ClientResponseFileTick, currentTick) <= 3000
            ? string.Format(CultureInfo.CurrentCulture, "{0}/{1}", input.ClientResponseFileIndex, input.ClientResponseFileCount)
            : string.Empty;
        return new RunGateOnlineRow(input.ContextId, values);
    }

    /// <summary>Ports GetSizeString, including the Delphi negative-value fall-through.</summary>
    public static string FormatSize(long bytes)
    {
        const double Tb = 1099511627776d;
        const double Gb = 1073741824d;
        const double Mb = 1048576d;
        const double Kb = 1024d;
        if (bytes >= Tb) return FormatDecimal(bytes / Tb, "TB");
        if (bytes >= Gb) return FormatDecimal(bytes / Gb, "GB");
        if (bytes >= Mb) return FormatDecimal(bytes / Mb, "MB");
        if (bytes >= Kb) return FormatDecimal(bytes / Kb, "KB");
        return bytes.ToString(CultureInfo.CurrentCulture) + "B";
    }

    private static string FormatDecimal(double value, string suffix) =>
        value.ToString("F2", CultureInfo.CurrentCulture) + suffix;

    public static uint TickDiff(uint start, uint end) =>
        end >= start ? end - start : unchecked(uint.MaxValue - start + end);
}

using System;
using System.Globalization;

namespace GameOfGeeM2.CSharp.DBServer.RecoveredHandlers;

/// <summary>Exact helper semantics for the Delphi TestSelGate ButtonTestClick handler.</summary>
public static class Wave8_019_TestSelGateButtonTestPolicy
{
    /// <summary>
    /// Trims the Delphi SysUtils.Trim edge range, resolves the route once, then writes either
    /// the missing-route message or the returned address and decimal port.
    /// </summary>
    public static void ButtonTestClick(
        string selectGateText,
        Func<string, (string GameGateIp, int Port)> resolveRoute,
        Action<string> setGameGateText)
    {
        ArgumentNullException.ThrowIfNull(selectGateText);
        ArgumentNullException.ThrowIfNull(resolveRoute);
        ArgumentNullException.ThrowIfNull(setGameGateText);

        var selectGateIp = TrimDelphi(selectGateText);
        var (gameGateIp, gameGatePort) = resolveRoute(selectGateIp);
        if (gameGateIp.Length == 0)
        {
            setGameGateText("无此网关设置");
            return;
        }

        setGameGateText(string.Concat(gameGateIp, ":", gameGatePort.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>Delphi Trim removes leading and trailing characters whose ordinal is at most 32.</summary>
    public static string TrimDelphi(string value)
    {
        var first = 0;
        var last = value.Length - 1;
        while (first <= last && value[first] <= '\u0020')
            first++;
        while (last >= first && value[last] <= '\u0020')
            last--;
        return value.Substring(first, last - first + 1);
    }
}

using System.Globalization;

namespace GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

/// <summary>
/// Source-ordered behavior for the SelGate GeneralConfig handlers not covered by
/// <see cref="GeneralGateEditPolicy"/>. Callbacks keep VCL property reads/writes
/// observable so the caller can preserve event reentrancy and exception behavior.
/// </summary>
public static class GeneralConfigHandlersPolicy
{
    public static void FormCreate(Action<bool> setShown) => setShown(false);

    public static void SaveClick(Action<int> saveConfig, Action close)
    {
        saveConfig(0);
        close();
    }

    public static void TitleChanged(bool shown, Func<string> readTitle, Action<string> writeTitle)
    {
        if (!shown)
            return;

        writeTitle(readTitle());
    }

    public static void GateCountChanged(
        bool shown,
        Func<int> readSenderValue,
        Action<int> writeGateCount,
        Func<int> readGateIndex,
        Action<int> writeGateIndex)
    {
        if (!shown)
            return;

        // Delphi reads Sender.Value independently for each occurrence.
        writeGateCount(readSenderValue());
        if (readGateIndex() > readSenderValue())
            writeGateIndex(readSenderValue());
    }

    public static void GateIndexChanged(
        bool shown,
        Action<bool> writeShown,
        Func<int> readGateIndex,
        Func<int> readGateCount,
        Action<int> writeGateIndex,
        Func<int, GeneralGateEndpoint> readGate,
        Action<string> writeServerAddress,
        Action<string> writeServerPortText,
        Action<string> writeGatePortText,
        int gateArrayLength)
    {
        if (!shown)
            return;

        // Delphi disables the form's change-event guard before entering try/finally.
        writeShown(false);
        try
        {
            if (readGateIndex() > readGateCount())
                writeGateIndex(readGateCount());

            int index = readGateIndex();
            if (index >= 1 && index <= gateArrayLength)
            {
                GeneralGateEndpoint gate = readGate(index);
                writeServerAddress(gate.ServerAddress);
                writeServerPortText(gate.ServerPort.ToString(CultureInfo.InvariantCulture));
                writeGatePortText(gate.GatePort.ToString(CultureInfo.InvariantCulture));
            }
        }
        finally
        {
            writeShown(true);
        }
    }

    public static void TrackBarLogLevelChanged(
        Func<int> readTrackBarPosition,
        Action<int> interlockedExchangeLevel,
        Func<int> readSharedLogLevel,
        Action<string> writeCaption)
    {
        interlockedExchangeLevel(readTrackBarPosition());
        writeCaption(string.Format(
            CultureInfo.CurrentCulture,
            "显示日志等级: {0}",
            readSharedLogLevel()));
    }
}

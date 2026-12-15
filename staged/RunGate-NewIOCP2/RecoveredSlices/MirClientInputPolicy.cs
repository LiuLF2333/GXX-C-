namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

public enum InputBlockMethod
{
    Disconnect = 0,
    TemporaryBlock = 1,
    PermanentBlock = 2
}

public enum SayFilterMode
{
    BlockAll = 0,
    ReplaceSelf = 1,
    CloseConnection = 2,
    DisableMessage = 3,
    DisableMessageAndWarn = 4
}

public sealed record SayControlSettings(
    bool Enabled,
    uint MaximumLength,
    uint IntervalMilliseconds,
    uint MaximumCount,
    uint DisableSeconds,
    string DisabledWarning,
    string DisableBeginTemplate);

public sealed record SayFilterSettings(
    bool Enabled,
    bool CustomVersionWhitelistEnabled,
    SayFilterMode Mode,
    string WarningText,
    char ReplacementCharacter,
    bool TriggerScript);

public sealed class MirClientSayState
{
    public uint DisabledUntilTick { get; set; }
    public uint LastSayTick { get; set; }
    public uint SayCount { get; set; }
}

public interface IMirClientInputHost
{
    /// <summary>Returns the filters in Delphi TStringList order while protecting shared storage.</summary>
    IReadOnlyList<string> SnapshotWordFilters();
    bool IsSayWhitelisted(string message);
    void SendWarning(string message);
    void TriggerFilteredSayScript();
    void CloseSocket();
    void DelayClose(uint milliseconds);
    void AddTemporaryBlock(string remoteAddress);
    void AddPermanentBlock(string remoteAddress);
    void LogOversizedPacket(int byteLength, string characterName, string remoteAddress, int messageIdent);
}

public readonly record struct SayFilterResult(bool IsBlocked, string Message);

public readonly record struct PacketLengthResult(bool IsAccepted, int ByteLength, int MaximumByteLength);

/// <summary>
/// Exact input-policy slice from MirClientContext.pas: chat moderation and packet-size admission.
/// Packet lengths are caller-supplied byte counts (Delphi AnsiString Length); chat maximum length
/// follows the source's Delphi 10.3 UnicodeString Length/Copy semantics (UTF-16 code units).
/// Session state changes and socket/IP actions are surfaced through explicit host callbacks.
/// </summary>
public sealed class MirClientInputPolicy(IMirClientInputHost host)
{
    private readonly IMirClientInputHost _host = host ?? throw new ArgumentNullException(nameof(host));

    public PacketLengthResult CheckPacketLength(
        int packetByteLength,
        int maximumByteLength,
        int messageIdent,
        bool kickOversized,
        InputBlockMethod blockMethod,
        string characterName,
        string remoteAddress)
    {
        ArgumentNullException.ThrowIfNull(characterName);
        ArgumentNullException.ThrowIfNull(remoteAddress);
        if (packetByteLength < 0)
            throw new ArgumentOutOfRangeException(nameof(packetByteLength));
        if (maximumByteLength < 0)
            throw new ArgumentOutOfRangeException(nameof(maximumByteLength));

        if (packetByteLength <= maximumByteLength || !kickOversized)
            return new PacketLengthResult(true, packetByteLength, maximumByteLength);

        switch (blockMethod)
        {
            case InputBlockMethod.TemporaryBlock:
                _host.AddTemporaryBlock(remoteAddress);
                break;
            case InputBlockMethod.PermanentBlock:
                _host.AddPermanentBlock(remoteAddress);
                break;
            case InputBlockMethod.Disconnect:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(blockMethod));
        }

        _host.LogOversizedPacket(packetByteLength, characterName, remoteAddress, messageIdent);
        _host.DelayClose(100);
        return new PacketLengthResult(false, packetByteLength, maximumByteLength);
    }

    public PacketLengthResult CheckPacketBytes(
        ReadOnlySpan<byte> packet,
        int maximumByteLength,
        int messageIdent,
        bool kickOversized,
        InputBlockMethod blockMethod,
        string characterName,
        string remoteAddress)
        => CheckPacketLength(packet.Length, maximumByteLength, messageIdent, kickOversized, blockMethod, characterName, remoteAddress);

    public SayFilterResult FilterSay(
        string message,
        uint currentTick,
        MirClientSayState state,
        SayControlSettings control,
        SayFilterSettings filter)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(filter);

        if (control.Enabled)
        {
            if (currentTick < state.DisabledUntilTick)
            {
                _host.SendWarning(control.DisabledWarning);
                return new SayFilterResult(true, string.Empty);
            }

            if (unchecked(currentTick - state.LastSayTick) < control.IntervalMilliseconds)
            {
                if (state.SayCount >= control.MaximumCount)
                {
                    state.DisabledUntilTick = unchecked(currentTick + control.DisableSeconds * 1000U);
                    string warning = ReplaceIgnoreCase(control.DisableBeginTemplate, "%d", control.DisableSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    _host.SendWarning(warning);
                    return new SayFilterResult(true, string.Empty);
                }
                state.SayCount = unchecked(state.SayCount + 1U);
            }
            else
            {
                state.SayCount = 0;
            }

            state.LastSayTick = currentTick;
            // The source casts the configured DWORD to signed Integer in the guard, then passes
            // the DWORD back to Copy. Values whose signed view is <= 0 therefore do not truncate.
            int signedMaximumLength = unchecked((int)control.MaximumLength);
            if (signedMaximumLength > 0 && message.Length > signedMaximumLength)
                message = message[..signedMaximumLength];
        }

        if (!filter.Enabled || (filter.CustomVersionWhitelistEnabled && _host.IsSayWhitelisted(message)))
            return new SayFilterResult(false, message);

        foreach (string word in _host.SnapshotWordFilters())
        {
            if (word is null || !ContainsIgnoreCase(message, word))
                continue;

            if (filter.Mode != SayFilterMode.CloseConnection && filter.TriggerScript)
                _host.TriggerFilteredSayScript();

            switch (filter.Mode)
            {
                case SayFilterMode.BlockAll:
                    message = filter.WarningText;
                    return new SayFilterResult(filter.WarningText.Length == 0, message);
                case SayFilterMode.ReplaceSelf:
                    message = ReplaceIgnoreCase(message, word, new string(filter.ReplacementCharacter, word.Length));
                    break;
                case SayFilterMode.CloseConnection:
                    _host.CloseSocket();
                    return new SayFilterResult(true, message);
                case SayFilterMode.DisableMessage:
                    return new SayFilterResult(true, string.Empty);
                case SayFilterMode.DisableMessageAndWarn:
                    if (filter.WarningText.Length > 0)
                        _host.SendWarning(filter.WarningText);
                    return new SayFilterResult(true, string.Empty);
                default:
                    throw new ArgumentOutOfRangeException(nameof(filter.Mode));
            }
        }

        return new SayFilterResult(false, message);
    }

    private static bool ContainsIgnoreCase(string source, string value)
        => source.IndexOf(value, StringComparison.CurrentCultureIgnoreCase) >= 0;

    private static string ReplaceIgnoreCase(string source, string oldValue, string newValue)
    {
        if (oldValue.Length == 0)
            return source;
        var result = new System.Text.StringBuilder(source.Length);
        int start = 0;
        while (true)
        {
            int found = source.IndexOf(oldValue, start, StringComparison.CurrentCultureIgnoreCase);
            if (found < 0)
            {
                result.Append(source, start, source.Length - start);
                return result.ToString();
            }
            result.Append(source, start, found - start);
            result.Append(newValue);
            start = found + oldValue.Length;
        }
    }
}

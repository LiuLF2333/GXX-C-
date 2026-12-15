using System;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Concrete protocol facade used by <see cref="AppMain"/>.  The Delphi gateway
/// keeps command identifiers in Common/Grobal2.pas and encodes the packed
/// <c>TDefaultMessage</c> through LoginGate/EDcode.pas.  Keeping those details in
/// one adapter prevents the host composition root from reimplementing wire rules.
/// </summary>
public sealed class LoginGateProtocol : ILoginGateProtocol
{
    // Common/Grobal2.pas: SM_SETL2PASSWORD, SM_CHECKL2PASSWORD,
    // SM_SELECTSERVER_OK and SM_PASSWD_FAIL.
    public const int SetSecondPasswordIdentifier = 2009;
    public const int CheckSecondPasswordIdentifier = 2011;
    public const int SelectServerOkIdentifier = 530;
    public const int PasswordFailedIdentifier = 503;

    public int SetSecondPassword => SetSecondPasswordIdentifier;
    public int CheckSecondPassword => CheckSecondPasswordIdentifier;
    public int SelectServerOk => SelectServerOkIdentifier;
    public int PasswordFailed => PasswordFailedIdentifier;

    /// <summary>
    /// Returns the bytes between the first prefix and the first following suffix.
    /// This is the byte equivalent of HUtil32.ArrestStringEx_Ansi used by
    /// LoginGate/AppMain.pas.  A partial or unframed packet yields an empty span.
    /// </summary>
    public ReadOnlyMemory<byte> ExtractMessage(ReadOnlyMemory<byte> framed, byte prefix, byte suffix)
    {
        var data = framed.Span;
        int start = data.IndexOf(prefix);
        if (start < 0 || start + 1 >= data.Length) return ReadOnlyMemory<byte>.Empty;
        int endRelative = data[(start + 1)..].IndexOf(suffix);
        if (endRelative < 0) return ReadOnlyMemory<byte>.Empty;
        int end = start + 1 + endRelative;
        return framed.Slice(start + 1, end - start - 1);
    }

    public LoginGateCommand DecodeMessage(ReadOnlyMemory<byte> message)
    {
        if (message.IsEmpty) return default;
        var decoded = EDcode.DecodeMessage(message.Span);
        return new LoginGateCommand(
            unchecked((int)decoded.Ident),
            decoded.Recog,
            decoded.Param,
            decoded.Tag,
            decoded.Series);
    }

    public ReadOnlyMemory<byte> EncodeMessage(LoginGateCommand command)
    {
        var encoded = EDcode.EncodeMessage(new EDcode.DefaultMessage(
            command.Recognition,
            unchecked((ushort)command.Identifier),
            unchecked((ushort)command.Param),
            unchecked((ushort)command.Tag),
            unchecked((ushort)command.Series)));
        return encoded;
    }

    public LoginGateCommand MakeDefaultMessage(int identifier, LoginGateCommand source)
        => source with { Identifier = identifier };
}

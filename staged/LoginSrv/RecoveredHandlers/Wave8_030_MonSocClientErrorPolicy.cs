using System;

namespace GameOfGeeM2.CSharp.LoginSrv.RecoveredHandlers;

/// <summary>Preserves the order of the Delphi monitor socket error callback.</summary>
public static class Wave8_030_MonSocClientErrorPolicy
{
    /// <summary>
    /// Delphi writes ErrorCode := 0 before closing the socket. Keeping the code
    /// by reference preserves that observable state even when Close throws.
    /// </summary>
    public static void Handle(ref int errorCode, Action closeSocket)
    {
        ArgumentNullException.ThrowIfNull(closeSocket);
        errorCode = 0;
        closeSocket();
    }
}

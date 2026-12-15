namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// The host operations corresponding to TFrmFileList.Handle and the unresolved
/// Method_423600 wrapper. The latter has the Win32 SendMessageW argument shape.
/// </summary>
public interface IPakNodeClickHost
{
    nint GetWindowHandle();
    void SendWindowMessage(nint windowHandle, uint message, nint wParam, nint lParam);
}

/// <summary>Ports TFrmFileList.vstPakNodeClick from the RTTI-recovered Delphi source.</summary>
public static class PakNodeClickHandler
{
    public const uint PakNodeClickMessage = 0x70A;
    public const int PasswordColumn = 3;

    /// <summary>
    /// A nil HitNode or any column except 3 exits without obtaining the window handle.
    /// On a password-column click, handle acquisition precedes the custom message;
    /// the node pointer and signed column are passed unchanged as WPARAM/LPARAM.
    /// </summary>
    public static void Handle(nint hitNode, int hitColumn, IPakNodeClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (hitNode == 0)
            return;
        if (hitColumn != PasswordColumn)
            return;

        nint handle = host.GetWindowHandle();
        host.SendWindowMessage(handle, PakNodeClickMessage, hitNode, (nint)hitColumn);
    }
}

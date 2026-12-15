using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Ports TFrmFileList.edtWzlFilterKeyDown: Escape clears only the sender edit.</summary>
public static class Wave7_007_EscapeFilterClearPolicy
{
    public const ushort EscapeKey = 0x1B;

    public static void HandleKeyDown(ushort key, object? sender)
    {
        if (key == EscapeKey)
            ((TextBox)sender!).Clear();
    }
}

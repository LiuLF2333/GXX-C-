namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>The single list property touched by TFrmSafeFilter.mniTempSortClick.</summary>
public interface ITempListSortTarget
{
    bool Sorted { get; set; }
}

/// <summary>Exact behavior of TFrmSafeFilter.mniTempSortClick: set lstTemp.Sorted to true.</summary>
public static class TempListSortClick
{
    /// <remarks>
    /// Delphi ignores Sender and invokes the VCL SetSorted(True) setter directly.
    /// The VCL setter itself decides whether changing FSorted requires RecreateWnd.
    /// </remarks>
    public static void Execute(object? sender, ITempListSortTarget tempList)
    {
        _ = sender;
        tempList.Sorted = true;
    }
}

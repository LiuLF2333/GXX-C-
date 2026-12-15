namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required VCL state reads and writes used by TFrmSafeFilter.pmTempPopup.</summary>
public interface ITempPopupState
{
    int ItemsCount { get; }
    int ItemIndex { get; }
    bool SortEnabled { get; set; }
    bool ClearEnabled { get; set; }
    bool AddAllToBlockEnabled { get; set; }
    bool DeleteEnabled { get; set; }
    bool AddToBlockEnabled { get; set; }
}

/// <summary>Source-ordered port of TFrmSafeFilter.pmTempPopup.</summary>
public static class TempPopupPolicy
{
    public static void Apply(ITempPopupState state)
    {
        state.SortEnabled = state.ItemsCount > 0;
        state.ClearEnabled = state.SortEnabled;
        state.AddAllToBlockEnabled = state.SortEnabled;

        bool selected = false;
        if (state.ItemIndex >= 0)
            selected = state.ItemIndex < state.ItemsCount;

        state.DeleteEnabled = selected;
        state.AddToBlockEnabled = selected;
    }
}

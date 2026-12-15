namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Delphi managed strings use the empty string for a nil string value. Keep that
/// boundary when nullable callers reach TNoticeManager.GetNoticeMsg.
/// </summary>
public static class NoticeNamePolicy
{
    public static string FromDelphiString(string? value) => value ?? string.Empty;
}

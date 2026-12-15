namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Exact string/password validation policy used by M2 script account-change handling.
/// The character rule lives in M2Share.pas CheckStringValid (not in FunctionConfig.pas);
/// ActionOfChangeAccountInfo adds the separate three-character password minimum.
/// </summary>
public static class FunctionConfigValidationPolicy
{
    /// <summary>
    /// Mirrors M2Share.CheckStringValid: only '/', '@', '$', '&lt;', and '&gt;' are rejected.
    /// All other UTF-16 code units pass, including whitespace and an empty/nil string.
    /// The Delphi helper has no maximum-length check.
    /// </summary>
    public static bool CheckStringValid(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return true;

        foreach (char character in value)
        {
            if (character is '/' or '@' or '$' or '<' or '>')
                return false;
        }
        return true;
    }

    /// <summary>
    /// Mirrors the password branch in NpcActionCmd.ActionOfChangeAccountInfo:
    /// Length(sPassword) must be at least 3, followed by CheckStringValid.
    /// There is no upper bound, trimming, or normalization in that branch.
    /// </summary>
    public static bool IsNpcPasswordValid(string? password) =>
        password is not null && password.Length >= 3 && CheckStringValid(password);
}

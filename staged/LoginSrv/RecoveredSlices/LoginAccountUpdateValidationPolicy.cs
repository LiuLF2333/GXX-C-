namespace GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

/// <summary>Fields validated by MasSock's SS_CHANGEACCOUNTINFO handler.</summary>
public readonly record struct LoginAccountUpdateValidationInput(
    string AccountName,
    string Password,
    string UserName,
    string Question1,
    string Answer1,
    string Question2,
    string Answer2,
    string MobilePhone,
    string Mail,
    string Level2Password);

/// <summary>Runtime switches read from LoginSrv's global configuration.</summary>
public readonly record struct LoginAccountUpdateValidationOptions(
    bool DisableIdSamePassword,
    bool DisablePasswordSameCharacter,
    bool DisablePasswordAllNumbers,
    bool DisablePasswordAllLetters,
    bool DisableQuizSameAnswer,
    bool DisableIdSameLevel2Password,
    bool DisableLevel2SamePassword,
    IReadOnlyList<string>? DisabledPasswordFragments);

/// <summary>
/// Pure validation policy extracted from LoginSrv/MasSock.pas SS_ChangeAccountInfo.
/// The source intentionally does not revalidate the account name because that block is
/// commented out; the existing account name is only used by the level-2-password rule.
/// </summary>
public static class LoginAccountUpdateValidationPolicy
{
    public static int Validate(
        LoginAccountUpdateValidationInput input,
        string existingAccountName,
        LoginAccountUpdateValidationOptions options)
    {
        ArgumentNullException.ThrowIfNull(existingAccountName);
        IReadOnlyList<string> fragments = options.DisabledPasswordFragments ?? Array.Empty<string>();

        if (input.Password.Length < 3 || !CheckStringValid(input.Password)) return -2;
        if (options.DisableIdSamePassword && SameText(input.AccountName, input.Password)) return -3;
        if (options.DisablePasswordSameCharacter && input.Password.Length > 0 && AllSame(input.Password)) return -4;
        if (options.DisablePasswordAllNumbers && input.Password.Length > 0 && input.Password.All(IsAsciiDigit)) return -5;
        if (options.DisablePasswordAllLetters && input.Password.Length > 0 && input.Password.All(IsAsciiLetter)) return -6;
        foreach (string fragment in fragments)
            if (!string.IsNullOrEmpty(fragment) && input.Password.Contains(fragment, StringComparison.Ordinal)) return -7;

        if (!CheckStringValid(input.UserName)) return -8;
        if (!CheckStringValid(input.Question1)) return -9;
        if (!CheckStringValid(input.Answer1)) return -10;
        if (!CheckStringValid(input.Question2)) return -11;
        if (!CheckStringValid(input.Answer2)) return -12;
        if (!CheckStringValid(input.MobilePhone) || input.MobilePhone.Any(c => !IsAsciiDigit(c))) return -13;
        if (!CheckStringValid2(input.Mail)) return -14;
        if (options.DisableQuizSameAnswer && SameText(input.Question1, input.Answer1)) return -15;
        if (options.DisableQuizSameAnswer && SameText(input.Question2, input.Answer2)) return -16;
        if (!CheckStringValid(input.Level2Password)) return -17;
        if (input.Level2Password.Length > 0 && options.DisableIdSameLevel2Password &&
            SameText(existingAccountName, input.Level2Password)) return -18;
        if (input.Level2Password.Length > 0 && options.DisableLevel2SamePassword &&
            SameText(input.Password, input.Level2Password)) return -19;
        return 0;
    }

    // Delphi CheckStringValid permits all UTF-16 units except these five delimiters.
    public static bool CheckStringValid(string? value) => value is null ||
        value.All(c => c is not ('/' or '@' or '$' or '<' or '>'));

    // CheckStringValid2 omits '@' from the forbidden set.
    public static bool CheckStringValid2(string? value) => value is null ||
        value.All(c => c is not ('/' or '$' or '<' or '>'));

    private static bool AllSame(string value)
    {
        char first = value[0];
        for (int i = 1; i < value.Length; i++) if (value[i] != first) return false;
        return true;
    }

    private static bool SameText(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static bool IsAsciiDigit(char c) => c is >= '0' and <= '9';
    private static bool IsAsciiLetter(char c) => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z';
}

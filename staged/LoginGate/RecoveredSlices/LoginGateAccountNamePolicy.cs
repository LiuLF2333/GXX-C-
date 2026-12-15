namespace GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

/// <summary>
/// LoginGate/Misc.pas account-name predicate. This intentionally uses the
/// source's byte-range rules instead of a modern Unicode letter/digit check.
/// </summary>
public static class LoginGateAccountNamePolicy
{
    public static bool IsValid(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;

        int index = 0;
        while (index < name.Length)
        {
            char current = name[index];
            if (current < '0' || current > 'z')
            {
                if (current < '\u00B0' || current > '\u00C8' ||
                    index + 1 >= name.Length || name[index + 1] < '\u00A1' || name[index + 1] > '\u00FE')
                    return false;

                // The Delphi code increments once here and once at the end of
                // the loop, consuming the two code units as a legacy pair.
                index++;
            }

            index++;
        }

        return true;
    }
}

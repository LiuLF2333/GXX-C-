namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Exact tab-token behavior used by FilterTexts.LoadFromFile via Delphi GetValidStr3.</summary>
public static class Wave8_096_FilterListTokenPolicy
{
    public static (string Token, string Remaining) GetValidStr3(string source, char delimiter = '\t')
    {
        ArgumentNullException.ThrowIfNull(source);
        int startIndex = 0;
        bool started = false;
        for (int index = 0; index < source.Length; index++)
        {
            if (source[index] == delimiter)
            {
                if (started)
                    return (source[startIndex..index], source[(index + 1)..]);
            }
            else if (!started)
            {
                started = true;
                startIndex = index;
            }
        }

        // Delphi initializes Dest := Str and only rewrites it after seeing a
        // non-delimiter. An all-delimiter string therefore remains intact.
        return started ? (source[startIndex..], string.Empty) : (source, string.Empty);
    }

    public static (string Message, string Replacement) ParseFilterLine(string line)
    {
        var first = GetValidStr3(line);
        var second = GetValidStr3(first.Remaining);
        return (first.Token, second.Token);
    }
}

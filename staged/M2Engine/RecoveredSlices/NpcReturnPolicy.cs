namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Host callbacks needed by NpcActionCmd.ActionOfReturn.</summary>
public interface INpcReturnHost
{
    void GetVariable(string expression, out string text, out int number, out bool breakParsing);
    bool SetVariable(string expression, string text, int number);
    void ScriptActionError(NpcReturnAction action);
}

public interface INpcReturnPlayer
{
    IList<string> ReturnParameters { get; }
}

public sealed record NpcReturnAction(string CommandLine);

/// <summary>
/// Ports ActionOfReturn from NpcActionCmd.pas. It resolves each expression in
/// the command line, then writes the resolved values into the return parameter
/// names until the first empty slot and marks the script branch as broken.
/// </summary>
public static class NpcReturnPolicy
{
    public static void Execute(
        INpcReturnHost host,
        INpcReturnPlayer player,
        NpcReturnAction action,
        Action markBreak)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(markBreak);

        string[] tokens = SplitDelphiTokens(action.CommandLine).ToArray();
        // Delphi first consumes and discards the command token (RETURN) from sCmdLine.
        var resolved = new List<(string Text, int Number)>();
        for (int tokenIndex = 1; tokenIndex < tokens.Length; tokenIndex++)
        {
            string expression = tokens[tokenIndex];
            host.GetVariable(expression, out string text, out int number, out _);
            resolved.Add((text, number));
        }

        for (int index = 0; index < player.ReturnParameters.Count; index++)
        {
            string returnName = player.ReturnParameters[index];
            if (returnName.Length == 0)
                break;
            // Delphi accesses sTmpList[nCut] directly. Preserve the observable
            // range failure when a script declares more return slots than values.
            if ((uint)index >= (uint)resolved.Count)
                throw new ArgumentOutOfRangeException(nameof(player), "RETURN has fewer values than return parameters.");

            (string text, int number) = resolved[index];
            if (!host.SetVariable(returnName, text, number))
                host.ScriptActionError(action);
        }

        markBreak();
    }

    private static IEnumerable<string> SplitDelphiTokens(string source)
    {
        int start = 0;
        for (int index = 0; index <= source.Length; index++)
        {
            bool separator = index == source.Length || source[index] is ' ' or ',' or '\t';
            if (!separator) continue;
            if (index > start)
                yield return source[start..index];
            start = index + 1;
        }
    }
}

// Behavior slice of GameOfGeeM2/M2Engine/HandleCommands.pas.
//
// The Pascal unit is a 9,000+ line M2 server command implementation with many
// game-world, database, guild, item, and player mutations. This port covers the
// real line parser and the common routing order. Individual built-in command
// bodies remain in the Delphi host and are reached through IHandleCommandsHost
// until their dependent runtime types are migrated.

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Eight positional parameters plus the unmodified tail after the command.</summary>
public sealed record ParsedUserCommand(
    string Name,
    string Parameter1,
    string Parameter2,
    string Parameter3,
    string Parameter4,
    string Parameter5,
    string Parameter6,
    string Parameter7,
    string RawParameters)
{
    public IReadOnlyList<string> Parameters =>
        [Parameter1, Parameter2, Parameter3, Parameter4, Parameter5, Parameter6, Parameter7];
}

/// <summary>
/// Host seam for the Delphi command engine's game-specific operations. Built-in
/// dispatch must return true only when it recognizes and consumes the command.
/// </summary>
public interface IHandleCommandsHost
{
    /// <summary>Consume one line if the player is in a pending password prompt.</summary>
    bool TryHandlePendingPassword(object playObject, string input);

    void ProcessSay(object playObject, string message);
    void SetInputParameters(ParsedUserCommand command);
    void ClearInputParameters();

    bool DispatchBuiltIn(object playObject, ParsedUserCommand command);
    bool TryRunUserCommand(object playObject, string commandName);
    bool HookPluginCommand(object playObject, ParsedUserCommand command);
    void ShowPermissionDenied(object playObject, string commandName);
    void LogCommandException(string input, Exception exception);
}

/// <summary>
/// Parses chat/command input and preserves ProcessUserLineMsg routing order:
/// password prompt, chat, built-in commands, UserCmd script aliases, plugin
/// hook, and the unknown/permission-denied response.
/// </summary>
public static class HandleCommands
{
    private static readonly char[] Separators = [' ', ':', ',', '\t'];

    public static void ProcessUserLineMsg(object playObject, string? input, IHandleCommandsHost host)
    {
        ArgumentNullException.ThrowIfNull(playObject);
        ArgumentNullException.ThrowIfNull(host);
        input ??= string.Empty;
        if (input.Length == 0) return;

        try
        {
            // The Delphi routine handles pending password entry before checking
            // whether the text begins with '@'.
            if (host.TryHandlePendingPassword(playObject, input)) return;

            if (input[0] != '@')
            {
                host.ProcessSay(playObject, input);
                return;
            }

            ParsedUserCommand command = ParseCommand(input);
            host.SetInputParameters(command);

            if (host.DispatchBuiltIn(playObject, command)) return;

            if (host.TryRunUserCommand(playObject, command.Name))
            {
                // Delphi clears all shared input parameter globals only after a
                // successful user-command script dispatch.
                host.ClearInputParameters();
                return;
            }

            if (host.HookPluginCommand(playObject, command)) return;
            host.ShowPermissionDenied(playObject, command.Name);
        }
        catch (Exception exception)
        {
            // ProcessUserLineMsg catches exceptions and reports both the input
            // line and the exception message instead of propagating them.
            host.LogCommandException(input, exception);
        }
    }

    /// <summary>
    /// Splits @command followed by up to seven positional fields. Separators
    /// are space, colon, comma, and tab. Consecutive leading separators are
    /// discarded between fields; the raw tail is retained for commands such as
    /// shout/text broadcasts which need embedded spaces.
    /// </summary>
    public static ParsedUserCommand ParseCommand(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Length == 0 || input[0] != '@')
            throw new ArgumentException("Command input must begin with '@'.", nameof(input));

        string remainder = input[1..];
        remainder = TakeField(remainder, out string name);
        string rawParameters = remainder;

        string[] parameters = Enumerable.Repeat(string.Empty, 7).ToArray();
        for (int i = 0; i < parameters.Length && remainder.Length != 0; i++)
            remainder = TakeField(remainder, out parameters[i]);

        return new ParsedUserCommand(
            name,
            parameters[0], parameters[1], parameters[2], parameters[3],
            parameters[4], parameters[5], parameters[6], rawParameters);
    }

    /// <summary>
    /// Delphi HUtil32.GetValidStr3 behavior: discard a run of separators at the
    /// start, extract through the next separator, and return text immediately
    /// after that separator (the next call discards any remaining run).
    /// </summary>
    private static string TakeField(string text, out string field)
    {
        int start = 0;
        while (start < text.Length && IsSeparator(text[start])) start++;
        if (start == text.Length)
        {
            // HUtil32 leaves an all-separator string intact when no token starts.
            field = text;
            return string.Empty;
        }

        int end = start;
        while (end < text.Length && !IsSeparator(text[end])) end++;
        field = text[start..end];
        return end < text.Length ? text[(end + 1)..] : string.Empty;
    }

    private static bool IsSeparator(char value) => Array.IndexOf(Separators, value) >= 0;
}

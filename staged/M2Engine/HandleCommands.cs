// Behavior slice of GameOfGeeM2/M2Engine/HandleCommands.pas.
//
// The Pascal unit is a 9,000+ line M2 server command implementation with many
// game-world, database, guild, item, and player mutations. This port covers the
// real line parser and the common routing order. Individual built-in command
// bodies remain in the Delphi host and are reached through IHandleCommandsHost
// until their dependent runtime types are migrated.

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Delphi command fields: sCmd, sParam1 through sParam7, the raw sTemp tail,
/// and the original sData line.
/// </summary>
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
    /// <summary>
    /// The exact line passed to ProcessUserLineMsg. Built-in commands can read
    /// Delphi's local sData here; RawParameters is sTemp and has already lost
    /// the delimiter immediately following the command name.
    /// </summary>
    public string OriginalInput { get; init; } = string.Empty;

    /// <summary>The sParam1 through sParam7 values in source order.</summary>
    public IReadOnlyList<string> Parameters =>
        [Parameter1, Parameter2, Parameter3, Parameter4, Parameter5, Parameter6, Parameter7];

    /// <summary>
    /// The seven values stored in g_sInputParam0 through g_sInputParam6:
    /// Name followed by Parameter1 through Parameter6. Parameter7 is
    /// intentionally absent because Delphi never stores sParam7 globally.
    /// </summary>
    public IReadOnlyList<string> ScriptInputParameters =>
        [Name, Parameter1, Parameter2, Parameter3, Parameter4, Parameter5, Parameter6];
}

/// <summary>
/// Host seam for the Delphi command engine's game-specific operations. Built-in
/// dispatch must return true only when it recognizes and consumes the command.
/// </summary>
public interface IHandleCommandsHost
{
    /// <summary>
    /// Consume one line if the player is in any pending password state and
    /// return true, even when the supplied password is invalid. Delphi checks
    /// for an empty line before reaching these states.
    /// </summary>
    bool TryHandlePendingPassword(object playObject, string input);

    /// <summary>Send a non-command line to ProcessSayMsg unchanged.</summary>
    void ProcessSay(object playObject, string message);

    /// <summary>
    /// Store g_sInputParam0..g_sInputParam6 from ScriptInputParameters and
    /// g_sInputParams from RawParameters before any built-in dispatch starts.
    /// </summary>
    void SetInputParameters(ParsedUserCommand command);

    /// <summary>Clear the g_sInputParam0..6 globals and g_sInputParams.</summary>
    void ClearInputParameters();

    /// <summary>
    /// Dispatch the built-in command and return true when it consumes the line
    /// (including permission-denied or throttled paths that still Exit).
    /// Command matching uses CommandNamesEqual, not case-sensitive equality.
    /// This stage also owns the GM red-message branch that inspects and rewrites
    /// the exact input in OriginalInput.
    /// </summary>
    bool DispatchBuiltIn(object playObject, ParsedUserCommand command);

    /// <summary>
    /// Run a UserCmd script alias. Matching uses CommandNamesEqual while the
    /// original command.Name remains available through input globals.
    /// </summary>
    bool TryRunUserCommand(object playObject, string commandName);

    /// <summary>
    /// Invoke the plugin hook with the original command.Name and Parameter1..7.
    /// A native plugin bridge must separately reproduce Delphi's AnsiString and
    /// PAnsiChar conversion if it expects embedded-NUL truncation or ANSI loss.
    /// </summary>
    bool HookPluginCommand(object playObject, ParsedUserCommand command);

    /// <summary>
    /// Emit Delphi's permission message using the original command.Name, e.g.
    /// '@' + name + g_sGameCommandPermissionTooLow.
    /// </summary>
    void ShowPermissionDenied(object playObject, string commandName);

    /// <summary>
    /// Report both the current Delphi sData buffer and the exception message.
    /// </summary>
    void LogCommandException(string input, Exception exception);
}

/// <summary>
/// Optional host hook for Delphi's local sData mutation. ProcessUserLineMsg
/// normally logs the original line from its except block, but the GM red-message
/// branch assigns sData := Copy(sData, 3, ...) and may then truncate sData before
/// broadcasting. A host that owns that branch implements this interface so an
/// exception from the broadcast is logged with the exact current sData value.
/// </summary>
public interface IHandleCommandsExceptionContext
{
    string GetCommandExceptionInput(object playObject, string originalInput, Exception exception);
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

        // Delphi checks sData = '' before dereferencing PlayObject or checking
        // any pending password state.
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
            string exceptionInput = host is IHandleCommandsExceptionContext context
                ? context.GetCommandExceptionInput(playObject, input, exception)
                : input;
            host.LogCommandException(exceptionInput, exception);
        }
    }

    /// <summary>
    /// Applies the active Unicode HUtil32.GetValidStr3 overload to split
    /// @command followed by up to seven positional fields. Only space, colon,
    /// comma, and tab are separators; all other whitespace and embedded NUL are
    /// token data. Leading separator runs are discarded, no Trim is applied,
    /// and an all-separator string is retained as Dest by GetValidStr3. The raw
    /// tail from sTemp is retained for commands such as top-chat broadcasts
    /// which need embedded spaces.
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
            parameters[4], parameters[5], parameters[6], rawParameters)
        {
            OriginalInput = input
        };
    }

    /// <summary>
    /// Matches Delphi SysUtils.CompareText/SameText for command and UserCmd
    /// lookup: ordinal UTF-16 comparison with ASCII a-z folding only. Length is
    /// significant, so an embedded NUL neither terminates nor pads a name.
    /// </summary>
    public static bool CommandNamesEqual(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        if (left.Length != right.Length) return false;

        for (int index = 0; index < left.Length; index++)
        {
            if (FoldAscii(left[index]) != FoldAscii(right[index])) return false;
        }

        return true;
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

    private static char FoldAscii(char value) =>
        value is >= 'a' and <= 'z' ? (char)(value - ('a' - 'A')) : value;
}

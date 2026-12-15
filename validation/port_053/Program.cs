using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var parsed = HandleCommands.ParseCommand("@SendTopChatBoardMsg  hello,wide text:tail\tlast");
Check(parsed.Name == "SendTopChatBoardMsg", "command name");
Check(parsed.Parameter1 == "hello", "comma separator");
Check(parsed.Parameter2 == "wide", "space separator");
Check(parsed.Parameter3 == "text", "colon separator");
Check(parsed.Parameter4 == "tail", "tab separator");
Check(parsed.Parameter5 == "last" && parsed.Parameter6.Length == 0 && parsed.Parameter7.Length == 0, "missing params default empty");
Check(parsed.RawParameters == " hello,wide text:tail\tlast", "unmodified parameter tail");

string longArgument = new('x', 25_000);
var longParsed = HandleCommands.ParseCommand("@LongCommand " + longArgument + " next");
Check(longParsed.Name == "LongCommand", "long-argument command name");
Check(longParsed.Parameter1 == longArgument, "argument longer than the legacy buffer limit is preserved");
Check(longParsed.Parameter2 == "next", "fields following a long argument still split");

var leading = HandleCommands.ParseCommand("@  \t:Name  one,, two");
Check(leading.Name == "Name" && leading.Parameter1 == "one" && leading.Parameter2 == "two", "leading and repeated separators");

var routes = new RecordingHost();
object player = new();
HandleCommands.ProcessUserLineMsg(player, "hello there", routes);
Check(routes.Calls.SequenceEqual(["pending", "say:hello there"]), "chat route after password prompt check");

routes.Calls.Clear();
routes.Pending = true;
HandleCommands.ProcessUserLineMsg(player, "password", routes);
Check(routes.Calls.SequenceEqual(["pending"]), "pending password route takes precedence");

routes.Calls.Clear(); routes.Pending = false;
routes.UserAlias = true;
HandleCommands.ProcessUserLineMsg(player, "@Go 1,2", routes);
Check(routes.Calls.SequenceEqual(["pending", "globals", "built-in", "user", "clear"]), "alias precedes plugin and clears params");

routes.Calls.Clear(); routes.UserAlias = false; routes.Plugin = true;
HandleCommands.ProcessUserLineMsg(player, "@Unknown arg", routes);
Check(routes.Calls.SequenceEqual(["pending", "globals", "built-in", "user", "plugin"]), "plugin follows user aliases");

routes.Calls.Clear(); routes.Plugin = false;
HandleCommands.ProcessUserLineMsg(player, "@Unknown arg", routes);
Check(routes.Calls.SequenceEqual(["pending", "globals", "built-in", "user", "plugin", "denied:Unknown"]), "denial is final route");

routes.Calls.Clear(); routes.ThrowBuiltIn = true;
HandleCommands.ProcessUserLineMsg(player, "@Crash now", routes);
Check(routes.Calls.Last() == "exception:@Crash now", "exceptions are contained and reported");

Console.WriteLine("HandleCommands parser and routing checks passed.");

sealed class RecordingHost : IHandleCommandsHost
{
    public List<string> Calls { get; } = [];
    public bool Pending { get; set; }
    public bool UserAlias { get; set; }
    public bool Plugin { get; set; }
    public bool ThrowBuiltIn { get; set; }
    public bool TryHandlePendingPassword(object player, string input) { Calls.Add("pending"); return Pending; }
    public void ProcessSay(object player, string message) => Calls.Add("say:" + message);
    public void SetInputParameters(ParsedUserCommand command) => Calls.Add("globals");
    public void ClearInputParameters() => Calls.Add("clear");
    public bool DispatchBuiltIn(object player, ParsedUserCommand command)
    {
        Calls.Add("built-in");
        if (ThrowBuiltIn) throw new InvalidOperationException("expected");
        return false;
    }
    public bool TryRunUserCommand(object player, string commandName) { Calls.Add("user"); return UserAlias; }
    public bool HookPluginCommand(object player, ParsedUserCommand command) { Calls.Add("plugin"); return Plugin; }
    public void ShowPermissionDenied(object player, string commandName) => Calls.Add("denied:" + commandName);
    public void LogCommandException(string input, Exception exception) => Calls.Add("exception:" + input);
}

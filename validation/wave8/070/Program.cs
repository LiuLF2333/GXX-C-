using GameOfGeeM2.CSharp.LoginGate.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

int checkWrites = 0;
ClientSoftVersionHandlers.CheckBoxClick(
    formShown: false,
    readChecked: () => throw new InvalidOperationException("hidden form must short-circuit"),
    writeCheckVersion: _ => throw new InvalidOperationException("hidden form must not write"));
ClientSoftVersionHandlers.CheckBoxClick(
    formShown: true,
    readChecked: () => { checkWrites++; return true; },
    writeCheckVersion: value => { Check(value, "checkbox value"); checkWrites++; });
Check(checkWrites == 2, "checkbox event reads and writes once");

string? storedVersion = "old";
int textReads = 0;
ClientSoftVersionHandlers.TextChanged(
    formShown: false,
    readText: () => throw new InvalidOperationException("hidden form must short-circuit"),
    writeClientSoftVersion: _ => throw new InvalidOperationException("hidden form must not write"));
ClientSoftVersionHandlers.TextChanged(
    formShown: true,
    readText: () => { textReads++; return "  v1.2\u00a0 "; },
    writeClientSoftVersion: value => storedVersion = value);
Check(textReads == 1 && storedVersion == "  v1.2\u00a0 ", "text is copied once without trimming");

var expected = new ApplicationException("getter failure");
Exception? observed = null;
try
{
    ClientSoftVersionHandlers.TextChanged(true,
        () => throw expected,
        _ => throw new InvalidOperationException("write must not run"));
}
catch (Exception error)
{
    observed = error;
}
Check(ReferenceEquals(expected, observed), "getter exception identity propagates");

Console.WriteLine("Wave8/070 checks passed.");

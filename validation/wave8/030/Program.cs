using GameOfGeeM2.CSharp.LoginSrv.RecoveredHandlers;

int errorCode = 10054;
bool closed = false;
Wave8_030_MonSocClientErrorPolicy.Handle(ref errorCode, () => closed = true);
if (errorCode != 0 || !closed)
    throw new InvalidOperationException("The error callback must clear the error before closing.");

errorCode = 10053;
var expected = new IOException("close failed");
try
{
    Wave8_030_MonSocClientErrorPolicy.Handle(ref errorCode, () => throw expected);
    throw new InvalidOperationException("Expected close failure to propagate.");
}
catch (IOException actual) when (ReferenceEquals(actual, expected))
{
    if (errorCode != 0)
        throw new InvalidOperationException("The error code must remain cleared when close throws.");
}

Console.WriteLine("PASS: error code clears before close and stays cleared when close throws");

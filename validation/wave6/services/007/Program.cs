using GameOfGeeM2.CSharp.LogDataServer.RecoveredSlices;

static void Expect(string input, string expected)
{
    string actual = LogManagePathPolicy.LastDirectoryName(input);
    if (!string.Equals(actual, expected, StringComparison.Ordinal))
        throw new InvalidOperationException($"Input [{input}] expected [{expected}], got [{actual}]");
}

Expect(@"C:\Realm\Logs", "Logs");
Expect(@"C:\Realm\Logs\", "Logs");
Expect(@"\\server\share\directory", "directory");
Expect(@"single-component", "");
Expect("C:/Realm/Logs", ""); // Delphi routine recognizes only '\'.
Expect("C:\\", "");
Expect("C:\\Realm\\Logs\\\\", ""); // only one trailing separator is removed.
Expect(string.Empty, "");

bool nullRejected = false;
try { LogManagePathPolicy.LastDirectoryName(null!); }
catch (ArgumentNullException ex) { nullRejected = ex.ParamName == "directory"; }
if (!nullRejected) throw new InvalidOperationException("Null input must be rejected explicitly.");

Console.WriteLine("LogManagePathPolicy checks passed.");

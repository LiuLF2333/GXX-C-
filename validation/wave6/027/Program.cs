using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void CheckNoThrow(Action action, string message)
{
    try { action(); }
    catch (Exception ex) { throw new InvalidOperationException(message, ex); }
}

var order = new List<string> { "build-save-list" };
Wave6ItemEffectsSaveFailurePolicy.SaveSilently(() => order.Add("write-file"));
order.Add("release-save-list");
Check(order.SequenceEqual(["build-save-list", "write-file", "release-save-list"]),
    "successful save keeps caller work and cleanup ordering around the isolated save action");

order.Clear();
order.Add("build-save-list");
Wave6ItemEffectsSaveFailurePolicy.SaveSilently(() =>
{
    order.Add("write-file");
    throw new IOException("disk full");
});
order.Add("release-save-list");
Check(order.SequenceEqual(["build-save-list", "write-file", "release-save-list"]),
    "Delphi's empty except block swallows write failure so outer finally cleanup continues");

bool nullRejected = false;
try { Wave6ItemEffectsSaveFailurePolicy.SaveSilently(null!); }
catch (ArgumentNullException) { nullRejected = true; }
Check(nullRejected, "missing save operation is a programming error, not a Delphi file-write error");

string impossiblePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "EffectList.txt");
using (var effects = new ItemEffects())
{
    effects.Add(new ItemEffect { Index = 1, EffectDesc = "test" });
    CheckNoThrow(() => effects.SaveToFile(impossiblePath),
        "production ItemEffects.SaveToFile must swallow failure for a nonexistent parent directory");
}

// Verify the implicit Windows encoding follows the system ACP even when a UI thread
// selects a culture with a different ANSI code page (e.g. ACP 936 vs en-US 1252).
if (OperatingSystem.IsWindows())
{
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    int systemAcp = checked((int)GetACP());
    var previousCulture = CultureInfo.CurrentCulture;
    string encodingPath = Path.Combine(Path.GetTempPath(), "ItemEffects-ACP-" + Guid.NewGuid().ToString("N") + ".txt");
    try
    {
        using var effects = new ItemEffects();
        effects.Add(new ItemEffect { Index = 9, EffectDesc = "中文" });
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        CheckNoThrow(() => effects.SaveToFile(encodingPath),
            "ItemEffects.SaveToFile should use Delphi's system ACP, independent of CurrentCulture");
        string[] columns = Enumerable.Repeat("0", 42).ToArray();
        columns[0] = "9";
        byte[] expected = Encoding.GetEncoding(systemAcp).GetBytes(
            string.Join('\t', columns) + "\t中文" + Environment.NewLine);
        Check(File.ReadAllBytes(encodingPath).SequenceEqual(expected),
            "saved bytes must match the system ACP, not en-US's code page");
    }
    finally
    {
        CultureInfo.CurrentCulture = previousCulture;
        if (File.Exists(encodingPath)) File.Delete(encodingPath);
    }
}

Console.WriteLine("Wave6 ItemEffects SaveToFile exception-boundary checks passed.");

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();

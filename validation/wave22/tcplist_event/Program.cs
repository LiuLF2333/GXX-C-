using GameOfGeeM2.CSharp.TcpListServer.RecoveredSlices;
using GameOfGeeM2.CSharp.TcpListServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Wave7ServerPortChangePolicy.Apply(() => " -1 ") == ushort.MaxValue,
    "edtServerPortChange preserves Delphi Word wrap after Trim/StrToIntDef");
Check(Wave7ServerPortChangePolicy.Apply(() => "$10") == 16,
    "edtServerPortChange accepts Delphi hexadecimal integers");
Check(Wave7ServerPortChangePolicy.Apply(() => "bad") == 1923,
    "edtServerPortChange keeps the Delphi default on invalid input");

var silence = 0;
MaxSilenceTimeChangePolicy.Apply(() => "\t -7 \t", value => silence = value);
Check(silence == -7, "max-silence handler trims Delphi control whitespace");
MaxSilenceTimeChangePolicy.Apply(() => "\u00A0-7", value => silence = value);
Check(silence == 5, "max-silence handler preserves NBSP and falls back on malformed input");

var source = File.ReadAllText(Path.Combine("GameOfGeeM2", "TcpListServer", "DelphiSource", "uMainForm.pas"));
Check(source.Contains("F0444 := StrToIntDef(Trim(edtServerPort.Text), 1923)", StringComparison.Ordinal),
    "Delphi server-port source anchor");
Check(source.Contains("F0440 := StrToIntDef(Trim(edtMaxSilenceTime.Text), 5)", StringComparison.Ordinal),
    "Delphi max-silence source anchor");

var csharp = File.ReadAllText(Path.Combine("GameOfGeeM2", "CSharpPort", "staged", "TcpListServer", "uMainForm.cs"));
Check(csharp.Contains("Wave7ServerPortChangePolicy.Apply", StringComparison.Ordinal),
    "WinForms handler delegates to the source-backed Word parser");
Console.WriteLine("TcpListServer event parity checks passed.");

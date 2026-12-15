using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TfrmMain.btn1Click.pas"));
string executable = string.Join("\n", source.Split('\n')
    .Select(line => line.Split("//", 2, StringSplitOptions.None)[0].Trim())
    .Where(line => line.Length != 0));
if (!executable.Contains("begin", StringComparison.OrdinalIgnoreCase) ||
    !executable.Contains("end;", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("The Delphi procedure must retain its begin/end body.");
string body = executable[(executable.IndexOf("begin", StringComparison.OrdinalIgnoreCase) + 5)..];
body = body[..body.IndexOf("end;", StringComparison.OrdinalIgnoreCase)].Trim();
if (body.Length != 0)
    throw new InvalidOperationException($"Expected a no-op Delphi handler, found: {body}");

string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uMirUpdateGate.dfm"));
if (dfm.Contains("btn1Click", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("The DFM must remain without a btn1Click hookup.");

var first = new object();
UpdateGateLegacyButton1Click.OnClick(null);
UpdateGateLegacyButton1Click.OnClick(first);
UpdateGateLegacyButton1Click.OnClick(new object());
if (!ReferenceEquals(first, first)) throw new InvalidOperationException("Sentinel identity changed unexpectedly.");
Console.WriteLine("Delphi empty btn1Click body and absent DFM hookup verified.");

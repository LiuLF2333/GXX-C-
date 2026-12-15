using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Wave9_053_OnlineMessageTrimPolicy.Trim(" \t\r\n\0msg\0\f ") == "msg",
    "Delphi Trim removes edge code units through U+0020");
Check(Wave9_053_OnlineMessageTrimPolicy.Trim("\u0020msg\u0020") == "msg" &&
      Wave9_053_OnlineMessageTrimPolicy.Trim("\u0021msg\u0021") == "\u0021msg\u0021",
    "Delphi Trim removes U+0020 and preserves U+0021 at message edges");
Check(Wave9_053_OnlineMessageTrimPolicy.Trim("\u00A0msg\u00A0") == "\u00A0msg\u00A0",
    "NBSP is retained by Delphi Trim");
Check(Wave9_053_OnlineMessageTrimPolicy.Trim("\u2003msg\u2003") == "\u2003msg\u2003",
    "em space is retained by Delphi Trim");
Check(!Wave9_053_OnlineMessageTrimPolicy.HasContent(" \t\r\n") &&
      Wave9_053_OnlineMessageTrimPolicy.HasContent("\u00A0"),
    "Delphi blank-message test distinguishes control whitespace from Unicode whitespace");

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "OnlineMsg.pas"));
string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "OnlineMsg.cs"));
Check(delphi.Contains("Length(Trim(Msg)) = 0", StringComparison.Ordinal),
    "Delphi send button uses SysUtils.Trim to decide whether the message is blank");
Check(delphi.Contains("Msg := Trim(ComboBoxMsg.Text)", StringComparison.Ordinal),
    "Delphi template-add handler trims by SysUtils semantics");
Check(delphi.Contains("if Trim(Msg) <> '' then", StringComparison.Ordinal) &&
      delphi.Contains("if Trim(ComboBoxMsg.Text) <> '' then", StringComparison.Ordinal),
    "Delphi Enter and change handlers use SysUtils.Trim for content checks");
Check(csharp.Contains("_add.Enabled = Wave9_053_OnlineMessageTrimPolicy.HasContent(_message.Text)", StringComparison.Ordinal),
    "WinForms template-change handler uses Delphi blank-text semantics");
Check(csharp.Contains("var value = Wave9_053_OnlineMessageTrimPolicy.Trim(_message.Text)", StringComparison.Ordinal),
    "WinForms template-add handler uses Delphi Trim semantics");
Check(csharp.Contains("if (Wave9_053_OnlineMessageTrimPolicy.HasContent(text))", StringComparison.Ordinal) &&
      csharp.Contains("if (!Wave9_053_OnlineMessageTrimPolicy.HasContent(text)) return", StringComparison.Ordinal),
    "WinForms Enter and send handlers use Delphi blank-message semantics");
Check(!csharp.Contains("string.IsNullOrWhiteSpace", StringComparison.Ordinal) &&
      !csharp.Contains("_message.Text.Trim()", StringComparison.Ordinal),
    "OnlineMsg handlers do not use .NET Unicode whitespace trimming");

Console.WriteLine("Wave9/053 OnlineMsg Delphi trim checks passed.");

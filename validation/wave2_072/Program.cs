using GameOfGeeM2.CSharp.MircroServer;
using System.Windows.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void CheckIndexes(string input, params nint[] expected)
{
    AddProtectIndexParseResult result = AddProtectFileIndexParser.Parse(input);
    Check(result.Success, $"Expected parse success for [{input}]; error={result.Error}, token={result.ErrorToken}");
    Check(result.Indexes.SequenceEqual(expected), $"Unexpected output for [{input}]: [{string.Join(",", result.Indexes)}]");
}

CheckIndexes("0", 0);
CheckIndexes("  12, 34;56|78  ", 12, 34, 56, 78);
CheckIndexes("1,,;|| 2", 1, 2);
CheckIndexes("1 2", 1, 2);
CheckIndexes("$10;0x20;+30", 16, 32, 30);
CheckIndexes("'1';3", 1, 3);
CheckIndexes("'1,2';3", 1, 2, 3);
CheckIndexes("\"4\"5", 4, 5);
CheckIndexes("6\r7\n8", 6, 7, 8);
CheckIndexes("9\0;10", 9);

var empty = AddProtectFileIndexParser.Parse("  ; | ,  ");
Check(empty.Success && empty.Indexes.Length == 0, "Non-empty separator-only text is accepted by Delphi after ExtractStrings drops all fields.");
var invalid = AddProtectFileIndexParser.Parse("4;nope;8");
Check(!invalid.Success && invalid.Error == AddProtectIndexParseError.InvalidInteger && invalid.ErrorToken == "nope",
    "Invalid token should stop at the failing element and preserve that token for the UI message.");
var negative = AddProtectFileIndexParser.Parse("1;-2;3");
Check(!negative.Success && negative.Error == AddProtectIndexParseError.Negative, "Negative value should be rejected.");
var overflow = AddProtectFileIndexParser.Parse("9223372036854775808");
Check(!overflow.Success && overflow.Error == AddProtectIndexParseError.InvalidInteger, "Int64 overflow should fail TryStrToInt conversion.");
var intOverflow = AddProtectFileIndexParser.Parse("2147483648");
Check(!intOverflow.Success && intOverflow.Error == AddProtectIndexParseError.InvalidInteger, "Delphi Integer overflow should fail TryStrToInt conversion.");

var host = new RecordingHost();
using var form = new FrmAddProtectFileIndex(host);
Check(form.ClientSize.Width == 324 && form.ClientSize.Height == 100, "DFM client size mismatch.");
Check(form.Text == "添加图片序号" && form.CancelDialogButton.DialogResult == DialogResult.Cancel,
    "Dialog caption or cancel button behavior mismatch.");
form.IndexText = "7; 11, 13";
Check(form.AcceptIndexes().Success && form.Indexes.SequenceEqual(new nint[] { 7, 11, 13 }) && form.DialogResult == DialogResult.OK,
    "Valid input should update Indexes and close with mrOk.");

form.DialogResult = DialogResult.None;
form.IndexText = " ";
Check(!form.AcceptIndexes().Success && form.DialogResult == DialogResult.None, "Empty validation must leave the form open.");
Check(host.Messages[^1].Message == "图片序号不能为空" && host.Messages[^1].Caption == "提示" && host.Messages[^1].Icon == MessageBoxIcon.Information, "Empty validation message mismatch.");
form.IndexText = "9;x";
Check(!form.AcceptIndexes().Success && form.Indexes.SequenceEqual(new nint[] { 7, 11, 13 }),
    "Failed parse must preserve the previously accepted array.");
Check(host.Messages[^1].Message == "x 不是一个有效的数字" && host.Messages[^1].Caption == "提示", "Invalid-number message mismatch.");
form.IndexText = "-1";
Check(!form.AcceptIndexes().Success && form.DialogResult == DialogResult.None, "Negative validation should keep the dialog open.");
Check(host.Messages[^1].Message == "图片序号不能小于0" && host.Messages[^1].Caption == "提示", "Negative-number message mismatch.");

Console.WriteLine("AddProtectFileIndex dialog checks passed.");

sealed class RecordingHost : IAddProtectFileIndexHost
{
    public List<(string Message, string Caption, MessageBoxIcon Icon)> Messages { get; } = [];
    public void ShowInformation(IWin32Window? owner, string message, string caption, MessageBoxIcon icon) =>
        Messages.Add((message, caption, icon));
}

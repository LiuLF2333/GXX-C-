using System.Text;
using GameOfGeeM2.CSharp.LoginSrv;

static void Assert(bool value, string message)
{
    if (!value) throw new Exception(message);
}

var entries = TThreadParseList.ParseFeedText("\r\n#acc 10 20 30\r\nAlice 12 34\r\nBob\t-2\t$10\r\n alice 99 99\r\n", accountList: true);
Assert(entries.Count == 4, "expected parsed rows, including the Delphi blank row and duplicate suppression");
Assert(entries.Select(e => e.Name).SequenceEqual(new[] { "", "#acc", "Alice", "Bob" }, StringComparer.OrdinalIgnoreCase), "sorted names");
Assert(entries[1].CostValue == 0x000A0014, "extra columns are ignored after third token");
Assert(entries[2].CostValue == 0x000C0022, "packed cost MakeLong high/low words");
Assert(entries[3].CostValue == 0x00000010, "negative account integer is clamped; hex IP-style parser accepts dollar value");
var ip = TThreadParseList.ParseFeedText("10.0.0.1 7 $10\n", accountList: false);
Assert(ip.Single().CostValue == 0x00070010, "IP parse order and Delphi $ hexadecimal");
var token = TThreadParseList.ParseFeedText("  \tName\t12 34 trailing\n", accountList: true);
Assert(token.Count == 1 && token[0].Name == "Name" && token[0].CostValue == 0x000C0022, "GetValidStr3 delimiters");
Console.WriteLine("LoginSrv Parse boundary checks passed.");

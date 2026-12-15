using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException($"Failed: {label}");
}

var tail = HUtil32.GetValidStr3_Ex(new byte[] { (byte)'|', (byte)'|', (byte)'|' }, out byte[] dest, (byte)'|');
Check(tail.Length == 0, "all delimiters return an empty tail");
Check(dest.Length == 0, "all delimiters clear Dest to match Delphi");

tail = HUtil32.GetValidStr3_Ex(new byte[] { (byte)'|', (byte)'|', (byte)'a', (byte)'b', (byte)'|', (byte)'c' }, out dest, (byte)'|');
Check(System.Text.Encoding.ASCII.GetString(dest) == "ab", "leading delimiters are skipped before the token");
Check(System.Text.Encoding.ASCII.GetString(tail) == "c", "tail after delimiter is retained");

tail = HUtil32.GetValidStr3_Ex(new byte[] { (byte)'|', (byte)'|', (byte)'a' }, out dest, (byte)'|');
Check(System.Text.Encoding.ASCII.GetString(dest) == "a", "delimiter-only prefix is removed without a separator suffix");
Check(tail.Length == 0, "missing later delimiter returns an empty tail");

tail = HUtil32.GetValidStr3_Ex(new byte[] { (byte)'a', (byte)'|' }, out dest, (byte)'|');
Check(System.Text.Encoding.ASCII.GetString(dest) == "a", "trailing delimiter returns preceding token");
Check(tail.Length == 0, "trailing delimiter returns an empty tail");

Console.WriteLine("HUtil32 byte delimiter checks passed.");

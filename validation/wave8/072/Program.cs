using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException(label);
}

var saved = Wave8_072_ReadFileIpTextPolicy.Normalize(
    " \tdeny.txt\r\n",
    "\u00A0https://deny.example/list\u00A0",
    "\0pass.txt\0",
    "https://pass.example/list\u2003",
    "  \u00A0  ",
    "\r\n");

Check(saved.ReadDenyIpFile == "deny.txt", "ASCII control and space trim on local deny path");
Check(saved.DownloadDenyIpUrl == "\u00A0https://deny.example/list\u00A0", "NBSP remains part of URL");
Check(saved.ReadPassIpFile == "pass.txt", "NUL is trimmed at field boundaries");
Check(saved.DownloadPassIpUrl == "https://pass.example/list\u2003", "em-space is preserved");
Check(saved.ReadDenyMacFile == "\u00A0", "space-only edges are trimmed around Unicode whitespace");
Check(saved.DownloadDenyMacUrl == string.Empty, "all Delphi-trimmable characters become empty");

Console.WriteLine("Wave8/072 ReadFileIP text policy checks passed.");

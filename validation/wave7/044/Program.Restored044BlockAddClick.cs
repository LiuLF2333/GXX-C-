using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new AddHost { Accepted = true, Valid = true, Address = "198.51.100.9" };
Wave7_044_BlockAddClick.Execute("sender", host);
Check(host.Events.SequenceEqual(new[] { "prompt", "validate:198.51.100.9", "ui:198.51.100.9", "lock", "copy", "add:198.51.100.9", "unlock", "save" }), "valid add order");
host = new AddHost { Accepted = false };
Wave7_044_BlockAddClick.Execute(null, host);
Check(host.Events.SequenceEqual(new[] { "prompt" }), "cancel has no side effects");
host = new AddHost { Accepted = true, Valid = false };
Wave7_044_BlockAddClick.Execute(null, host);
Check(host.Events.SequenceEqual(new[] { "prompt", "validate:198.51.100.9", "error" }), "invalid input reports and exits");
Console.WriteLine("Wave7/044 block add checks passed.");

static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
sealed class AddHost : IWave7BlockAddClickHost
{
    public readonly List<string> Events = new();
    public bool Accepted;
    public bool Valid;
    public string Address = "198.51.100.9";
    public bool PromptForAddress(string title, string prompt, string defaultText, out string address) { Events.Add("prompt"); address = Address; return Accepted; }
    public bool IsValidIpv4(string address) { Events.Add($"validate:{address}"); return Valid; }
    public void ShowAddressError(string message) => Events.Add("error");
    public void AddToPermanentListBox(string address) => Events.Add($"ui:{address}");
    public void LockGlobalAddressList() => Events.Add("lock");
    public string CopyAddressForGlobalTable(string address) { Events.Add("copy"); return address; }
    public void AddAddressRecordIfMissing(string address) => Events.Add($"add:{address}");
    public void UnlockGlobalAddressList() => Events.Add("unlock");
    public void SavePermanentBlockList() => Events.Add("save");
}

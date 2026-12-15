using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new IpHost([new SafeFilterInputResult(true, "1.2.3.4"), new SafeFilterInputResult(true, "1.2.3.8")]);
SafeFilterIpSectionAddPolicy.Handle(null, host);
Check(host.Events.SequenceEqual(new[] { "prompt:过滤IP段信息", "copy:1.2.3.4", "parse:1.2.3.4", "prompt:过滤IP段信息", "copy:1.2.3.8", "parse:1.2.3.8", "alloc", "add-global", "format:1", "format:8", "display:1.2.3.4 - 1.2.3.8", "save" }), "IP range add order");
Console.WriteLine("Wave7/050 IP section add checks passed.");
static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
sealed class IpHost(SafeFilterInputResult[] inputs) : ISafeFilterIpSectionAddHost
{
    public readonly List<string> Events = new();
    private int _next;
    public SafeFilterInputResult PromptForText(string title,string prompt,string defaultText) { Events.Add($"prompt:{title}"); return inputs[_next++]; }
    public string CopyPCharText(string value) { Events.Add($"copy:{value}"); return value; }
    public int ParseIpv4ToHostOrder(string value) { Events.Add($"parse:{value}"); return value.EndsWith("8", StringComparison.Ordinal) ? 8 : 1; }
    public void ShowMessageBox(string message,string caption,int flags) => Events.Add("message");
    public SafeFilterIpRangeRecord AllocateRangeRecord() { Events.Add("alloc"); return new(); }
    public void AddGlobalRange(SafeFilterIpRangeRecord range) => Events.Add("add-global");
    public string FormatHostOrderIpv4(int address) { Events.Add($"format:{address}"); return address == 1 ? "1.2.3.4" : "1.2.3.8"; }
    public void AddDisplayedRange(string text,SafeFilterIpRangeRecord range) => Events.Add($"display:{text}");
    public void SaveIpSectionList() => Events.Add("save");
}

using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new Host { RadioPackersChecked = false };
TFrmMainRadioPackersClick.Execute(host);
if (host.Messages.Count != 0)
    throw new InvalidOperationException("Unchecked RadioPackers must not show a notice.");

host.RadioPackersChecked = true;
TFrmMainRadioPackersClick.Execute(host);
if (host.Messages.Count != 1 || host.Messages[0] != TFrmMainRadioPackersClick.NoticeText)
    throw new InvalidOperationException("Checked RadioPackers must show the exact notice once.");

Console.WriteLine("RadioPackersClick compatibility checks passed.");

sealed class Host : IRadioPackersClickHost
{
    public bool RadioPackersChecked { get; set; }
    public List<string> Messages { get; } = new();
    public void ShowPatchModeNotice(string text) => Messages.Add(text);
}

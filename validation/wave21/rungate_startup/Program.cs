using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;
var events = new List<string>();
var life = new FakeLifetime(events);
var composition = new RunGateStartupComposition(life, () => { events.Add("form"); return new Form(); });
if (composition.Run() != 0) throw new Exception("unexpected exit");
var actual = string.Join(",", events);
if (actual != "ime,initialize,form,run") throw new Exception("order mismatch: " + actual);
var concrete = new WinFormsRunGateApplicationLifetime();
concrete.ConfigureHints(0, 0, 5000);
if (concrete.HintHidePauseMilliseconds != 5000) throw new Exception("hint timing mismatch");
Console.WriteLine("RunGate startup composition checks passed");
sealed class FakeLifetime(List<string> events) : IRunGateApplicationLifetime
{
 public void DisableImeForCurrentThread() => events.Add("ime");
 public void Initialize(string title, bool mainFormOnTaskBar) { if (!mainFormOnTaskBar || title != "RunGate") throw new Exception("init args"); events.Add("initialize"); }
 public void Run(Form mainForm) { if (mainForm.IsDisposed) throw new Exception("disposed"); events.Add("run"); }
}

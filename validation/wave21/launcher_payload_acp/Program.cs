using System.Text;
using GameOfGeeM2.CSharp.Launcher;
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var p = new ClientLaunchParameters { ServerCaption = "沉默世界" };
byte[] bytes = ClientParamCodec.Serialize(p);
int cp = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 936;
Encoding acp = Encoding.GetEncoding(cp);
byte[] expected = acp.GetBytes("沉默世界");
if (!Find(bytes, expected)) throw new Exception("ClientParam ShortString did not use system ACP");
string pas = File.ReadAllText(Path.Combine("GameOfGeeM2", "Launcher", "uLauncherMain.pas"));
if (!pas.Contains("TClientParam = packed record", StringComparison.Ordinal)) throw new Exception("Delphi record source anchor missing");
Console.WriteLine("Launcher payload ACP checks passed");
static bool Find(byte[] h, byte[] n) { for (int i=0;i+n.Length<=h.Length;i++) if (h.AsSpan(i,n.Length).SequenceEqual(n)) return true; return false; }
[System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();

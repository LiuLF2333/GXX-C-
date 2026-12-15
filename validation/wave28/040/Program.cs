using GameOfGeeM2.CSharp.M2Engine.Forms;

using var form = new TFrmSrvMsg(new Host());
Check(form.Text == "FrmSrvMsg", "DFM caption is retained");
Check(form.BackColor == System.Drawing.SystemColors.Control, "DFM clBtnFace maps to system control color");
Check(form.ForeColor == System.Drawing.SystemColors.WindowText, "DFM clWindowText maps to system window text");
Check(form.Font.Name == "宋体", "DFM GB2312 font face is retained");
Check(Math.Abs(form.Font.SizeInPoints - 9f) < 0.01f, "DFM -12 logical pixel font height maps to 9 points at 96 DPI");
Check(form.Font.GdiCharSet == 134, "DFM GB2312 charset is retained");
Console.WriteLine("InterServerMsg DFM appearance checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Host : IInterServerMsgHost
{
    public string MessageServerAddress => "127.0.0.1";
    public int MessageServerPort => 0;
    public void SetMessageServerActive(bool active) { }
    public void SetMessageServerEndpoint(string address, int port) { }
    public void MainOutMessage(string message) { }
    public bool IsDebuggerPresent => false;
    public void TerminateApplication() { }
}

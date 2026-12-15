using GameOfGeeM2.CSharp.MicroServer;
using System.Drawing;
using System.Windows.Forms;

using var form = new FrmBaseConfig();
Check(form.Name == "FrmBaseConfig", "component name");
Check(form.Text == "基本设置", "DFM caption");
Check(form.ClientSize == new Size(487, 293), "DFM client dimensions");
Check(form.Left == 0 && form.Top == 0, "DFM position");
Check(form.BackColor == SystemColors.Control, "clBtnFace mapping");
Check(form.Font.Name == "Tahoma" && Math.Abs(form.Font.Size - 8.25f) < 0.01f, "DFM font");
Check(form.Controls.Count == 0, "captured DFM has no child controls");
Check(form.FormBorderStyle == FormBorderStyle.Sizable, "VCL default border style");
Console.WriteLine("uFrmBaseConfig recovered-form checks passed.");
static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }

using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// WinForms counterpart of the recovered Delphi TFrmCustomMoney form.
/// The original Pascal unit declares no controls, event handlers, or business
/// methods; its DFM is an otherwise empty 635 by 299 client area. Custom-money
/// data and editing behavior therefore remain in the owning server services,
/// rather than being invented in this form.
/// </summary>
public sealed class FrmCustomMoney : Form
{
    public FrmCustomMoney()
    {
        Name = "FrmCustomMoney";
        Text = "FrmCustomMoney";
        ClientSize = new Size(635, 299);
        BackColor = SystemColors.Control;
        ForeColor = SystemColors.WindowText;
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.Manual;
    }
}

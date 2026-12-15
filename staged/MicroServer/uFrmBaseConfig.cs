using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MicroServer;

/// <summary>
/// Faithful shell for the recovered uFrmBaseConfig form. Its captured DFM contains no child
/// controls and its RTTI has no published fields or methods, so this unit exposes no invented
/// configuration behavior. The actual updater Config.ini logic is owned by uMirUpdateGate.
/// </summary>
public sealed class FrmBaseConfig : Form
{
    public FrmBaseConfig()
    {
        Name = "FrmBaseConfig";
        Text = "基本设置";
        Left = 0;
        Top = 0;
        ClientSize = new Size(487, 293);
        BackColor = SystemColors.Control;
        Font = new Font("Tahoma", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.Sizable;
    }
}

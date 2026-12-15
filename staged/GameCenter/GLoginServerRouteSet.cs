using System;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Host boundary for the VCL ShowModal call. The source form has no click handlers,
/// persistence, route mutation, or INI access; the only active operation is to retain
/// the requested mode and show this otherwise-empty dialog modally.
/// </summary>
public interface ILoginServerRouteSetHost
{
    DialogResult ShowModal(Form form, bool isNewRouteMode);
}

/// <summary>
/// C# port of GameCenter/GLoginServerRouteSet.pas. The DFM defines a fixed 482x357
/// window with one empty GroupBox; the Pascal Open method stores the Boolean mode and
/// calls ShowModal. No default route settings or mode-dependent behavior are present
/// in this unit, so the adapter exposes the mode to the owning application without
/// fabricating UI or INI semantics.
/// </summary>
public sealed class LoginServerRouteSetForm : Form
{
    private readonly ILoginServerRouteSetHost _host;
    private bool _newRouteMode;

    public LoginServerRouteSetForm(ILoginServerRouteSetHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeFromSourceForm();
    }

    /// <summary>The stored m_boNewRouteMode value for the currently opened dialog.</summary>
    public bool NewRouteMode => _newRouteMode;

    /// <summary>Matches the source: assign the mode first, then run a modal dialog.</summary>
    public DialogResult Open(bool boNewRouteMode)
    {
        _newRouteMode = boNewRouteMode;
        return _host.ShowModal(this, _newRouteMode);
    }

    private void InitializeFromSourceForm()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(482, 357);
        Location = new Point(840, 365);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        ControlBox = true;
        MinimizeBox = true;
        MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Font = new Font("宋体", 9.0f, FontStyle.Regular, GraphicsUnit.Point);
        Text = "路由设置";

        var group = new GroupBox
        {
            Left = 8,
            Top = 8,
            Width = 457,
            Height = 153,
            Text = "GroupBox1",
            TabIndex = 0
        };
        Controls.Add(group);
        ResumeLayout(false);
    }
}

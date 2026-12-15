using System.ComponentModel;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.Client;

/// <summary>
/// Modal editor for the legacy NG item list. The Delphi form only exposes a
/// memo and an OK button; canceling the window leaves the caller's list alone.
/// </summary>
public sealed class FrmNGItemEdit : Form
{
    private readonly TextBox _itemsMemo;

    public FrmNGItemEdit(string initialText)
    {
        Text = "内挂物品编辑";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new System.Drawing.Size(449, 308);
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;

        _itemsMemo = new TextBox
        {
            Name = "mmoItems",
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            AcceptsReturn = true,
            AcceptsTab = true,
            WordWrap = true,
            Left = 0,
            Top = 0,
            Width = 449,
            Height = 276,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Text = initialText
        };

        var ok = new Button
        {
            Name = "btnOK",
            Text = "确定",
            DialogResult = DialogResult.OK,
            Left = 374,
            Top = 280,
            Width = 75,
            Height = 25,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right
        };
        Controls.Add(_itemsMemo);
        Controls.Add(ok);
        AcceptButton = ok;
        CancelButton = null;
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string ItemsText
    {
        get => _itemsMemo.Text;
        set => _itemsMemo.Text = value ?? string.Empty;
    }
}

/// <summary>Modal interaction boundary, useful for hosts and deterministic tests.</summary>
public interface INGItemEditDialogHost
{
    (bool Accepted, string EditedText) Edit(string initialText);
}

public sealed class WinFormsNGItemEditDialogHost : INGItemEditDialogHost
{
    private readonly IWin32Window? _owner;

    public WinFormsNGItemEditDialogHost(IWin32Window? owner = null) => _owner = owner;

    public (bool Accepted, string EditedText) Edit(string initialText)
    {
        using var form = new FrmNGItemEdit(initialText);
        bool accepted = form.ShowDialog(_owner) == DialogResult.OK;
        return (accepted, form.ItemsText);
    }
}

/// <summary>Equivalent to Delphi TStrings.Text (CRLF between lines and after the final line).</summary>
public static class NGItemEditText
{
    public static string GetText(IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
            return string.Empty;

        var builder = new StringBuilder();
        for (int i = 0; i < lines.Count; i++)
        {
            builder.Append(lines[i]);
            builder.Append("\r\n");
        }
        return builder.ToString();
    }

    public static List<string> SetText(string text)
    {
        text ??= string.Empty;
        // TStrings.SetTextStr scans a null-terminated PChar. Empty input makes
        // no items; each encountered line start makes one item, and a final
        // line ending does not create another item.
        int length = text.IndexOf('\0');
        if (length < 0)
            length = text.Length;

        var lines = new List<string>();
        int position = 0;
        while (position < length)
        {
            int start = position;
            while (position < length && text[position] is not ('\r' or '\n'))
                position++;

            lines.Add(text.Substring(start, position - start));

            if (position < length && text[position] == '\r')
                position++;
            if (position < length && text[position] == '\n')
                position++;
        }

        return lines;
    }

    public static bool ShowFrmNGItemEdit(IList<string> items, INGItemEditDialogHost host)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(host);

        string initialText = GetText(items as IReadOnlyList<string> ?? items.ToList());
        var result = host.Edit(initialText);
        if (!result.Accepted)
            return false;

        List<string> edited = SetText(result.EditedText);
        items.Clear();
        foreach (string item in edited)
            items.Add(item);
        return true;
    }

    public static bool ShowFrmNGItemEdit(IList<string> items, IWin32Window? owner = null) =>
        ShowFrmNGItemEdit(items, new WinFormsNGItemEditDialogHost(owner));
}

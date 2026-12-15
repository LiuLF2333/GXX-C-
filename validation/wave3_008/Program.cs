using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.ClientHge;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        var image1 = new NpcImageResource("wil1");
        var image2 = new NpcImageResource("wil2");
        var host = new FakeHost(image1, image2);
        using var form = new TFrmNPCDeBug(host);

        Check(form.ClientSize == new Size(822, 400), "DFM client size");
        Check(form.Memo1.Size == new Size(561, 305) && form.Memo2.Size == new Size(241, 305), "DFM memo sizes");
        Check(form.SpinEdit1.Minimum == 0 && form.SpinEdit1.Value == 0, "spin edit defaults");

        form.Open();
        Check(form.ComboBox1.Items.Count == 2 && form.ComboBox1.SelectedIndex == 0, "Open repopulates image choices and selects first");
        form.Memo1.Text = "line1\r\nline2\n";
        form.SpinEdit1.Value = 42;
        form.Button1Click(form.Button1, EventArgs.Empty);
        Check(host.DialogMessage == "line1line2", "apply strips all CR/LF");
        Check(host.DialogId == 0 && host.DialogTitle == "???" && host.Compact && host.Modal, "dialog arguments");
        Check(ReferenceEquals(host.AppliedImage, image1) && host.AppliedIndex == 42, "image preview adapter");

        var label = new NpcLabelDebugControl
        {
            Caption = "hello", Hint = "tip", Left = 5, Top = 6, Command = "say",
            CaptionFont = new NpcFontInfo(new NpcRgb(255, 255, 255), "Arial", 12, NpcFontStyle.Bold)
        };
        Check(form.SerializeControl(label) == "<99999&TEXT:hello|tip:5:6{FBOLD:FSIZE=12:FNAME=Arial:}/say>", "label ID/font/command format");

        var button = new NpcButtonDebugControl
        {
            ControlId = 8, ButtonCaption = "PLAYIMGEX", Image = image2,
            StartImageIndex = 4, StopImageCount = 9, PlayImageTime = 50, AddData1 = 77,
            Left = 10, Top = 11, BlendMode = 2, Hint = "hint", PostText = "post", Command = "act"
        };
        Check(form.SerializeControl(button) == "<8&PLAYIMGEX:1:4:6:50:77:10:11:0:hint:post/act>", "PLAYIMGEX serialization");

        var input = new NpcInputEditDebugControl
        {
            ControlId = 9, IsNumber = true, Id = 4, Left = 1, Top = 2, Width = 30, Height = 12,
            Transparent = true, DrawBorder = false, Minimum = -10, Maximum = 100,
            ValidityTips = "valid", HintText = "enter", HintFontColor = new NpcRgb(1, 2, 3)
        };
        Check(form.SerializeControl(input) == "<9&INPUTNUM:4:1:2:30:12:-1:-1:1:-10:100:valid:enter:2>", "input field serialization");

        var root = new NpcLabelDebugControl { ControlId = 10, Caption = "root", Children = new NpcDebugControl[] { new NpcLabelDebugControl { ControlId = 11, Caption = "child1" }, new NpcLabelDebugControl { ControlId = 12, Caption = "child2" } } };
        host.SetControls(new NpcDebugControl[] { new NpcLabelDebugControl { ControlId = 20, Caption = "first" }, root });
        form.Button2Click(form.Button2, EventArgs.Empty);
        Check(form.Memo2.Lines.SequenceEqual(new[] { "<10&TEXT:root:0:0>", "<12&TEXT:child2:0:0>", "<11&TEXT:child1:0:0>", "<20&TEXT:first:0:0>" }), "recursive reverse-order export");

        Check(form.SerializeControl(new NpcProgressBoxDebugControl { ControlId = 1, ProgressTextColor = new NpcRgb(1, 0, 0) }).Contains(":2:0:0:", StringComparison.Ordinal), "legacy nearest-color fallback winner");
        form.Close();
        Console.WriteLine("NPCFormDeBug port checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class FakeHost : INpcFormDebugHost
    {
        public FakeHost(params NpcImageResource[] images)
        {
            EffectImages = images;
            DefaultColorTable = new NpcRgb[] { new(10, 10, 10), new(0, 0, 0), new(2, 2, 2) };
        }
        public IReadOnlyList<NpcImageResource> EffectImages { get; }
        public IReadOnlyList<NpcRgb> DefaultColorTable { get; }
        public bool OpenMerchantBigDialog => false;
        public IReadOnlyList<NpcDebugControl> MerchantControls { get; private set; } = Array.Empty<NpcDebugControl>();
        public int DialogId { get; private set; }
        public string DialogTitle { get; private set; } = string.Empty;
        public string DialogMessage { get; private set; } = string.Empty;
        public bool Compact { get; private set; }
        public bool Modal { get; private set; }
        public NpcImageResource? AppliedImage { get; private set; }
        public int AppliedIndex { get; private set; }
        public void SetControls(IReadOnlyList<NpcDebugControl> controls) => MerchantControls = controls;
        public void ShowMerchantDialog(int dialogId, string title, string message, bool compactMode, bool modal)
        {
            DialogId = dialogId;
            DialogTitle = title;
            DialogMessage = message;
            Compact = compactMode;
            Modal = modal;
        }
        public void ApplyMerchantImage(NpcImageResource image, int frameIndex) { AppliedImage = image; AppliedIndex = frameIndex; }
    }
}

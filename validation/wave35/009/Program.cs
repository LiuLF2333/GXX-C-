using System.Reflection;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine.Forms;

string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ViewSession.dfm"));
Match button = Regex.Match(dfm, @"object ButtonRefGrid: TButton(?<body>[\s\S]*?)\r?\n  end");
Match panel = Regex.Match(dfm, @"object PanelStatus: TPanel(?<body>[\s\S]*?)\r?\n  end");
Check(button.Success && button.Groups["body"].Value.Contains("TabOrder = 0", StringComparison.Ordinal) &&
      button.Groups["body"].Value.Contains("Caption = #21047#26032'(&R)'", StringComparison.Ordinal),
    "DFM defines the refresh button at tab order zero");
Check(panel.Success && panel.Groups["body"].Value.Contains("TabOrder = 1", StringComparison.Ordinal),
    "DFM defines the status panel at tab order one");

ApplicationConfiguration.Initialize();
using var form = new TfrmViewSession(new EmptySessions());
int buttonTabIndex = ReadTabIndex(form, "_refreshButton");
int panelTabIndex = ReadTabIndex(form, "_statusPanel");
Check(buttonTabIndex == 0 && panelTabIndex == 1,
    $"refresh button and status panel tab order should match DFM (actual {buttonTabIndex}, {panelTabIndex})");
Console.WriteLine("ViewSession tab-order parity checks passed.");

static int ReadTabIndex(TfrmViewSession form, string fieldName)
{
    object control = typeof(TfrmViewSession).GetField(fieldName,
        BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(form)
        ?? throw new InvalidOperationException($"Missing form control {fieldName}.");
    return control is Control winFormsControl
        ? winFormsControl.TabIndex
        : throw new InvalidOperationException($"{fieldName} is not a WinForms control.");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class EmptySessions : IViewSessionSource
{
    public void Lock() { }
    public void Unlock() { }
    public int Count => 0;
    public TSessInfo GetItem(int index) => throw new ArgumentOutOfRangeException(nameof(index));
}

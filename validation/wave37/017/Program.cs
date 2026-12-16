using System.Collections;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        string sourceRoot = AppContext.BaseDirectory;
        string pas = File.ReadAllText(Path.Combine(sourceRoot, "uFrmHeroMagicSetting.pas"));
        string dfm = File.ReadAllText(Path.Combine(sourceRoot, "uFrmHeroMagicSetting.dfm"));
        string spinEdit = File.ReadAllText(Path.Combine(sourceRoot, "SpinEditEx.pas"));

        Check(pas.Contains("MinValue := 0;\r\n          MaxValue := 0;", StringComparison.Ordinal) ||
              pas.Contains("MinValue := 0;\n          MaxValue := 0;", StringComparison.Ordinal),
            "Delphi configures UseRate with the 0/0 unrestricted spin range");
        Check(spinEdit.Contains("if (MaxValue <> MinValue) then", StringComparison.Ordinal) &&
              spinEdit.Contains("Text := IntToStr(CheckValue(Value))", StringComparison.Ordinal) &&
              spinEdit.Contains("Result := StrToIntDef(Text, 0)", StringComparison.Ordinal) &&
              spinEdit.Contains("if Length(Text) = 0 then\r\n    Value := MinValue", StringComparison.Ordinal),
            "SpinEditEx applies optional bounds and uses zero for empty or invalid text");
        Check(pas.Contains("for AttackTarget := Low(TMagicAttackTarget) to matMaster do", StringComparison.Ordinal) &&
              pas.Contains("for AttackTarget := Low(TMagicAttackTarget) to High(TMagicAttackTarget) do", StringComparison.Ordinal),
            "Delphi limits wizard targets through Master, while the other tabs include Partner");
        Check(dfm.Contains("ClientHeight = 620", StringComparison.Ordinal) &&
              dfm.Contains("ClientWidth = 912", StringComparison.Ordinal) &&
              dfm.Contains("Font.Name = 'Tahoma'", StringComparison.Ordinal) &&
              dfm.Contains("Font.Name = #23435#20307", StringComparison.Ordinal),
            "form and help-label fonts and client size are anchored to the DFM");

        var manager = new CustomHeroMagicManager(new MagicHost());
        HeroMagicDefinition warrior = Add(manager, UCustomHeroMagicType.WarriorAttack, 101, HeroMagicAttackTarget.Partner);
        HeroMagicDefinition wizard = Add(manager, UCustomHeroMagicType.WizardAttack, 102, HeroMagicAttackTarget.Enemy);
        HeroMagicDefinition taoist = Add(manager, UCustomHeroMagicType.TaoistAttack, 103, HeroMagicAttackTarget.Partner);
        var form = new uFrmHeroMagicSetting(new SettingHost(manager));
        try
        {
            Check(form.ClientSize == new Size(912, 620), "form client geometry matches the DFM");
            Check(form.Font.Name == "Tahoma" && Math.Abs(form.Font.Size - 8.25f) < 0.01,
                "form font matches the explicit DFM Tahoma setting");
            Check(form.MagicGrids.Count == 3 && form.MagicGrids.All(grid => grid.Rows.Count == 1),
                "manager rows are placed into the three DFM tabs by magic type");

            var saveButton = (Button)(typeof(uFrmHeroMagicSetting).GetField("_saveButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!);
            var help = (Label)(typeof(uFrmHeroMagicSetting).GetField("_help", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!);
            Check(saveButton.Bounds == new Rectangle(830, 5, 81, 27) && !saveButton.Enabled,
                "save-button position, size, and initial state match the DFM");
            Check(help.Location == new Point(4, 7) && help.Size == new Size(792, 26) &&
                  help.ForeColor == Color.Red && help.Font.Name == "宋体" && Math.Abs(help.Font.Size - 9.75f) < 0.01,
                "help-label geometry, color, and explicit DFM font are retained");
            Check(form.MagicGrids.All(grid => grid.ColumnHeadersHeight == 26 && grid.RowTemplate.Height == 22 &&
                  grid.Columns.Count == 8 && grid.Columns[1].Width == 100 && grid.Columns[2].Width == 80 &&
                  grid.Columns[3].Width == 60 && grid.Columns[4].Width == 60 && grid.Columns[7].Width == 60),
                "grid columns and default row/header dimensions match the common DFM properties");

            int[] warriorTargets = TargetValues(form.MagicGrids[0]);
            int[] wizardTargets = TargetValues(form.MagicGrids[1]);
            int[] taoistTargets = TargetValues(form.MagicGrids[2]);
            Check(warriorTargets.SequenceEqual([0, 1, 2, 3]), "warrior tab retains all target choices");
            Check(wizardTargets.SequenceEqual([0, 1, 2, 3]), "wizard grid displays existing target values even when its editor omits Partner");
            Check(taoistTargets.SequenceEqual([0, 1, 2, 3]), "taoist tab retains all target choices");
            Check(form.MagicGrids[0].Columns[6].AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill &&
                  form.MagicGrids[1].Columns[6].AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill &&
                  form.MagicGrids[2].Columns[6].AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill,
                "condition column expands into the available tab width");

            DataGridView wizardGrid = form.MagicGrids[1];
            MethodInfo setWizardTargets = typeof(uFrmHeroMagicSetting).GetMethod("SetWizardTargetEditChoices", BindingFlags.Static | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("Missing wizard target edit policy");
            setWizardTargets.Invoke(null, [wizardGrid, 0]);
            int[] wizardEditTargets = CellTargetValues(wizardGrid.Rows[0].Cells[5]);
            Check(wizardEditTargets.SequenceEqual([0, 1, 2]), "wizard editor offers Enemy, Self, and Master only");
            MethodInfo restoreTargets = typeof(uFrmHeroMagicSetting).GetMethod("RestoreTargetChoices", BindingFlags.Static | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("Missing target-choice restoration");
            restoreTargets.Invoke(null, [wizardGrid, 0]);
            Check(CellTargetValues(wizardGrid.Rows[0].Cells[5]).SequenceEqual([0, 1, 2, 3]),
                "ending wizard editing restores display support for the legacy Partner value");

            var rateParsing = new DataGridViewCellParsingEventArgs(0, 3, "-17", typeof(int), wizardGrid.DefaultCellStyle);
            InvokeProtected(wizardGrid, "OnCellParsing", rateParsing);
            Check(rateParsing.ParsingApplied && wizard.UseRate == -17 && wizard.IsChanged,
                "negative UseRate is parsed and marks the manager-owned record dirty");
            var rangeLowParsing = new DataGridViewCellParsingEventArgs(0, 4, "-1", typeof(int), wizardGrid.DefaultCellStyle);
            InvokeProtected(wizardGrid, "OnCellParsing", rangeLowParsing);
            Check(wizard.AttackRange == 0, "AttackRange below its minimum is clamped to zero");
            var rangeHighParsing = new DataGridViewCellParsingEventArgs(0, 4, "21", typeof(int), wizardGrid.DefaultCellStyle);
            InvokeProtected(wizardGrid, "OnCellParsing", rangeHighParsing);
            Check(wizard.AttackRange == 20, "AttackRange above its maximum is clamped to 20");
            var blankRangeParsing = new DataGridViewCellParsingEventArgs(0, 4, string.Empty, typeof(int), wizardGrid.DefaultCellStyle);
            InvokeProtected(wizardGrid, "OnCellParsing", blankRangeParsing);
            Check(wizard.AttackRange == 0, "empty AttackRange input becomes the zero minimum on exit");
            var invalidRateParsing = new DataGridViewCellParsingEventArgs(0, 3, "invalid", typeof(int), wizardGrid.DefaultCellStyle);
            InvokeProtected(wizardGrid, "OnCellParsing", invalidRateParsing);
            Check(wizard.UseRate == 0, "non-numeric spin text uses Delphi StrToIntDef's zero fallback");

            Check(warrior.MagicType == UCustomHeroMagicType.WarriorAttack && taoist.MagicType == UCustomHeroMagicType.TaoistAttack,
                "test fixtures preserve manager record identity and tab assignment");
        }
        finally
        {
            form.Dispose();
        }

        Console.WriteLine("Hero magic setting Delphi behavior and layout checks passed.");
    }

    private static HeroMagicDefinition Add(CustomHeroMagicManager manager, UCustomHeroMagicType type,
        int magicId, HeroMagicAttackTarget target)
    {
        HeroMagicDefinition magic = manager.Add();
        magic.MagicType = type;
        magic.MagicId = magicId;
        magic.IsCustomMagic = true;
        magic.AttackTarget = target;
        return magic;
    }

    private static int[] TargetValues(DataGridView grid)
    {
        var combo = (DataGridViewComboBoxColumn)grid.Columns[5];
        return TargetValues(combo.DataSource);
    }

    private static int[] CellTargetValues(DataGridViewCell cell) => TargetValues(((DataGridViewComboBoxCell)cell).DataSource);

    private static int[] TargetValues(object? dataSource)
    {
        return ((IEnumerable)dataSource!).Cast<object>()
            .Select(option => (int)(option.GetType().GetProperty("Value")!.GetValue(option)!)).ToArray();
    }

    private static void InvokeProtected(DataGridView grid, string methodName, EventArgs args)
    {
        MethodInfo method = typeof(DataGridView).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
            .FirstOrDefault(candidate => candidate.Name == methodName && candidate.GetParameters() is [{ ParameterType: var parameterType }] &&
                                         parameterType == args.GetType())
            ?? throw new InvalidOperationException($"Missing DataGridView.{methodName}");
        method.Invoke(grid, [args]);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

internal sealed class MagicHost : ICustomHeroMagicHost
{
    public string EnvironmentDirectory => string.Empty;
    public bool FileExists(string path) => false;
    public bool DirectoryExists(string path) => true;
    public void CreateDirectory(string path) { }
    public IHeroMagicIniFile OpenIni(string path) => throw new NotSupportedException();
    public bool IsCustomMagic(int magicId) => true;
    public bool HasCustomHeroMagic(int magicId) => true;
    public bool HasStandardHeroMagic(int magicId) => true;
}

internal sealed class SettingHost(CustomHeroMagicManager manager) : IHeroMagicSettingHost
{
    public CustomHeroMagicManager MagicManager { get; } = manager;
    public IReadOnlyList<HeroMagicCatalogEntry> GetMagicCatalog() =>
    [
        new(101, "Warrior", true, true, true),
        new(102, "Wizard", true, true, false),
        new(103, "Taoist", true, true, false)
    ];
    public bool ShowConditionEditor(UCustomHeroMagicUseCondition conditionCopy) => false;
}

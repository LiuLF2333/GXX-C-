using System.Text;
using System.Windows.Forms;
using System.Reflection;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    private const string Ascii25 = "ABCDEFGHIJKLMNOPQRSTUVWXY";

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        CheckSourceAnchors();
        CheckDelphiTrim();
        CheckShortStringCapacity();
        CheckDelphiStrToIntDef();
        CheckSpinEditControl();
        CheckFormIntegration();

        Console.WriteLine("Wave 38 / 015 GameCommand parity checks passed.");
    }

    private static void CheckSourceAnchors()
    {
        string pas = Read("GameCommand.pas");
        Check(pas.Contains("sCommand := Trim(edtUserCmdName.Text);", StringComparison.Ordinal) &&
              pas.Contains("sCommand := Trim(edtAdminCmdName.Text);", StringComparison.Ordinal) &&
              pas.Contains("sCommand := Trim(edtDebugCmdName.Text);", StringComparison.Ordinal),
            "Delphi trims all three command name editors with SysUtils.Trim");
        Check(pas.Contains("NodeData.GameCmd.sCmd := sCommand;", StringComparison.Ordinal) &&
              pas.Contains("NodeData.GameCmd.nPermissionMin := seAdminCmdPermission.Value;", StringComparison.Ordinal),
            "Delphi stores command names in ShortString fields and reads permission from TSpinEditEx.Value");

        string m2Share = Read("M2Share.pas");
        Check(m2Share.Contains("sCmd: string[25];", StringComparison.Ordinal),
            "TGameCmd.sCmd is declared string[25]");

        string spinEdit = Read("SpinEditEx.pas");
        Check(spinEdit.Contains("Result := StrToIntDef(Text, 0);", StringComparison.Ordinal) &&
              spinEdit.Contains("Text := IntToStr(CheckValue(Value));", StringComparison.Ordinal) &&
              spinEdit.Contains("if (MaxValue <> MinValue) then", StringComparison.Ordinal) &&
              spinEdit.Contains("if Length(Text) = 0 then", StringComparison.Ordinal),
            "TSpinEditEx parses raw Text through StrToIntDef and clamps only when bounds differ");

        string dfm = Read("GameCommand.dfm");
        Check(dfm.Contains("object seUserCmdPermission: TSpinEditEx", StringComparison.Ordinal) &&
              dfm.Contains("object seAdminCmdPermission: TSpinEditEx", StringComparison.Ordinal) &&
              dfm.Contains("object seDebugCmdPermission: TSpinEditEx", StringComparison.Ordinal) &&
              Count(dfm, "MaxValue = 10") == 3 &&
              Count(dfm, "MinValue = 0") == 3,
            "the three DFM spin editors retain 0..10 bounds");

        string port = Read("GameCommand.cs");
        Check(!port.Contains("GetACP", StringComparison.Ordinal) &&
              port.Contains("DllImport(\"kernel32.dll\", CharSet = CharSet.Unicode, ExactSpelling = true)", StringComparison.Ordinal) &&
              port.Contains("WideCharToMultiByte", StringComparison.Ordinal) &&
              port.Contains("Encoding.GetEncoding(0,", StringComparison.Ordinal),
            "the port resolves ACP through the registered provider and uses Win32 flags-zero best fit");
    }

    private static void CheckDelphiTrim()
    {
        string controls = new string(Enumerable.Range(0, 0x21).Select(value => (char)value).ToArray());
        Check(GameCommandTextPolicy.Trim(controls + "Command" + controls) == "Command",
            "Delphi Trim removes every UTF-16 unit from U+0000 through U+0020 at both ends");
        Check(GameCommandTextPolicy.Trim("\u00A0Command\u3000") == "\u00A0Command\u3000",
            "Delphi Trim preserves NBSP and ideographic space");
        Check(GameCommandTextPolicy.Trim("\u200BCommand\u200B") == "\u200BCommand\u200B",
            "Delphi Trim preserves non-whitespace format characters above U+0020");
        Check(GameCommandTextPolicy.Trim(null) == string.Empty &&
              GameCommandTextPolicy.Trim(controls) == string.Empty,
            "empty and control-only inputs trim to an empty string");
    }

    private static void CheckShortStringCapacity()
    {
        Encoding ansi936 = Encoding.GetEncoding(936,
            EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);
        Check(GameCommandTextPolicy.DefaultAnsiEncoding.CodePage == Encoding.GetEncoding(0).CodePage,
            "the default encoding is the Windows ACP supplied by Encoding.GetEncoding(0)");

        Check(GameCommandTextPolicy.FitShortString(Ascii25, ansi936) == Ascii25,
            "25 ASCII characters fit the 25-byte ShortString");
        Check(GameCommandTextPolicy.FitShortString(Ascii25 + "Z", ansi936) == Ascii25,
            "the 26th ASCII character is excluded before encoding");
        Check(new GameCommandSetting { Command = Ascii25 + "Z" }.Command == Ascii25,
            "GameCommandSetting.Command applies the 25-byte capacity");

        string twelveChinese = new string('汉', 12);
        string thirteenChinese = new string('汉', 13);
        Check(ansi936.GetByteCount(twelveChinese) == 24 &&
              GameCommandTextPolicy.FitShortString(twelveChinese, ansi936) == twelveChinese,
            "12 Chinese characters occupy 24 CP936 bytes and fit");
        string splitThirteen = GameCommandTextPolicy.FitShortString(thirteenChinese, ansi936);
        Check(splitThirteen == new string('汉', 12) + "?" &&
              ansi936.GetByteCount(splitThirteen) == 25,
            "13 Chinese characters convert to 26 CP936 bytes and are cut at byte 25");

        Encoding strict1252 = Encoding.GetEncoding(1252,
            EncoderFallback.ExceptionFallback,
            DecoderFallback.ReplacementFallback);
        Check(GameCommandTextPolicy.FitShortString(Ascii25 + "\u03A9", strict1252) == Ascii25,
            "an unmappable 26th UTF-16 character is never passed to a strict encoder");
        Check(GameCommandTextPolicy.FitShortString(Ascii25 + new string('\u03A9', 1_000_000), strict1252) == Ascii25,
            "a large unmappable tail is excluded before conversion");

        bool threwAtTwentyFifth = false;
        try
        {
            _ = GameCommandTextPolicy.FitShortString(new string('A', 24) + "\u03A9", strict1252);
        }
        catch (EncoderFallbackException)
        {
            threwAtTwentyFifth = true;
        }
        Check(threwAtTwentyFifth, "an unmappable 25th character is still encoded");

        if (GameCommandTextPolicy.DefaultAnsiEncoding.CodePage == 936)
        {
            Check(new GameCommandSetting { Command = "A\u00A6B" }.Command == "A|B",
                "default CP936 conversion uses Windows best fit for U+00A6");
        }
        else if (GameCommandTextPolicy.DefaultAnsiEncoding.CodePage == 1252)
        {
            Check(new GameCommandSetting { Command = "A\u03A9B" }.Command == "AOB",
                "default CP1252 conversion uses Windows best fit for U+03A9");
        }
    }

    private static void CheckDelphiStrToIntDef()
    {
        Check(GameCommandTextPolicy.StrToIntDef("12", -1) == 12 &&
              GameCommandTextPolicy.StrToIntDef("  +12", -1) == 12 &&
              GameCommandTextPolicy.StrToIntDef("  -12", -1) == -12 &&
              GameCommandTextPolicy.StrToIntDef("-2147483648", -1) == int.MinValue &&
              GameCommandTextPolicy.StrToIntDef("2147483647", -1) == int.MaxValue,
            "decimal parsing matches StrToIntDef leading ASCII spaces, sign, and Int32 limits");

        Check(GameCommandTextPolicy.StrToIntDef("$A", -1) == 10 &&
              GameCommandTextPolicy.StrToIntDef("+$A", -1) == 10 &&
              GameCommandTextPolicy.StrToIntDef("-$A", -1) == -10 &&
              GameCommandTextPolicy.StrToIntDef("0x10", -1) == 16 &&
              GameCommandTextPolicy.StrToIntDef("0X10", -1) == 16 &&
              GameCommandTextPolicy.StrToIntDef("x10", -1) == 16 &&
              GameCommandTextPolicy.StrToIntDef("X10", -1) == 16,
            "all Delphi hex prefixes accept optional signs");

        Check(GameCommandTextPolicy.StrToIntDef("$FFFFFFFF", 0) == -1 &&
              GameCommandTextPolicy.StrToIntDef("-$FFFFFFFF", 0) == 1 &&
              GameCommandTextPolicy.StrToIntDef("+$80000000", 0) == int.MinValue &&
              GameCommandTextPolicy.StrToIntDef("-$80000000", 0) == int.MinValue,
            "hex parsing preserves 32-bit bit patterns and unchecked negation");
        Check(GameCommandTextPolicy.StrToIntDef("12\0ignored", -1) == 12 &&
              GameCommandTextPolicy.StrToIntDef("-$10\0tail", -1) == -16 &&
              GameCommandTextPolicy.StrToIntDef("0x2A\0tail", -1) == 42,
            "NUL after at least one digit terminates StrToIntDef successfully");

        string[] invalid =
        [
            "", " ", "+", "-", "-+1", "+-1", "+ $1", "2147483648", "-2147483649",
            "12 ", "\t12", "\v12", "\u00A012", "\0" + "12", "+\0" + "12",
            "$\0" + "10", "12abc", "1.0", "$", "x", "0x", "$G", "0x10 ", "$100000000"
        ];
        foreach (string input in invalid)
        {
            Check(GameCommandTextPolicy.StrToIntDef(input, -7) == -7,
                $"invalid StrToIntDef input falls back: {Escape(input)}");
        }
    }

    private static void CheckSpinEditControl()
    {
        var spin = new GameCommandSpinEdit();
        Check(spin.Minimum == 0 && spin.Maximum == 10 && spin.GetDelphiValue() == 10 && spin.Text == "10",
            "the spin control starts at the DFM's 0..10 range and value 10");

        spin.Text = "$A";
        Check(spin.Text == "$A" && spin.GetDelphiValue() == 10,
            "raw Delphi hex edit text is retained and read through StrToIntDef");
        spin.Text = "0x10";
        Check(spin.GetDelphiValue() == 16,
            "TSpinEditEx.GetValue reads unclamped StrToIntDef before the edit loses focus");
        spin.CommitEditText();
        Check(spin.Text == "10" && spin.GetDelphiValue() == 10,
            "exit clamping rewrites an out-of-range value");

        spin.Text = "-5";
        spin.CommitEditText();
        Check(spin.Text == "0" && spin.GetDelphiValue() == 0,
            "exit clamping maps a negative value to the minimum");
        spin.Text = "12abc";
        spin.CommitEditText();
        Check(spin.Text == "12abc" && spin.GetDelphiValue() == 0,
            "CheckValue(0) equals 0, so malformed non-empty text remains until apply");

        spin.Text = "  +5";
        spin.UpButton();
        Check(spin.Text == "6" && spin.GetDelphiValue() == 6,
            "UpButton uses StrToIntDef(Text, 0) plus increment");
        spin.Text = "abc";
        spin.DownButton();
        Check(spin.Text == "0" && spin.GetDelphiValue() == 0,
            "DownButton clamps a fallback-zero decrement to the minimum");
        spin.Text = "15";
        spin.DownButton();
        Check(spin.Text == "10" && spin.GetDelphiValue() == 10,
            "DownButton clamps 14 back to the maximum");
    }

    private static void CheckFormIntegration()
    {
        var settings = new GameCommandSetting { Command = "KICK", PermissionMin = 4, PermissionMax = 10 };
        var host = new TestHost(settings);
        using var form = new GameCommandForm(host);

        TabControl tabs = form.Controls.OfType<TabControl>().Single();
        TabPage adminPage = tabs.TabPages.Cast<TabPage>().Single(page => page.Text == "管理员命令");
        tabs.SelectedTab = adminPage;
        form.Show();
        Application.DoEvents();

        DataGridView grid = adminPage.Controls.OfType<DataGridView>().Single();
        Panel editor = adminPage.Controls.OfType<Panel>().Single();
        TextBox name = editor.Controls.OfType<TextBox>().Single();
        NumericUpDown permission = editor.Controls.OfType<NumericUpDown>().Single();
        Label formatLabel = editor.Controls.OfType<Label>().Single(label => label.Left == 64 && label.Top == 57);
        Button apply = editor.Controls.OfType<Button>().Single(button => button.Text == "确定(&O)");
        DataGridViewRow kick = grid.Rows.Cast<DataGridViewRow>()
            .Single(row => row.Tag is GameCommandRow { Field: "KICK" });
        grid.ClearSelection();
        grid.CurrentCell = kick.Cells["Command"];
        Application.DoEvents();

        name.Text = "HexPermission";
        permission.Text = "$A";
        Check(apply.Enabled, "raw permission text changes enable apply like TSpinEditEx.OnChange");
        apply.PerformClick();
        Check(settings.Command == "HexPermission" && settings.PermissionMin == 10,
            "apply reads $A through StrToIntDef");

        name.Text = "ClampedPermission";
        permission.Text = "0x10";
        apply.PerformClick();
        Check(settings.PermissionMin == 10 && permission.Text == "10",
            "apply commits TSpinEditEx exit clamping before reading Value");

        name.Text = "PlusPermission";
        permission.Text = "+5";
        apply.PerformClick();
        Check(settings.PermissionMin == 5, "apply accepts a leading plus sign");

        name.Text = "MalformedPermission";
        permission.Text = "12abc";
        apply.PerformClick();
        Check(settings.PermissionMin == 0, "apply rejects trailing characters instead of decimal-prefix parsing");

        name.Text = "EmptyPermission";
        permission.Text = string.Empty;
        apply.PerformClick();
        Check(settings.PermissionMin == 0 && permission.Text == "0",
            "CMExit maps an empty edit to MinValue");

        Encoding defaultEncoding = GameCommandTextPolicy.DefaultAnsiEncoding;
        if (defaultEncoding.GetString(defaultEncoding.GetBytes("\u3000")) == "\u3000")
        {
            name.Text = "\u3000TrimOnly\u3000";
            apply.PerformClick();
            Check(settings.Command == "\u3000TrimOnly\u3000",
                "form apply uses Delphi Trim and preserves ideographic spaces");
        }

        DataGridViewRow gm = grid.Rows.Cast<DataGridViewRow>()
            .Single(row => row.Tag is GameCommandRow { Field: "GAMEMASTER" });
        grid.CurrentCell = null;
        Application.DoEvents();
        grid.CurrentCell = gm.Cells["Command"];
        gm.Selected = true;
        Application.DoEvents();
        MethodInfo setEditor = typeof(GameCommandForm).GetMethod(
            "SetEditor", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("FAILED: GameCommandForm.SetEditor was not found");
        setEditor.Invoke(form, new object?[]
        {
            "Admin", gm.Tag, host.Commands["GAMEMASTER"]
        });
        Check(grid.CurrentRow?.Tag is GameCommandRow { Field: "GAMEMASTER" },
            "the GAMEMASTER row is current before applying the trailing-separator fixture");
        Check(formatLabel.Text == "GM ",
            "the editor format label preserves Delphi's separator even with an empty parameter list");
        name.Text = "GM2";
        apply.PerformClick();
        Check((string?)gm.Cells["Format"].Value == "@GM2 ",
            "applying a command preserves the trailing separator in the format column");

        form.Close();
    }

    private static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

    private static int Count(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }

    private static string Escape(string value) =>
        value.Replace("\0", "\\0", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal)
            .Replace("\v", "\\v", StringComparison.Ordinal);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }
}

internal sealed class TestHost(GameCommandSetting kick) : IGameCommandHost
{
    public IDictionary<string, GameCommandSetting> Commands { get; } = new Dictionary<string, GameCommandSetting>
    {
        ["KICK"] = kick,
        ["GAMEMASTER"] = new GameCommandSetting { Command = "GM", PermissionMin = 1, PermissionMax = 10 }
    };

    public IGameCommandSettingsStore Configuration { get; } = new TestSettingsStore();
}

internal sealed class TestSettingsStore : IGameCommandSettingsStore
{
    public void WriteString(string section, string key, string value) { }
    public void WriteInteger(string section, string key, int value) { }
}

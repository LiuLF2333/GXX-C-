using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ValidateManifestAndDelphiEvidence();
        ValidateClientConfigComparisons();
        ValidateMissionPageOpen();
        ValidateMonsterGenerationScan();
        ValidateMerchantListAndSave();
        ValidateConfirmReplaceDialog();
        Console.WriteLine("Wave13 manifest task 044 checks passed.");
    }

    private static void ValidateManifestAndDelphiEvidence()
    {
        using var json = JsonDocument.Parse(Read("audit-assignments.json"));
        JsonElement task = json.RootElement.GetProperty("tasks").EnumerateArray()
            .Single(item => item.GetProperty("id").GetString() == "044");
        var expected = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["M2Engine\\Forms\\ConfigClient.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\ConfigClient.cs",
            ["M2Engine\\Forms\\ConfigMerchant.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\ConfigMerchant.cs",
            ["M2Engine\\Forms\\ConfigMissionNpcPage.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\ConfigMissionNpcPage.cs",
            ["M2Engine\\Forms\\ConfigMonGen.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\ConfigMonGen.cs",
            ["M2Engine\\Forms\\dlgConfirmReplace.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\dlgConfirmReplace.cs"
        };
        JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
        Check(files.Length == expected.Count, "task 044 has exactly five source assignments");
        foreach (JsonElement file in files)
        {
            string source = file.GetProperty("source").GetString()!;
            Check(expected.TryGetValue(source, out string? candidate), $"expected Delphi source is assigned: {source}");
            string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
                .Select(value => value.GetString()!).ToArray();
            Check(candidates.SequenceEqual([candidate]), $"candidate mapping is exact for {source}");
            string sourceCopy = source.EndsWith("dlgConfirmReplace.pas", StringComparison.Ordinal)
                ? "DelphiConfirmReplace.pas"
                : "Delphi" + Path.GetFileNameWithoutExtension(source) + ".pas";
            Check(File.Exists(Path.Combine(AppContext.BaseDirectory, sourceCopy)),
                $"source copy exists for {source}");
            Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(candidate!))),
                $"staged candidate exists for {source}");
        }

        string clientSource = Read("DelphiConfigClient.pas");
        Check(clientSource.Contains("CompareText(ListBoxClientItemName.Items.Strings[I], sItemName) = 0", StringComparison.Ordinal) &&
              clientSource.Contains("CompareText(pTClientCmd(g_SpecialCmdList.Items[I]).sCmd, sCmd) = 0", StringComparison.Ordinal),
            "client item and command duplicates use Delphi CompareText");

        string missionSource = Read("DelphiConfigMissionNpcPage.pas");
        Check(ContainsInOrder(missionSource, "procedure TFrmMissionNpcPageEditDlg.Open;", "ListBoxMissionPageCaptionList.Items.AddStrings(g_MissionPageCaptionList);", "ShowModal();") &&
              missionSource.Contains("if GetMissionPageCaption(sCaption) then", StringComparison.Ordinal),
            "mission-page Open appends persisted rows and Add checks the persisted caption list");
        string shareSource = Read("DelphiM2Share.pas");
        Check(ContainsInOrder(shareSource, "function GetMissionPageCaption(const sCaption: string): Boolean;", "CompareText(sCaption, g_MissionPageCaptionList.Strings[i]) = 0"),
            "persisted mission-page duplicate lookup is case-insensitive");

        string monGenSource = Read("DelphiConfigMonGen.pas");
        Check(ContainsInOrder(monGenSource, "if g_MultiThreadRun then", "UserEngine.m_MonGenList.LockR(14);", "try", "for I := 0 to UserEngine.m_MonGenList.Count - 1 do", "finally", "UserEngine.m_MonGenList.UnLockR;", "Self.ShowModal;"),
            "monster-generation scan preserves lock reason, protected scan, finally unlock, and modal order");
        Check(monGenSource.Contains("MonGen.sMapName + '(' + IntToStr(MonGen.nX) + ':' + IntToStr(MonGen.nY) + ')' + ' - ' + MonGen.sMonName", StringComparison.Ordinal) &&
              monGenSource.Contains("Clipboard.AsText := ListBoxMonGen.Items[ListBoxMonGen.ItemIndex]", StringComparison.Ordinal),
            "monster-generation rows preserve the displayed text and clipboard behavior");

        string merchantSource = Read("DelphiConfigMerchant.pas");
        Check(merchantSource.Contains("if (Merchant.m_sMapName = '0') and (Merchant.m_nCurrX = 0) and (Merchant.m_nCurrY = 0) then", StringComparison.Ordinal) &&
              merchantSource.Contains("if Merchant.m_sMapName = '0' then", StringComparison.Ordinal) &&
              merchantSource.Contains("LockR(13)", StringComparison.Ordinal) && merchantSource.Contains("LockR(11)", StringComparison.Ordinal),
            "merchant list and save retain their distinct source filters and lock reasons");
        Check(merchantSource.Contains("StringReplace(Script, '\\', '/', [rfReplaceAll])", StringComparison.Ordinal) &&
              merchantSource.Contains("MemoScript.Lines.Add(LineText)", StringComparison.Ordinal),
            "merchant persistence and script loading retain source operations");

        string replaceSource = Read("DelphiConfirmReplace.pas");
        string replaceDfm = Read("DelphiConfirmReplace.dfm");
        Check(replaceSource.Contains("Format(SAskReplaceText, [AReplaceText])", StringComparison.Ordinal) &&
              replaceSource.Contains("MulDiv(nH, 2, 3)", StringComparison.Ordinal) &&
              replaceSource.Contains("Y2 := Y1 - Height - 4", StringComparison.Ordinal),
            "confirm-replace prompt and editor-relative vertical placement follow Delphi");
        Check(replaceDfm.Contains("ModalResult = 6", StringComparison.Ordinal) &&
              replaceDfm.Contains("ModalResult = 7", StringComparison.Ordinal) &&
              replaceDfm.Contains("ModalResult = 2", StringComparison.Ordinal) &&
              replaceDfm.Contains("ModalResult = 14", StringComparison.Ordinal),
            "confirm-replace buttons retain mrYes, mrNo, mrCancel, and mrAll values");
    }

    private static void ValidateClientConfigComparisons()
    {
        var editor = new ConfigClientEditor(new ConfigClientHost
        {
            ItemNames = ["Potion"],
            Commands = [new ConfigClientSpecialCommand("caption", "@shop")]
        });
        editor.Open();
        Check(editor.AddClientItemName("pOTION") == ConfigClientEditResult.DuplicateName,
            "item-name duplicate comparison is case-insensitive");
        Check(editor.AddSpecialCommand("next", "@SHOP") == ConfigClientEditResult.DuplicateCommand,
            "command duplicate comparison is case-insensitive");
    }

    private static void ValidateMissionPageOpen()
    {
        var host = new MissionPageHost { Captions = ["第一", "第二"] };
        var state = new MissionNpcPageEditorState(host);
        state.Open();
        state.Select(0);
        state.Open();
        Check(state.Captions.SequenceEqual(["第一", "第二", "第一", "第二"]),
            "mission-page Open appends current persisted captions");
        Check(state.SelectedIndex == 0 && state.DeleteEnabled,
            "mission-page Open leaves existing selection state alone, as the source handler does");
        state.EditText = "  ";
        Check(state.Add() == false && host.Errors.Count == 1,
            "blank mission-page addition remains rejected");
    }

    private static void ValidateMonsterGenerationScan()
    {
        var host = new MonGenHost { Rows = [new("比奇", 12, 34, "祖玛卫士")], Locked = true };
        using var form = new TFrmConfigMonGen(host);
        form.Open();
        Check(host.LockReason == 14 && host.LockCalls == 1 && host.UnlockCalls == 1 && host.SnapshotWasLocked,
            "monster rows are copied while holding the source read lock");
        Check(host.ModalCalls == 1 && form.ListBoxMonGen.Items[0]!.ToString() == "比奇(12:34) - 祖玛卫士",
            "monster row formatting and modal call match source");
        form.ListBoxMonGen.SelectedIndex = 0;
        typeof(TFrmConfigMonGen).GetMethod("ListBoxMonGenDblClick", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(form, [form.ListBoxMonGen, EventArgs.Empty]);
        Check(host.Clipboard == "比奇(12:34) - 祖玛卫士", "double-click copies selected displayed text");
    }

    private static void ValidateMerchantListAndSave()
    {
        string temp = Path.Combine(Path.GetTempPath(), "manifest044-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var host = new MerchantHost
            {
                EnvironmentDirectory = temp,
                Merchants =
                [
                    new Merchant { MapName = "0", X = 0, Y = 0, ScriptName = "omitted" },
                    new Merchant { MapName = "0", X = 1, Y = 2, ScriptName = "zero-map-but-positioned" },
                    new Merchant { MapName = "town", X = 12, Y = 34, ScriptName = "folder\\merchant", DisplayName = "Vendor", Direction = 5, Appearance = 1234, IsCastle = true, CanMove = true, MoveTime = 67 }
                ]
            };
            using var form = new ConfigMerchantForm(host);
            typeof(ConfigMerchantForm).GetMethod("RefreshMerchantList", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(form, null);
            var list = (ListBox)typeof(ConfigMerchantForm).GetField("_merchantList", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;
            Check(host.LockReasons.SequenceEqual([13]) && list.Items.Count == 2,
                "merchant list uses reason 13 and skips only map 0 at 0,0");

            typeof(ConfigMerchantForm).GetMethod("SaveMerchantList", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(form, null);
            Check(host.LockReasons.SequenceEqual([13, 11]), "merchant persistence uses source reason 11");
            string[] rows = File.ReadAllLines(Path.Combine(temp, "Merchant.txt"), host.TextEncoding);
            Check(rows.Length == 1 && rows[0].Split('\t').SequenceEqual(
                ["folder/merchant", "town", "12", "34", "Vendor", "5", "1234", "1", "1", "67"]),
                "Merchant.txt retains the source map filter, slash conversion, and tab field order");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static void ValidateConfirmReplaceDialog()
    {
        Check(ConfirmReplaceDialogLogic.FormatPrompt("词") == "是否要对 \"词\" 进行替换?",
            "confirm-replace prompt formatting");
        Rectangle bounds = ConfirmReplaceDialogLogic.CalculateBounds(new Rectangle(100, 50, 200, 300), 180, 190, 300, new Size(328, 98));
        Check(bounds == new Rectangle(36, 88, 328, 98), "confirm-replace centered placement and lower-half vertical branch");

        using var dialog = new ConfirmReplaceDialog("text");
        var buttons = dialog.Controls.OfType<Button>().ToDictionary(button => button.Text, StringComparer.Ordinal);
        Check(dialog.AcceptButton == buttons["&Yes"] && dialog.CancelButton == buttons["Cancel"],
            "confirm-replace default and cancel buttons match DFM");
        ClickChoice(dialog, ConfirmReplaceChoice.Yes);
        ClickChoice(dialog, ConfirmReplaceChoice.No);
        ClickChoice(dialog, ConfirmReplaceChoice.Cancel);
        ClickChoice(dialog, ConfirmReplaceChoice.YesToAll);
    }

    private static void ClickChoice(ConfirmReplaceDialog dialog, ConfirmReplaceChoice expected)
    {
        typeof(ConfirmReplaceDialog).GetMethod("SelectChoice", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(dialog, [expected]);
        Check(dialog.Choice == expected, $"confirm-replace button returns {expected}");
        Check(dialog.DialogResult == (expected == ConfirmReplaceChoice.Cancel ? DialogResult.Cancel : DialogResult.OK),
            $"confirm-replace button closes with WinForms modal result for {expected}");
    }

    private static bool ContainsInOrder(string text, params string[] fragments)
    {
        int offset = 0;
        foreach (string fragment in fragments)
        {
            int found = text.IndexOf(fragment, offset, StringComparison.Ordinal);
            if (found < 0) return false;
            offset = found + fragment.Length;
        }
        return true;
    }

    private static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private sealed class ConfigClientHost : IConfigClientHost
    {
        public IReadOnlyList<string> ItemNames { get; init; } = [];
        public IReadOnlyList<ConfigClientSpecialCommand> Commands { get; init; } = [];
        public void RefreshClientConfigControls() { }
        public bool ConfirmDiscardChanges() => true;
        public void ShowModal() { }
        public void SetLiveConfigValue(string fieldName, object value) { }
        public IReadOnlyList<string> ReadClientItemNames() => ItemNames;
        public void SaveClientItemNames(IReadOnlyList<string> names) { }
        public IReadOnlyList<ConfigClientSpecialCommand> ReadSpecialCommands() => Commands;
        public void SaveSpecialCommands(IReadOnlyList<ConfigClientSpecialCommand> commands) { }
        public IReadOnlyList<int> ReadBrightnessConfig() => [];
        public void WriteBool(string section, string key, bool value) { }
        public void WriteString(string section, string key, string value) { }
        public void WriteInteger(string section, string key, int value) { }
        public void SendServerConfig() { }
        public void SendSpecialCommandList() { }
    }

    private sealed class MissionPageHost : IMissionNpcPageHost
    {
        public IReadOnlyList<string> Captions { get; init; } = [];
        public List<string> Errors { get; } = [];
        public IReadOnlyList<string> GetMissionPageCaptions() => Captions;
        public bool ContainsMissionPageCaption(string caption) => false;
        public void SaveMissionPageCaptions(IReadOnlyList<string> captions) { }
        public void SendMissionNpc() { }
        public void ShowError(string message, string title) => Errors.Add(message);
        public DialogResult ShowModal(IWin32Window? owner, Form dialog) => DialogResult.Cancel;
    }

    private sealed class MonGenHost : IConfigMonGenHost
    {
        public IReadOnlyList<MonGenDisplayInfo> Rows { get; init; } = [];
        public bool Locked { get; set; }
        public bool SnapshotWasLocked { get; private set; }
        public int LockReason { get; private set; }
        public int LockCalls { get; private set; }
        public int UnlockCalls { get; private set; }
        public int ModalCalls { get; private set; }
        public string? Clipboard { get; private set; }
        public bool MultiThreadRun => true;
        public void LockRead(int reason) { LockReason = reason; LockCalls++; Locked = true; }
        public IReadOnlyList<MonGenDisplayInfo> GetMonGenItems() { SnapshotWasLocked = Locked; return Rows; }
        public void UnlockRead() { UnlockCalls++; Locked = false; }
        public void SetClipboardText(string text) => Clipboard = text;
        public DialogResult ShowModal(Form form) { ModalCalls++; return DialogResult.OK; }
    }

    private sealed class MerchantHost : IMerchantConfigHost
    {
        public IReadOnlyList<IMerchantConfigTarget> Merchants { get; init; } = [];
        public string EnvironmentDirectory { get; init; } = string.Empty;
        public Encoding TextEncoding { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        public List<int> LockReasons { get; } = [];
        public IDisposable AcquireMerchantReadLock(int reason) { LockReasons.Add(reason); return NoopDisposable.Instance; }
        public bool ConfirmClearTemporaryData(IWin32Window owner) => false;
    }

    private sealed class Merchant : IMerchantConfigTarget
    {
        public string ScriptName { get; set; } = "merchant";
        public string MapName { get; set; } = string.Empty;
        public string MapDescription => string.Empty;
        public int X { get; set; }
        public int Y { get; set; }
        public string DisplayName { get; set; } = "Merchant";
        public int Direction { get; set; }
        public int Appearance { get; set; }
        public bool IsCastle { get; set; }
        public bool CanMove { get; set; }
        public uint MoveTime { get; set; }
        public bool DenyRefreshStatus { get; set; }
        public bool Buy { get; set; }
        public bool Sell { get; set; }
        public bool MakeDrug { get; set; }
        public bool Storage { get; set; }
        public bool GetBack { get; set; }
        public bool UpgradeNow { get; set; }
        public bool GetBackupNow { get; set; }
        public bool Repair { get; set; }
        public bool SuperRepair { get; set; }
        public bool SendMessage { get; set; }
        public bool CreateHero { get; set; }
        public bool BuyHero { get; set; }
        public bool ArmRemoveStone { get; set; }
        public int PriceRate { get; set; }
        public IList<int> ItemTypes { get; } = new List<int>();
        public void ClearTemporaryData() { }
        public void ClearScript() { }
        public void LoadNpcScript() { }
    }

    private sealed class NoopDisposable : IDisposable
    {
        public static NoopDisposable Instance { get; } = new();
        public void Dispose() { }
    }
}

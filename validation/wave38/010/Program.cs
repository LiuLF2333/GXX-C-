using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    private const string BasicTab = "\u57FA\u672C\u8BBE\u7F6E";
    private const string ExperienceTab = "\u5347\u7EA7\u7ECF\u9A8C";
    private const string SettingsTab = "\u53C2\u6570\u8BBE\u7F6E";
    private const string PetSettingsTab = "\u5BA0\u7269\u53C2\u6570";
    private const string ErrorCaption = "\u9519\u8BEF\u4FE1\u606F";
    private const string ConfirmCaption = "\u786E\u8BA4\u4FE1\u606F";
    private const string DefaultSuffix = "\u7684\u5BA0\u7269";

    [STAThread]
    private static int Main()
    {
        ApplicationConfiguration.Initialize();
        var failures = new List<string>();
        void Fail(string message) => failures.Add(message);

        string pas = ReadOutputText("uFrmMainGamePets.pas");
        string dfm = ReadOutputText("uFrmMainGamePets.dfm");
        string csharp = ReadOutputText("uFrmMainGamePets.cs");

        CheckSourceAnchors(pas, dfm, csharp, Fail);
        CheckTabProjection(Fail);
        CheckPetDefaultsAndBounds(Fail);
        CheckCrudDirtyState(Fail);
        CheckExperienceSaveStateAcrossReopen(Fail);
        CheckDuplicateNameComparison(Fail);
        CheckExperienceParsing(Fail);
        CheckExperienceCancelSelection(Fail);
        CheckSuffixTrim(Fail);

        if (failures.Count == 0)
        {
            Console.WriteLine("Wave 38 / 010 GamePetEditor parity checks passed.");
            return 0;
        }

        Console.Error.WriteLine($"Wave 38 / 010 confirmed {failures.Count} parity discrepancy(s):");
        foreach (string failure in failures)
            Console.Error.WriteLine(" - " + failure);
        return 1;
    }

    private static void CheckSourceAnchors(
        string pas, string dfm, string csharp, Action<string> fail)
    {
        Require(pas.Contains("pgcMain.ActivePageIndex := 0;", StringComparison.Ordinal),
            "Delphi DoOpen resets the active page to index zero", fail);
        Require(dfm.Contains("Caption = #22522#26412#35774#32622", StringComparison.Ordinal) &&
                dfm.Contains("Caption = #21319#32423#32463#39564", StringComparison.Ordinal) &&
                dfm.Contains("Caption = #21442#25968#35774#32622", StringComparison.Ordinal),
            "DFM defines the expected page captions", fail);
        Require(dfm.Contains("Value = 2", StringComparison.Ordinal) &&
                dfm.Contains("Value = 50", StringComparison.Ordinal),
            "DFM supplies pet level-difference and HP-scale defaults", fail);
        Require(CountOccurrences(dfm, "MaxValue = 2100000000") == 4,
            "DFM defines four 2,100,000,000 numeric upper bounds", fail);

        string addPet = MethodSlice(pas, "procedure TFrmGamePets.btnAddPetClick", "procedure TFrmGamePets.btnDelPetClick");
        string editPet = MethodSlice(pas, "procedure TFrmGamePets.btnEditPetClick", "procedure TFrmGamePets.RefreshGamePetConfigList");
        string deletePet = MethodSlice(pas, "procedure TFrmGamePets.btnDelPetClick", "procedure TFrmGamePets.btnSavePetClick");
        string doOpen = MethodSlice(pas, "procedure TFrmGamePets.DoOpen", "procedure TFrmGamePets.lstGamePetsClick");
        string stagedDoOpen = MethodSlice(csharp, "public DialogResult DoOpen", "private void BuildUi");
        Require(addPet.Contains("lstGamePets.Items.IndexOf(S) >= 0", StringComparison.Ordinal),
            "Delphi checks duplicate pet names through TStrings.IndexOf", fail);
        Require(addPet.Contains("btnSavePet.Enabled := True;", StringComparison.Ordinal) &&
                !addPet.Contains("btnSavePetParams.Enabled", StringComparison.Ordinal),
            "Delphi AddPet enables only the pet save button", fail);
        Require(editPet.Contains("btnSavePet.Enabled := True;", StringComparison.Ordinal) &&
                !editPet.Contains("btnSavePetParams.Enabled", StringComparison.Ordinal),
            "Delphi EditPet enables only the pet save button", fail);
        Require(!deletePet.Contains("btnSavePet.Enabled", StringComparison.Ordinal) &&
                !deletePet.Contains("btnSavePetParams.Enabled", StringComparison.Ordinal),
            "Delphi DeletePet does not enable either save button", fail);
        Require(doOpen.Contains("btnSavePet.Enabled := False;", StringComparison.Ordinal) &&
                doOpen.Contains("btnSavePetParams.Enabled := False;", StringComparison.Ordinal) &&
                !doOpen.Contains("btnSaveExp.Enabled", StringComparison.Ordinal) &&
                !stagedDoOpen.Contains("saveExperienceButton.Enabled", StringComparison.Ordinal),
            "DoOpen resets only pet and parameter save buttons, leaving the experience save state untouched", fail);
        Require(pas.Contains("dwExp := StrToInt64Def(GridLevelExp.Cells[1, I], 0);", StringComparison.Ordinal),
            "Delphi experience cells use StrToInt64Def", fail);
        Require(pas.Contains("g_Config.sPetSuffixName := Trim(edtPetSuffixName.Text);", StringComparison.Ordinal),
            "Delphi uses SysUtils.Trim for the pet suffix", fail);
        Require(pas.Contains("for I := Low(g_Config.dwPetNeedExps) to High(g_Config.dwPetNeedExps) do", StringComparison.Ordinal),
            "Delphi writes Level1 through Level1000 when saving experience", fail);
        Require(pas.Contains("= IDNO then", StringComparison.Ordinal) &&
                MethodSlice(pas, "procedure TFrmGamePets.cbbLevelExpClick", "procedure TFrmGamePets.GridLevelExpSetEditText")
                    .Contains("Exit;\n  end;", StringComparison.Ordinal),
            "Delphi leaves the selected experience scheme in place when confirmation is declined", fail);
        Require(csharp.Contains("TryParseDelphiInt64", StringComparison.Ordinal),
            "staged C# parses experience cells with StrToInt64Def-compatible semantics", fail);
    }

    private static void CheckTabProjection(Action<string> fail)
    {
        using var form = new GamePetEditorForm(new PetHost());
        TabControl tabs = form.Controls.OfType<TabControl>().Single();
        string[] actualTitles = tabs.TabPages.Cast<TabPage>().Select(page => page.Text).ToArray();
        string[] expectedTitles = [BasicTab, ExperienceTab, SettingsTab];
        if (!actualTitles.SequenceEqual(expectedTitles, StringComparer.Ordinal))
        {
            fail($"DFM tab projection: expected [{string.Join(", ", expectedTitles.Select(Escape))}], " +
                 $"got [{string.Join(", ", actualTitles.Select(Escape))}].");
        }

        Dictionary<string, Control> fields = GetFields(form);
        TabPage? fixedExperiencePage = FindAncestor<TabPage>(fields["nPetBaseExp"]);
        if (fixedExperiencePage?.Text != ExperienceTab)
        {
            fail("DFM page placement: the fixed-experience controls belong on the experience tab; " +
                 $"staged C# places nPetBaseExp on {Escape(fixedExperiencePage?.Text ?? "<none>")}.");
        }

        int firstActive = -1;
        int reopenedActive = -1;
        int shown = 0;
        form.Shown += (_, _) =>
        {
            shown++;
            if (shown == 1)
            {
                firstActive = tabs.SelectedIndex;
                tabs.SelectedIndex = 2;
            }
            else
            {
                reopenedActive = tabs.SelectedIndex;
            }
            form.Close();
        };

        form.DoOpen();
        form.DoOpen();
        if (firstActive != 0)
            fail($"Initial page selection: expected 0, got {firstActive}.");
        if (reopenedActive != 0)
        {
            fail("DoOpen pagination: Delphi assigns pgcMain.ActivePageIndex := 0 on every open; " +
                 $"staged C# reopened on page {reopenedActive}.");
        }
    }

    private static void CheckPetDefaultsAndBounds(Action<string> fail)
    {
        var host = new PetHost();
        using var form = new GamePetEditorForm(host);
        form.Shown += (_, _) =>
        {
            try
            {
                Dictionary<string, Control> fields = GetFields(form);
                decimal levelDifference = ((NumericUpDown)fields["LevelDifference"]).Value;
                decimal hpScale = ((NumericUpDown)fields["HPScale"]).Value;
                if (levelDifference != 2m || hpScale != 50m)
                {
                    fail($"DFM pet defaults: expected LevelDifference=2 and HPScale=50, got " +
                         $"LevelDifference={levelDifference}, HPScale={hpScale}.");
                }

                string[] boundedNames =
                [
                    "nPetHighLevel", "nPetHighLevelGetExp", "nPetBaseExp", "nPetAddExp"
                ];
                var wrongBounds = new List<string>();
                foreach (string name in boundedNames)
                {
                    decimal maximum = ((NumericUpDown)fields[name]).Maximum;
                    if (maximum != 2_100_000_000m)
                        wrongBounds.Add($"{name}={maximum}");
                }
                if (wrongBounds.Count > 0)
                {
                    fail("DFM numeric bounds: nPetHighLevel, nPetHighLevelGetExp, nPetBaseExp, " +
                         "and nPetAddExp allow 2100000000; staged C# uses " +
                         string.Join(", ", wrongBounds) + ".");
                }

                ((TextBox)fields["Name"]).Text = "DefaultProbe";
                InvokePrivate(form, "AddPet");
                GamePetConfig pet = host.GamePetConfigs.Single();
                int storedLevelDifference = Convert.ToInt32(
                    pet.Values["LevelDifference"], CultureInfo.InvariantCulture);
                int storedHpScale = Convert.ToInt32(
                    pet.Values["HPScale"], CultureInfo.InvariantCulture);
                if (storedLevelDifference != 2 || storedHpScale != 50)
                {
                    fail("AddPet default propagation: Delphi copies the DFM values 2 and 50 into a new pet; " +
                         $"staged C# stored {storedLevelDifference} and {storedHpScale}.");
                }
            }
            catch (Exception ex)
            {
                fail($"Pet defaults/bounds check threw {ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                form.Close();
            }
        };
        form.DoOpen();
    }

    private static void CheckCrudDirtyState(Action<string> fail)
    {
        var addHost = new PetHost();
        OpenAndAct(addHost, "AddPet dirty-state check", form =>
        {
            ((TextBox)GetFields(form)["Name"]).Text = "AddedPet";
            InvokePrivate(form, "AddPet");
            ReportButtonState(form, "AddPet", petExpected: true, settingsExpected: false, fail);
        }, fail);

        var editHost = new PetHost(seedPet: true);
        OpenAndAct(editHost, "EditPet dirty-state check", form =>
        {
            InvokePrivate(form, "EditPet");
            ReportButtonState(form, "EditPet", petExpected: true, settingsExpected: false, fail);
        }, fail);

        var deleteHost = new PetHost(seedPet: true);
        OpenAndAct(deleteHost, "DeletePet dirty-state check", form =>
        {
            InvokePrivate(form, "DeletePet");
            ReportButtonState(form, "DeletePet", petExpected: false, settingsExpected: false, fail);
        }, fail);
    }

    private static void CheckExperienceSaveStateAcrossReopen(Action<string> fail)
    {
        var host = new PetHost();
        using var form = new GamePetEditorForm(host);
        int shown = 0;
        form.Shown += (_, _) =>
        {
            try
            {
                shown++;
                Button saveExperience = GetPrivateField<Button>(form, "saveExperienceButton");
                if (shown == 1)
                {
                    if (!saveExperience.Enabled)
                        fail("Initial experience save state: the DFM button starts enabled.");
                    InvokePrivate(form, "SaveExperience");
                    if (saveExperience.Enabled)
                        fail("Experience save state: saving experience must disable the button.");
                }
                else if (saveExperience.Enabled)
                {
                    fail("Experience save state on reopen: Delphi DoOpen does not re-enable btnSaveExp.");
                }
            }
            catch (Exception ex)
            {
                fail($"Experience save reopen check threw {ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                form.Close();
            }
        };
        form.DoOpen();
        form.DoOpen();
        if (shown != 2)
            fail($"Experience save reopen check expected two modal opens, got {shown}.");
    }

    private static void CheckDuplicateNameComparison(Action<string> fail)
    {
        var host = new PetHost(seedPet: true);
        OpenAndAct(host, "duplicate pet-name check", form =>
        {
            ((TextBox)GetFields(form)["Name"]).Text = "wolf";
            ClickMessageBoxButton(ErrorCaption, 1, () => InvokePrivate(form, "AddPet"));
            if (host.GamePetConfigs.Count != 1)
            {
                fail("Duplicate pet names: Delphi's TStrings.IndexOf rejects 'wolf' when 'Wolf' exists; " +
                     $"staged C# accepted it (config count={host.GamePetConfigs.Count}).");
            }
        }, fail);
    }

    private static void CheckExperienceParsing(Action<string> fail)
    {
        var host = new PetHost();
        OpenAndAct(host, "experience-cell parsing check", form =>
        {
            var grid = GetPrivateField<DataGridView>(form, "experienceGrid");
            grid.Rows[0].Cells[1].Value = "$10";
            InvokePrivate(form, "SaveExperience");
            uint actual = host.PetNeedExps[1];
            if (actual != 16)
            {
                fail("Experience cell parsing: Delphi StrToInt64Def parses '$10' as 16; " +
                     $"staged C# saved {actual}.");
            }

            host.WrittenPetExperiences.Clear();
            grid.Rows[0].Cells[1].Value = "42\0ignored";
            InvokePrivate(form, "SaveExperience");
            if (host.PetNeedExps[1] != 42)
            {
                fail("Experience decimal NUL termination: Delphi StrToInt64Def parses '42\\0ignored' as 42; " +
                     $"staged C# saved {host.PetNeedExps[1]}.");
            }

            host.WrittenPetExperiences.Clear();
            grid.Rows[0].Cells[1].Value = "$2A\0ignored";
            InvokePrivate(form, "SaveExperience");
            if (host.PetNeedExps[1] != 42)
            {
                fail("Experience hexadecimal NUL termination: Delphi StrToInt64Def parses '$2A\\0ignored' as 42; " +
                     $"staged C# saved {host.PetNeedExps[1]}.");
            }

            string[] writtenKeys = host.WrittenPetExperiences.Select(item => item.Key).ToArray();
            if (writtenKeys.Length != 1000 ||
                writtenKeys[0] != "Level1" ||
                writtenKeys[^1] != "Level1000" ||
                writtenKeys.Contains("Level0", StringComparer.Ordinal))
            {
                fail("Experience key range: Delphi writes Low..High = Level1..Level1000; " +
                     $"staged C# wrote {writtenKeys.Length} key(s), " +
                     $"first={writtenKeys.FirstOrDefault() ?? "<none>"}, last={writtenKeys.LastOrDefault() ?? "<none>"}.");
            }

            host.WrittenPetExperiences.Clear();
            grid.Rows[0].Cells[1].Value = "$10000000000000001";
            InvokePrivate(form, "SaveExperience");
            if (host.PetNeedExps[1] != 0)
            {
                fail("Hexadecimal overflow: Delphi StrToInt64Def returns 0 when a value exceeds 64 bits; " +
                     $"staged C# saved {host.PetNeedExps[1]}.");
            }
            if (host.WrittenPetExperiences.Count != 1000 ||
                host.WrittenPetExperiences[0].Key != "Level1")
            {
                fail("Experience key range after overflow: expected 1000 entries starting at Level1.");
            }
        }, fail);
    }

    private static void CheckExperienceCancelSelection(Action<string> fail)
    {
        var host = new PetHost();
        OpenAndAct(host, "experience scheme cancel check", form =>
        {
            var scheme = GetPrivateField<ComboBox>(form, "experienceScheme");
            bool clickedNo = ClickMessageBoxButton(ConfirmCaption, 7, () => SelectExperienceScheme(scheme, 1));
            if (!clickedNo)
                fail("Experience scheme cancel check could not find the confirmation dialog.");
            if (scheme.SelectedIndex != 1)
            {
                fail("Experience scheme cancellation: Delphi exits without clearing cbbLevelExp.ItemIndex; " +
                     $"staged C# reset SelectedIndex to {scheme.SelectedIndex}.");
            }
        }, fail);
    }

    private static void SelectExperienceScheme(ComboBox scheme, int index)
    {
        scheme.SelectedIndex = index;
        MethodInfo onClick = typeof(Control).GetMethod(
            "OnClick", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(typeof(Control).FullName, "OnClick");
        onClick.Invoke(scheme, new object[] { EventArgs.Empty });
    }

    private static void CheckSuffixTrim(Action<string> fail)
    {
        var host = new PetHost();
        host.SettingValues["sPetSuffixName"] = DefaultSuffix;
        OpenAndAct(host, "suffix whitespace check", form =>
        {
            var suffix = (TextBox)GetFields(form)["sPetSuffixName"];
            suffix.Text = "\u00A0x";
            string actual = Convert.ToString(
                host.SettingValues["sPetSuffixName"], CultureInfo.InvariantCulture) ?? string.Empty;
            if (actual != "\u00A0x")
            {
                fail("Pet suffix trimming: Delphi SysUtils.Trim preserves NBSP; " +
                     $"staged C# stored {Escape(actual)}.");
            }
        }, fail);
    }

    private static void ReportButtonState(
        GamePetEditorForm form, string operation, bool petExpected, bool settingsExpected, Action<string> fail)
    {
        bool petActual = GetPrivateField<Button>(form, "savePetsButton").Enabled;
        bool settingsActual = GetPrivateField<Button>(form, "saveSettingsButton").Enabled;
        if (petActual != petExpected || settingsActual != settingsExpected)
        {
            fail($"{operation} dirty state: Delphi expects pet-save={petExpected}, " +
                 $"settings-save={settingsExpected}; staged C# has pet-save={petActual}, " +
                 $"settings-save={settingsActual}.");
        }
    }

    private static void OpenAndAct(
        PetHost host, string label, Action<GamePetEditorForm> action, Action<string> fail)
    {
        using var form = new GamePetEditorForm(host);
        form.Shown += (_, _) =>
        {
            try
            {
                action(form);
            }
            catch (Exception ex)
            {
                fail($"{label} threw {ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                form.Close();
            }
        };
        form.DoOpen();
    }

    private static bool ClickMessageBoxButton(string caption, int buttonId, Action action)
    {
        using var cancellation = new CancellationTokenSource();
        int clicked = 0;
        string? watcherError = null;
        uint uiThreadId = GetCurrentThreadId();
        uint processId = checked((uint)Environment.ProcessId);
        Task watcher = Task.Run(() =>
        {
            try
            {
                if (WatchForMessageBox(
                        caption, buttonId, processId, uiThreadId, cancellation.Token))
                    Volatile.Write(ref clicked, 1);
            }
            catch (Exception ex)
            {
                watcherError = $"{ex.GetType().Name}: {ex.Message}";
            }
        });

        try
        {
            action();
        }
        finally
        {
            cancellation.Cancel();
            if (!watcher.Wait(TimeSpan.FromSeconds(12)) && watcherError is null)
                watcherError = "the modal dialog watcher did not stop";
        }
        return Volatile.Read(ref clicked) == 1 && watcherError is null;
    }

    private static bool WatchForMessageBox(
        string caption,
        int buttonId,
        uint processId,
        uint threadId,
        CancellationToken cancellation)
    {
        const uint ButtonClickMessage = 0x00F5;
        const uint WindowCloseMessage = 0x0010;
        const uint SendAbortIfHung = 0x0002;

        long deadline = Environment.TickCount64 + 8000;
        IntPtr clickedDialog = IntPtr.Zero;
        long nextAttempt = 0;
        while (!cancellation.IsCancellationRequested)
        {
            IntPtr dialog = FindThreadDialog(caption, processId, threadId);
            if (dialog == IntPtr.Zero)
            {
                if (clickedDialog != IntPtr.Zero && !IsWindowVisible(clickedDialog))
                    return true;
                if (Environment.TickCount64 >= deadline)
                {
                    IntPtr unexpectedDialog = FindThreadDialog(null, processId, threadId);
                    if (unexpectedDialog != IntPtr.Zero)
                    {
                        PostMessageW(unexpectedDialog, WindowCloseMessage, IntPtr.Zero, IntPtr.Zero);
                        cancellation.WaitHandle.WaitOne(50);
                    }
                    return false;
                }
                cancellation.WaitHandle.WaitOne(10);
                continue;
            }

            if (Environment.TickCount64 >= deadline)
            {
                PostMessageW(dialog, WindowCloseMessage, IntPtr.Zero, IntPtr.Zero);
                cancellation.WaitHandle.WaitOne(50);
                return false;
            }

            long now = Environment.TickCount64;
            if (now >= nextAttempt)
            {
                IntPtr button = FindMessageBoxButton(dialog, buttonId, processId, threadId);
                if (button != IntPtr.Zero &&
                    SendMessageTimeoutW(
                        button,
                        ButtonClickMessage,
                        IntPtr.Zero,
                        IntPtr.Zero,
                        SendAbortIfHung,
                        500,
                        out _) != IntPtr.Zero)
                {
                    clickedDialog = dialog;
                    nextAttempt = Environment.TickCount64 + 100;
                }
                else
                {
                    nextAttempt = now + 10;
                }
            }

            if (clickedDialog != IntPtr.Zero && !IsWindowVisible(clickedDialog))
                return true;
            cancellation.WaitHandle.WaitOne(10);
        }
        return false;
    }

    private static IntPtr FindThreadDialog(string? caption, uint processId, uint threadId)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || !IsWindowEnabled(window))
                return true;

            var className = new StringBuilder(64);
            if (GetClassNameW(window, className, className.Capacity) == 0 ||
                !string.Equals(className.ToString(), "#32770", StringComparison.Ordinal))
            {
                return true;
            }

            uint windowThreadId = GetWindowThreadProcessId(window, out uint windowProcessId);
            if (windowThreadId != threadId || windowProcessId != processId)
                return true;

            var title = new StringBuilder(512);
            if (caption is not null &&
                (GetWindowTextW(window, title, title.Capacity) == 0 ||
                 !string.Equals(title.ToString(), caption, StringComparison.Ordinal)))
            {
                return true;
            }

            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    private static IntPtr FindMessageBoxButton(
        IntPtr dialog, int buttonId, uint processId, uint threadId)
    {
        IntPtr exact = GetDlgItem(dialog, buttonId);
        if (IsUsableButton(exact, processId, threadId))
            return exact;

        string[] captions = buttonId switch
        {
            1 => ["确定", "OK"],
            2 => ["取消", "Cancel"],
            6 => ["是", "Yes"],
            7 => ["否", "No"],
            _ => [],
        };
        IntPtr found = IntPtr.Zero;
        EnumChildWindows(dialog, (child, _) =>
        {
            if (!IsUsableButton(child, processId, threadId))
                return true;

            var text = new StringBuilder(128);
            GetWindowTextW(child, text, text.Capacity);
            string caption = text.ToString().Replace("&", string.Empty, StringComparison.Ordinal);
            if (captions.Any(candidate => caption.Contains(candidate, StringComparison.OrdinalIgnoreCase)))
            {
                found = child;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static bool IsUsableButton(IntPtr window, uint processId, uint threadId)
    {
        if (window == IntPtr.Zero || !IsWindow(window) ||
            !IsWindowVisible(window) || !IsWindowEnabled(window))
        {
            return false;
        }

        uint windowThreadId = GetWindowThreadProcessId(window, out uint windowProcessId);
        if (windowThreadId != threadId || windowProcessId != processId)
            return false;

        var className = new StringBuilder(64);
        return GetClassNameW(window, className, className.Capacity) > 0 &&
               string.Equals(className.ToString(), "Button", StringComparison.Ordinal);
    }

    private static Dictionary<string, Control> GetFields(GamePetEditorForm form) =>
        GetPrivateField<Dictionary<string, Control>>(form, "fields");

    private static T GetPrivateField<T>(object instance, string name) where T : class
    {
        FieldInfo field = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(instance.GetType().Name, name);
        return field.GetValue(instance) as T
            ?? throw new InvalidOperationException($"Field {name} is not a {typeof(T).Name}.");
    }

    private static void InvokePrivate(object instance, string methodName)
    {
        MethodInfo method = instance.GetType().GetMethod(
            methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(instance.GetType().Name, methodName);
        method.Invoke(instance, null);
    }

    private static T? FindAncestor<T>(Control? control) where T : Control
    {
        for (Control? current = control; current is not null; current = current.Parent)
        {
            if (current is T match)
                return match;
        }
        return null;
    }

    private static string MethodSlice(string source, string startMarker, string endMarker)
    {
        int start = source.IndexOf(startMarker, StringComparison.Ordinal);
        if (start < 0)
            return string.Empty;
        int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
        return end < 0 ? source[start..] : source[start..end];
    }

    private static int CountOccurrences(string value, string search)
    {
        int count = 0;
        int offset = 0;
        while ((offset = value.IndexOf(search, offset, StringComparison.Ordinal)) >= 0)
        {
            count++;
            offset += search.Length;
        }
        return count;
    }

    private static void Require(bool condition, string message, Action<string> fail)
    {
        if (!condition)
            fail("Delphi source anchor missing: " + message + ".");
    }

    private static string ReadOutputText(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName))
            .Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string Escape(string value) =>
        string.Concat(value.Select(ch => ch is >= ' ' and <= '~'
            ? ch.ToString()
            : $"\\u{(int)ch:X4}"));

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern IntPtr GetDlgItem(IntPtr dialog, int controlId);

    private delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr parameter);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(IntPtr window, StringBuilder text, int count);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(IntPtr window, StringBuilder className, int count);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr window);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessageW(IntPtr hWnd, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeoutW(
        IntPtr window,
        uint message,
        IntPtr wParam,
        IntPtr lParam,
        uint flags,
        uint timeout,
        out IntPtr result);

    private sealed class PetHost(bool seedPet = false) : IPetEditorHost
    {
        public PetHost()
            : this(false)
        {
        }

        public List<GamePetConfig> GamePetConfigList { get; } = CreatePets(seedPet);
        public Dictionary<string, object> SettingValues { get; } = new(StringComparer.Ordinal);
        public uint[] PetNeedExps { get; } = CreateExperienceTable();
        public uint[] OldPetNeedExps { get; } = CreateExperienceTable();
        public List<(string Key, uint Value)> WrittenPetExperiences { get; } = [];
        public IReadOnlyList<MonsterInfo> Monsters { get; } = [new MonsterInfo("Wolf", 50)];
        public IReadOnlyList<string> EffectImages { get; } = ["effect-a"];
        public IList<GamePetConfig> GamePetConfigs => GamePetConfigList;
        public IDictionary<string, object> Settings => SettingValues;
        public bool ClientPickItemsKeyEnabled => true;

        public void SaveGamePetsConfig() { }
        public void WriteSetupValue(string key, object value) => SettingValues[key] = value;
        public void WritePetExperience(string key, uint value) => WrittenPetExperiences.Add((key, value));
        public void SendServerConfig() { }

        private static List<GamePetConfig> CreatePets(bool seedPet) =>
            seedPet ? [new GamePetConfig { Name = "Wolf" }] : [];

        private static uint[] CreateExperienceTable()
        {
            var values = new uint[1001];
            for (int level = 1; level < values.Length; level++)
                values[level] = (uint)(100 + level);
            return values;
        }
    }
}

using GameOfGeeM2.CSharp.GameCenter;

namespace GameOfGeeM2.CSharp.GameCenter.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Length == 2 && args[0] == "--check-config")
            return CheckConfiguration(args[1]);
        if (args.Length == 1 && args[0] == "--check-ui")
            return CheckUiLayout();
        if (args.Length == 1 && args[0] == "--preview-ui")
            return PreviewUiLayout();

        string configPath;
        if (args.Length == 0) configPath = Path.Combine(AppContext.BaseDirectory, "Config.ini");
        else if (args.Length == 2 && args[0] == "--config") configPath = Path.GetFullPath(args[1]);
        else return Fail("用法: GameCenter.App.exe [--config <Config.ini>]、--check-config <Config.ini>、--check-ui 或 --preview-ui。配置服务文件见 apps/GameCenter/README.md。");

        BuiltInGameCenterHost? host = null;
        try
        {
            GameCenterMainForm? mainForm = null;
            host = new BuiltInGameCenterHost(configPath, () =>
            {
                if (mainForm is null || mainForm.IsDisposed) return;
                if (mainForm.InvokeRequired) mainForm.BeginInvoke(mainForm.Close); else mainForm.Close();
            });
            using (mainForm = new GameCenterMainForm(host))
            {
            TextBox? memoLog = FindControl<TextBox>(mainForm, "MemoLog");
            Label? statusLabel = FindControl<Label>(mainForm, "LabelBackMsg");
            Button? startButton = FindControl<Button>(mainForm, "ButtonStartGame");
            Button? reloadButton = FindControl<Button>(mainForm, "ButtonReLoadConfig");
            Button? saveButton = FindControl<Button>(mainForm, "ButtonSave");
            Button? setPathButton = FindControl<Button>(mainForm, "btnSetPath");

            void RefreshView()
            {
                if (mainForm.IsDisposed) return;
                if (mainForm.InvokeRequired) { mainForm.BeginInvoke(RefreshView); return; }
                if (memoLog is not null)
                {
                    memoLog.Lines = host.LogEntries.TakeLast(100).ToArray();
                    memoLog.SelectionStart = memoLog.TextLength;
                    memoLog.ScrollToCaret();
                }
                if (statusLabel is not null)
                    statusLabel.Text = $"已创建子服务进程: {host.RunningProcessCount}";
            }

            host.Changed += RefreshView;
            if (startButton is not null)
            {
                startButton.Click += (_, _) =>
                {
                    try
                    {
                        if (host.RunningProcessCount > 0) host.StopProcesses();
                        else host.StartProcesses(unchecked((ulong)mainForm.Handle.ToInt64()));
                        mainForm.StartStatus = host.RunningProcessCount > 0 ? 2 : 0;
                        RefreshView();
                    }
                    catch (Exception ex) { host.ShowError(ex.GetBaseException().Message, "服务启动失败"); }
                };
            }
            if (reloadButton is not null)
                reloadButton.Click += (_, _) => { mainForm.ReloadConfig(); RefreshView(); };
            if (saveButton is not null)
                saveButton.Click += (_, _) =>
                {
                    try { host.WriteMainConfiguration(); host.AddLog("主配置已保存。"); }
                    catch (Exception ex) { host.ShowError(ex.GetBaseException().Message, "保存配置失败"); }
                };
            if (setPathButton is not null)
            {
                var pathSetup = new GameCenterPathSetupController(
                    host.Config,
                    host.OpenIni(host.ConfigPath),
                    AppContext.BaseDirectory,
                    File.Exists,
                    host.OpenIni,
                    host.Confirm,
                    host.ShowError,
                    (message, caption) => MessageBox.Show(message, caption,
                        MessageBoxButtons.OK, MessageBoxIcon.Information));
                setPathButton.Click += (_, _) => { pathSetup.Execute(); RefreshView(); };
            }

            mainForm.Shown += (_, _) =>
            {
                try
                {
                    if (!mainForm.Initialize()) { RefreshView(); mainForm.Close(); return; }
                    RefreshView();
                }
                catch (Exception ex) { host.AddLog(ex.GetBaseException().Message); mainForm.Close(); }
            };
            using var startupTimer = new System.Windows.Forms.Timer { Interval = 100 };
            using var closeTimer = new System.Windows.Forms.Timer { Interval = 100 };
            using var processTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            processTimer.Tick += (_, _) =>
            {
                host.PollProcesses();
                mainForm.StartStatus = host.RunningProcessCount > 0 ? 2 : 0;
                RefreshView();
            };
            startupTimer.Tick += (_, _) =>
            {
                startupTimer.Stop();
                try
                {
                    bool databaseReady = mainForm.OnStartupTimer();
                    host.AddLog(databaseReady
                        ? "SQLite schema ready. Configure Process.ini before starting child services."
                        : "Database check did not pass. See GameCenter.log; service launch remains disabled.");
                }
                catch (Exception ex) { host.AddLog(ex.GetBaseException().Message); mainForm.Close(); }
            };
            closeTimer.Tick += (_, _) =>
            {
                if (!mainForm.CloseTimerEnabled) return;
                closeTimer.Stop();
                mainForm.OnCloseTimer();
                if (!mainForm.IsDisposed) closeTimer.Start();
            };
            mainForm.FormClosing += (_, e) =>
            {
                if (!mainForm.CanClose())
                {
                    e.Cancel = true;
                    if (mainForm.CloseTimerEnabled && !closeTimer.Enabled) closeTimer.Start();
                }
            };
            mainForm.Shown += (_, _) => startupTimer.Start();
            mainForm.Shown += (_, _) => processTimer.Start();
            Application.Run(mainForm);
            processTimer.Stop();
            }
            return 0;
        }
        catch (Exception ex) { return Fail($"GameCenter startup failed: {ex.GetBaseException().Message}"); }
        finally { host?.Dispose(); }
    }

    private static int CheckConfiguration(string path)
    {
        try
        {
            using var host = new BuiltInGameCenterHost(Path.GetFullPath(path), static () => { }, interactive: false);
            host.Config.LoadConfig(host.MainConfigReader);
            if (!File.Exists(host.ConfigPath)) throw new FileNotFoundException("Config.ini was not found.", host.ConfigPath);
            IReadOnlyList<ProcessDefinition> plan = host.ReadProcessPlan();
            Console.WriteLine($"Config OK. SQLite mode={host.Config.UseSqliteDb}; configured service executables={plan.Count}.");
            foreach (ProcessDefinition service in plan) Console.WriteLine($"{service.Name}: {service.File}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.GetBaseException().Message);
            return 2;
        }
    }

    private static int CheckUiLayout()
    {
        try
        {
            using var form = new GameCenterMainForm();
            int tabPages = FindControls<TabControl>(form).Sum(tab => tab.TabPages.Count);
            GroupBox? clearGroup = FindControl<GroupBox>(form, "CheckGroupClear");
            TextBox? memoLog = FindControl<TextBox>(form, "MemoLog");
            DateTimePicker? timePicker = FindControl<DateTimePicker>(form, "dtpTime");
            NumericUpDown? hourPicker = FindControl<NumericUpDown>(form, "EditHour1");
            PictureBox? aboutImage = FindControl<PictureBox>(form, "img1");
            int controlCount = FindControls<Control>(form).Count();
            int restoredGlyphCount = FindControls<Button>(form).Count(button => button.Image is not null);
            var failures = new List<string>();
            if (form.Name != "frmMain" || form.ClientSize != new Size(674, 452)) failures.Add("form identity/size");
            if (tabPages != 19) failures.Add($"tab page count ({tabPages})");
            if (controlCount < 353) failures.Add($"control count ({controlCount})");
            if (FindControl<Button>(form, "ButtonStartGame") is null ||
                FindControl<Button>(form, "ButtonSave") is null ||
                FindControl<Control>(form, "EditDBName") is null) failures.Add("expected named controls");
            if (FindControl<TabControl>(form, "PageControl1")?.SelectedTab?.Name != "TabSheet1") failures.Add("default page");
            if (FindControl<TabControl>(form, "PageControl3")?.SelectedTab?.Name != "TabSheet4") failures.Add("initial wizard page");
            if (clearGroup?.Controls.Count != 15) failures.Add($"clear options ({clearGroup?.Controls.Count ?? 0})");
            if (memoLog?.ForeColor.ToArgb() != Color.Lime.ToArgb()) failures.Add("log text color");
            if (FindControl<DateTimePicker>(form, "dtpDate")?.Format != DateTimePickerFormat.Short ||
                timePicker?.Format != DateTimePickerFormat.Time || timePicker.ShowUpDown != true)
                failures.Add("Delphi date/time picker defaults");
            if (hourPicker?.Maximum != 23) failures.Add("hour range");
            if (aboutImage?.Image?.Size != new Size(473, 31) || aboutImage.Visible) failures.Add("hidden about image resource");
            TextBox? gameDirectory = FindControl<TextBox>(form, "EditGameDir");
            if (gameDirectory is null || form.GetDesignToolTip(gameDirectory)?.Contains(@"D:\MirServer\", StringComparison.Ordinal) != true)
                failures.Add("source hint tooltip");
            if (restoredGlyphCount != 11) failures.Add($"restored glyphs ({restoredGlyphCount})");
            if (failures.Count > 0)
            {
                Console.Error.WriteLine($"Created tabs={tabPages}, controls={controlCount}; pages=" +
                    string.Join(" | ", FindControls<TabControl>(form).SelectMany(tab => tab.TabPages.Cast<TabPage>()).Select(page => page.Name)));
                Console.Error.WriteLine($"Memo color={memoLog?.ForeColor}; check-group count={clearGroup?.Controls.Count}; glyphs={restoredGlyphCount}; about image={aboutImage?.Image?.Size}");
                Console.Error.WriteLine("GameCenter DFM UI check failed: " + string.Join(", ", failures));
                return 2;
            }
            Console.WriteLine($"GameCenter designer UI check passed: {tabPages} tabs, {controlCount} controls, {restoredGlyphCount} glyphs.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("GameCenter DFM UI check failed: " + ex.GetBaseException().Message);
            return 2;
        }
    }

    private static int PreviewUiLayout()
    {
        try
        {
            using var form = new GameCenterMainForm();
            Application.Run(form);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("GameCenter UI preview failed: " + ex.GetBaseException().Message);
            return 2;
        }
    }

    private static TControl? FindControl<TControl>(Control root, string name) where TControl : Control =>
        root.Controls.Find(name, searchAllChildren: true).OfType<TControl>().FirstOrDefault();

    private static IEnumerable<TControl> FindControls<TControl>(Control root) where TControl : Control
    {
        foreach (Control child in root.Controls)
        {
            if (child is TControl matching) yield return matching;
            foreach (TControl descendant in FindControls<TControl>(child)) yield return descendant;
        }
    }

    private static int Fail(string message)
    {
        try { MessageBox.Show(message, "GameCenter host configuration", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        catch { Console.Error.WriteLine(message); }
        return 2;
    }
}

using System.Data.Common;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.LoginSrv;
using Microsoft.Data.Sqlite;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        CheckManifest();
        CheckParserAgainstDelphi();
        CheckSqliteAccountStore();
        CheckBatchAccountForm();
        CheckDataManager();
        CheckVerifyCodeRendererContract();
        Console.WriteLine("Wave13 manifest 040 strict checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private static bool Throws<TException>(Action action) where TException : Exception
    {
        try { action(); }
        catch (TException) { return true; }
        return false;
    }

    private static void CheckManifest()
    {
        var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
        var files = document.RootElement.GetProperty("tasks").EnumerateArray()
            .Single(task => task.GetProperty("id").GetString() == "040")
            .GetProperty("files").EnumerateArray().ToArray();
        var expected = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [@"LoginSrv\Parse.pas"] = @"CSharpPort\staged\LoginSrv\Parse.cs",
            [@"LoginSrv\SqliteAccountDB.pas"] = @"CSharpPort\staged\LoginSrv\SqliteAccountDB.cs",
            [@"LoginSrv\uFrmBatchEditAccountInfo.pas"] = @"CSharpPort\staged\LoginSrv\uFrmBatchEditAccountInfo.cs",
            [@"LoginSrv\uFrmDataManager.pas"] = @"CSharpPort\staged\LoginSrv\uFrmDataManager.cs",
            [@"LoginSrv\VerifyCodeUtils.pas"] = @"CSharpPort\staged\LoginSrv\VerifyCodeUtils.cs"
        };
        Check(files.Length == expected.Count, "task 040 has its exact five assigned sources");
        foreach (JsonElement file in files)
        {
            string source = file.GetProperty("source").GetString()!;
            string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
                .Select(candidate => candidate.GetString()!).ToArray();
            Check(expected.TryGetValue(source, out string? candidate) && candidates.SequenceEqual([candidate]),
                $"task 040 mapping is exact for {source}");
            Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))),
                $"assigned Delphi source is available for {source}");
            string candidatePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", "..", "..", "..", candidate!["CSharpPort\\".Length..]));
            Check(File.Exists(candidatePath),
                $"assigned C# candidate is compiled for {source}");
        }
    }

    private static void CheckParserAgainstDelphi()
    {
        string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Parse.pas"));
        string candidate = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Parse.cs"));
        Check(delphi.Contains("GetValidStr3(s18, s1C, [' ', #9])", StringComparison.Ordinal) &&
              delphi.Contains("nC := MakeLong(_MAX(n14, 0), _MAX(n10, 0))", StringComparison.Ordinal),
            "Delphi parser source retains its token and packed-cost rules");
        Check(candidate.Contains("unchecked(now - lastRefreshTick) > RefreshIntervalMilliseconds", StringComparison.Ordinal) &&
              candidate.Contains("if (entries.Count > 0) _accountCache = entries", StringComparison.Ordinal),
            "ported poll interval and empty-file cache behavior are explicit");

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding ansi = Encoding.GetEncoding(1252, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        var rows = TThreadParseList.ParseFeedText(" beta   -2 7 trailing\r\nAlpha\t3\t4\r\nBETA 99 99\r\nHex $10 &10\r\nNeg -1 -2\r\n", accountList: false);
        Check(rows.Select(row => row.Name).SequenceEqual(["Alpha", "beta", "Hex", "Neg"]),
            "feed rows sort case-insensitively and retain the first duplicate");
        Check(rows[0].CostValue == unchecked((3 << 16) | 4) && rows[1].CostValue == 7,
            "delimiter tokenization keeps the field-three low word and field-two high word");
        Check(rows.Single(row => row.Name == "Hex").CostValue == unchecked((16 << 16) | 8),
            "IP feed accepts Pascal hexadecimal and octal numeric fields");
        Check(rows.Single(row => row.Name == "Neg").CostValue == 0,
            "negative fields are independently clamped before MakeLong packing");
        Check(TThreadParseList.ParseFeedText("x -2 7\ny 0x10 0x20", accountList: true)
                .Select(row => row.CostValue).SequenceEqual([7, 0]),
            "account field two uses HUtil32.Str_ToInt decimal-only gate");

        string root = Path.Combine(Path.GetTempPath(), "manifest040-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string account = Path.Combine(root, "account.txt");
            string ip = Path.Combine(root, "missing-ip.txt");
            File.WriteAllText(account, "First 1 2\n", ansi);
            var host = new FeedHost(account, ip);
            using var parser = new TThreadParseList(createSuspended: true, host, ansi);
            parser.RefreshOnce();
            Check(host.AccountEntries.Single().Name == "First" && host.IpEntries.Count == 0,
                "one refresh loads an existing account feed and leaves a missing IP feed alone");
            File.WriteAllText(account, string.Empty, ansi);
            parser.RefreshOnce();
            Check(host.AccountEntries.Single().Name == "First",
                "empty existing feed reloads the previous account list instead of clearing it");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static void CheckSqliteAccountStore()
    {
        string connectionString = "Data Source=manifest040-" + Guid.NewGuid().ToString("N") + ";Mode=Memory;Cache=Shared";
        using var anchor = new SqliteConnection(connectionString);
        anchor.Open();
        using var database = new SqliteAccountDB(connectionString, _ => new SqliteConnection(connectionString));
        database.Init();
        var account = new AccountInfo
        {
            AccountName = "alice", Password = "pw", UserName = "Alice", UID = "quick-user", CID = "quick-char",
            Memo = "memo", MobilePhone = "123", LoginIP = 0x01020304, LastActionTick = 0xF0000001
        };
        Check(database.AddAccount(account), "new account insert succeeds");
        Check(database.GetAccount("alice", out AccountInfo loaded) && loaded.AccountName == "alice" &&
            loaded.UserName == "Alice" && loaded.LastActionTick == 0,
            "account lookup maps ordered fields and leaves omitted login state at its schema default");
        Check(database.GetAccountByPhone("123", out AccountInfo byPhone) && byPhone.AccountName == "alice",
            "phone lookup uses MobilePhone as the Delphi statement does");
        Check(database.GetAccountByQuick("quick-user", "quick-char", out AccountInfo quick) &&
              quick.UID == "quick-user" && quick.CID == "quick-char",
            "quick lookup maps trailing UID and CID columns");
        Check(database.FindAccount("ali").Single().AccountName == "alice", "prefix search appends a LIKE wildcard");
        Check(database.EnabledAccounts(["alice"], enabled: false) &&
              database.GetAllAccount().Single() is { IsDisabled: true, DisableValue: 1 },
            "batch disable stores the source 1 flag and preserves its raw value");
        Check(database.EnabledAccounts(["alice"], enabled: true) &&
              database.GetAllAccount().Single() is { IsDisabled: false, DisableValue: 0 },
            "batch enable stores the source 0 flag");
        loaded.Password = "new-pw";
        loaded.LoginDate = 20261213;
        loaded.LastActionTick = 0xF0000001;
        loaded.ErrorCount = 7;
        Check(database.UpdateAccount(loaded, AccountUpdateField.PartField) &&
              database.GetAccount("alice", out AccountInfo partial) && partial.Password == "pw" &&
              partial.LoginDate == 20261213 && partial.LastActionTick == 0xF0000001 && partial.ErrorCount == 7,
            "part update changes login fields and leaves profile fields untouched");
        loaded.Password = "new-pw";
        loaded.Memo = "new memo";
        Check(database.UpdateAccount(loaded, AccountUpdateField.AllField) &&
              database.GetAccount("alice", out AccountInfo full) && full.Password == "new-pw" && full.Memo == "new memo",
            "full update changes profile fields");
        Check(database.UnlockAccount("alice") && database.GetAccount("alice", out AccountInfo unlocked) &&
              unlocked.LastActionTick == 0 && unlocked.ErrorCount == 0,
            "unlock clears the tick and error count");
        Check(database.CheckAccountExists("alice") && !database.CheckAccountExists("nobody"),
            "account existence query reports matches");
        database.Final();
        Check(Throws<InvalidOperationException>(() => database.GetAccount("alice", out _)),
            "final closes the store and subsequent reads fail as uninitialized");
    }

    private static void CheckBatchAccountForm()
    {
        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmBatchEditAccountInfo.pas"));
        Check(source.Contains("Node.Index mod 2", StringComparison.Ordinal),
            "Delphi row striping uses underlying virtual-tree node index");
        var host = new BatchHost();
        using var form = new TFrmBatchEditAccountInfo(host);
        Check(form.EnabledNodes.Select(node => node.AccountName).SequenceEqual(["one", "two"]) &&
              form.DisabledNodes.Single().AccountName == "off",
            "account nodes split by Delphi's zero-enabled flag");
        form.FilterEnabledAccounts("one");
        Check(form.EnabledNodes.Single(node => node.AccountName == "two").Visible == false,
            "account substring filter hides nonmatching nodes");
        form.FilterEnabledAccounts("two");
        BatchAccountNode filteredSecondNode = form.EnabledNodes.Single(node => node.AccountName == "two");
        Check(form.EnabledAccountList.Items.Count == 1 && TFrmBatchEditAccountInfo.UsesAlternateRowColor(filteredSecondNode),
            "filtering preserves zebra color from the node's underlying tree index");
        form.FilterEnabledAccounts("one");
        Check(form.ImportAccounts(["one", "two"]) == 1 && form.EnabledAccountFilter.Text == "one" &&
              form.EnabledAccountList.Items.Count == 2,
            "import keeps the filter text while matching Delphi's index-greater-than-zero quirk and visibility update");
        form.EnabledNodes.Single(node => node.AccountName == "one").Checked = true;
        form.EnabledNodes.Single(node => node.AccountName == "two").Checked = true;
        Check(form.DisableCheckedAccounts() && host.LastEnabled is false &&
              host.LastAccounts.SequenceEqual(["one", "two"]) && form.DisabledNodes.Count == 3,
            "successful disable commits checked names in source tree order");
        host.Succeed = false;
        form.DisabledNodes.Single(node => node.AccountName == "off").Checked = true;
        Check(!form.EnableCheckedAccounts() && form.DisabledNodes.Any(node => node.AccountName == "off"),
            "failed database change leaves checked nodes in place");
    }

    private static void CheckDataManager()
    {
        string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmDataManager.pas"));
        Check(delphi.Contains("IsDelete and (not 2)", StringComparison.Ordinal) &&
              delphi.Contains("RoleData.IsDelete or 2", StringComparison.Ordinal),
            "Delphi data manager sets and clears only the disabled bit");
        var host = new RoleHost();
        using var form = new TFrmDataManager(host);
        form.AccountSearchBox.Text = "acct";
        form.AccountFuzzyCheckBox.Checked = true;
        form.SearchAccount();
        Check(host.Events.SequenceEqual(["human-account:acct:Fuzzy", "hero-account:acct:Fuzzy"]) &&
              form.Results.Select(role => role.RoleName).SequenceEqual(["Human", "Hero"]),
            "account search merges human results before hero results with the selected mode");
        Check(form.SelectRole(0) && form.DisableHumanButton.Enabled && form.EditDataButton.Enabled,
            "human focus enables edit and disable actions");
        host.ConfirmResult = true;
        Check(form.DisableSelectedHuman() && host.LastFlags == 3 && form.Results[0].IsDelete == 3,
            "disable preserves other delete bits while setting bit 2");
        Check(form.EnableSelectedHuman() && host.LastFlags == 1 && form.Results[0].IsDelete == 1,
            "enable clears bit 2 while preserving other delete bits");
        Check(form.EditSelectedRole() && host.LastEdit == "human:acct:Human",
            "edit dispatches selected human data");
        Check(form.SelectRole(1) && !form.DisableHumanButton.Enabled && form.EditDataButton.Enabled,
            "hero focus enables edit but no human-only action");
        Check(form.EditSelectedRole() && host.LastEdit == "hero:Hero", "hero edit dispatch uses its name");
        host.ConfirmResult = false;
        Check(!form.DeleteSelectedRole() && form.Results.Count == 2,
            "canceled deletion does not call erase or remove a result");
        host.ConfirmResult = true;
        Check(form.DeleteSelectedRole() && form.RoleGrid.Rows.Count == 1 && host.LastErased == "hero:Hero" &&
              delphi.Contains("vstRole.DeleteNode(vstRole.FocusedNode)", StringComparison.Ordinal),
            "confirmed deletion dispatches to the hero store and removes the focused display node");
        form.RoleSearchBox.Text = string.Empty;
        form.SearchRole();
        Check(form.Results.Count == 1, "empty role search leaves the previous rows");
    }

    private static void CheckVerifyCodeRendererContract()
    {
        string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "VerifyCodeUtils.pas"));
        Check(delphi.Contains("procedure ProduceWave", StringComparison.Ordinal) &&
              delphi.Contains("nx := Round(x + (Distortion * Sin(PI * y / 90.0)))", StringComparison.Ordinal) &&
              delphi.Contains("ny := Round(y + (Distortion * Cos(PI * x / 48.0)))", StringComparison.Ordinal),
            "Delphi wave transform uses the same sine and cosine coordinate formulas");
        var bitmap = new TestBitmap(3, 2);
        for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++) bitmap.SetPixel(x, y, y * 10 + x);
        VerifyCodeUtils.ProduceWave(bitmap, 0);
        Check(bitmap.Pixels.SequenceEqual([0, 1, 2, 10, 11, 12]),
            "zero wave distortion copies the original pixel snapshot without modification");

        var renderer = new TestRenderer();
        VerifyCodeUtils.MakeVerifyCode("", renderer, new VerifyFont("Arial", 10, 0, 0), 0, drawNoise: false);
        Check(renderer.HatchCount == 1 && renderer.StringCount == 0 && renderer.CurveCount == 0 &&
              renderer.SmoothingCalls == 1,
            "empty code still paints the background while suppressing text and optional noise");
    }

    private sealed class FeedHost(string accountPath, string ipPath) : IThreadParseHost
    {
        public string AccountFeedPath => accountPath;
        public string IpFeedPath => ipPath;
        public IReadOnlyList<FeedCostEntry> AccountEntries { get; private set; } = [];
        public IReadOnlyList<FeedCostEntry> IpEntries { get; private set; } = [];
        public void LoadAccountCostList(IReadOnlyList<FeedCostEntry> entries) => AccountEntries = entries.ToArray();
        public void LoadIpAddressCostList(IReadOnlyList<FeedCostEntry> entries) => IpEntries = entries.ToArray();
        public void MainOutMessage(string message) => throw new InvalidOperationException(message);
    }

    private sealed class BatchHost : IBatchEditAccountHost
    {
        public bool Succeed { get; set; } = true;
        public bool? LastEnabled { get; private set; }
        public IReadOnlyList<string> LastAccounts { get; private set; } = [];
        public IReadOnlyList<BatchAccountRecord> GetAllAccounts() =>
            [new("one", 0), new("two", 0), new("off", 7)];
        public bool SetAccountsEnabled(IReadOnlyList<string> accountNames, bool enabled)
        {
            LastAccounts = accountNames.ToArray();
            LastEnabled = enabled;
            return Succeed;
        }
        public IReadOnlyList<string> ReadAccountFile(string path) => [];
        public Encoding AccountNameEncoding => Encoding.ASCII;
        public void ShowMessage(string message, IWin32Window owner) { }
    }

    private sealed class RoleHost : IRoleDataManagerHost
    {
        public List<string> Events { get; } = [];
        public bool ConfirmResult { get; set; }
        public int LastFlags { get; private set; }
        public string? LastEdit { get; private set; }
        public string? LastErased { get; private set; }
        private static RoleSearchResult Human => new("acct", "Human", false, 1, 0, 1, 42);
        private static RoleSearchResult Hero => new("acct", "Hero", true, 0, 1, 2, 99);
        public IReadOnlyList<RoleSearchResult> SearchHumansByAccount(string account, RoleSearchMode mode)
        { Events.Add($"human-account:{account}:{mode}"); return [Human]; }
        public IReadOnlyList<RoleSearchResult> SearchHeroesByAccount(string account, RoleSearchMode mode)
        { Events.Add($"hero-account:{account}:{mode}"); return [Hero]; }
        public IReadOnlyList<RoleSearchResult> SearchHumansByName(string roleName, RoleSearchMode mode) => [Human];
        public IReadOnlyList<RoleSearchResult> SearchHeroesByName(string roleName, RoleSearchMode mode) => [Hero];
        public bool SetHumanEnabled(string account, string roleName, int deleteFlags) { LastFlags = deleteFlags; return true; }
        public bool EraseHuman(string account, string roleName) { LastErased = $"human:{account}:{roleName}"; return true; }
        public bool EraseHero(string roleName) { LastErased = $"hero:{roleName}"; return true; }
        public void EditHuman(string account, string roleName) => LastEdit = $"human:{account}:{roleName}";
        public void EditHero(string roleName) => LastEdit = $"hero:{roleName}";
        public bool Confirm(string message, string caption) => ConfirmResult;
        public void ShowInformation(string message, string caption) { }
    }

    private sealed class TestBitmap(int width, int height) : IVerifyCodeBitmap
    {
        public int Width { get; } = width;
        public int Height { get; } = height;
        public int[] Pixels { get; } = new int[width * height];
        public int GetPixel(int x, int y) => Pixels[y * Width + x];
        public void SetPixel(int x, int y, int color) => Pixels[y * Width + x] = color;
        public void Dispose() { }
    }

    private sealed class TestRenderer : IVerifyCodeRenderer
    {
        public VerifyRect ClipRect => new(0, 0, 20, 10);
        public int Width => 20;
        public int Height => 10;
        public int HatchCount { get; private set; }
        public int StringCount { get; private set; }
        public int CurveCount { get; private set; }
        public int SmoothingCalls { get; private set; }
        public int ColorToRgb(int color) => color;
        public void SetSmoothingMode(VerifySmoothingMode mode) => SmoothingCalls++;
        public void SetTextRenderingHint(VerifyTextRenderingHint hint) { }
        public void FillHatchRectangle(VerifyRect rectangle, VerifyHatchStyle hatchStyle, uint foregroundArgb, uint backgroundArgb) => HatchCount++;
        public void FillEllipse(float x, float y, float width, float height, uint foregroundArgb, uint backgroundArgb) { }
        public void DrawLine(float x1, float y1, float x2, float y2, uint colorArgb, float width) { }
        public void DrawClosedCurve(ReadOnlySpan<VerifyPointF> points, float tension, uint colorArgb, float width) => CurveCount++;
        public IVerifyCodeBitmap CreateBitmap(int width, int height) => new TestBitmap(width, height);
        public void FillBitmap(IVerifyCodeBitmap bitmap, int color) { }
        public bool IsFontFamilyAvailable(string familyName, byte style) => true;
        public void FillStringPath(IVerifyCodeBitmap bitmap, string text, string familyName, byte style,
            float sizePoints, VerifyRectF layout, VerifyStringAlignment horizontalAlignment,
            VerifyStringAlignment verticalAlignment, VerifyHotkeyPrefix hotkeyPrefix, uint colorArgb) => StringCount++;
        public void DrawBitmapColorKey(IVerifyCodeBitmap source, int destinationX, int destinationY, int transparentColor) { }
    }
}

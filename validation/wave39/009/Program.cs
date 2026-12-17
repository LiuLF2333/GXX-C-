using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    private const string EmptyMd5 = "d41d8cd98f00b204e9800998ecf8427e";

    [STAThread]
    private static void Main()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Wave 39/009 checks Win32 ANSI best-fit behavior and requires Windows.");

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        CheckSourceAnchors();
        CheckDefaultAcp();
        CheckEncodingResolution();
        CheckShortStringPolicy();

        string root = Path.Combine(Path.GetTempPath(), "client-plug-wave39-009-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Encoding cp936 = CreateEncoding(936);
            CheckManifest(root, cp936);
            RunOnSta(() => CheckForm(root, cp936));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }

        Console.WriteLine("Wave 39/009 client plug manager ShortString and form parity checks passed.");
    }

    private static void CheckSourceAnchors()
    {
        string pas = Read("Delphi", "uFrmClientPlugManager.pas");
        string dfm = Read("Delphi", "uFrmClientPlugManager.dfm");
        string share = Read("Delphi", "M2Share.pas");
        string candidate = Read("Candidate", "uFrmClientPlugManager.cs");

        Check(pas.Contains("TFrmClientPlugManager = class(TForm)", StringComparison.Ordinal) &&
              pas.Contains("ListBoxPlugin: TListBox;", StringComparison.Ordinal) &&
              pas.Contains("ButtonRef: TButton;", StringComparison.Ordinal) &&
              pas.Contains("procedure ButtonRefClick(Sender: TObject);", StringComparison.Ordinal),
            "Delphi form declarations expose ListBoxPlugin, ButtonRef, and ButtonRefClick");
        Check(pas.Contains("ExtractFilePath(Application.ExeName) + 'PlugClient'", StringComparison.Ordinal) &&
              pas.Contains("FindFirst(SearchDirectory + '*.dll', faAnyFile, Info)", StringComparison.Ordinal) &&
              pas.Contains("while (FindNext(Info) = 0) and (not Application.Terminated) do", StringComparison.Ordinal),
            "Delphi scans PlugClient\\*.dll and gates FindNext results on Application.Terminated");
        CheckCount(pas, "PlugClientInfo.sFileName := SearchDirectory + Info.Name;", 2,
            "both FindFirst and FindNext store the path in the sFileName ShortString");
        CheckCount(pas, "PlugClientInfo.sMD5 := RivestFile(PlugClientInfo.sFileName);", 2,
            "Delphi hashes the stored sFileName, after its ShortString assignment");
        Check(pas.Contains("g_PlugFileMD5ListTextCRC := BufferCrc(PAnsiChar(g_PlugFileMD5ListText), Length(g_PlugFileMD5ListText));", StringComparison.Ordinal),
            "Delphi computes the CRC over the encoded MD5 manifest");

        int loadStart = pas.IndexOf("procedure LoadPlugClientFiles();", StringComparison.Ordinal);
        int openStart = pas.IndexOf("procedure TFrmClientPlugManager.Open;", StringComparison.Ordinal);
        int clickStart = pas.IndexOf("procedure TFrmClientPlugManager.ButtonRefClick", StringComparison.Ordinal);
        Check(loadStart >= 0 && openStart > loadStart && clickStart > openStart,
            "Delphi load, Open, and ButtonRefClick implementation order is anchored");
        string loadBody = pas[loadStart..openStart];
        string openBody = pas[openStart..clickStart];
        string clickBody = pas[clickStart..];
        Check(openBody.Contains("ListBoxPlugin.Clear;", StringComparison.Ordinal) &&
              openBody.Contains("ListBoxPlugin.Items.AddObject(PlugClientInfo.sFileName, TObject(PlugClientInfo));", StringComparison.Ordinal) &&
              openBody.Contains("ShowModal;", StringComparison.Ordinal) &&
              !openBody.Contains("LoadPlugClientFiles();", StringComparison.Ordinal),
            "Open repopulates the displayed snapshot without rescanning or hashing");
        Check(clickBody.Contains("LoadPlugClientFiles();", StringComparison.Ordinal) &&
              clickBody.Contains("ListBoxPlugin.Clear;", StringComparison.Ordinal) &&
              clickBody.Contains("ListBoxPlugin.Items.AddObject(PlugClientInfo.sFileName, TObject(PlugClientInfo));", StringComparison.Ordinal) &&
              clickBody.Contains("UserEngine.SendPlugClientList();", StringComparison.Ordinal),
            "ButtonRefClick reloads, repopulates, then notifies UserEngine");
        int inc = loadBody.IndexOf("Inc(nFileCount);", StringComparison.Ordinal);
        int pump = loadBody.IndexOf("Application.ProcessMessages;", inc, StringComparison.Ordinal);
        int findNextStore = loadBody.IndexOf("PlugClientInfo.sFileName := SearchDirectory + Info.Name;", loadBody.IndexOf("while (FindNext", StringComparison.Ordinal), StringComparison.Ordinal);
        Check(inc >= 0 && pump > inc && findNextStore > pump,
            "every hundredth FindNext pumps before storing and hashing that result");

        Check(dfm.Contains("object FrmClientPlugManager: TFrmClientPlugManager", StringComparison.Ordinal) &&
              dfm.Contains("BorderStyle = bsDialog", StringComparison.Ordinal) &&
              dfm.Contains("Caption = #23458#25143#31471#25554#20214#31649#29702", StringComparison.Ordinal) &&
              dfm.Contains("ClientHeight = 243", StringComparison.Ordinal) &&
              dfm.Contains("ClientWidth = 625", StringComparison.Ordinal) &&
              dfm.Contains("Font.Height = -11", StringComparison.Ordinal) &&
              dfm.Contains("Font.Name = 'Tahoma'", StringComparison.Ordinal) &&
              dfm.Contains("Position = poMainFormCenter", StringComparison.Ordinal),
            "DFM anchors the fixed dialog caption, client size, font, and main-form centering");
        Check(dfm.Contains("object ListBoxPlugin: TListBox", StringComparison.Ordinal) &&
              dfm.Contains("Left = 9", StringComparison.Ordinal) &&
              dfm.Contains("Top = 9", StringComparison.Ordinal) &&
              dfm.Contains("Width = 518", StringComparison.Ordinal) &&
              dfm.Contains("Height = 217", StringComparison.Ordinal) &&
              dfm.Contains("ItemHeight = 13", StringComparison.Ordinal) &&
              dfm.Contains("TabOrder = 0", StringComparison.Ordinal),
            "DFM anchors ListBoxPlugin geometry, item height, and tab order");
        Check(dfm.Contains("object ButtonRef: TButton", StringComparison.Ordinal) &&
              dfm.Contains("Left = 534", StringComparison.Ordinal) &&
              dfm.Contains("Width = 81", StringComparison.Ordinal) &&
              dfm.Contains("Height = 27", StringComparison.Ordinal) &&
              dfm.Contains("Caption = #21047#26032'(&R)'", StringComparison.Ordinal) &&
              dfm.Contains("TabOrder = 1", StringComparison.Ordinal) &&
              dfm.Contains("OnClick = ButtonRefClick", StringComparison.Ordinal) &&
              !dfm.Contains("Enabled = False", StringComparison.Ordinal) &&
              !dfm.Contains("Visible = False", StringComparison.Ordinal),
            "ButtonRef remains default-enabled/default-visible and is wired to ButtonRefClick");

        Check(share.Contains("TPlugClientInfo = record", StringComparison.Ordinal) &&
              share.Contains("sFileName: string[255];", StringComparison.Ordinal) &&
              share.Contains("sMD5: string[32];", StringComparison.Ordinal),
            "M2Share anchors the 255-byte sFileName ShortString and 32-byte MD5 field");

        Check(candidate.Contains("ClientPlugShortStringPolicy.FileNameCapacityBytes", StringComparison.Ordinal) &&
              candidate.Contains("WideCharToMultiByte(", StringComparison.Ordinal) &&
              candidate.Contains("nativeCodePage, 0, source", StringComparison.Ordinal) &&
              candidate.Contains("Encoding.Latin1", StringComparison.Ordinal) &&
              candidate.Contains("FindNext increments the count and may pump before", StringComparison.Ordinal) &&
              !candidate.Contains("if (bytes.Length <= maximumBytes)", StringComparison.Ordinal),
            "candidate anchors native flags-zero best fit, byte truncation, ACP fallback, and pump order");
        Check(candidate.Contains("ItemHeight = 13", StringComparison.Ordinal) &&
              candidate.Contains("TabIndex = 0", StringComparison.Ordinal) &&
              candidate.Contains("TabIndex = 1", StringComparison.Ordinal) &&
              candidate.Contains("\"Tahoma\", 8.25f", StringComparison.Ordinal),
            "candidate anchors DFM font, item height, and control tab order");
    }

    private static void CheckDefaultAcp()
    {
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ja-JP");
            int expected = checked((int)GetACP());
            Encoding viaManifest = ClientPlugManifest.GetWindowsAnsiEncoding();
            Encoding viaPolicy = ClientPlugShortStringPolicy.GetWindowsAnsiEncoding();
            Check(viaManifest.CodePage == expected && viaPolicy.CodePage == expected,
                "default ShortString encoding follows Windows GetACP independently of CurrentCulture");
            Check(viaManifest.EncoderFallback is EncoderReplacementFallback &&
                  viaManifest.DecoderFallback is DecoderReplacementFallback &&
                  ((DecoderReplacementFallback)viaManifest.DecoderFallback).DefaultString == "?",
                "default ACP encoding uses replacement fallbacks for unrepresentable input");
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    private static void CheckEncodingResolution()
    {
        Check(ClientPlugShortStringPolicy.TryCreateAnsiEncoding(936, out Encoding cp936) &&
              cp936.CodePage == 936,
            "valid CP936 input resolves to a managed CP936 encoder");

        int[] invalidCodePages = [int.MinValue, -1, 0, 42, ushort.MaxValue + 1, int.MaxValue];
        foreach (int codePage in invalidCodePages)
        {
            bool resolved = ClientPlugShortStringPolicy.TryCreateAnsiEncoding(codePage, out Encoding fallback);
            Check(!resolved &&
                  fallback.CodePage == Encoding.Latin1.CodePage &&
                  fallback.DecoderFallback is DecoderReplacementFallback &&
                  fallback.GetBytes("A\u4E2DB").SequenceEqual(new byte[] { 0x41, 0x3F, 0x42 }),
                $"invalid ACP value {codePage} is rejected and falls back to replacement-safe Latin-1");
        }

        Check(ClientPlugShortStringPolicy.ResolveWindowsAnsiEncoding(936).CodePage == 936,
            "the public-style uint ACP path resolves a valid Windows code page");
        uint[] invalidActiveCodePages =
        [
            0u,
            42u,
            ushort.MaxValue + 1u,
            (uint)int.MaxValue + 1u,
            uint.MaxValue
        ];
        foreach (uint codePage in invalidActiveCodePages)
        {
            Encoding fallback = ClientPlugShortStringPolicy.ResolveWindowsAnsiEncoding(codePage);
            Check(fallback.CodePage == Encoding.Latin1.CodePage &&
                  fallback.GetBytes("A\u4E2DB").SequenceEqual(new byte[] { 0x41, 0x3F, 0x42 }),
                $"uint ACP value {codePage} resolves to replacement-safe Latin-1");
        }
    }

    private static void CheckShortStringPolicy()
    {
        Encoding cp936 = CreateEncoding(936);
        Encoding cp1252 = CreateEncoding(1252);
        Encoding utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

        Check(Fit(null, 255, cp936) == string.Empty &&
              Fit(string.Empty, 255, cp936) == string.Empty &&
              Fit("not empty", 0, cp936) == string.Empty,
            "null, empty, and zero-capacity ShortString inputs produce an empty string");
        Check(Throws<ArgumentOutOfRangeException>(() => Fit("x", -1, cp936)),
            "a negative ShortString byte capacity is rejected");
        Check(Throws<ArgumentNullException>(() => Fit("x", 255, null!)),
            "a null encoding is rejected");

        string ascii255 = new('A', 255);
        Check(Fit(ascii255, 255, cp936) == ascii255 &&
              Fit(ascii255 + "Z", 255, cp936) == ascii255,
            "ASCII file names retain exactly 255 bytes and exclude byte 256");

        string chinese127 = new('\u4E2D', 127);
        string chinese128 = new('\u4E2D', 128);
        Check(cp936.GetByteCount(chinese127) == 254 &&
              Fit(chinese127 + "Z", 255, cp936) == chinese127 + "Z",
            "127 CP936 double-byte characters plus one ASCII byte fit 255 bytes exactly");
        string splitChinese = Fit(chinese128, 255, cp936);
        string expectedSplit = chinese127 + "?";
        Check(cp936.GetByteCount(chinese128) == 256 &&
              splitChinese == expectedSplit &&
              cp936.GetByteCount(splitChinese) == 255,
            "byte 255 cutting a CP936 lead byte decodes that incomplete tail as '?'");
        byte[] rawFirst255 = cp936.GetBytes(chinese128)[..255];
        char[] oracleBuffer = new char[255];
        int oracleLength = MultiByteToWideChar(
            936, 0, rawFirst255, rawFirst255.Length, oracleBuffer, oracleBuffer.Length);
        Check(oracleLength == 128 &&
              new string(oracleBuffer, 0, oracleLength) == expectedSplit,
            "an independent Win32 CP936 decode confirms the partial DBCS tail is U+003F ('?')");
        Check(Fit("A" + chinese128, 255, cp936) == "A" + chinese127 &&
              cp936.GetByteCount("A" + chinese127) == 255,
            "a multibyte tail cut exactly on a character boundary adds no replacement character");

        string utf8Chinese85 = new('\u6C49', 85);
        string utf8Chinese86 = new('\u6C49', 86);
        Check(utf8.GetByteCount(utf8Chinese85) == 255 &&
              Fit(utf8Chinese85, 255, utf8) == utf8Chinese85 &&
              Fit(utf8Chinese86, 255, utf8) == utf8Chinese85,
            "an explicitly injected UTF-8 encoding is measured and truncated by bytes");

        Check(Fit("A\u00A6B", 255, cp936) == "A|B" &&
              Fit("A\u00B2B", 255, cp936) == "A2B",
            "CP936 uses Windows flags-zero best-fit mappings before the byte cap");
        Check(Fit("A\u03A9B", 255, cp1252) == "AOB" &&
              Fit("A\u4E2DB", 255, cp1252) == "A?B",
            "CP1252 uses Windows best fit and '?' for unmappable characters");
        Check(Fit("A\uD800B", 255, cp1252) == "A?B",
            "an invalid lone surrogate is canonicalized instead of escaping from the ACP conversion");
        Check(Fit(new string('A', 254) + "\u03A9", 255, cp1252) == new string('A', 254) + "O",
            "best fit is applied before enforcing the byte boundary");
        string splitWithLeadByte = Fit(new string('A', 254) + "\u4E2D", 255, cp936);
        Check(splitWithLeadByte == new string('A', 254) + "?" &&
              cp936.GetByteCount(splitWithLeadByte) == 255,
            "a best-fit-capable code page still decodes a partial trailing DBCS byte as '?'");
    }

    private static void CheckManifest(string root, Encoding cp936)
    {
        string normalRoot = Path.Combine(root, "normal");
        string normalPlugins = Path.Combine(normalRoot, "PlugClient");
        Directory.CreateDirectory(normalPlugins);
        string a = Path.Combine(normalPlugins, "a.dll");
        string b = Path.Combine(normalPlugins, "b.dll");
        byte[] aBytes = [0, 1, 2, 253, 254, 255];
        byte[] bBytes = Encoding.UTF8.GetBytes("plugin two\n\u6C49\u5B57");
        File.WriteAllBytes(a, aBytes);
        File.WriteAllBytes(b, bBytes);

        var host = new RecordingHost(normalRoot);
        host.Entries.Add(a);
        host.Entries.Add(b);
        var manifest = new ClientPlugManifest(host, cp936);
        manifest.Reload();
        Check(manifest.Plugins.Count == 2 &&
              manifest.Plugins[0] == new PlugClientInfo(a, Convert.ToHexString(MD5.HashData(aBytes)).ToLowerInvariant()) &&
              manifest.Plugins[1] == new PlugClientInfo(b, Convert.ToHexString(MD5.HashData(bBytes)).ToLowerInvariant()),
            "manifest preserves enumeration order and lower-case MD5 values");
        string joined = string.Join(Environment.NewLine, manifest.Plugins.Select(plugin => plugin.Md5));
        byte[] raw = cp936.GetBytes(joined);
        byte[] encoded = EDcode.EncodeString(raw);
        Check(manifest.Md5ListLength == raw.Length &&
              manifest.EncodedMd5List == cp936.GetString(encoded) &&
              manifest.Md5ListCrc == CheckUnit.BufferCrc(encoded, encoded.Length),
            "manifest length, six-bit encoded text, and CRC use the stored MD5 list");
        Check(host.ProcessCount == 0, "FindFirst does not advance the hundred-result pump counter");

        host.Entries.Clear();
        manifest.Reload();
        Check(manifest.Plugins.Count == 0 &&
              manifest.EncodedMd5List == string.Empty &&
              manifest.Md5ListLength == 0 &&
              manifest.Md5ListCrc == 0,
            "a no-result reload clears plugins and manifest state");

        string fitRoot = Path.Combine(root, "best-fit");
        string fitPlugins = Path.Combine(fitRoot, "PlugClient");
        Directory.CreateDirectory(fitPlugins);
        string brokenBarPath = Path.Combine(fitPlugins, "A\u00A6B.dll");
        File.WriteAllBytes(brokenBarPath, [1, 2, 3, 4]);
        var fitHost = new RecordingHost(fitRoot);
        fitHost.Entries.Add(brokenBarPath);
        var fitManifest = new ClientPlugManifest(fitHost, cp936);
        fitManifest.Reload();
        string bestFitStoredPath = Path.Combine(fitPlugins, "A|B.dll");
        Check(fitManifest.Plugins.Count == 1 &&
              fitManifest.Plugins[0].FileName == bestFitStoredPath &&
              fitManifest.Plugins[0].Md5 == EmptyMd5,
            "CP936 best fit changes the stored sFileName before MD5 attempts to open it");

        var longHost = new RecordingHost(fitRoot);
        string prefix = fitPlugins + Path.DirectorySeparatorChar;
        int prefixBytes = cp936.GetByteCount(prefix);
        Check(prefixBytes < 254, "the temporary fixture prefix leaves room for the 255-byte path boundary");
        int asciiPadding = 254 - prefixBytes;
        string longInput = prefix + new string('x', asciiPadding) + "\u4E2D.dll";
        longHost.Entries.Add(longInput);
        var longManifest = new ClientPlugManifest(longHost, cp936);
        longManifest.Reload();
        string expectedLongName = prefix + new string('x', asciiPadding) + "?";
        Check(longManifest.Plugins.Count == 1 &&
              longManifest.Plugins[0].FileName == expectedLongName &&
              cp936.GetByteCount(longManifest.Plugins[0].FileName) == 255 &&
              longManifest.Plugins[0].Md5 == EmptyMd5,
            "manifest stores the 255-byte canonical path with a decoded '?' tail and hashes that stored value");

        string orderRoot = Path.Combine(root, "order");
        string orderPlugins = Path.Combine(orderRoot, "PlugClient");
        Directory.CreateDirectory(orderPlugins);
        var orderedHost = new RecordingHost(orderRoot);
        for (int index = 0; index < 102; index++)
        {
            string path = Path.Combine(orderPlugins, $"p{index:D3}.dll");
            File.WriteAllBytes(path, [(byte)index]);
            orderedHost.Entries.Add(path);
        }

        var orderedManifest = new ClientPlugManifest(orderedHost, cp936);
        int countWhenPumped = -1;
        orderedHost.OnProcessMessages = () => countWhenPumped = orderedManifest.Plugins.Count;
        orderedManifest.Reload();
        Check(orderedHost.ProcessCount == 1 &&
              countWhenPumped == 100 &&
              orderedManifest.Plugins.Count == 102,
            "the 100th FindNext pumps before hashing and adding that result");

        var terminatingHost = new RecordingHost(orderRoot);
        terminatingHost.Entries.AddRange(orderedHost.Entries);
        var terminatingManifest = new ClientPlugManifest(terminatingHost, cp936);
        terminatingHost.OnProcessMessages = () => terminatingHost.Terminated = true;
        terminatingManifest.Reload();
        Check(terminatingHost.ProcessCount == 1 &&
              terminatingManifest.Plugins.Count == 101,
            "termination raised by the 100th-result pump still stores that result, then stops before FindNext 101");

        var initiallyTerminatingHost = new RecordingHost(orderRoot) { Terminated = true };
        initiallyTerminatingHost.Entries.AddRange(orderedHost.Entries);
        var initiallyTerminatingManifest = new ClientPlugManifest(initiallyTerminatingHost, cp936);
        initiallyTerminatingManifest.Reload();
        Check(initiallyTerminatingHost.ProcessCount == 0 &&
              initiallyTerminatingManifest.Plugins.Count == 1,
            "FindFirst is still processed when Application.Terminated is already true");
    }

    private static void CheckForm(string root, Encoding cp936)
    {
        string formRoot = Path.Combine(root, "form");
        string formPlugins = Path.Combine(formRoot, "PlugClient");
        Directory.CreateDirectory(formPlugins);
        var host = new RecordingHost(formRoot);
        for (int index = 0; index < 2; index++)
        {
            string path = Path.Combine(formPlugins, $"plugin{index}.dll");
            File.WriteAllBytes(path, [(byte)(index + 1)]);
            host.Entries.Add(path);
        }

        var manifest = new ClientPlugManifest(host, cp936);
        manifest.Reload();
        string thirdPath = Path.Combine(formPlugins, "plugin2.dll");
        File.WriteAllBytes(thirdPath, [3]);
        host.Entries.Add(thirdPath);

        using var form = new TFrmClientPlugManager(host, manifest);
        Check(form.Name == "FrmClientPlugManager" &&
              form.Text == "\u5BA2\u6237\u7AEF\u63D2\u4EF6\u7BA1\u7406" &&
              form.ClientSize == new System.Drawing.Size(625, 243) &&
              form.FormBorderStyle == FormBorderStyle.FixedDialog &&
              form.StartPosition == FormStartPosition.CenterParent &&
              !form.MaximizeBox &&
              !form.MinimizeBox &&
              form.BackColor == System.Drawing.SystemColors.Control &&
              form.ForeColor == System.Drawing.SystemColors.WindowText &&
              form.AutoScaleMode == AutoScaleMode.None &&
              form.Font.Name == "Tahoma" &&
              Math.Abs(form.Font.SizeInPoints - 8.25f) < 0.01f,
            "form defaults match the DFM caption, client size, fixed-dialog style, centering, and Tahoma font");

        Check(form.ListBoxPlugin.Name == "ListBoxPlugin" &&
              form.ListBoxPlugin.Bounds == new System.Drawing.Rectangle(9, 9, 518, 217) &&
              form.ListBoxPlugin.ItemHeight == 13 &&
              form.ListBoxPlugin.TabIndex == 0 &&
              !form.ListBoxPlugin.IntegralHeight &&
              form.ListBoxPlugin.Enabled &&
              form.ListBoxPlugin.Items.Count == 0,
            "ListBoxPlugin matches the DFM geometry/item height/default state and starts empty");
        Check(form.ButtonRef.Name == "ButtonRef" &&
              form.ButtonRef.Bounds == new System.Drawing.Rectangle(534, 9, 81, 27) &&
              form.ButtonRef.Text == "\u5237\u65B0(&R)" &&
              form.ButtonRef.TabIndex == 1 &&
              form.ButtonRef.Enabled,
            "ButtonRef matches DFM geometry, caption, tab order, and default-enabled state");

        form.ShowInTaskbar = false;
        form.Show();
        Application.DoEvents();
        Check(form.Visible &&
              form.ListBoxPlugin.Visible &&
              form.ButtonRef.Visible &&
              form.ButtonRef.Enabled,
            "the visible form keeps the DFM default-visible controls and enabled refresh button");

        int modalItems = -1;
        bool buttonEnabledInModal = false;
        host.OnModal = displayed =>
        {
            var manager = (TFrmClientPlugManager)displayed;
            modalItems = manager.ListBoxPlugin.Items.Count;
            buttonEnabledInModal = manager.ButtonRef.Enabled;
        };
        DialogResult openResult = form.Open();
        Check(openResult == DialogResult.Cancel &&
              modalItems == 2 &&
              buttonEnabledInModal &&
              form.ButtonRef.Enabled,
            "Open displays the existing two-item snapshot without rescanning and leaves refresh enabled");

        int sentItems = -1;
        bool enabledWhenSent = false;
        bool visibleWhenSent = false;
        host.OnSend = () =>
        {
            sentItems = form.ListBoxPlugin.Items.Count;
            enabledWhenSent = form.ButtonRef.Enabled;
            visibleWhenSent = form.ButtonRef.Visible;
        };
        form.ButtonRef.PerformClick();
        Application.DoEvents();
        Check(host.SendCount == 1 &&
              sentItems == 3 &&
              enabledWhenSent &&
              visibleWhenSent &&
              form.ButtonRef.Enabled &&
              form.ButtonRef.Visible &&
              form.ListBoxPlugin.Items.Count == 3,
            "ButtonRefClick reloads, rebuilds the list, sends the client list last, and never disables the button");

        form.Close();
    }

    private static Encoding CreateEncoding(int codePage) =>
        Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);

    private static string Fit(string? value, int maximumBytes, Encoding encoding) =>
        ClientPlugShortStringPolicy.Fit(value, maximumBytes, encoding);

    private static string Read(string directory, string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, directory, fileName));

    private static void CheckCount(string source, string value, int expected, string message)
    {
        int actual = 0;
        int index = 0;
        while ((index = source.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            actual++;
            index += value.Length;
        }
        Check(actual == expected, $"{message} (expected {expected} occurrences, got {actual})");
    }

    private static bool Throws<TException>(Action action)
        where TException : Exception
    {
        try
        {
            action();
            return false;
        }
        catch (TException)
        {
            return true;
        }
    }

    private static void RunOnSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                error = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
            throw new InvalidOperationException("STA form validation failed.", error);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("FAILED: " + message);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    [DllImport("kernel32.dll", EntryPoint = "MultiByteToWideChar",
        CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MultiByteToWideChar(
        uint codePage,
        uint flags,
        byte[] source,
        int sourceLength,
        [Out] char[] destination,
        int destinationLength);
}

internal sealed class RecordingHost(string executableDirectory) : IClientPlugManagerHost
{
    public string ExecutableDirectory { get; } = executableDirectory;
    public List<string> Entries { get; } = [];
    public bool Terminated { get; set; }
    public bool IsTerminated => Terminated;
    public int ProcessCount { get; private set; }
    public int SendCount { get; private set; }
    public Action? OnProcessMessages { get; set; }
    public Action? OnSend { get; set; }
    public Action<Form>? OnModal { get; set; }

    public IEnumerable<string> EnumerateDllFiles(string directory) => Entries;

    public void ProcessMessages()
    {
        ProcessCount++;
        OnProcessMessages?.Invoke();
    }

    public void SendPlugClientList()
    {
        SendCount++;
        OnSend?.Invoke();
    }

    public DialogResult ShowModal(Form form)
    {
        OnModal?.Invoke(form);
        return DialogResult.Cancel;
    }
}

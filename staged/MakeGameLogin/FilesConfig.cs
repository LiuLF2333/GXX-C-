using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;
using UnitDes = GameOfGeeM2.CSharp.Launcher.ClientDatBuilder.UnitDes;

namespace GameOfGeeM2.CSharp.MakeGameLogin;

/// <summary>
/// Shared state for the recovered FilesConfig dialog. Supply the same six lists and
/// resource directory value used by the launcher so scans, Main's startup loader, and
/// saves observe one copy of the configuration.
/// </summary>
public sealed class FilesConfigContext
{
    public IList<string>[] FileLists { get; } = Enumerable.Range(0, 6)
        .Select(_ => (IList<string>)new List<string>()).ToArray();
    public string ResourceDirectoryName { get; set; } = string.Empty;
    public string RuleDirectory { get; set; } = AppContext.BaseDirectory;
    public bool ResourcesChanged { get; set; }
    public Encoding LegacyEncoding { get; set; } = FilesConfigEncoding.WindowsAnsi;
}

internal static class FilesConfigEncoding
{
    public static Encoding WindowsAnsi
    {
        get
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
        }
    }
}

/// <summary>
/// C# port of the recovered TFrmFilesDlg. The original VCL controls are represented
/// by WinForms controls; the dialog's file lists, rule files and PAK header algorithms
/// retain the source behavior. The context must be shared with the launcher Main port.
/// </summary>
public sealed class FilesConfigForm : Form
{
    private const int HeaderInfoSize = 10;
    private const int PakHeaderSize = 256;
    private const int CheckCodeLengthOffset = 68;
    private const int CheckCodeTextOffset = 69;
    private const uint PakEncryptionKey = 0x0DC6DAC1E;
    private const string DefaultPakPassword = "GEEM2";
    private const string LzHeadPassword = "442517066";
    private static readonly string[] LzCheckCodes = ["D3DM2", "HXM2", "HeroM2", "HeroM2.", "HXM2.", "FreeMF"];
    private static readonly string[] ResourceExtensions = [".PAK", ".WIL", ".WZL", ".WIX", ".WZX", ".WIS"];

    private readonly FilesConfigContext _context;
    private readonly TabControl _pages = new() { Dock = DockStyle.Fill };
    private readonly TextBox _wil = CreateMemo();
    private readonly TextBox _wzl = CreateMemo();
    private readonly TextBox _data = CreateMemo();
    private readonly TextBox _map = CreateMemo();
    private readonly TextBox _wav = CreateMemo();
    private readonly DataGridView _pak = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };

    public static FilesConfigContext? SharedContext { get; set; }

    public FilesConfigForm(FilesConfigContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        Text = "资源读取规则";
        Width = 900;
        Height = 620;
        StartPosition = FormStartPosition.CenterParent;
        BuildUi();
        RefreshFromSharedState();
    }

    /// <summary>Matches the original procedure entry: show the shared modal form.</summary>
    public static void ShowFilesDlg(IWin32Window? owner = null)
    {
        var context = SharedContext ?? throw new InvalidOperationException("Set FilesConfigForm.SharedContext to the launcher's shared rule state first.");
        using var form = new FilesConfigForm(context);
        form.ShowDialog(owner);
    }

    /// <summary>Equivalent of the source radio-group click handler.</summary>
    public void MarkResourcesChanged() => _context.ResourcesChanged = true;

    private static TextBox CreateMemo() => new()
    {
        Multiline = true,
        AcceptsReturn = true,
        AcceptsTab = true,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        Dock = DockStyle.Fill,
        Font = new System.Drawing.Font("Consolas", 9F)
    };

    private void BuildUi()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        Controls.Add(root);
        root.Controls.Add(_pages, 0, 0);

        AddMemoPage("Wil", _wil);
        AddMemoPage("Wzl", _wzl);
        AddPakPage();
        AddMemoPage("Data", _data);
        AddMemoPage("Map", _map);
        AddMemoPage("Wav", _wav);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8, 4, 8, 4) };
        var save = new Button { Text = "保存", Width = 100 };
        save.Click += (_, _) => SaveRules();
        var scan = new Button { Text = "读取客户端目录", Width = 140 };
        scan.Click += (_, _) => ScanClient();
        var delWil = new Button { Text = "Wil 去重", Width = 100 };
        delWil.Click += (_, _) => RemoveWilEntriesAlsoInWzl();
        var delWzl = new Button { Text = "Wzl 去重", Width = 100 };
        delWzl.Click += (_, _) => RemoveWzlEntriesAlsoInWil();
        buttons.Controls.Add(save);
        buttons.Controls.Add(scan);
        buttons.Controls.Add(delWzl);
        buttons.Controls.Add(delWil);
        root.Controls.Add(buttons, 0, 1);
    }

    private void AddMemoPage(string title, Control memo)
    {
        var page = new TabPage(title);
        page.Controls.Add(memo);
        _pages.TabPages.Add(page);
    }

    private void AddPakPage()
    {
        var page = new TabPage("Pak");
        _pak.Columns.Add("Index", "序号");
        _pak.Columns.Add("File", "文件");
        _pak.Columns.Add("Password", "密码");
        _pak.Columns.Add("Status", "状态");
        _pak.Columns[0].FillWeight = 12;
        _pak.Columns[1].FillWeight = 52;
        _pak.Columns[2].FillWeight = 20;
        _pak.Columns[3].FillWeight = 22;
        _pak.CellPainting += PaintPakCell;
        page.Controls.Add(_pak);
        _pages.TabPages.Add(page);
    }

    private void RefreshFromSharedState()
    {
        SetMemo(_wil, _context.FileLists[0]);
        SetMemo(_wzl, _context.FileLists[1]);
        SetMemo(_data, _context.FileLists[3]);
        SetMemo(_map, _context.FileLists[4]);
        SetMemo(_wav, _context.FileLists[5]);
        RefreshPakGrid();
        _pages.SelectedIndex = 0;
    }

    private static void SetMemo(TextBox memo, IEnumerable<string> lines) => memo.Lines = lines.ToArray();

    private void RefreshPakGrid()
    {
        _pak.Rows.Clear();
        for (var i = 0; i < _context.FileLists[2].Count; i++)
        {
            var line = _context.FileLists[2][i] ?? string.Empty;
            var split = line.IndexOf('|');
            var file = split >= 0 ? line[..split] : string.Empty;
            var password = split >= 0 ? line[(split + 1)..] : string.Empty;
            var status = !File.Exists(file) ? "×文件不存在" : IsPakFile(file, password) ? "√密码正确" : "×密码错误！！";
            _pak.Rows.Add(i.ToString(CultureInfo.InvariantCulture), file, password, status);
        }
    }

    private void PaintPakCell(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        var status = Convert.ToString(_pak.Rows[e.RowIndex].Cells[3].Value) ?? string.Empty;
        e.CellStyle!.ForeColor = status.Contains("密码正确", StringComparison.Ordinal) ? System.Drawing.Color.Red
            : status.Contains("密码错误", StringComparison.Ordinal) ? System.Drawing.Color.Blue
            : status.Contains("文件不存在", StringComparison.Ordinal) ? System.Drawing.Color.Gray
            : System.Drawing.Color.Black;
    }

    private static List<string> RemoveBlankLines(TextBox memo) => memo.Lines
        // Delphi SysUtils.Trim removes only characters <= #32 at the ends. A line
        // containing (for example) NBSP is therefore data, even though .NET's
        // Unicode whitespace helpers would classify it as blank.
        .Where(static line => line.Any(static character => character > '\x20'))
        .ToList();

    private void SaveRules()
    {
        var baseDir = string.IsNullOrWhiteSpace(_context.RuleDirectory) ? AppContext.BaseDirectory : _context.RuleDirectory;
        Directory.CreateDirectory(baseDir);
        SaveMemo(0, _wil, Path.Combine(baseDir, "Wil.txt"));
        SaveMemo(1, _wzl, Path.Combine(baseDir, "Wzl.txt"));

        var pakRows = new List<string>();
        for (var row = 0; row < _pak.Rows.Count; row++)
        {
            var file = Cell(row, 1);
            if (file.Length == 0) continue;
            var password = Cell(row, 2);
            var checkPassword = password.Length == 0 ? DefaultPakPassword : password;
            string status;
            string savedPassword;
            if (!File.Exists(file))
            {
                status = "×文件不存在";
                savedPassword = password;
            }
            else if (IsPakFile(file, checkPassword))
            {
                status = "√密码正确";
                savedPassword = checkPassword;
            }
            else
            {
                status = "×密码错误！！";
                savedPassword = password;
            }
            _pak.Rows[row].Cells[3].Value = status;
            pakRows.Add(file + "|" + savedPassword);
        }
        _context.FileLists[2].Clear();
        foreach (var line in pakRows) _context.FileLists[2].Add(line);
        SaveList(_context.FileLists[2], Path.Combine(baseDir, "Pak.txt"));
        RefreshPakGrid();

        SaveMemo(3, _data, Path.Combine(baseDir, "Data.txt"));
        SaveMemo(4, _map, Path.Combine(baseDir, "Map.txt"));
        SaveMemo(5, _wav, Path.Combine(baseDir, "Wav.txt"));
        MessageBox.Show(this, "保存成功！", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private string Cell(int row, int column) => Convert.ToString(_pak.Rows[row].Cells[column].Value) ?? string.Empty;

    private void SaveMemo(int index, TextBox memo, string path)
    {
        var lines = RemoveBlankLines(memo);
        memo.Lines = lines.ToArray();
        _context.FileLists[index].Clear();
        foreach (var line in lines) _context.FileLists[index].Add(line);
        SaveList(_context.FileLists[index], path);
    }

    private void SaveList(IEnumerable<string> items, string path)
    {
        File.WriteAllLines(path, items, _context.LegacyEncoding);
    }

    private void RemoveWilEntriesAlsoInWzl()
    {
        var wzl = new HashSet<string>(_wzl.Lines, StringComparer.OrdinalIgnoreCase);
        _wil.Lines = _wil.Lines.Where(line => !wzl.Contains(line)).ToArray();
    }

    private void RemoveWzlEntriesAlsoInWil()
    {
        var wil = new HashSet<string>(_wil.Lines, StringComparer.OrdinalIgnoreCase);
        _wzl.Lines = _wzl.Lines.Where(line => !wil.Contains(line)).ToArray();
    }

    private void ScanClient()
    {
        using var picker = new FolderBrowserDialog { Description = "请选择传奇完整客户端目录", UseDescriptionForTitle = true, ShowNewFolderButton = true };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        foreach (var list in _context.FileLists) list.Clear();
        var client = Path.EndsInDirectorySeparator(picker.SelectedPath) ? picker.SelectedPath : picker.SelectedPath + Path.DirectorySeparatorChar;
        CollectClientFiles(client + "Data", false, 1);
        CollectClientFiles(Path.Combine(client, _context.ResourceDirectoryName, "Graphics"), true, 1);
        CollectClientFiles(Path.Combine(client, _context.ResourceDirectoryName, "Graphics"), true, 2);
        CollectClientFiles(client + "Data", false, 2);
        CollectClientFiles(Path.Combine(client, _context.ResourceDirectoryName, "Data"), false, 2);
        CollectClientFiles(Path.Combine(client, _context.ResourceDirectoryName, "Data"), true, 3);
        CollectClientFiles(Path.Combine(client, _context.ResourceDirectoryName, "Map"), true, 4);
        CollectClientFiles(Path.Combine(client, _context.ResourceDirectoryName, "Wav"), true, 5);

        // Reproduce the recovered cross-list pass, including the legacy double-directory
        // concatenation in TargetWil/TargetWzl. This operation therefore normally keeps
        // matching files, as did the original executable.
        foreach (var pakLine in _context.FileLists[2])
        {
            var split = pakLine.IndexOf('|');
            var pakPath = split >= 0 ? pakLine[..split] : pakLine;
            var pattern = "\\" + _context.ResourceDirectoryName + "\\";
            var found = pakPath.IndexOf(pattern, StringComparison.OrdinalIgnoreCase);
            if (found < 0) continue;
            var tail = pakPath[(found + pattern.Length)..];
            var clientPakPath = client + tail;
            var targetWil = Path.GetDirectoryName(clientPakPath) + Path.DirectorySeparatorChar + Path.ChangeExtension(clientPakPath, ".wil");
            var targetWzl = Path.GetDirectoryName(clientPakPath) + Path.DirectorySeparatorChar + Path.ChangeExtension(clientPakPath, ".wzl");
            RemoveFirstIgnoreCase(_context.FileLists[0], targetWil);
            RemoveFirstIgnoreCase(_context.FileLists[1], targetWzl);
        }

        SetMemo(_wil, _context.FileLists[0]);
        SetMemo(_wzl, _context.FileLists[1]);
        SetMemo(_data, _context.FileLists[3]);
        SetMemo(_map, _context.FileLists[4]);
        SetMemo(_wav, _context.FileLists[5]);
        RefreshPakGrid();
    }

    private static void RemoveFirstIgnoreCase(IList<string> items, string target)
    {
        for (var i = items.Count - 1; i >= 0; i--)
            if (string.Equals(items[i], target, StringComparison.OrdinalIgnoreCase))
            {
                items.RemoveAt(i);
                return;
            }
    }

    private void CollectClientFiles(string path, bool recurse, int kind)
    {
        FilesConfigClientScanner.Collect(
            path,
            recurse,
            EnumerateClientDirectory,
            () =>
            {
                Application.DoEvents();
                return !IsDisposed && !Disposing;
            },
            file =>
            {
                var ext = Path.GetExtension(file).ToUpperInvariant();
                var index = kind switch
                {
                    1 when ext == ".WIL" => 0,
                    1 when ext == ".WZL" => 1,
                    2 when ext == ".PAK" => 2,
                    3 when !ResourceExtensions.Contains(ext, StringComparer.Ordinal) => 3,
                    4 when !ResourceExtensions.Contains(ext, StringComparer.Ordinal) => 4,
                    5 when !ResourceExtensions.Contains(ext, StringComparer.Ordinal) => 5,
                    _ => -1
                };
                if (index >= 0) _context.FileLists[index].Add(file);
            });
    }

    private static IEnumerable<FilesConfigClientScanner.Entry> EnumerateClientDirectory(string path)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(path))
        {
            bool isDirectory;
            try
            {
                isDirectory = (File.GetAttributes(entry) & FileAttributes.Directory) != 0;
            }
            catch (UnauthorizedAccessException) { continue; }
            catch (IOException) { continue; }
            yield return new FilesConfigClientScanner.Entry(entry, isDirectory);
        }
    }

    /// <summary>Checks the original GEEM2/GEEPAK2/GEEPAK3/HXM2 header password variants.</summary>
    public static bool IsPakFile(string fileName, string password)
    {
        if (!File.Exists(fileName)) return false;
        try
        {
            using var stream = new FileStream(fileName, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
            var head = new byte[HeaderInfoSize];
            if (ReadAt(stream, 0, head) != head.Length) return false;
            var magicLength = head[0];
            var magic = magicLength <= head.Length - 1 ? Encoding.Latin1.GetString(head, 1, magicLength) : string.Empty;
            var kind = -1;
            if (magic.Length >= 5 && magic[..5].Equals("GEEM2", StringComparison.OrdinalIgnoreCase)) kind = 0;
            else if (magic.Length >= 7 && magic[..7].Equals("GEEPAK2", StringComparison.OrdinalIgnoreCase)) kind = 1;
            else if (magic.Length >= 7 && magic[..7].Equals("GEEPAK3", StringComparison.OrdinalIgnoreCase)) kind = 2;
            else if (Encoding.Latin1.GetString(head, 0, 4).Equals("HXM2", StringComparison.OrdinalIgnoreCase)) kind = 3;
            if (kind < 0) return false;

            var raw = new byte[PakHeaderSize];
            var plain = new byte[PakHeaderSize];
            Span<byte> chain = stackalloc byte[20];
            Span<uint> keyData = stackalloc uint[32];
            if (kind == 3)
            {
                if (ReadAt(stream, 5, raw) != PakHeaderSize) return false;
                raw = UnitDes.DecryptDes(raw, Encoding.Latin1.GetBytes(LzHeadPassword));
                raw.CopyTo(plain, 0);
                UnitDes.GetKeyData(password, chain, keyData);
                var name = DecryptCheckCode(plain, chain, keyData);
                return LzCheckCodes.Contains(name, StringComparer.Ordinal);
            }

            UnitDes.GetKeyDataPak(password, chain, keyData);
            if (ReadAt(stream, HeaderInfoSize, raw) != PakHeaderSize) return false;
            var fixedPassword = Encoding.ASCII.GetBytes(PakEncryptionKey.ToString(CultureInfo.InvariantCulture));
            switch (kind)
            {
                case 0:
                    plain = UnitDes.DecryptDes(raw, fixedPassword);
                    break;
                case 1:
                    plain = DesUtils.DecryptDesNew(raw, Encoding.ASCII.GetString(fixedPassword));
                    break;
                case 2:
                    Span<uint> pak3 = stackalloc uint[64];
                    InitPak3Password(keyData, chain, pak3);
                    var aesKey = new byte[16];
                    MemoryMarshal.AsBytes(pak3).Slice(0, 16).CopyTo(aesKey);
                    AESUtils.AESDecrypt(aesKey, aesKey.Length, raw, plain, PakHeaderSize);
                    break;
            }
            return DecryptCheckCode(plain, chain, keyData) == "GEEM2";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or CryptographicException)
        {
            return false;
        }
    }

    private static int ReadAt(FileStream stream, long offset, byte[] buffer)
    {
        stream.Seek(offset, SeekOrigin.Begin);
        var total = 0;
        while (total < buffer.Length)
        {
            var read = stream.Read(buffer, total, buffer.Length - total);
            if (read == 0) break;
            total += read;
        }
        return total;
    }

    private static string DecryptCheckCode(byte[] plain, Span<byte> chain, ReadOnlySpan<uint> keyData)
    {
        var length = plain[CheckCodeLengthOffset];
        if (length <= 0 || length > PakHeaderSize - CheckCodeTextOffset) return string.Empty;
        var result = new byte[length];
        UnitDes.DecryptCBC(plain.AsSpan(CheckCodeTextOffset, length), result, chain, keyData);
        return Encoding.Latin1.GetString(result);
    }

    private static void InitPak3Password(ReadOnlySpan<uint> keyData, ReadOnlySpan<byte> chain, Span<uint> output)
    {
        output.Clear();
        for (var i = 0; i < 32; i++) output[i * 2] = keyData[31 - i];
        output[1] = BinaryPrimitives.ReadUInt32LittleEndian(chain[..4]);
        output[7] = BinaryPrimitives.ReadUInt32LittleEndian(chain.Slice(4, 4));
        output[11] = BinaryPrimitives.ReadUInt32LittleEndian(chain.Slice(8, 4));
        output[13] = BinaryPrimitives.ReadUInt32LittleEndian(chain.Slice(12, 4));
        output[15] = BinaryPrimitives.ReadUInt32LittleEndian(chain.Slice(16, 4));

        uint a = 0xBCA24215, b = 0xBD194331, c = 0xB99EAC12;
        var len = keyData.Length;
        var k = 0;
        unchecked
        {
            while (len >= 3)
            {
                a += keyData[k]; b += keyData[k + 1]; c += keyData[k + 2];
                Mix(ref a, ref b, ref c, 8, 9, 13); Mix(ref a, ref b, ref c, 9, 6, 4); Mix(ref a, ref b, ref c, 8, 3, 15);
                k += 3; len -= 3;
            }
            c += (uint)keyData.Length;
            if (len >= 1) a += keyData[k];
            if (len >= 2) a += keyData[k + 1];
            Mix(ref a, ref b, ref c, 4, 9, 19); Mix(ref a, ref b, ref c, 11, 14, 5); Mix(ref a, ref b, ref c, 9, 12, 3);
            output[3] = a; output[5] = b; output[9] = c;

            c = 1315423911;
            for (var i = 0; i <= 16; i++) c ^= (c << 5) + output[i] + (c >> 2);
            output[17] = c;
            c = 5381;
            for (var i = 0; i <= 17; i++) c = ((c << 5) + c) + output[i];
            output[19] = c;

            for (var i = 10; i <= 31; i++)
            {
                len = i * 2; k = 0; a = 0x16B997C8; b = 0x48744D94; c = 0xBA06742F;
                while (len >= 3)
                {
                    a += output[k]; b += output[k + 1]; c += output[k + 2];
                    Mix(ref a, ref b, ref c, 9, 3, 12);
                    a -= b; a -= c; a ^= c >> 11; b -= c; b -= a; b &= a << 7; c -= a; c -= b; c ^= b >> 10;
                    Mix(ref a, ref b, ref c, 4, 1, 8);
                    k += 3; len -= 3;
                }
                c += (uint)(i * 2);
                if (len >= 1) a += output[k];
                if (len >= 2) a += output[k + 1];
                Mix(ref a, ref b, ref c, 11, 1, 15); Mix(ref a, ref b, ref c, 2, 7, 9);
                a -= b; a -= c; a ^= c >> 1; b -= c; b -= a; b ^= a << 3; c -= a; c -= b; c |= b >> 5;
                output[i * 2 + 1] = c;
            }
        }
    }

    private static void Mix(ref uint a, ref uint b, ref uint c, int s1, int s2, int s3)
    {
        unchecked
        {
            a -= b; a -= c; a ^= c >> s1;
            b -= c; b -= a; b ^= a << s2;
            c -= a; c -= b; c ^= b >> s3;
        }
    }
}

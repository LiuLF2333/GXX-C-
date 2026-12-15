using System.Drawing;
using System.Security;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MakeGameLogin;

/// <summary>A file-system result equivalent to the fields used from Delphi TSearchRec.</summary>
public sealed record PluginDirectoryEntry(string Name, bool IsDirectory);

/// <summary>
/// Host boundary for Application.ExeName, the shared gPluginList, Windows FindFirst/FindNext,
/// and Application.ProcessMessages. Enumeration must return only entries matching the supplied
/// wildcard, including matching directories so the Delphi directory filter remains testable.
/// </summary>
public interface IPlugClientConfigHost
{
    string ExecutablePath { get; }
    IList<string> PluginPaths { get; }
    IEnumerable<PluginDirectoryEntry> EnumerateEntries(string folder, string wildcard);
    void ProcessMessages();
}

/// <summary>Pure filtering/path rules recovered from PlugClientConfig.pas.</summary>
public static class PlugClientConfigRules
{
    public const string PluginFolderRelativePath = "补丁文件夹\\Plugin";
    public const string PluginWildcard = "*.dll";

    public static bool IsPluginDllEntry(string name, bool isDirectory)
    {
        ArgumentNullException.ThrowIfNull(name);
        return !isDirectory && name != "." && name != "..";
    }

    public static string GetPluginFolder(string executablePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(executablePath);
        string? executableDirectory = Path.GetDirectoryName(Path.GetFullPath(executablePath));
        if (string.IsNullOrEmpty(executableDirectory))
            throw new ArgumentException("Executable path has no containing directory.", nameof(executablePath));
        return Path.Combine(executableDirectory, "补丁文件夹", "Plugin");
    }
}

/// <summary>
/// Default Windows implementation of the host adapter. The process-wide plugin list belongs to
/// this object and can be shared by the main form and the plugin dialog.
/// </summary>
public sealed class PhysicalPlugClientConfigHost : IPlugClientConfigHost
{
    public PhysicalPlugClientConfigHost(string? executablePath = null)
    {
        ExecutablePath = executablePath ?? Application.ExecutablePath;
    }

    public string ExecutablePath { get; }
    public IList<string> PluginPaths { get; } = new List<string>();

    public IEnumerable<PluginDirectoryEntry> EnumerateEntries(string folder, string wildcard)
    {
        foreach (string path in Directory.EnumerateFileSystemEntries(folder, wildcard, SearchOption.TopDirectoryOnly))
        {
            string name = Path.GetFileName(path);
            FileAttributes attributes = File.GetAttributes(path);
            yield return new PluginDirectoryEntry(name, (attributes & FileAttributes.Directory) != 0);
        }
    }

    public void ProcessMessages() => Application.DoEvents();
}

/// <summary>
/// WinForms port of PlugClientConfig.pas / PlugClientConfig.dfm. The Delphi application creates
/// the form at startup; ShowPlugClientDlg copies the current global list into the list box and
/// shows it, while the Refresh button rescans the patch Plugin folder first.
/// </summary>
public sealed class TFrmPlugClient : Form
{
    private readonly IPlugClientConfigHost _host;
    private readonly ListBox _pluginList;

    public TFrmPlugClient(IPlugClientConfigHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "客户端插件";
        ClientSize = new Size(630, 295);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        AutoScaleMode = AutoScaleMode.None;

        _pluginList = new ListBox
        {
            Name = "ListBoxPlugin",
            Location = new Point(8, 8),
            Size = new Size(613, 251),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            IntegralHeight = false
        };
        Controls.Add(_pluginList);

        var hint = new Label
        {
            Name = "lbl1",
            Text = "插件 DLL 文件放在登录器目录下的补丁文件夹\\Plugin 子文件夹内",
            Location = new Point(8, 271),
            Size = new Size(440, 16),
            ForeColor = Color.Blue,
            Anchor = AnchorStyles.Left | AnchorStyles.Bottom,
            AutoEllipsis = true
        };
        Controls.Add(hint);

        var refresh = new Button
        {
            Name = "ButtonRef",
            Text = "刷新(&R)",
            Location = new Point(547, 265),
            Size = new Size(75, 25),
            Anchor = AnchorStyles.Right | AnchorStyles.Bottom,
            UseVisualStyleBackColor = true
        };
        refresh.Click += (_, _) => RefreshPluginList();
        Controls.Add(refresh);
    }

    public IReadOnlyList<string> DisplayedPlugins => _pluginList.Items.Cast<string>().ToArray();

    /// <summary>The original ShowPlugClientDlg does not rescan; it refreshes display from gPluginList.</summary>
    public void LoadCurrentPluginList()
    {
        _pluginList.BeginUpdate();
        try
        {
            _pluginList.Items.Clear();
            foreach (string plugin in _host.PluginPaths) _pluginList.Items.Add(plugin);
        }
        finally { _pluginList.EndUpdate(); }
    }

    /// <summary>Equivalent of ButtonRefClick: reload the global list, then repopulate the ListBox.</summary>
    public void RefreshPluginList()
    {
        ReloadPluginList(_host);
        LoadCurrentPluginList();
    }

    public static void ReloadPluginList(IPlugClientConfigHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        IList<string> plugins = host.PluginPaths;
        plugins.Clear();
        string folder = PlugClientConfigRules.GetPluginFolder(host.ExecutablePath);

        int count = 0;
        try
        {
            foreach (PluginDirectoryEntry entry in host.EnumerateEntries(folder, PlugClientConfigRules.PluginWildcard))
            {
                if (PlugClientConfigRules.IsPluginDllEntry(entry.Name, entry.IsDirectory))
                    plugins.Add(Path.Combine(folder, entry.Name));

                count++;
                if (count % 100 == 0) host.ProcessMessages();
            }
        }
        catch (DirectoryNotFoundException)
        {
            // Delphi FindFirst failure leaves the just-cleared plugin list empty.
        }
        catch (FileNotFoundException)
        {
            // A missing wildcard target has the same FindFirst result as an empty folder.
        }
        catch (IOException)
        {
            // FindNext reports any enumeration failure with a nonzero status and the Delphi
            // loop ends normally. Directory.EnumerateFileSystemEntries instead surfaces the
            // same failure as IOException while MoveNext runs; keep entries already collected.
        }
        catch (UnauthorizedAccessException)
        {
            // FindFirst reports a non-zero result for an inaccessible folder.
        }
        catch (SecurityException)
        {
            // Match the source's failed FindFirst behavior rather than surfacing an exception.
        }
    }

    public DialogResult ShowCurrentPlugins(IWin32Window? owner = null)
    {
        LoadCurrentPluginList();
        return owner is null ? ShowDialog() : ShowDialog(owner);
    }

    /// <summary>
    /// Equivalent of ShowPlugClientDlg: uses the application-owned form instance, copies the
    /// current gPluginList into its ListBox and returns whether ShowModal yielded mrOK.
    /// </summary>
    public static bool ShowPlugClientDlg(TFrmPlugClient applicationForm, IWin32Window? owner = null)
    {
        ArgumentNullException.ThrowIfNull(applicationForm);
        return applicationForm.ShowCurrentPlugins(owner) == DialogResult.OK;
    }
}

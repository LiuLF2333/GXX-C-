using System.Globalization;

namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// Required adapter for the VCL edit control and VirtualStringTree operations used by
/// TFrmFileList.edtPakFilterChange. A null node name represents a nil GetNodeData result.
/// </summary>
public interface IPakFilterTreeHost
{
    string ReadEditText(object sender);
    bool FileNameOnlyChecked { get; }
    void BeginUpdate();
    void EndUpdate();
    object? GetFirst(bool includeHidden);
    object? GetNext(object node, bool includeHidden);
    string? GetPakNodeName(object node);
    void SetVisible(object node, bool visible);
}

/// <summary>Behavioral port of TFrmFileList.edtPakFilterChange from uFrmFileList.pas.</summary>
public static class PakFilterPolicy
{
    public static void Apply(object sender, IPakFilterTreeHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // The Delphi handler casts Sender to TEdit before reading Text and snapshots
        // the filename-only checkbox before it begins updating the tree.
        string filter = Lower(host.ReadEditText(sender));
        bool fileNameOnly = host.FileNameOnlyChecked;

        if (filter.Length == 0)
        {
            host.BeginUpdate();
            object? node = host.GetFirst(includeHidden: false);
            while (node is not null)
            {
                host.SetVisible(node, true);
                node = host.GetNext(node, includeHidden: false);
            }
            host.EndUpdate();
            return;
        }

        host.BeginUpdate();
        object? current = host.GetFirst(includeHidden: false);
        while (current is not null)
        {
            host.SetVisible(current, false);
            current = host.GetNext(current, includeHidden: false);
        }

        current = host.GetFirst(includeHidden: false);
        while (current is not null)
        {
            string? name = host.GetPakNodeName(current);
            if (name is not null)
            {
                if (fileNameOnly)
                    name = ExtractFileName(name);

                if (Lower(name).IndexOf(filter, StringComparison.Ordinal) >= 0)
                    host.SetVisible(current, true);
            }

            current = host.GetNext(current, includeHidden: false);
        }
        host.EndUpdate();
    }

    private static string Lower(string value) =>
        CultureInfo.CurrentCulture.TextInfo.ToLower(value);

    private static string ExtractFileName(string path)
    {
        int separator = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
        return separator < 0 ? path : path[(separator + 1)..];
    }
}

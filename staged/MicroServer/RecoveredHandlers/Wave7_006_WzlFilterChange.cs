namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Sender contract for the recovered TFrmFileList.edtWzlFilterChange handler.</summary>
public interface IWave7FileFilterEdit
{
    string Text { get; }
    int Tag { get; }
}

public interface IWave7FileFilterNode { }

/// <summary>Virtual-tree calls used by the Delphi handler, in their original call order.</summary>
public interface IWave7FileFilterTree
{
    void BeginUpdate();
    IWave7FileFilterNode? GetFirst(bool includeHidden);
    IWave7FileFilterNode? GetNext(IWave7FileFilterNode node, bool includeHidden);
    int? GetNodeDataIndex(IWave7FileFilterNode node);
    void SetVisible(IWave7FileFilterNode node, bool visible);
    void EndUpdate();
}

/// <summary>Host values corresponding to the four tree/check-box field pairs.</summary>
public interface IWave7FileFilterHost
{
    IWave7FileFilterTree? WzlTree { get; }
    IWave7FileFilterTree? MapTree { get; }
    IWave7FileFilterTree? WavTree { get; }
    IWave7FileFilterTree? OtherTree { get; }
    bool WzlFileNameOnly { get; }
    bool MapFileNameOnly { get; }
    bool WavFileNameOnly { get; }
    bool OtherFileNameOnly { get; }
    IReadOnlyList<string?> FileNames { get; }
}

/// <summary>
/// Source-faithful port of TFrmFileList.edtWzlFilterChange. Tag 0..3 maps to Wzl/Map/Wav/Other;
/// the Delphi DFM assigns different tags to some edit boxes, so the original mismatch is kept.
/// BeginUpdate/EndUpdate is intentionally not wrapped in finally because the source isn't.
/// </summary>
public static class Wave7WzlFilterChange
{
    public static void Handle(object? sender, IWave7FileFilterHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var edit = (IWave7FileFilterEdit)sender!;
        string text = edit.Text;
        string filter = LowerAscii(text);
        IWave7FileFilterTree? tree;
        bool fileNameOnly;

        switch (edit.Tag)
        {
            case 0:
                tree = host.WzlTree;
                fileNameOnly = host.WzlFileNameOnly;
                break;
            case 1:
                tree = host.MapTree;
                fileNameOnly = host.MapFileNameOnly;
                break;
            case 2:
                tree = host.WavTree;
                fileNameOnly = host.WavFileNameOnly;
                break;
            case 3:
                tree = host.OtherTree;
                fileNameOnly = host.OtherFileNameOnly;
                break;
            default:
                return;
        }

        if (filter.Length == 0)
        {
            tree!.BeginUpdate();
            IWave7FileFilterNode? node = tree.GetFirst(false);
            while (node is not null)
            {
                tree.SetVisible(node, true);
                node = tree.GetNext(node, false);
            }
            tree.EndUpdate();
            return;
        }

        tree!.BeginUpdate();
        IWave7FileFilterNode? current = tree.GetFirst(false);
        while (current is not null)
        {
            tree.SetVisible(current, false);
            current = tree.GetNext(current, false);
        }

        current = tree.GetFirst(false);
        while (current is not null)
        {
            int? index = tree.GetNodeDataIndex(current);
            if (index.HasValue && index.Value >= 0 && index.Value <= host.FileNames.Count - 1)
            {
                string? name = host.FileNames[index.Value];
                if (name is not null)
                {
                    if (fileNameOnly) name = ExtractWindowsFileName(name);
                    name = LowerAscii(name);
                    if (name.Contains(filter, StringComparison.Ordinal))
                        tree.SetVisible(current, true);
                }
            }
            current = tree.GetNext(current, false);
        }
        tree.EndUpdate();
    }

    /// <summary>SysUtils.LowerCase behavior evidenced for this unit: ASCII A-Z only.</summary>
    public static string LowerAscii(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return string.Create(value.Length, value, static (destination, source) =>
        {
            for (int i = 0; i < source.Length; i++)
            {
                char c = source[i];
                destination[i] = c is >= 'A' and <= 'Z' ? (char)(c + ('a' - 'A')) : c;
            }
        });
    }

    private static string ExtractWindowsFileName(string value)
    {
        int slash = value.LastIndexOf('/');
        int backslash = value.LastIndexOf('\\');
        int separator = Math.Max(slash, backslash);
        return separator < 0 ? value : value[(separator + 1)..];
    }
}

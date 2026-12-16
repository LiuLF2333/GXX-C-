// C# migration of M2Engine/FilterTexts.pas. The Delphi unit is retained unchanged.
// File access is injected so the host can choose the same text encoding as its
// Delphi build. Matching uses the current culture, as the Delphi text helpers do.

namespace GameOfGeeM2.CSharp.M2Engine;

public sealed class TFilterMsg
{
    public string Msg { get; set; }
    public string Replace { get; set; }

    public TFilterMsg(string msg, string replace)
    {
        Msg = msg;
        Replace = replace;
    }
}

public interface IFilterTextsHost
{
    string FilterListPath { get; }
    bool FileExists(string path);
    IReadOnlyList<string> ReadAllLines(string path);
    void WriteAllLines(string path, IReadOnlyList<string> lines);

    // M2Share.CanFilterMsg currently always returns true. This hook lets the
    // application preserve that predicate if it gains host-specific rules.
    bool CanFilterMessage(string message) => true;
}

public sealed class TFilterTexts
{
    private readonly List<TFilterMsg> _items = [];
    private readonly IFilterTextsHost _host;
    private int _recordCount;

    public TFilterTexts(IFilterTextsHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public int Count => _items.Count;
    public int RecordCount => _recordCount;
    public TFilterMsg this[int index] => _items[index];

    // Delphi TrimAll first trims RTL characters <= U+0020 and then removes
    // every UTF-16 code unit outside [32,255], including controls and non-Latin.
    public static string TrimAll(string? text)
    {
        text ??= string.Empty;
        int start = 0;
        int end = text.Length;
        while (start < end && text[start] <= ' ') start++;
        while (end > start && text[end - 1] <= ' ') end--;
        text = text[start..end];
        if (text.Length == 0) return text;
        var result = new System.Text.StringBuilder(text.Length);
        foreach (char c in text)
            if (c is >= (char)32 and <= (char)255)
                result.Append(c);
        return result.ToString();
    }

    public bool Find(string? message)
    {
        string normalized = TrimAll(message);
        return _items.Any(item => CompareText(normalized, item.Msg) == 0);
    }

    public bool Filter(string? message, out string newMessage)
    {
        newMessage = message ?? string.Empty;
        newMessage = TrimAll(newMessage);
        if (!_host.CanFilterMessage(newMessage)) return false;

        if (CompareText(newMessage, "$") == 0 || ContainsText(newMessage, "$"))
        {
            newMessage = ReplaceText(newMessage, "$", string.Empty);
            return true;
        }

        bool filtered = false;
        foreach (TFilterMsg item in _items)
        {
            bool same = CompareText(newMessage, item.Msg) == 0;
            if (!same && !ContainsText(newMessage, item.Msg)) continue;

            filtered = true;
            if (item.Replace.Length == 0)
            {
                newMessage = string.Empty;
            }
            else if (same)
            {
                newMessage = item.Replace;
            }
            else
            {
                newMessage = ReplaceText(newMessage, item.Msg, item.Replace);
            }

            if (newMessage.Length == 0) break;
        }
        return filtered;
    }

    public bool Add(string? message, string? replaceMessage)
    {
        string normalized = TrimAll(message);
        if (_items.Any(item => CompareText(normalized, item.Msg) == 0)) return false;
        if (!_host.CanFilterMessage(normalized)) return false;
        _items.Add(new TFilterMsg(normalized, replaceMessage ?? string.Empty));
        _recordCount++;
        return true;
    }

    // Delphi Delete compares its argument as supplied; unlike Find/Add it does
    // not call TrimAll first.
    public bool Delete(string? message)
    {
        string key = message ?? string.Empty;
        int index = _items.FindIndex(item => CompareText(key, item.Msg) == 0);
        if (index < 0) return false;
        _items.RemoveAt(index);
        _recordCount--;
        return true;
    }

    public void LoadFromFile()
    {
        string path = _host.FilterListPath;
        if (!_host.FileExists(path)) return;

        // The original appends to the current list and does not de-duplicate
        // entries loaded from disk. RecordCount tracks every appended row.
        foreach (string line in _host.ReadAllLines(path))
        {
            if (line.Length == 0 || line[0] == ';') continue;
            string remaining = GetValidStr3(line, out string message, '\t');
            _ = GetValidStr3(remaining, out string replacement, '\t');
            if (!_host.CanFilterMessage(message)) continue;
            _items.Add(new TFilterMsg(message, replacement));
            _recordCount++;
        }
    }

    public void SaveToFile()
    {
        string[] lines = _items.Select(item => item.Msg + '\t' + item.Replace).ToArray();
        try
        {
            _host.WriteAllLines(_host.FilterListPath, lines);
        }
        catch
        {
            // Delphi intentionally ignores all SaveToFile failures.
        }
    }

    private static string GetValidStr3(string source, out string destination, char delimiter)
    {
        // Match Common/HUtil32.GetValidStr3: leading delimiters are skipped,
        // but when the entire input is delimiters Dest remains the original
        // string. After a token, consume exactly one delimiter and leave any
        // following delimiters for the next call.
        destination = source;
        int start = -1;
        bool hasToken = false;
        for (int index = 0; index < source.Length; index++)
        {
            if (source[index] == delimiter)
            {
                if (hasToken)
                {
                    destination = source[start..index];
                    return source[(index + 1)..];
                }
                // Delphi skips all delimiters at the beginning of each call.
                // If the entire string consists of delimiters, its final
                // StartIndex is past the end and Copy therefore yields empty.
                start = index + 1;
            }
            else if (!hasToken)
            {
                hasToken = true;
                start = index;
            }
        }

        // The Delphi helper initializes Dest to the original input and only
        // changes it after finding a token. An all-delimiter input therefore
        // leaves Dest unchanged even though the returned remainder is empty.
        if (hasToken)
            destination = source[start..];
        return string.Empty;
    }

    private static int CompareText(string left, string right) =>
        string.Compare(left, right, StringComparison.CurrentCultureIgnoreCase);

    private static bool ContainsText(string value, string search) =>
        search.Length != 0 && value.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0;

    private static string ReplaceText(string value, string search, string replacement) =>
        value.Replace(search, replacement, StringComparison.CurrentCultureIgnoreCase);
}

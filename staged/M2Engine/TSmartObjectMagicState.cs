using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Small managed projection of Delphi's pointer-free TList.  The original
/// list exposes Count and Items; keeping those names makes the staged ObjDummy
/// code source-traceable while retaining a strongly typed backing store.
/// </summary>
public sealed class DelphiObjectList<T>
{
    private readonly List<T> _items = new();

    public int Count => _items.Count;
    public IList<T> Items => _items;
    public T this[int index] { get => _items[index]; set => _items[index] = value; }
    public void Add(T item) => _items.Add(item);
    public void Clear() => _items.Clear();
}

/// <summary>
/// Managed projection of Delphi TStringList's text/object association.  Text
/// and object entries are moved together by CustomSort, as TStringList does.
/// </summary>
public sealed class DelphiStringObjectList
{
    private readonly List<string> _strings = new();
    private readonly List<object?> _objects = new();

    public int Count => _strings.Count;
    public IList<string> Strings => _strings;
    public IList<object?> Objects => _objects;

    public void Add(string value, object? associatedObject = null)
    {
        _strings.Add(value ?? string.Empty);
        _objects.Add(associatedObject);
    }

    public void Clear()
    {
        _strings.Clear();
        _objects.Clear();
    }

    public void CustomSort(Comparison<DelphiStringObjectListEntry> comparison)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        var entries = new List<DelphiStringObjectListEntry>(_strings.Count);
        for (int i = 0; i < _strings.Count; i++)
            entries.Add(new DelphiStringObjectListEntry(_strings[i], _objects[i]));
        entries.Sort(comparison);
        for (int i = 0; i < entries.Count; i++)
        {
            _strings[i] = entries[i].Text;
            _objects[i] = entries[i].Value;
        }
    }
}

public readonly record struct DelphiStringObjectListEntry(string Text, object? Value);

public partial class TSmartObject
{
    // ObjBase.pas declares both fields on TSmartObject.  They are initialized
    // eagerly here because Delphi creates these containers in its constructor.
    public DelphiObjectList<TUserMagic> m_MagicList { get; } = new();
    public DelphiStringObjectList m_SayList { get; } = new();

    /// <summary>ObjLongWordSort_2 from Common/SDK.pas (ascending tick order).</summary>
    public static int ObjLongWordSort_2(DelphiStringObjectListEntry first, DelphiStringObjectListEntry second)
    {
        try
        {
            return ReadLongWord(first.Value).CompareTo(ReadLongWord(second.Value));
        }
        catch
        {
            // Common/SDK.pas:ObjLongWordSort_2 swallows failed TObject→LongWord
            // conversions and returns the default comparison value (0).
            return 0;
        }
    }

    private static uint ReadLongWord(object? value) => value switch
    {
        null => 0,
        uint number => number,
        ulong number => unchecked((uint)number),
        int number => unchecked((uint)number),
        long number => unchecked((uint)number),
        _ => Convert.ToUInt32(value)
    };
}

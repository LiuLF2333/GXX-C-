using System;
using System.Collections.Generic;
using System.IO;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

var store = new FakeClipboard();
using (var source = new MemoryStream(new byte[] { 1, 2, 3 }))
{
    source.Position = 2;
    DxControlClpbrd.CopyStreamToClipboard(7, source, store);
    Check.Sequence(new byte[] { 1, 2, 3 }, store.Formats[7], "copy-to uses the stream beginning");
    Check.Equal(0L, source.Position, "copy-to resets source position");
}

store.Formats[7] = new byte[] { 8, 9 };
using (var destination = new MemoryStream())
{
    destination.Write(new byte[] { 4, 5, 6 });
    destination.Position = destination.Length;
    DxControlClpbrd.CopyStreamFromClipboard(7, destination, store);
    Check.Sequence(new byte[] { 4, 5, 6, 8, 9 }, destination.ToArray(), "copy-from appends bytes");
    Check.Equal(0L, destination.Position, "copy-from resets destination position");
}

store.Formats[7] = new byte[] { 0xAA, 0xBB };
store.Names[7] = "X";
using var serialized = new MemoryStream();
DxControlClpbrd.SaveClipboard(serialized, store);
Check.Equal(1, store.OpenCount, "save opens clipboard once");
Check.Equal(1, store.CloseCount, "save closes clipboard once");
Check.Sequence(new byte[] { 1, 4, 7, 0, 0, 0, 6, 1, (byte)'X', 4, 2, 0, 0, 0, 0xAA, 0xBB, 0 },
    serialized.ToArray(), "save writes Delphi TWriter list bytes through the facade");

var loadStore = new FakeClipboard { RegisteredFormat = 0xC123 };
using var input = new MemoryStream(serialized.ToArray());
DxControlClpbrd.LoadClipboard(input, loadStore);
Check.Equal(1, loadStore.OpenCount, "load opens clipboard once");
Check.Equal(1, loadStore.CloseCount, "load closes clipboard once");
Check.Equal(1, loadStore.ClearCount, "load clears clipboard before restoring");
Check.Equal("X", loadStore.LastRegisteredName, "load registers the named format");
Check.Sequence(new byte[] { 0xAA, 0xBB }, loadStore.Formats[0xC123], "load restores payload under registered format");

Console.WriteLine("DxControlClpbrd facade checks passed.");

static class Check
{
    public static void Equal<T>(T expected, T actual, string label)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{label}: expected {expected}, got {actual}.");
    }

    public static void Sequence(byte[] expected, byte[] actual, string label)
    {
        if (!expected.AsSpan().SequenceEqual(actual))
            throw new InvalidOperationException($"{label}: byte sequences differ.");
    }
}

sealed class FakeClipboard : IClipboardFormatStore
{
    public Dictionary<uint, byte[]> Formats { get; } = new();
    public Dictionary<uint, string> Names { get; } = new();
    public uint RegisteredFormat { get; set; } = 0xC456;
    public string? LastRegisteredName { get; private set; }
    public int OpenCount { get; private set; }
    public int CloseCount { get; private set; }
    public int ClearCount { get; private set; }

    public void Open() => OpenCount++;
    public void Close() => CloseCount++;
    public void Clear() { ClearCount++; Formats.Clear(); }
    public IReadOnlyList<uint> GetFormats() => new List<uint>(Formats.Keys);
    public string? GetFormatName(uint format) => Names.TryGetValue(format, out var name) ? name : null;
    public uint RegisterFormat(string formatName) { LastRegisteredName = formatName; return RegisteredFormat; }
    public bool TryGetFormat(uint format, out ReadOnlyMemory<byte> data)
    {
        if (Formats.TryGetValue(format, out var bytes)) { data = bytes; return true; }
        data = default;
        return false;
    }
    public void SetFormat(uint format, ReadOnlyMemory<byte> data) => Formats[format] = data.ToArray();
}

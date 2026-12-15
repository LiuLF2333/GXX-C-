using GameOfGeeM2.CSharp.Common;

string path = Path.Combine(Path.GetTempPath(), $"mapfiles-{Guid.NewGuid():N}.wil");
File.WriteAllBytes(path, new byte[] { 10, 20, 30, 40, 50 });
try
{
    using var stream = new TMapStream();
    Require(stream.LoadFromFile(path), "file maps successfully");
    Require(stream.IsInitialized && stream.Size == 5 && stream.Position == 0, "initial mapped state");
    Require(stream.Memory != IntPtr.Zero, "mapped address exists");

    byte[] first = new byte[3];
    Require(stream.Read(first, 3) == 3 && first.SequenceEqual(new byte[] { 10, 20, 30 }), "full read copies bytes");
    Require(stream.Position == 3, "full read advances position");

    byte[] untouched = { 0xCC, 0xCC, 0xCC };
    Require(stream.Read(untouched, 3) == 2, "short read reports remaining bytes");
    Require(untouched.SequenceEqual(new byte[] { 0xCC, 0xCC, 0xCC }), "short read leaves destination unchanged");
    Require(stream.Position == 3, "short read does not advance position");

    Require(stream.Seek(-1, 1) == 2 && stream.Position == 2, "seek relative to current");
    byte[] last = new byte[3];
    Require(stream.Read(last) == 3 && last.SequenceEqual(new byte[] { 30, 40, 50 }), "read after relative seek");
    Require(stream.Seek(-2, 2) == 3, "seek relative to end");

    stream.Position = -2;
    Require(stream.Position == -2, "negative positions are accepted by the source setter");
    Require(stream.Seek(0, 77) == -2, "unknown origin preserves a negative position too");
    stream.Position = 0;
    Require(stream.Read(Span<byte>.Empty, 0) == 0, "zero-count read returns zero");

    long oldPosition = stream.Position;
    stream.Position = 6;
    Require(stream.Position == oldPosition, "position beyond end ignored");
    stream.Position = 4;
    Require(stream.Seek(99, 77) == 4, "unknown origin leaves position unchanged");

    stream.Size = 99;
    Require(stream.Size == 5, "size setter no-op");
    Require(stream.Write(new byte[] { 1, 2, 3 }) == 0, "write no-op");
    Require(File.ReadAllBytes(path).SequenceEqual(new byte[] { 10, 20, 30, 40, 50 }), "source remains unchanged");

    Require(!stream.LoadFromFile(path + ".missing"), "missing file fails");
    Require(!stream.IsInitialized && stream.Size == 0 && stream.Position == 0 && stream.Memory == IntPtr.Zero,
        "failed reload releases prior mapping and resets state");

    string emptyPath = path + ".empty";
    File.WriteAllBytes(emptyPath, Array.Empty<byte>());
    try { Require(!stream.LoadFromFile(emptyPath), "empty files cannot be mapped"); }
    finally { File.Delete(emptyPath); }

    Console.WriteLine("wave2_023 MapFiles checks passed");
}
finally
{
    File.Delete(path);
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

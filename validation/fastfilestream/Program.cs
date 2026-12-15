using GameOfGeeM2.CSharp.LogDataServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static string TempPath() => Path.Combine(Path.GetTempPath(), "FastFileStream_" + Guid.NewGuid().ToString("N") + ".bin");

int granularity = 64 * 1024; // System allocation granularity on supported Windows test agents.
string path = TempPath();
try
{
    byte[] payload = new byte[granularity * 2 + 37];
    for (int i = 0; i < payload.Length; i++) payload[i] = (byte)(i * 37 + 11);

    using (var stream = new TFastFileStream(path, TFastFileStream.FmCreate))
    {
        Check(stream.Length == 0, "new file starts at logical length 0");
        stream.BufferSize = granularity - 1;
        Check(stream.BufferSize == granularity, "BufferSize rounds up to allocation granularity");

        int writeCount = stream.WriteCount(payload);
        Check(writeCount == payload.Length, $"cross-window write count {writeCount}");
        Check(stream.Position == payload.Length, "position after cross-window write");
        Check(stream.Length == payload.Length, "logical length after write extension");
        Check(new FileInfo(path).Length >= stream.Length, "physical preallocation covers logical size");

        Check(stream.Seek(0, SeekOrigin.Begin) == 0, "seek begin");
        byte[] readBack = new byte[payload.Length + 100];
        int readCount = stream.Read(readBack, 0, readBack.Length);
        Check(readCount == payload.Length, $"read crossing windows and EOF returns short count {readCount}");
        Check(readBack.AsSpan(0, readCount).SequenceEqual(payload), "cross-window data round-trip");
        Check(stream.Position == payload.Length, "read ends at logical EOF");
        Check(stream.Read(readBack, 0, 1) == 0, "read at EOF returns zero");

        long position = stream.Position;
        Check(stream.Seek(-1, SeekOrigin.Begin) == position, "negative seek retains source position");
        Check(stream.Seek(payload.Length + 10L, SeekOrigin.Begin) == payload.Length + 10L,
            "seeking beyond logical EOF is allowed");
        Check(stream.Read(readBack, 0, 1) == 0, "read beyond EOF returns zero");

        stream.SetLength(granularity + 7);
        Check(stream.Length == granularity + 7, "SetLength updates logical length");
        Check(stream.Position == granularity + 7, "SetLength positions at requested logical end");
        stream.Flush();
    }
    Check(new FileInfo(path).Length == granularity + 7, "Dispose trims physical reserve to logical EOF");

    using (var readOnly = new TFastFileStream(path, TFastFileStream.FmOpenRead))
    {
        Check(readOnly.Length == granularity + 7, "read-only reopen length");
        byte[] beyondEnd = new byte[granularity + 200];
        readOnly.Seek(0, SeekOrigin.Begin);
        int n = readOnly.Read(beyondEnd, 0, beyondEnd.Length);
        Check(n == granularity + 7, $"read-only short EOF count {n}");
        Check(readOnly.WriteCount(new byte[] { 0xFF }) == 0, "read-only write returns zero bytes written");
        Check(readOnly.LastError == 5, "read-only write records ERROR_ACCESS_DENIED");
        Check(readOnly.Length == granularity + 7, "read-only write does not extend logical length");
        readOnly.Seek(3, SeekOrigin.Begin);
        readOnly.SetLength(17);
        Check(readOnly.LastError == 5, "read-only SetLength records ERROR_ACCESS_DENIED");
        Check(readOnly.Length == granularity + 7, "read-only SetLength preserves logical size");
        Check(readOnly.Position == 3, "read-only SetLength exits without repositioning");
    }

    Console.WriteLine("PASS mapped-window cross-boundary write/read");
    Console.WriteLine("PASS short read and zero read at/beyond logical EOF");
    Console.WriteLine("PASS seek, SetLength, preallocation and destructor truncation");
    Console.WriteLine("PASS read-only EOF and write access-denied behavior");
}
finally
{
    if (File.Exists(path)) File.Delete(path);
}

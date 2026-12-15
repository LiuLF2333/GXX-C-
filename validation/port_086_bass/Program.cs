using System.Security.Cryptography;
using GameOfGeeM2.CSharp.ClientHge.Bass;

using var stream = BassDllFiles.GetDllStream() ?? throw new Exception("embedded zlib resource failed to decompress");
if (!stream.CanRead || !stream.CanSeek) throw new Exception("returned stream must be seekable and readable");
if (stream.Position != 0) throw new Exception("returned stream must be rewound");
if (stream.Length != 100408) throw new Exception($"unexpected DLL length {stream.Length}");
var bytes = new byte[checked((int)stream.Length)];
if (stream.Read(bytes, 0, bytes.Length) != bytes.Length) throw new Exception("short read");
if (Convert.ToHexString(SHA256.HashData(bytes)) != "5CE72179B327B79AF31A1824430AB6F86E3A6ED46D858E0A799B6B65999D5E0E")
    throw new Exception("embedded DLL bytes differ from the source resource fixture");
if (bytes[0] != 0x4D || bytes[1] != 0x5A) throw new Exception("missing MZ image signature");
stream.Position = 0;
var second = new byte[bytes.Length];
if (stream.Read(second, 0, second.Length) != second.Length || !bytes.AsSpan().SequenceEqual(second))
    throw new Exception("stream rewind did not reproduce the exact embedded bytes");
if (BassDllFiles.GetDllStream()?.Length != bytes.Length) throw new Exception("repeated extraction length mismatch");
Console.WriteLine("BassDllFiles embedded payload checks passed");

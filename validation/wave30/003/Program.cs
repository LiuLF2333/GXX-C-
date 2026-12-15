using System.Security.Cryptography;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge;

string path = Path.Combine(Path.GetTempPath(), "wave30-003-" + Guid.NewGuid().ToString("N") + ".bin");
byte[] contents = Encoding.UTF8.GetBytes("module contents remain readable while the updater owns a write handle");
File.WriteAllBytes(path, contents);

try
{
    string expected = Convert.ToHexStringLower(MD5.HashData(contents));
    var api = new WindowsProcessModuleApi(static value => value);

    using (var updater = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
    {
        string actual = api.GetFileMd5(path);
        Check(actual == expected,
            $"hash remains correct while another process has a compatible write handle (expected {expected}, got {actual})");
    }

    Check(api.GetFileMd5(path) == expected, "ordinary file hashing remains lowercase MD5");
    Console.WriteLine("Wave30/003 Delphi-compatible shared file access passed.");
}
finally
{
    File.Delete(path);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

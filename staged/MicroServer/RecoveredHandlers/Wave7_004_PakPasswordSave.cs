namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Strings read from the file-list virtual tree's node-data record.</summary>
public sealed record MicroPakPasswordRow(string FileName, string PlainPassword, string CipherPassword);

/// <summary>
/// Required operations supplied by the MicroServer host. The adapter owns VCL/VirtualTree,
/// Delphi string crypto, the shared dictionary, and TStringList behavior.
/// </summary>
public interface IMicroServerPakPasswordSaveHost
{
    void EndEditNode();
    void ClearSharedPasswordDictionary();
    IMicroServerPakPasswordLineList CreateLineList();
    object? GetFirstNode(bool includeHidden);
    object? GetNextNode(object node, bool includeHidden);
    MicroPakPasswordRow GetNodeData(object node);
    string EncryptPassword(string plainPassword, string key);
    string DecryptPassword(string cipherPassword, string key);
    bool CheckPakPassword(string fileName, string plainPassword);
    void SetNodePasswordCheckFlag(object node, byte flag);
    void SetSharedPassword(string fileName, string cipherPassword);
    string AppPath { get; }
    void InvalidatePakTree();
    void SetSaveButtonEnabled(bool enabled);
}

/// <summary>Projection of TStringList methods used by TFrmFileList.btnSaveClick.</summary>
public interface IMicroServerPakPasswordLineList
{
    void Add(string line);
    void SaveToFile(string path);
    void Free();
}

/// <summary>
/// Source-faithful behavioral slice for MicroServer's TFrmFileList.btnSaveClick.
/// In particular, only password transform failures are caught. A later persistence failure
/// propagates before Free/Invalidate/button-disable, matching the original method body.
/// </summary>
public static class MicroServerPakPasswordSavePolicy
{
    public const string CryptoKey = "CHINA";
    public const string DefaultPlainPassword = "GEEM2";
    public const string PasswordFileName = "pak.txt";

    public static void Save(IMicroServerPakPasswordSaveHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.EndEditNode();
        host.ClearSharedPasswordDictionary();
        IMicroServerPakPasswordLineList list = host.CreateLineList();

        object? node = host.GetFirstNode(includeHidden: false);
        while (node is not null)
        {
            MicroPakPasswordRow data = host.GetNodeData(node);
            string plain = string.Empty;
            string cipher = string.Empty;
            try
            {
                if (data.PlainPassword.Length > 0)
                {
                    plain = data.PlainPassword;
                    cipher = host.EncryptPassword(plain, CryptoKey);
                }
                else if (data.CipherPassword.Length > 0)
                {
                    cipher = data.CipherPassword;
                    plain = host.DecryptPassword(cipher, CryptoKey);
                }
            }
            catch
            {
                // Delphi's local exception block clears Plain only. Cipher is retained.
                plain = string.Empty;
            }

            if (plain.Length == 0)
                plain = DefaultPlainPassword;

            byte flag = host.CheckPakPassword(data.FileName, plain) ? (byte)1 : (byte)0;
            host.SetNodePasswordCheckFlag(node, flag);
            host.SetSharedPassword(data.FileName, cipher);

            if (cipher.Length > 0)
                list.Add(data.FileName + "|" + cipher);

            node = host.GetNextNode(node, includeHidden: false);
        }

        // Keep Delphi's direct concatenation: do not normalize or insert a separator.
        list.SaveToFile(host.AppPath + PasswordFileName);
        list.Free();
        host.InvalidatePakTree();
        host.SetSaveButtonEnabled(false);
    }
}

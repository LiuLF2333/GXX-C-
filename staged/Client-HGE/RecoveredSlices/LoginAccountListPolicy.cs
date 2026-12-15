namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Mutable TStringList-style name/value storage used by Login.pas.</summary>
public interface ILegacyAccountNameValueList
{
    int Count { get; }
    string this[int index] { get; set; }
    void Add(string value);
    void Delete(int index);
}

/// <summary>
/// Ports TFrmLogin.AddGameAccount and RemoveGameAccount over TStringList's
/// NameValueSeparator behavior: names compare case-insensitively, the first
/// duplicate is updated/removed, and account order is retained.
/// </summary>
public static class LoginAccountListPolicy
{
    public static bool AddGameAccount(string account, string password, ILegacyAccountNameValueList accounts)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(accounts);

        int index = IndexOfName(accounts, account);
        string entry = string.Concat(account, "=", password);
        if (index >= 0)
        {
            accounts[index] = entry;
            return false;
        }

        accounts.Add(entry);
        return true;
    }

    public static void RemoveGameAccount(string account, ILegacyAccountNameValueList accounts)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(accounts);
        int index = IndexOfName(accounts, account);
        if (index >= 0)
            accounts.Delete(index);
    }

    private static int IndexOfName(ILegacyAccountNameValueList accounts, string name)
    {
        for (int i = 0; i < accounts.Count; i++)
        {
            string entry = accounts[i];
            int separator = entry.IndexOf('=');
            if (separator >= 0 && string.Compare(entry, 0, name, 0, separator,
                    StringComparison.OrdinalIgnoreCase) == 0 && name.Length == separator)
                return i;
        }

        return -1;
    }
}

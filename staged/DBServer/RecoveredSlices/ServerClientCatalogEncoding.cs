using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

/// <summary>Input record used by M2 DataEngn.SendMagicAndStdItems.</summary>
public sealed record ServerMagicCatalogEntry(int MagicAttrOrdinal, int MagicId, string Name);

/// <summary>
/// Host boundary for the catalog side effects in DBServer.ServerClient.SaveMagicList
/// and SaveStdItemList. The caller supplies its active Delphi AnsiString code page
/// explicitly; this source unit has AnsiString parameters but no pinned code-page
/// directive, so the proper code page is the original process's Windows ACP.
/// </summary>
public interface IServerClientCatalogHost
{
    void UnloadMagicList();
    void AddMagic(ushort magicId, string name, byte magicAttrOrdinal);
    void UnloadStdItemList();
    void AddStdItemName(string name);
    void SendAcknowledgement(DefaultMessage message);
    void WriteLog(string message);
    int MagicCount { get; }
    int StdItemCount { get; }
}

/// <summary>
/// The 6-bit/slash catalog wire format shared by M2 DataEngn and DBServer.
/// It deliberately preserves source quirks: trailing slash per entry, skipped
/// repeated leading separators during parsing, ignored declared counts, duplicate
/// retention, break-on-first-invalid-record, and acknowledgement after a partial
/// parse. Text is AnsiString bytes encoded through the caller's explicit code page.
/// </summary>
public static class ServerClientCatalogEncoding
{
    private const byte Delimiter = (byte)'/';

    /// <summary>Wire encoder matching M2 DataEngn's attr/id/name slash records.</summary>
    public static byte[] EncodeMagicCatalog(IEnumerable<ServerMagicCatalogEntry> entries, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        using var raw = new MemoryStream();
        foreach (ServerMagicCatalogEntry entry in entries)
        {
            ArgumentNullException.ThrowIfNull(entry);
            WriteAsciiNumber(raw, entry.MagicAttrOrdinal);
            raw.WriteByte(Delimiter);
            WriteAsciiNumber(raw, entry.MagicId);
            raw.WriteByte(Delimiter);
            WriteText(raw, entry.Name, ansiEncoding);
            raw.WriteByte(Delimiter);
        }
        return EDcode.Encode6BitBuf(raw.ToArray());
    }

    /// <summary>Wire encoder matching M2 DataEngn's name-plus-slash item records.</summary>
    public static byte[] EncodeStdItemCatalog(IEnumerable<string> names, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        using var raw = new MemoryStream();
        foreach (string name in names)
        {
            ArgumentNullException.ThrowIfNull(name);
            WriteText(raw, name, ansiEncoding);
            raw.WriteByte(Delimiter);
        }
        return EDcode.Encode6BitBuf(raw.ToArray());
    }

    /// <summary>Decodes a magic list and reproduces SaveMagicList's side-effect order.</summary>
    public static void SaveMagicList(
        long declaredMagicCount,
        ReadOnlySpan<byte> encodedPayload,
        Encoding ansiEncoding,
        IServerClientCatalogHost host)
    {
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        ArgumentNullException.ThrowIfNull(host);
        _ = declaredMagicCount; // Delphi receives an Integer but never reads nMagicCount.

        host.UnloadMagicList();
        byte[] decoded = DecodePayload(encodedPayload);
        while (decoded.Length != 0)
        {
            decoded = ExtractField(decoded, out byte[] typeBytes);
            decoded = ExtractField(decoded, out byte[] idBytes);
            decoded = ExtractField(decoded, out byte[] nameBytes);

            int type = StrToIntDef(ansiEncoding.GetString(typeBytes), 0);
            int id = StrToIntDef(ansiEncoding.GetString(idBytes), -1);
            string name = ansiEncoding.GetString(nameBytes);
            if (id > 0 && name.Length != 0)
            {
                // TMagicDB.wMagicID is a Word and TMagicAttr has 1-byte Delphi
                // enum storage. The Win32 DBServer project does not enable $R+.
                host.AddMagic(unchecked((ushort)id), name, unchecked((byte)type));
            }
            else
            {
                break;
            }
        }

        host.SendAcknowledgement(new DefaultMessage(1, CommonConstants.DBR_SAVEMAGICLIST, 0, 0, 0));
        host.WriteLog($"技能数据库读取完成({host.MagicCount})...");
    }

    /// <summary>Decodes a standard-item list and reproduces SaveStdItemList's side-effect order.</summary>
    public static void SaveStdItemList(
        long declaredItemCount,
        ReadOnlySpan<byte> encodedPayload,
        Encoding ansiEncoding,
        IServerClientCatalogHost host)
    {
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        ArgumentNullException.ThrowIfNull(host);
        _ = declaredItemCount; // Delphi receives an Integer but never reads nItemCount.

        host.UnloadStdItemList();
        byte[] decoded = DecodePayload(encodedPayload);
        while (decoded.Length != 0)
        {
            decoded = ExtractField(decoded, out byte[] nameBytes);
            string name = ansiEncoding.GetString(nameBytes);
            if (name.Length != 0)
            {
                host.AddStdItemName(name);
            }
            else
            {
                break;
            }
        }

        host.SendAcknowledgement(new DefaultMessage(1, CommonConstants.DBR_SAVESTDITEMLIST, 0, 0, 0));
        host.WriteLog($"物品数据库读取完成({host.StdItemCount})...");
    }

    private static byte[] DecodePayload(ReadOnlySpan<byte> encoded)
    {
        // Delphi DecodeString preallocates GetDecodeSize bytes and ignores the
        // decoder's returned count. Invalid encoded bytes clear that buffer but
        // do not shorten the returned AnsiString. Preserve its zero-filled data.
        byte[] decoded = new byte[EDcode.GetDecodeSize(encoded.Length)];
        _ = EDcode.Decode6BitBuf(encoded, decoded);
        return decoded;
    }

    /// <summary>
    /// Port of the active Unicode-build GetValidStr3(AnsiString, AnsiString, ['/'])
    /// overload. Leading/repeated delimiters are skipped when a token exists. If
    /// the input consists only of delimiters, Dest remains the entire input.
    /// </summary>
    private static byte[] ExtractField(ReadOnlySpan<byte> source, out byte[] field)
    {
        field = source.ToArray();
        if (source.IsEmpty) return Array.Empty<byte>();

        int start = 0;
        while (start < source.Length && source[start] == Delimiter) start++;
        if (start == source.Length) return Array.Empty<byte>();

        int delimiter = source[start..].IndexOf(Delimiter);
        if (delimiter < 0)
        {
            field = source[start..].ToArray();
            return Array.Empty<byte>();
        }

        delimiter += start;
        field = source[start..delimiter].ToArray();
        return source[(delimiter + 1)..].ToArray();
    }

    private static int StrToIntDef(string value, int fallback)
    {
        string text = value.Trim();
        if (text.Length == 0) return fallback;

        // SysUtils.StrToInt accepts Delphi's '$' hexadecimal prefix as well as
        // signed decimal integers. Parse hex through an unsigned magnitude so
        // high-bit values retain the source's unchecked Int32 narrowing.
        int sign = 1;
        if (text[0] is '+' or '-')
        {
            if (text[0] == '-') sign = -1;
            text = text[1..];
        }
        if (text.StartsWith('$'))
        {
            if (!uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint hex)) return fallback;
            return unchecked((int)(sign < 0 ? 0u - hex : hex));
        }
        string decimalText = sign < 0 ? "-" + text : text;
        return int.TryParse(decimalText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
            ? number : fallback;
    }

    private static void WriteAsciiNumber(Stream destination, int value)
    {
        Span<byte> scratch = stackalloc byte[11];
        if (!value.TryFormat(scratch, out int written, provider: CultureInfo.InvariantCulture))
            throw new InvalidOperationException("Could not format Int32 catalog field.");
        destination.Write(scratch[..written]);
    }

    private static void WriteText(Stream destination, string value, Encoding ansiEncoding)
    {
        byte[] bytes = ansiEncoding.GetBytes(value);
        destination.Write(bytes);
    }
}


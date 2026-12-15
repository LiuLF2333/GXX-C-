using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Field kinds used by the SQLite schema-to-memory-table portion of LocalDB.pas.</summary>
public enum LocalDbFieldKind
{
    String,
    WideString,
    Float,
    Date,
    DateTime,
    Time,
    TimeStamp,
    Integer,
    Boolean,
    Currency,
    Blob,
    Graphic,
    Memo
}

/// <summary>
/// Parsed counterpart of Delphi GetFieldInfo. Size/precision values intentionally preserve
/// the original loader's conventions (including its unusual text and Unicode multipliers).
/// </summary>
public readonly record struct LocalDbFieldDefinition(
    LocalDbFieldKind Kind,
    int Size,
    int Precision);

/// <summary>Declared column metadata obtained from the SQLite provider/statement adapter.</summary>
public readonly record struct LocalDbColumnMetadata(string Name, string? DeclaredType);

/// <summary>
/// Host boundary for SQLite metadata. Delphi LocalDB owns a FireDAC SQLite statement; a C# host
/// can implement this contract with its selected SQLite provider without leaking provider types.
/// </summary>
public interface ILocalDbSchemaSource
{
    IReadOnlyList<LocalDbColumnMetadata> ReadColumns(string sql);
}

public static class LocalDbSchema
{
    /// <summary>Maps SQLite declared types to the Delphi memory-table field definition.</summary>
    public static LocalDbFieldDefinition ParseFieldInfo(string fieldInfo, bool includeTimestamp = false)
    {
        ArgumentNullException.ThrowIfNull(fieldInfo);

        var kind = LocalDbFieldKind.String;
        var size = 255;
        var precision = 0;
        var p1 = fieldInfo.IndexOf('(');

        if (p1 >= 0)
        {
            var p2 = fieldInfo.IndexOf(')');
            if (p2 >= 0)
            {
                var type = fieldInfo[..p1].ToLowerInvariant();
                var parameter = p2 <= p1 + 1 ? string.Empty : fieldInfo.Substring(p1 + 1, p2 - p1 - 1);

                if (Is(type, "varchar", "char", "varchar2", "text"))
                {
                    size = ParseDelphiInteger(parameter);
                    if (Is(type, "text"))
                        size = unchecked(size * 2);
                }
                else if (Is(type, "nvarchar", "nchar", "nvarchar2"))
                {
                    kind = LocalDbFieldKind.WideString;
                    size = unchecked(ParseDelphiInteger(parameter) * 2);
                }
                else if (Is(type, "numeric"))
                {
                    var separator = parameter.IndexOf('.');
                    if (separator < 0)
                        separator = parameter.IndexOf(',');

                    kind = LocalDbFieldKind.Float;
                    if (separator < 0)
                    {
                        size = ParseDelphiInteger(parameter);
                    }
                    else
                    {
                        size = ParseDelphiInteger(parameter[..separator]);
                        var decimalText = parameter.Substring(separator + 1, Math.Min(2, parameter.Length - separator - 1));
                        precision = ParseDelphiInteger(decimalText);
                    }
                }
            }
            else
            {
                // Delphi assigns FieldLen=256 for a type containing '(' without a closing ')'.
                size = 256;
            }

            return new LocalDbFieldDefinition(kind, size, precision);
        }

        var bareType = fieldInfo.ToLowerInvariant();
        if (Is(bareType, "date"))
        {
            kind = LocalDbFieldKind.Date;
            size = 10;
        }
        else if (Is(bareType, "datetime"))
        {
            kind = LocalDbFieldKind.DateTime;
            size = 24;
        }
        else if (Is(bareType, "time"))
        {
            kind = LocalDbFieldKind.Time;
            size = 12;
        }
        else if (includeTimestamp && Is(bareType, "timestamp"))
        {
            kind = LocalDbFieldKind.TimeStamp;
            size = 12;
        }
        else if (Is(bareType, "integer", "int"))
        {
            kind = LocalDbFieldKind.Integer;
            size = 12;
        }
        else if (Is(bareType, "float", "real"))
        {
            kind = LocalDbFieldKind.Float;
            size = 12;
        }
        else if (Is(bareType, "boolean", "logical"))
        {
            kind = LocalDbFieldKind.Boolean;
            size = 2;
        }
        else if (Is(bareType, "char", "byte"))
        {
            // Delphi 10.3's Char is UTF-16.
            size = 2;
        }
        else if (Is(bareType, "text", "shorttext", "string"))
        {
            size = 255;
        }
        else if (Is(bareType, "widetext", "widestring"))
        {
            kind = LocalDbFieldKind.WideString;
            size = 512;
        }
        else if (Is(bareType, "currency", "financial", "money"))
        {
            kind = LocalDbFieldKind.Currency;
            size = 10;
        }
        else if (Is(bareType, "blob"))
        {
            kind = LocalDbFieldKind.Blob;
            size = IntPtr.Size;
        }
        else if (Is(bareType, "graphic"))
        {
            kind = LocalDbFieldKind.Graphic;
            size = IntPtr.Size;
        }
        else if (Is(bareType, "clob", "memo", "text", "longtext"))
        {
            kind = LocalDbFieldKind.Memo;
            size = IntPtr.Size;
        }
        else if (Is(bareType, "nclob", "nmemo", "ntext", "nlongtext"))
        {
            kind = LocalDbFieldKind.WideString;
            size = IntPtr.Size;
        }

        return new LocalDbFieldDefinition(kind, size, precision);
    }

    /// <summary>
    /// Reads statement metadata through an injected SQLite adapter and applies Delphi's fallback
    /// of treating an empty declared type as "string".
    /// </summary>
    public static IReadOnlyList<(string Name, LocalDbFieldDefinition Definition)> Inspect(
        ILocalDbSchemaSource source,
        string sql,
        bool includeTimestamp = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sql);

        return source.ReadColumns(sql)
            .Select(column => (
                column.Name,
                ParseFieldInfo(string.IsNullOrEmpty(column.DeclaredType) ? "string" : column.DeclaredType,
                    includeTimestamp)))
            .ToArray();
    }

    private static bool Is(string value, params string[] candidates) =>
        candidates.Any(candidate => string.Equals(value, candidate, StringComparison.OrdinalIgnoreCase));

    private static int ParseDelphiInteger(string value) =>
        value.StartsWith('$')
            ? int.Parse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)
            : int.Parse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
}

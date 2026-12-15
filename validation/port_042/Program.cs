using GameOfGeeM2.CSharp.M2Engine;

static void Equal<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

var checks = new (string Declared, bool IncludeTimestamp, LocalDbFieldDefinition Expected)[]
{
    ("varchar(40)", false, new(LocalDbFieldKind.String, 40, 0)),
    ("TEXT(300)", false, new(LocalDbFieldKind.String, 600, 0)),
    ("nvarchar(64)", false, new(LocalDbFieldKind.WideString, 128, 0)),
    ("numeric(10,2)", false, new(LocalDbFieldKind.Float, 10, 2)),
    ("numeric(12)", false, new(LocalDbFieldKind.Float, 12, 0)),
    ("datetime", false, new(LocalDbFieldKind.DateTime, 24, 0)),
    ("timestamp", false, new(LocalDbFieldKind.String, 255, 0)),
    ("timestamp", true, new(LocalDbFieldKind.TimeStamp, 12, 0)),
    ("integer", false, new(LocalDbFieldKind.Integer, 12, 0)),
    ("boolean", false, new(LocalDbFieldKind.Boolean, 2, 0)),
    ("char", false, new(LocalDbFieldKind.String, 2, 0)),
    ("blob", false, new(LocalDbFieldKind.Blob, IntPtr.Size, 0)),
    ("widetext", false, new(LocalDbFieldKind.WideString, 512, 0)),
    ("varchar(20", false, new(LocalDbFieldKind.String, 256, 0)),
    ("mystery", false, new(LocalDbFieldKind.String, 255, 0)),
};

foreach (var (declared, includeTimestamp, expected) in checks)
    Equal(expected, LocalDbSchema.ParseFieldInfo(declared, includeTimestamp), declared);

var source = new FakeSchemaSource();
var columns = LocalDbSchema.Inspect(source, "select * from StdItems");
Equal("select * from StdItems", source.LastSql, "source SQL");
Equal(3, columns.Count, "column count");
Equal(new LocalDbFieldDefinition(LocalDbFieldKind.String, 255, 0), columns[0].Definition, "empty declared type fallback");
Equal("id", columns[0].Name, "column name");
Equal(new LocalDbFieldDefinition(LocalDbFieldKind.Integer, 12, 0), columns[1].Definition, "integer metadata");

Console.WriteLine("LocalDB schema compatibility checks passed.");

sealed class FakeSchemaSource : ILocalDbSchemaSource
{
    public string? LastSql { get; private set; }

    public IReadOnlyList<LocalDbColumnMetadata> ReadColumns(string sql)
    {
        LastSql = sql;
        return new[]
        {
            new LocalDbColumnMetadata("id", ""),
            new LocalDbColumnMetadata("count", "integer"),
            new LocalDbColumnMetadata("title", "nvarchar(40)")
        };
    }
}

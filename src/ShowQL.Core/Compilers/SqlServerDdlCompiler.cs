using ShowQL.Core.Models;

namespace ShowQL.Core.Compilers;

public sealed class SqlServerDdlCompiler : BaseSqlDdlCompiler
{
    public override SqlDialect Dialect => SqlDialect.SqlServer;

    protected override string Quote(string identifier) => $"[{identifier}]";

    protected override string MapDataType(ColumnDefinition column)
    {
        var upper = column.DataType.Trim().ToUpperInvariant();
        if (upper.StartsWith("VARCHAR")) return column.DataType.Replace("VARCHAR", "NVARCHAR", StringComparison.OrdinalIgnoreCase);

        return upper switch
        {
            "SERIAL" => "INT",
            "BIGSERIAL" => "BIGINT",
            "TEXT" or "JSONB" or "JSON" => "NVARCHAR(MAX)",
            "BOOLEAN" or "TINYINT(1)" => "BIT",
            "TIMESTAMP" or "TIMESTAMPTZ" or "DATETIME" => "DATETIME2",
            "UUID" => "UNIQUEIDENTIFIER",
            _ => column.DataType
        };
    }

    protected override string FormatAutoIncrementColumn(ColumnDefinition column, string mappedType)
        => $"{mappedType} IDENTITY(1,1)";

    protected override string MapDefaultValue(string defaultValue) => defaultValue.Trim().ToUpperInvariant() switch
    {
        "NOW()" or "CURRENT_TIMESTAMP" => "GETUTCDATE()",
        "TRUE" => "1",
        "FALSE" => "0",
        _ => defaultValue
    };
}
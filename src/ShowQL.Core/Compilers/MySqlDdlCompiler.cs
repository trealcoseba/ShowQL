using ShowQL.Core.Models;

namespace ShowQL.Core.Compilers;

public sealed class MySqlDdlCompiler : BaseSqlDdlCompiler
{
    public override SqlDialect Dialect => SqlDialect.MySql;

    protected override string Quote(string identifier) => $"`{identifier}`";

    protected override string MapDataType(ColumnDefinition column)
    {
        var upper = column.DataType.Trim().ToUpperInvariant();
        if (upper.StartsWith("NVARCHAR")) return column.DataType.Replace("NVARCHAR", "VARCHAR", StringComparison.OrdinalIgnoreCase);

        return upper switch
        {
            "SERIAL" => "INT",
            "BIGSERIAL" => "BIGINT",
            "BOOLEAN" or "BIT" => "TINYINT(1)",
            "TIMESTAMPTZ" or "DATETIME2" => "DATETIME",
            "UUID" or "UNIQUEIDENTIFIER" => "CHAR(36)",
            "JSONB" => "JSON",
            _ => column.DataType
        };
    }

    protected override string FormatAutoIncrementColumn(ColumnDefinition column, string mappedType)
        => $"{mappedType} AUTO_INCREMENT";

    protected override string MapDefaultValue(string defaultValue) => defaultValue.Trim().ToUpperInvariant() switch
    {
        "NOW()" or "GETUTCDATE()" or "GETDATE()" => "CURRENT_TIMESTAMP",
        _ => defaultValue
    };
}
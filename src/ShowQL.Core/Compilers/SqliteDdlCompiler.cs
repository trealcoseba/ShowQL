using ShowQL.Core.Models;

namespace ShowQL.Core.Compilers;

public sealed class SqliteDdlCompiler : BaseSqlDdlCompiler
{
    public override SqlDialect Dialect => SqlDialect.Sqlite;
    protected override bool SupportsAlterTableForeignKeys => false;
    protected override bool IsInlinePrimaryKeyRequired(ColumnDefinition col) => col.IsAutoIncrement;

    protected override string Quote(string identifier) => $"\"{identifier}\"";

    protected override string MapDataType(ColumnDefinition column)
    {
        var upper = column.DataType.Trim().ToUpperInvariant();
        if (upper.StartsWith("VARCHAR") || upper.StartsWith("NVARCHAR") || upper is "UUID" or "UNIQUEIDENTIFIER" or "JSON" or "JSONB" or "TIMESTAMP" or "TIMESTAMPTZ" or "DATETIME" or "DATETIME2")
            return "TEXT";
        if (upper.StartsWith("NUMERIC") || upper.StartsWith("DECIMAL") || upper is "DOUBLE" or "FLOAT")
            return "REAL";

        return upper switch
        {
            "INT" or "BIGINT" or "SERIAL" or "BIGSERIAL" or "BOOLEAN" or "BIT" or "TINYINT(1)" => "INTEGER",
            _ => column.DataType
        };
    }

    protected override string FormatAutoIncrementColumn(ColumnDefinition column, string mappedType)
        => column.IsPrimaryKey ? "INTEGER" : mappedType;

    protected override string MapDefaultValue(string defaultValue) => defaultValue.Trim().ToUpperInvariant() switch
    {
        "NOW()" or "GETUTCDATE()" or "GETDATE()" => "CURRENT_TIMESTAMP",
        _ => defaultValue
    };
}
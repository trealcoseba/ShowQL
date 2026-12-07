using ShowQL.Core.Models;

namespace ShowQL.Core.Compilers;

public static class DdlCompilerFactory
{
    public static ISqlDdlCompiler GetCompiler(SqlDialect dialect) => dialect switch
    {
        SqlDialect.PostgreSql => new PostgresDdlCompiler(),
        SqlDialect.SqlServer => new SqlServerDdlCompiler(),
        SqlDialect.MySql => new MySqlDdlCompiler(),
        SqlDialect.Sqlite => new SqliteDdlCompiler(),
        _ => throw new ArgumentOutOfRangeException(nameof(dialect), dialect, null)
    };

    public static string Compile(SchemaGraph graph)
        => GetCompiler(graph.Dialect).Compile(graph);
}
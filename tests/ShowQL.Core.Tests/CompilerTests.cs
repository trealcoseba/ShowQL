using ShowQL.Core.Compilers;
using ShowQL.Core.Models;

namespace ShowQL.Core.Tests;

public class CompilerTests
{
    private static SchemaGraph BuildSampleSchema(SqlDialect dialect, Cardinality cardinality = Cardinality.OneToMany)
    {
        var graph = new SchemaGraph { Name = "Shop", Dialect = dialect };
        var users = graph.AddDefaultTable(0, 0);
        users.Name = "users";
        users.Columns.Add(new ColumnDefinition { Name = "is_active", DataType = "BOOLEAN", IsNullable = false, DefaultValue = "TRUE" });

        var roles = graph.AddDefaultTable(300, 0);
        roles.Name = "roles";
        var userIdCol = new ColumnDefinition { Name = "user_id", DataType = "INT", IsNullable = false };
        roles.Columns.Add(userIdCol);

        graph.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = roles.Id,
            SourceColumnId = userIdCol.Id,
            TargetTableId = users.Id,
            TargetColumnId = users.Columns[0].Id,
            Cardinality = cardinality,
            OnDelete = ReferentialAction.Cascade
        });

        return graph;
    }

    [Fact]
    public void PostgresCompiler_QuotesWithDoubleQuotesAndEmitsAlterTable()
    {
        var sql = DdlCompilerFactory.Compile(BuildSampleSchema(SqlDialect.PostgreSql));

        Assert.Contains("CREATE TABLE \"users\"", sql);
        Assert.Contains("ALTER TABLE \"roles\"", sql);
        Assert.Contains("ON DELETE CASCADE", sql);
    }

    [Fact]
    public void SqlServerCompiler_UsesBracketsIdentityAndBit()
    {
        var sql = DdlCompilerFactory.Compile(BuildSampleSchema(SqlDialect.SqlServer));

        Assert.Contains("CREATE TABLE [users]", sql);
        Assert.Contains("IDENTITY(1,1)", sql);
        Assert.Contains("[is_active] BIT NOT NULL DEFAULT 1", sql);
    }

    [Fact]
    public void MySqlCompiler_UsesBackticksAndAutoIncrement()
    {
        var sql = DdlCompilerFactory.Compile(BuildSampleSchema(SqlDialect.MySql));

        Assert.Contains("CREATE TABLE `users`", sql);
        Assert.Contains("AUTO_INCREMENT", sql);
        Assert.Contains("TINYINT(1)", sql);
    }

    [Fact]
    public void SqliteCompiler_InlinesForeignKeysInsideCreateTable()
    {
        var sql = DdlCompilerFactory.Compile(BuildSampleSchema(SqlDialect.Sqlite));

        Assert.Contains("INTEGER PRIMARY KEY AUTOINCREMENT", sql);
        Assert.Contains("FOREIGN KEY (\"user_id\") REFERENCES \"users\" (\"id\") ON DELETE CASCADE", sql);
        Assert.DoesNotContain("ALTER TABLE", sql);
    }

    [Fact]
    public void ManyToManyRelationship_GeneratesJunctionTable()
    {
        var graph = new SchemaGraph { Name = "Shop", Dialect = SqlDialect.PostgreSql };
        var users = graph.AddDefaultTable(0, 0);
        users.Name = "users";
        var roles = graph.AddDefaultTable(300, 0);
        roles.Name = "roles";

        graph.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = roles.Id,
            SourceColumnId = roles.Columns[0].Id,
            TargetTableId = users.Id,
            TargetColumnId = users.Columns[0].Id,
            Cardinality = Cardinality.ManyToMany
        });

        var sql = DdlCompilerFactory.Compile(graph);

        Assert.Contains("CREATE TABLE \"roles_users\"", sql);
        Assert.Contains("PRIMARY KEY (\"roles_id\", \"users_id\")", sql);
    }
}
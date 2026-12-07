using ShowQL.Core.Diffing;
using ShowQL.Core.Models;

namespace ShowQL.Core.Tests;

public class DiffEngineTests
{
    [Fact]
    public void SqlSchemaParser_ParsesCreateAndAlterTablesWithForeignKeys()
    {
        const string sql = """
            -- Baseline database
            CREATE TABLE "users" (
                "id" SERIAL PRIMARY KEY,
                "email" VARCHAR(255) NOT NULL UNIQUE
            );

            CREATE TABLE "orders" (
                "id" INT PRIMARY KEY,
                "user_id" INT NOT NULL,
                "total" NUMERIC(10,2) DEFAULT 0.00
            );

            ALTER TABLE "orders"
                ADD CONSTRAINT "fk_orders_user_id" FOREIGN KEY ("user_id")
                REFERENCES "users" ("id") ON DELETE CASCADE;
            """;

        var parsed = SqlSchemaParser.Parse(sql);

        Assert.Equal(2, parsed.Tables.Count);
        Assert.Single(parsed.Relationships);

        var users = parsed.Tables.First(t => t.Name == "users");
        Assert.True(users.Columns[0].IsPrimaryKey);
        Assert.True(users.Columns[1].IsUnique);
        Assert.False(users.Columns[1].IsNullable);
        Assert.Equal(ReferentialAction.Cascade, parsed.Relationships[0].OnDelete);
    }

    [Fact]
    public void MigrationGenerator_DetectsAddedTableAddedColumnAndDroppedColumn()
    {
        const string baselineSql = """
            CREATE TABLE "users" (
                "id" INT PRIMARY KEY,
                "legacy_name" VARCHAR(100)
            );
            """;

        var baseline = SqlSchemaParser.Parse(baselineSql, SqlDialect.PostgreSql);

        var target = new SchemaGraph { Name = "Updated", Dialect = SqlDialect.PostgreSql };
        var users = target.AddDefaultTable(0, 0);
        users.Name = "users";
        users.Columns.Add(new ColumnDefinition { Name = "email", DataType = "VARCHAR(255)", IsNullable = false });

        var invoices = target.AddDefaultTable(300, 0);
        invoices.Name = "invoices";

        var (diff, migrationSql) = MigrationGenerator.Generate(baseline, target);

        Assert.True(diff.HasChanges);
        Assert.Single(diff.AddedTables);
        Assert.Single(diff.ModifiedTables);
        Assert.Contains("CREATE TABLE \"invoices\"", migrationSql);
        Assert.Contains("ADD \"email\" VARCHAR(255) NOT NULL", migrationSql);
        Assert.Contains("DROP COLUMN \"legacy_name\"", migrationSql);
    }

    [Fact]
    public void MigrationGenerator_IdenticalSchemas_ReturnsNoChanges()
    {
        const string sql = """
            CREATE TABLE "users" (
                "id" INT PRIMARY KEY
            );
            """;

        var baseline = SqlSchemaParser.Parse(sql);
        var target = SqlSchemaParser.Parse(sql);

        var (diff, migrationSql) = MigrationGenerator.Generate(baseline, target);

        Assert.False(diff.HasChanges);
        Assert.Contains("No migration statements required", migrationSql);
    }
}
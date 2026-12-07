using System.Text;
using ShowQL.Core.Compilers;
using ShowQL.Core.Models;

namespace ShowQL.Core.Diffing;

public static class MigrationGenerator
{
    public static (SchemaDiffResult Diff, string MigrationSql) Generate(SchemaGraph baseline, SchemaGraph target)
    {
        var diff = SchemaDiffEngine.Compare(baseline, target);
        var dialect = target.Dialect;

        if (!diff.HasChanges)
        {
            return (diff, "-- Schemas are identical. No migration statements required.\n");
        }

        var sb = new StringBuilder();
        sb.AppendLine($"-- Incremental Migration Script ({dialect})");
        sb.AppendLine($"-- Target Schema: {target.Name}");
        sb.AppendLine();

        string Q(string id) => dialect switch
        {
            SqlDialect.SqlServer => $"[{id}]",
            SqlDialect.MySql => $"`{id}`",
            _ => $"\"{id}\""
        };

        // 1. Drop removed foreign keys first so tables/columns can drop cleanly
        if (diff.DroppedRelationships.Count > 0 && dialect != SqlDialect.Sqlite)
        {
            sb.AppendLine("-- 1. Drop Removed Foreign Keys");
            foreach (var fk in diff.DroppedRelationships)
            {
                var fkName = $"fk_{fk.SourceTable}_{fk.SourceColumn}";
                var keyword = dialect == SqlDialect.MySql ? "DROP FOREIGN KEY" : "DROP CONSTRAINT";
                sb.AppendLine($"ALTER TABLE {Q(fk.SourceTable)} {keyword} {Q(fkName)};");
            }
            sb.AppendLine();
        }

        // 2. Create newly added tables (compile sub-graph with only added tables)
        if (diff.AddedTables.Count > 0)
        {
            sb.AppendLine("-- 2. Create New Tables");
            var addedSubGraph = new SchemaGraph
            {
                Name = target.Name,
                Dialect = dialect,
                Tables = diff.AddedTables.Select(t => t.Clone()).ToList()
            };
            var compiled = DdlCompilerFactory.Compile(addedSubGraph);
            // Strip the header comment lines from sub-graph output
            var lines = compiled.Split(["\r\n", "\n"], StringSplitOptions.None)
                                .SkipWhile(l => l.StartsWith("--") || string.IsNullOrWhiteSpace(l));
            sb.AppendLine(string.Join(Environment.NewLine, lines));
            sb.AppendLine();
        }

        // 3. Alter existing tables (Add / Modify / Drop columns)
        if (diff.ModifiedTables.Count > 0)
        {
            sb.AppendLine("-- 3. Alter Existing Tables");
            foreach (var td in diff.ModifiedTables)
            {
                var tableName = Q(td.TargetTable.Name);

                foreach (var col in td.AddedColumns)
                {
                    var nullSql = col.IsNullable ? "NULL" : "NOT NULL";
                    var defSql = string.IsNullOrWhiteSpace(col.DefaultValue) ? "" : $" DEFAULT {col.DefaultValue}";
                    sb.AppendLine($"ALTER TABLE {tableName} ADD {Q(col.Name)} {col.DataType} {nullSql}{defSql};");
                }

                foreach (var mod in td.ModifiedColumns)
                {
                    AppendColumnAlter(sb, dialect, td.TargetTable.Name, mod.Target, Q);
                }

                foreach (var col in td.DroppedColumns)
                {
                    sb.AppendLine($"ALTER TABLE {tableName} DROP COLUMN {Q(col.Name)};");
                }
            }
            sb.AppendLine();
        }

        // 4. Add new foreign keys
        if (diff.AddedRelationships.Count > 0 && dialect != SqlDialect.Sqlite)
        {
            sb.AppendLine("-- 4. Add New Foreign Keys");
            foreach (var fk in diff.AddedRelationships)
            {
                var fkName = $"fk_{fk.SourceTable}_{fk.SourceColumn}";
                var onDelete = fk.OnDelete == ReferentialAction.NoAction ? "" : $" ON DELETE {fk.OnDelete.ToString().ToUpperInvariant()}";
                sb.AppendLine($"ALTER TABLE {Q(fk.SourceTable)} ADD CONSTRAINT {Q(fkName)} FOREIGN KEY ({Q(fk.SourceColumn)}) REFERENCES {Q(fk.TargetTable)} ({Q(fk.TargetColumn)}){onDelete};");
            }
            sb.AppendLine();
        }

        // 5. Drop removed tables
        if (diff.DroppedTables.Count > 0)
        {
            sb.AppendLine("-- 5. Drop Removed Tables (Review carefully before running in production)");
            foreach (var t in diff.DroppedTables)
            {
                sb.AppendLine($"DROP TABLE {Q(t.Name)};");
            }
        }

        return (diff, sb.ToString().TrimEnd() + Environment.NewLine);
    }

    private static void AppendColumnAlter(
        StringBuilder sb,
        SqlDialect dialect,
        string tableName,
        ColumnDefinition targetCol,
        Func<string, string> q)
    {
        var t = q(tableName);
        var c = q(targetCol.Name);
        var nullability = targetCol.IsNullable ? "NULL" : "NOT NULL";

        switch (dialect)
        {
            case SqlDialect.PostgreSql:
                sb.AppendLine($"ALTER TABLE {t} ALTER COLUMN {c} TYPE {targetCol.DataType};");
                sb.AppendLine($"ALTER TABLE {t} ALTER COLUMN {c} {(targetCol.IsNullable ? "DROP NOT NULL" : "SET NOT NULL")};");
                break;

            case SqlDialect.SqlServer:
                sb.AppendLine($"ALTER TABLE {t} ALTER COLUMN {c} {targetCol.DataType} {nullability};");
                break;

            case SqlDialect.MySql:
                var defSql = string.IsNullOrWhiteSpace(targetCol.DefaultValue) ? "" : $" DEFAULT {targetCol.DefaultValue}";
                sb.AppendLine($"ALTER TABLE {t} MODIFY COLUMN {c} {targetCol.DataType} {nullability}{defSql};");
                break;

            case SqlDialect.Sqlite:
                sb.AppendLine($"-- Note: SQLite requires table recreation to alter type/nullability on {t}.{c} ({targetCol.DataType} {nullability}).");
                break;
        }
    }
}
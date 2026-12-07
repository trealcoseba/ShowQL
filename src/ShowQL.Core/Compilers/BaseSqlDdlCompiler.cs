using System.Text;
using ShowQL.Core.Models;

namespace ShowQL.Core.Compilers;

public abstract class BaseSqlDdlCompiler : ISqlDdlCompiler
{
    public abstract SqlDialect Dialect { get; }

    protected virtual bool SupportsAlterTableForeignKeys => true;

    protected abstract string Quote(string identifier);
    protected abstract string MapDataType(ColumnDefinition column);
    protected virtual string MapDefaultValue(string defaultValue) => defaultValue;
    protected virtual string FormatAutoIncrementColumn(ColumnDefinition column, string mappedType)
        => mappedType;

    public string Compile(SchemaGraph graph)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"-- Schema: {graph.Name}");
        sb.AppendLine($"-- Dialect: {Dialect}");
        sb.AppendLine();

        // 1. Expand N:M relationships into synthetic junction tables
        var (allTables, allEdges) = ExpandManyToMany(graph);

        // 2. Emit CREATE TABLE statements
        foreach (var table in allTables)
        {
            AppendCreateTable(sb, table, allTables, allEdges);
            sb.AppendLine();
        }

        // 3. Emit ALTER TABLE foreign keys (for PostgreSQL, SQL Server, MySQL)
        if (SupportsAlterTableForeignKeys && allEdges.Count > 0)
        {
            sb.AppendLine("-- Foreign Key & Cardinality Constraints");
            foreach (var edge in allEdges)
            {
                AppendAlterTableForeignKey(sb, edge, allTables);
            }
        }

        return sb.ToString().TrimEnd() + Environment.NewLine;
    }

    protected virtual void AppendCreateTable(
        StringBuilder sb,
        TableNode table,
        IReadOnlyList<TableNode> allTables,
        IReadOnlyList<RelationshipEdge> allEdges)
    {
        sb.AppendLine($"CREATE TABLE {Quote(table.Name)} (");

        var definitions = new List<string>();
        var pkColumns = table.Columns.Where(c => c.IsPrimaryKey).ToList();
        var inlineSinglePk = pkColumns.Count == 1 && IsInlinePrimaryKeyRequired(pkColumns[0]);

        foreach (var col in table.Columns)
        {
            definitions.Add("    " + FormatColumnDefinition(col, inlineSinglePk));
        }

        if (pkColumns.Count > 1 || (pkColumns.Count == 1 && !inlineSinglePk))
        {
            var pkCols = string.Join(", ", pkColumns.Select(c => Quote(c.Name)));
            definitions.Add($"    CONSTRAINT {Quote($"pk_{table.Name}")} PRIMARY KEY ({pkCols})");
        }

        foreach (var col in table.Columns.Where(c => c.IsUnique && !c.IsPrimaryKey))
        {
            definitions.Add($"    CONSTRAINT {Quote($"uq_{table.Name}_{col.Name}")} UNIQUE ({Quote(col.Name)})");
        }

        if (!SupportsAlterTableForeignKeys)
        {
            foreach (var edge in allEdges.Where(e => e.SourceTableId == table.Id))
            {
                var srcCol = table.FindColumn(edge.SourceColumnId);
                var tgtTable = allTables.FirstOrDefault(t => t.Id == edge.TargetTableId);
                var tgtCol = tgtTable?.FindColumn(edge.TargetColumnId);
                if (srcCol is null || tgtTable is null || tgtCol is null) continue;

                var fkName = string.IsNullOrWhiteSpace(edge.Name)
                    ? $"fk_{table.Name}_{srcCol.Name}"
                    : edge.Name;

                var fkLine = $"    CONSTRAINT {Quote(fkName)} FOREIGN KEY ({Quote(srcCol.Name)}) " +
                             $"REFERENCES {Quote(tgtTable.Name)} ({Quote(tgtCol.Name)})" +
                             FormatReferentialActions(edge);
                definitions.Add(fkLine);

                if (edge.Cardinality == Cardinality.OneToOne && !srcCol.IsUnique && !srcCol.IsPrimaryKey)
                {
                    definitions.Add($"    CONSTRAINT {Quote($"uq_{table.Name}_{srcCol.Name}_1to1")} UNIQUE ({Quote(srcCol.Name)})");
                }
            }
        }

        sb.AppendLine(string.Join("," + Environment.NewLine, definitions));
        sb.AppendLine(");");
    }

    protected virtual bool IsInlinePrimaryKeyRequired(ColumnDefinition col) => false;

    protected virtual string FormatColumnDefinition(ColumnDefinition col, bool inlinePrimaryKey)
    {
        var mappedType = MapDataType(col);
        if (col.IsAutoIncrement)
        {
            mappedType = FormatAutoIncrementColumn(col, mappedType);
        }

        var parts = new List<string> { Quote(col.Name), mappedType };

        if (inlinePrimaryKey && col.IsPrimaryKey)
        {
            parts.Add("PRIMARY KEY");
            if (col.IsAutoIncrement && Dialect == SqlDialect.Sqlite)
                parts.Add("AUTOINCREMENT");
        }

        if (!col.IsNullable && !(inlinePrimaryKey && Dialect == SqlDialect.Sqlite))
        {
            parts.Add("NOT NULL");
        }

        if (!string.IsNullOrWhiteSpace(col.DefaultValue))
        {
            parts.Add($"DEFAULT {MapDefaultValue(col.DefaultValue!)}");
        }

        return string.Join(" ", parts);
    }

    protected virtual void AppendAlterTableForeignKey(
        StringBuilder sb,
        RelationshipEdge edge,
        IReadOnlyList<TableNode> allTables)
    {
        var srcTable = allTables.FirstOrDefault(t => t.Id == edge.SourceTableId);
        var srcCol = srcTable?.FindColumn(edge.SourceColumnId);
        var tgtTable = allTables.FirstOrDefault(t => t.Id == edge.TargetTableId);
        var tgtCol = tgtTable?.FindColumn(edge.TargetColumnId);

        if (srcTable is null || srcCol is null || tgtTable is null || tgtCol is null) return;

        var fkName = string.IsNullOrWhiteSpace(edge.Name)
            ? $"fk_{srcTable.Name}_{srcCol.Name}"
            : edge.Name;

        sb.AppendLine($"ALTER TABLE {Quote(srcTable.Name)}");
        sb.AppendLine($"    ADD CONSTRAINT {Quote(fkName)} FOREIGN KEY ({Quote(srcCol.Name)})");
        sb.AppendLine($"    REFERENCES {Quote(tgtTable.Name)} ({Quote(tgtCol.Name)}){FormatReferentialActions(edge)};");

        if (edge.Cardinality == Cardinality.OneToOne && !srcCol.IsUnique && !srcCol.IsPrimaryKey)
        {
            sb.AppendLine($"ALTER TABLE {Quote(srcTable.Name)}");
            sb.AppendLine($"    ADD CONSTRAINT {Quote($"uq_{srcTable.Name}_{srcCol.Name}")} UNIQUE ({Quote(srcCol.Name)});");
        }

        sb.AppendLine();
    }

    protected static string FormatReferentialActions(RelationshipEdge edge)
    {
        var sb = new StringBuilder();
        if (edge.OnDelete != ReferentialAction.NoAction)
            sb.Append($" ON DELETE {FormatAction(edge.OnDelete)}");
        if (edge.OnUpdate != ReferentialAction.NoAction)
            sb.Append($" ON UPDATE {FormatAction(edge.OnUpdate)}");
        return sb.ToString();
    }

    private static string FormatAction(ReferentialAction action) => action switch
    {
        ReferentialAction.Cascade => "CASCADE",
        ReferentialAction.SetNull => "SET NULL",
        ReferentialAction.Restrict => "RESTRICT",
        _ => "NO ACTION"
    };

    private static (List<TableNode> Tables, List<RelationshipEdge> Edges) ExpandManyToMany(SchemaGraph graph)
    {
        var tables = graph.Tables.Select(t => t.Clone()).ToList();
        var edges = new List<RelationshipEdge>();

        foreach (var edge in graph.Relationships)
        {
            if (edge.Cardinality != Cardinality.ManyToMany)
            {
                edges.Add(edge.Clone());
                continue;
            }

            var left = tables.FirstOrDefault(t => t.Id == edge.SourceTableId);
            var leftCol = left?.FindColumn(edge.SourceColumnId);
            var right = tables.FirstOrDefault(t => t.Id == edge.TargetTableId);
            var rightCol = right?.FindColumn(edge.TargetColumnId);

            if (left is null || leftCol is null || right is null || rightCol is null)
                continue;

            var fkLeft = new ColumnDefinition
            {
                Name = $"{left.Name}_{leftCol.Name}",
                DataType = NormalizeFkType(leftCol.DataType),
                IsPrimaryKey = true,
                IsNullable = false
            };
            var fkRight = new ColumnDefinition
            {
                Name = $"{right.Name}_{rightCol.Name}",
                DataType = NormalizeFkType(rightCol.DataType),
                IsPrimaryKey = true,
                IsNullable = false
            };

            var junction = new TableNode
            {
                Name = $"{left.Name}_{right.Name}",
                Columns = [fkLeft, fkRight]
            };

            tables.Add(junction);
            edges.Add(new RelationshipEdge
            {
                SourceTableId = junction.Id,
                SourceColumnId = fkLeft.Id,
                TargetTableId = left.Id,
                TargetColumnId = leftCol.Id,
                Cardinality = Cardinality.OneToMany,
                OnDelete = ReferentialAction.Cascade
            });
            edges.Add(new RelationshipEdge
            {
                SourceTableId = junction.Id,
                SourceColumnId = fkRight.Id,
                TargetTableId = right.Id,
                TargetColumnId = rightCol.Id,
                Cardinality = Cardinality.OneToMany,
                OnDelete = ReferentialAction.Cascade
            });
        }

        return (tables, edges);
    }

    private static string NormalizeFkType(string pkType) => pkType.ToUpperInvariant() switch
    {
        "SERIAL" => "INT",
        "BIGSERIAL" => "BIGINT",
        "SMALLSERIAL" => "SMALLINT",
        _ => pkType
    };
}
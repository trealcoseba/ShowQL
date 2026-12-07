using ShowQL.Core.Models;

namespace ShowQL.Core.Diffing;

public enum DiffChangeType { Added, Modified, Removed }

public sealed record DiffSummaryItem(DiffChangeType Type, string Description);

public sealed record ColumnChange(ColumnDefinition Baseline, ColumnDefinition Target, List<string> ChangedAspects);

public sealed class TableDiff
{
    public required TableNode BaselineTable { get; init; }
    public required TableNode TargetTable { get; init; }
    public List<ColumnDefinition> AddedColumns { get; } = [];
    public List<ColumnDefinition> DroppedColumns { get; } = [];
    public List<ColumnChange> ModifiedColumns { get; } = [];

    public bool HasChanges => AddedColumns.Count > 0 || DroppedColumns.Count > 0 || ModifiedColumns.Count > 0;
}

public sealed record RelationshipSignature(
    string SourceTable,
    string SourceColumn,
    string TargetTable,
    string TargetColumn,
    Cardinality Cardinality,
    ReferentialAction OnDelete);

public sealed class SchemaDiffResult
{
    public List<TableNode> AddedTables { get; } = [];
    public List<TableNode> DroppedTables { get; } = [];
    public List<TableDiff> ModifiedTables { get; } = [];
    public List<RelationshipSignature> AddedRelationships { get; } = [];
    public List<RelationshipSignature> DroppedRelationships { get; } = [];

    public bool HasChanges =>
        AddedTables.Count > 0 ||
        DroppedTables.Count > 0 ||
        ModifiedTables.Count > 0 ||
        AddedRelationships.Count > 0 ||
        DroppedRelationships.Count > 0;

    public IReadOnlyList<DiffSummaryItem> GetSummaryItems()
    {
        var items = new List<DiffSummaryItem>();

        foreach (var t in AddedTables)
            items.Add(new(DiffChangeType.Added, $"Create table '{t.Name}' ({t.Columns.Count} columns)"));

        foreach (var td in ModifiedTables)
        {
            foreach (var c in td.AddedColumns)
                items.Add(new(DiffChangeType.Added, $"Add column '{td.TargetTable.Name}.{c.Name}' ({c.DataType})"));
            foreach (var mc in td.ModifiedColumns)
                items.Add(new(DiffChangeType.Modified, $"Alter '{td.TargetTable.Name}.{mc.Target.Name}': {string.Join(", ", mc.ChangedAspects)}"));
            foreach (var c in td.DroppedColumns)
                items.Add(new(DiffChangeType.Removed, $"Drop column '{td.BaselineTable.Name}.{c.Name}'"));
        }

        foreach (var t in DroppedTables)
            items.Add(new(DiffChangeType.Removed, $"Drop table '{t.Name}'"));

        foreach (var r in AddedRelationships)
            items.Add(new(DiffChangeType.Added, $"Add FK '{r.SourceTable}.{r.SourceColumn}' → '{r.TargetTable}.{r.TargetColumn}'"));

        foreach (var r in DroppedRelationships)
            items.Add(new(DiffChangeType.Removed, $"Drop FK '{r.SourceTable}.{r.SourceColumn}' → '{r.TargetTable}.{r.TargetColumn}'"));

        return items;
    }
}

public static class SchemaDiffEngine
{
    public static SchemaDiffResult Compare(SchemaGraph baseline, SchemaGraph target)
    {
        var result = new SchemaDiffResult();

        var baseTables = baseline.Tables.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
        var targetTables = target.Tables.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var targetTable in target.Tables)
        {
            if (!baseTables.TryGetValue(targetTable.Name, out var baseTable))
            {
                result.AddedTables.Add(targetTable);
                continue;
            }

            var tableDiff = CompareTables(baseTable, targetTable);
            if (tableDiff.HasChanges)
                result.ModifiedTables.Add(tableDiff);
        }

        foreach (var baseTable in baseline.Tables)
        {
            if (!targetTables.ContainsKey(baseTable.Name))
                result.DroppedTables.Add(baseTable);
        }

        var baseRels = ToSignatures(baseline);
        var targetRels = ToSignatures(target);

        foreach (var rel in targetRels.Where(r => !baseRels.Contains(r)))
            result.AddedRelationships.Add(rel);

        foreach (var rel in baseRels.Where(r => !targetRels.Contains(r)))
            result.DroppedRelationships.Add(rel);

        return result;
    }

    private static TableDiff CompareTables(TableNode baseline, TableNode target)
    {
        var diff = new TableDiff { BaselineTable = baseline, TargetTable = target };

        var baseCols = baseline.Columns.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        var targetCols = target.Columns.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var targetCol in target.Columns)
        {
            if (!baseCols.TryGetValue(targetCol.Name, out var baseCol))
            {
                diff.AddedColumns.Add(targetCol);
                continue;
            }

            var changes = new List<string>();
            if (!NormalizeType(baseCol.DataType).Equals(NormalizeType(targetCol.DataType), StringComparison.OrdinalIgnoreCase))
                changes.Add($"type {baseCol.DataType} → {targetCol.DataType}");
            if (baseCol.IsNullable != targetCol.IsNullable)
                changes.Add(targetCol.IsNullable ? "NULLABLE" : "NOT NULL");
            if (!string.Equals(baseCol.DefaultValue ?? "", targetCol.DefaultValue ?? "", StringComparison.OrdinalIgnoreCase))
                changes.Add($"default '{baseCol.DefaultValue ?? "none"}' → '{targetCol.DefaultValue ?? "none"}'");
            if (baseCol.IsUnique != targetCol.IsUnique)
                changes.Add(targetCol.IsUnique ? "+UNIQUE" : "-UNIQUE");

            if (changes.Count > 0)
                diff.ModifiedColumns.Add(new ColumnChange(baseCol, targetCol, changes));
        }

        foreach (var baseCol in baseline.Columns)
        {
            if (!targetCols.ContainsKey(baseCol.Name))
                diff.DroppedColumns.Add(baseCol);
        }

        return diff;
    }

    private static string NormalizeType(string type)
        => type.Trim().Replace(" ", "");

    private static HashSet<RelationshipSignature> ToSignatures(SchemaGraph graph)
    {
        var set = new HashSet<RelationshipSignature>();
        foreach (var rel in graph.Relationships)
        {
            var srcT = graph.FindTable(rel.SourceTableId);
            var srcC = srcT?.FindColumn(rel.SourceColumnId);
            var tgtT = graph.FindTable(rel.TargetTableId);
            var tgtC = tgtT?.FindColumn(rel.TargetColumnId);
            if (srcT is null || srcC is null || tgtT is null || tgtC is null) continue;

            set.Add(new RelationshipSignature(
                srcT.Name.ToLowerInvariant(),
                srcC.Name.ToLowerInvariant(),
                tgtT.Name.ToLowerInvariant(),
                tgtC.Name.ToLowerInvariant(),
                rel.Cardinality,
                rel.OnDelete));
        }
        return set;
    }
}
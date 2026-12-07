namespace ShowQL.Core.Models;

public sealed class SchemaGraph
{
    public string Name { get; set; } = "Untitled Schema";
    public SqlDialect Dialect { get; set; } = SqlDialect.PostgreSql;
    public List<TableNode> Tables { get; set; } = [];
    public List<RelationshipEdge> Relationships { get; set; } = [];

    public TableNode? FindTable(Guid tableId)
        => Tables.FirstOrDefault(t => t.Id == tableId);

    public TableNode AddDefaultTable(double x, double y)
    {
        var index = Tables.Count + 1;
        var table = new TableNode
        {
            Name = $"table_{index}",
            X = x,
            Y = y,
            Columns =
            [
                new ColumnDefinition
                {
                    Name = "id",
                    DataType = "INT",
                    IsPrimaryKey = true,
                    IsNullable = false,
                    IsAutoIncrement = true
                }
            ]
        };

        Tables.Add(table);
        return table;
    }

    public bool RemoveTable(Guid tableId)
    {
        var table = FindTable(tableId);
        if (table is null) return false;

        Tables.Remove(table);
        Relationships.RemoveAll(r => r.SourceTableId == tableId || r.TargetTableId == tableId);
        return true;
    }

    public bool RemoveColumn(Guid tableId, Guid columnId)
    {
        var table = FindTable(tableId);
        var col = table?.FindColumn(columnId);
        if (table is null || col is null) return false;

        table.Columns.Remove(col);
        Relationships.RemoveAll(r =>
            (r.SourceTableId == tableId && r.SourceColumnId == columnId) ||
            (r.TargetTableId == tableId && r.TargetColumnId == columnId));
        return true;
    }

    public bool TryAddRelationship(RelationshipEdge edge)
    {
        if (edge.SourceTableId == edge.TargetTableId && edge.SourceColumnId == edge.TargetColumnId)
            return false;

        var sourceExists = FindTable(edge.SourceTableId)?.FindColumn(edge.SourceColumnId) is not null;
        var targetExists = FindTable(edge.TargetTableId)?.FindColumn(edge.TargetColumnId) is not null;
        if (!sourceExists || !targetExists)
            return false;

        var duplicate = Relationships.Any(r =>
            r.SourceTableId == edge.SourceTableId &&
            r.SourceColumnId == edge.SourceColumnId &&
            r.TargetTableId == edge.TargetTableId &&
            r.TargetColumnId == edge.TargetColumnId);

        if (duplicate) return false;

        Relationships.Add(edge);
        return true;
    }

    public SchemaGraph Clone() => new()
    {
        Name = Name,
        Dialect = Dialect,
        Tables = Tables.Select(t => t.Clone()).ToList(),
        Relationships = Relationships.Select(r => r.Clone()).ToList()
    };
}
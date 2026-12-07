namespace ShowQL.Core.Models;

public sealed class RelationshipEdge
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SourceTableId { get; set; }
    public Guid SourceColumnId { get; set; }
    public Guid TargetTableId { get; set; }
    public Guid TargetColumnId { get; set; }
    public Cardinality Cardinality { get; set; } = Cardinality.OneToMany;
    public ReferentialAction OnDelete { get; set; } = ReferentialAction.NoAction;
    public ReferentialAction OnUpdate { get; set; } = ReferentialAction.NoAction;
    public string? Name { get; set; }

    public RelationshipEdge Clone() => new()
    {
        Id = Id,
        SourceTableId = SourceTableId,
        SourceColumnId = SourceColumnId,
        TargetTableId = TargetTableId,
        TargetColumnId = TargetColumnId,
        Cardinality = Cardinality,
        OnDelete = OnDelete,
        OnUpdate = OnUpdate,
        Name = Name
    };
}
using ShowQL.Core.Models;
using ShowQL.Core.State;

namespace ShowQL.Client.Services;

public sealed class SchemaStateService
{
    private readonly SchemaHistory _history = new();

    public SchemaGraph Schema => _history.Current;
    public bool CanUndo => _history.CanUndo;
    public bool CanRedo => _history.CanRedo;

    public Guid? SelectedTableId { get; private set; }
    public Guid? SelectedRelationshipId { get; private set; }

    public event Action? OnChange;

    public void SelectTable(Guid? tableId)
    {
        SelectedTableId = tableId;
        SelectedRelationshipId = null;
        NotifyChanged();
    }

    public void SelectRelationship(Guid? relationshipId)
    {
        SelectedRelationshipId = relationshipId;
        SelectedTableId = null;
        NotifyChanged();
    }

    public void SetDialect(SqlDialect dialect)
    {
        _history.Apply(g => g.Dialect = dialect);
        NotifyChanged();
    }

    public TableNode AddTable(double x, double y)
    {
        TableNode? created = null;
        _history.Apply(g => created = g.AddDefaultTable(x, y));
        SelectedTableId = created!.Id;
        SelectedRelationshipId = null;
        NotifyChanged();
        return created;
    }

    public void DeleteTable(Guid tableId)
    {
        _history.Apply(g => g.RemoveTable(tableId));
        if (SelectedTableId == tableId) SelectedTableId = null;
        NotifyChanged();
    }

    public void BeginTableMove() => _history.SaveCheckpoint();

    public void MoveTable(Guid tableId, double x, double y)
    {
        _history.MutateWithoutHistory(g =>
        {
            var table = g.FindTable(tableId);
            if (table is null) return;
            table.X = x;
            table.Y = y;
        });
        NotifyChanged();
    }

    public void AddColumn(Guid tableId)
    {
        _history.Apply(g =>
        {
            var table = g.FindTable(tableId);
            table?.Columns.Add(new ColumnDefinition
            {
                Name = $"col_{table.Columns.Count + 1}",
                DataType = "VARCHAR(255)",
                IsNullable = true
            });
        });
        NotifyChanged();
    }

    public void UpdateColumn(Guid tableId, Guid columnId, Action<ColumnDefinition> update)
    {
        _history.Apply(g =>
        {
            var col = g.FindTable(tableId)?.FindColumn(columnId);
            if (col is not null) update(col);
        });
        NotifyChanged();
    }

    public void DeleteColumn(Guid tableId, Guid columnId)
    {
        _history.Apply(g => g.RemoveColumn(tableId, columnId));
        NotifyChanged();
    }

    public void RenameTable(Guid tableId, string newName)
    {
        _history.Apply(g =>
        {
            var table = g.FindTable(tableId);
            if (table is not null && !string.IsNullOrWhiteSpace(newName))
                table.Name = newName.Trim();
        });
        NotifyChanged();
    }

    public bool AddRelationship(RelationshipEdge edge)
    {
        var added = false;
        _history.Apply(g => added = g.TryAddRelationship(edge));
        if (added) NotifyChanged();
        return added;
    }

    public void DeleteRelationship(Guid relationshipId)
    {
        _history.Apply(g => g.Relationships.RemoveAll(r => r.Id == relationshipId));
        if (SelectedRelationshipId == relationshipId) SelectedRelationshipId = null;
        NotifyChanged();
    }

    public void UpdateRelationship(Guid relationshipId, Action<RelationshipEdge> update)
    {
        _history.Apply(g =>
        {
            var rel = g.Relationships.FirstOrDefault(r => r.Id == relationshipId);
            if (rel is not null) update(rel);
        });
        NotifyChanged();
    }

    public void Undo()
    {
        if (_history.Undo())
        {
            ClearDanglingSelections();
            NotifyChanged();
        }
    }

    public void Redo()
    {
        if (_history.Redo())
        {
            ClearDanglingSelections();
            NotifyChanged();
        }
    }

    public void LoadSchema(SchemaGraph graph)
    {
        _history.Load(graph);
        SelectedTableId = null;
        SelectedRelationshipId = null;
        NotifyChanged();
    }

    private void ClearDanglingSelections()
    {
        if (SelectedTableId.HasValue && Schema.FindTable(SelectedTableId.Value) is null)
            SelectedTableId = null;
        if (SelectedRelationshipId.HasValue && Schema.Relationships.All(r => r.Id != SelectedRelationshipId.Value))
            SelectedRelationshipId = null;
    }

    private void NotifyChanged() => OnChange?.Invoke();
}
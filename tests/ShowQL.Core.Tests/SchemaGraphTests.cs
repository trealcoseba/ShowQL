using ShowQL.Core.Models;
using ShowQL.Core.State;

namespace ShowQL.Core.Tests;

public class SchemaGraphTests
{
    [Fact]
    public void RemoveTable_RemovesAttachedRelationships()
    {
        var graph = new SchemaGraph();
        var users = graph.AddDefaultTable(0, 0);
        var orders = graph.AddDefaultTable(300, 0);
        var userIdFk = new ColumnDefinition { Name = "user_id", DataType = "INT", IsNullable = false };
        orders.Columns.Add(userIdFk);

        var added = graph.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = orders.Id,
            SourceColumnId = userIdFk.Id,
            TargetTableId = users.Id,
            TargetColumnId = users.Columns[0].Id
        });

        Assert.True(added);
        Assert.Single(graph.Relationships);

        graph.RemoveTable(users.Id);

        Assert.Single(graph.Tables);
        Assert.Empty(graph.Relationships);
    }

    [Fact]
    public void RemoveColumn_RemovesOnlyRelationshipsReferencingThatColumn()
    {
        var graph = new SchemaGraph();
        var users = graph.AddDefaultTable(0, 0);
        var orders = graph.AddDefaultTable(300, 0);
        var userIdFk = new ColumnDefinition { Name = "user_id", DataType = "INT" };
        orders.Columns.Add(userIdFk);

        graph.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = orders.Id,
            SourceColumnId = userIdFk.Id,
            TargetTableId = users.Id,
            TargetColumnId = users.Columns[0].Id
        });

        var removed = graph.RemoveColumn(orders.Id, userIdFk.Id);

        Assert.True(removed);
        Assert.Empty(graph.Relationships);
        Assert.Single(orders.Columns); // 'id' column stays intact
    }

    [Fact]
    public void TryAddRelationship_PreventsSelfSameColumnAndDuplicates()
    {
        var graph = new SchemaGraph();
        var users = graph.AddDefaultTable(0, 0);
        var pk = users.Columns[0];

        var selfSameCol = graph.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = users.Id,
            SourceColumnId = pk.Id,
            TargetTableId = users.Id,
            TargetColumnId = pk.Id
        });
        Assert.False(selfSameCol);

        var managerCol = new ColumnDefinition { Name = "manager_id", DataType = "INT" };
        users.Columns.Add(managerCol);

        var first = graph.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = users.Id,
            SourceColumnId = managerCol.Id,
            TargetTableId = users.Id,
            TargetColumnId = pk.Id
        });
        var duplicate = graph.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = users.Id,
            SourceColumnId = managerCol.Id,
            TargetTableId = users.Id,
            TargetColumnId = pk.Id
        });

        Assert.True(first);
        Assert.False(duplicate);
    }

    [Fact]
    public void SchemaHistory_UndoAndRedo_RestoresDeepSnapshots()
    {
        var history = new SchemaHistory();
        history.Apply(g => g.AddDefaultTable(50, 50));
        var table = history.Current.Tables[0];

        history.Apply(g => g.FindTable(table.Id)!.Name = "customers");
        Assert.Equal("customers", history.Current.Tables[0].Name);

        Assert.True(history.Undo());
        Assert.Equal("table_1", history.Current.Tables[0].Name);

        Assert.True(history.Redo());
        Assert.Equal("customers", history.Current.Tables[0].Name);
    }
}
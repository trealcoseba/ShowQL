using ShowQL.Core.Geometry;
using ShowQL.Core.Models;

namespace ShowQL.Core.Tests;

public class GeometryTests
{
    [Fact]
    public void Calculate_TargetToRight_ConnectsSourceRightToTargetLeft()
    {
        var graph = new SchemaGraph();
        var orders = graph.AddDefaultTable(0, 100);
        var users = graph.AddDefaultTable(500, 100);

        var edge = new RelationshipEdge
        {
            SourceTableId = orders.Id,
            SourceColumnId = orders.Columns[0].Id,
            TargetTableId = users.Id,
            TargetColumnId = users.Columns[0].Id,
            Cardinality = Cardinality.OneToMany
        };
        graph.TryAddRelationship(edge);

        var geo = SvgPathCalculator.Calculate(graph, edge);

        Assert.NotNull(geo);
        Assert.Equal(SvgPathCalculator.CardWidth, geo.StartPoint.X); // Right edge of orders (0 + 340)
        Assert.Equal(500, geo.EndPoint.X);                          // Left edge of users
        Assert.StartsWith($"M {SvgPathCalculator.CardWidth} ", geo.PathData);
    }

    [Fact]
    public void Calculate_SelfReferencingTable_LoopsOnRightSide()
    {
        var graph = new SchemaGraph();
        var employees = graph.AddDefaultTable(100, 100);
        var managerCol = new ColumnDefinition { Name = "manager_id", DataType = "INT" };
        employees.Columns.Add(managerCol);

        var edge = new RelationshipEdge
        {
            SourceTableId = employees.Id,
            SourceColumnId = managerCol.Id,
            TargetTableId = employees.Id,
            TargetColumnId = employees.Columns[0].Id
        };
        graph.TryAddRelationship(edge);

        var geo = SvgPathCalculator.Calculate(graph, edge);

        Assert.NotNull(geo);
        Assert.Equal(100 + SvgPathCalculator.CardWidth, geo.StartPoint.X);
        Assert.Equal(100 + SvgPathCalculator.CardWidth, geo.EndPoint.X);
        Assert.NotEqual(geo.StartPoint.Y, geo.EndPoint.Y);
    }

    [Fact]
    public void GetColumnPortPoint_AccountsForDefaultValueExtraRow()
    {
        var table = new TableNode
        {
            X = 0,
            Y = 0,
            Columns =
            [
                new() { Name = "id", DefaultValue = "1" },
                new() { Name = "email" }
            ]
        };

        var emailPort = SvgPathCalculator.GetColumnPortPoint(table, table.Columns[1].Id, rightSide: false);

        var expectedY = SvgPathCalculator.HeaderTotalHeight
                        + SvgPathCalculator.RowHeight
                        + SvgPathCalculator.DefaultExtraHeight
                        + (SvgPathCalculator.RowHeight / 2.0);

        Assert.Equal(expectedY, emailPort.Y);
    }
}
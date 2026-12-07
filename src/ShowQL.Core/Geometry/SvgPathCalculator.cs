using System.Globalization;
using ShowQL.Core.Models;

namespace ShowQL.Core.Geometry;

public sealed record SvgPoint(double X, double Y);

public sealed record SvgRelationshipGeometry(
    Guid RelationshipId,
    string PathData,
    SvgPoint StartPoint,
    SvgPoint EndPoint,
    SvgPoint MidPoint,
    Cardinality Cardinality);

public static class SvgPathCalculator
{
    public const double CardWidth = 390.0;
    public const double HeaderTotalHeight = 50.0; // 6px accent bar + 44px header
    public const double RowHeight = 36.0;
    public const double DefaultExtraHeight = 24.0;

    public static SvgPoint GetColumnPortPoint(TableNode table, Guid columnId, bool rightSide)
    {
        var yOffset = HeaderTotalHeight;
        foreach (var col in table.Columns)
        {
            if (col.Id == columnId)
            {
                yOffset += RowHeight / 2.0;
                break;
            }

            yOffset += RowHeight;
            if (!string.IsNullOrWhiteSpace(col.DefaultValue))
            {
                yOffset += DefaultExtraHeight;
            }
        }

        var x = rightSide ? table.X + CardWidth : table.X;
        return new SvgPoint(x, table.Y + yOffset);
    }

    public static SvgRelationshipGeometry? Calculate(SchemaGraph graph, RelationshipEdge edge)
    {
        var sourceTable = graph.FindTable(edge.SourceTableId);
        var targetTable = graph.FindTable(edge.TargetTableId);
        if (sourceTable is null || targetTable is null) return null;

        if (sourceTable.FindColumn(edge.SourceColumnId) is null ||
            targetTable.FindColumn(edge.TargetColumnId) is null)
            return null;

        var srcLeft = sourceTable.X;
        var srcRight = sourceTable.X + CardWidth;
        var tgtLeft = targetTable.X;
        var tgtRight = targetTable.X + CardWidth;

        bool srcUseRight;
        bool tgtUseRight;
        int srcOutDir;
        int tgtOutDir;

        if (sourceTable.Id == targetTable.Id)
        {
            // Self-referencing relationship loops out to the right
            srcUseRight = true;
            tgtUseRight = true;
            srcOutDir = 1;
            tgtOutDir = 1;
        }
        else if (tgtLeft >= srcRight + 24)
        {
            // Target is cleanly to the right of Source
            srcUseRight = true;
            tgtUseRight = false;
            srcOutDir = 1;
            tgtOutDir = -1;
        }
        else if (srcLeft >= tgtRight + 24)
        {
            // Target is cleanly to the left of Source
            srcUseRight = false;
            tgtUseRight = true;
            srcOutDir = -1;
            tgtOutDir = 1;
        }
        else
        {
            // Overlapping horizontally -> connect both on their right edges
            srcUseRight = true;
            tgtUseRight = true;
            srcOutDir = 1;
            tgtOutDir = 1;
        }

        var start = GetColumnPortPoint(sourceTable, edge.SourceColumnId, srcUseRight);
        var end = GetColumnPortPoint(targetTable, edge.TargetColumnId, tgtUseRight);

        SvgPoint cp1;
        SvgPoint cp2;

        if (srcOutDir == tgtOutDir)
        {
            var loopX = Math.Max(start.X, end.X) + 70.0;
            cp1 = new SvgPoint(loopX, start.Y);
            cp2 = new SvgPoint(loopX, end.Y);
        }
        else
        {
            var offset = Math.Max(Math.Abs(end.X - start.X) * 0.5, 55.0);
            cp1 = new SvgPoint(start.X + srcOutDir * offset, start.Y);
            cp2 = new SvgPoint(end.X + tgtOutDir * offset, end.Y);
        }

        var path = BuildCubicBezier(start, cp1, cp2, end);

        // Cubic Bezier midpoint at t = 0.5
        var midX = 0.125 * start.X + 0.375 * cp1.X + 0.375 * cp2.X + 0.125 * end.X;
        var midY = 0.125 * start.Y + 0.375 * cp1.Y + 0.375 * cp2.Y + 0.125 * end.Y;

        return new SvgRelationshipGeometry(
            edge.Id,
            path,
            start,
            end,
            new SvgPoint(midX, midY),
            edge.Cardinality);
    }

    public static string BuildPreviewBezier(SvgPoint start, SvgPoint end)
    {
        var dir = end.X >= start.X ? 1 : -1;
        var offset = Math.Max(Math.Abs(end.X - start.X) * 0.45, 45.0);
        var cp1 = new SvgPoint(start.X + dir * offset, start.Y);
        var cp2 = new SvgPoint(end.X - dir * offset, end.Y);
        return BuildCubicBezier(start, cp1, cp2, end);
    }

    private static string BuildCubicBezier(SvgPoint start, SvgPoint cp1, SvgPoint cp2, SvgPoint end)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"M {start.X:0.##} {start.Y:0.##} C {cp1.X:0.##} {cp1.Y:0.##}, {cp2.X:0.##} {cp2.Y:0.##}, {end.X:0.##} {end.Y:0.##}");
}
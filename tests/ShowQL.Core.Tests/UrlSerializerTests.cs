using ShowQL.Core.Models;
using ShowQL.Core.Serialization;

namespace ShowQL.Core.Tests;

public class UrlSerializerTests
{
    [Fact]
    public void EncodeAndDecodeFragment_PreservesFullSchemaAndRelationships()
    {
        var original = new SchemaGraph
        {
            Name = "Library DB",
            Dialect = SqlDialect.SqlServer
        };

        var authors = original.AddDefaultTable(120, 80);
        authors.Name = "authors";
        authors.HeaderColor = "#10b981";
        authors.Columns.Add(new ColumnDefinition
        {
            Name = "pen_name",
            DataType = "NVARCHAR(120)",
            IsNullable = false,
            IsUnique = true,
            DefaultValue = "'Anonymous'"
        });

        var books = original.AddDefaultTable(550, 110);
        books.Name = "books";
        var authorId = new ColumnDefinition { Name = "author_id", DataType = "INT", IsNullable = false };
        books.Columns.Add(authorId);

        original.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = books.Id,
            SourceColumnId = authorId.Id,
            TargetTableId = authors.Id,
            TargetColumnId = authors.Columns[0].Id,
            Cardinality = Cardinality.OneToMany,
            OnDelete = ReferentialAction.Cascade
        });

        var fragment = UrlStateSerializer.EncodeFragment(original);
        Assert.StartsWith("s=", fragment);
        Assert.DoesNotContain("+", fragment);
        Assert.DoesNotContain("/", fragment);
        Assert.DoesNotContain("=", fragment[2..]);

        var ok = UrlStateSerializer.TryDecodeFragment("#" + fragment, out var decoded);
        Assert.True(ok);
        Assert.NotNull(decoded);
        Assert.Equal("Library DB", decoded.Name);
        Assert.Equal(SqlDialect.SqlServer, decoded.Dialect);
        Assert.Equal(2, decoded.Tables.Count);
        Assert.Single(decoded.Relationships);

        var decodedAuthors = decoded.Tables[0];
        Assert.Equal("authors", decodedAuthors.Name);
        Assert.Equal("#10b981", decodedAuthors.HeaderColor);
        Assert.Equal("'Anonymous'", decodedAuthors.Columns[1].DefaultValue);
        Assert.Equal(ReferentialAction.Cascade, decoded.Relationships[0].OnDelete);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#")]
    [InlineData("#s=not-valid-brotli-data!!!")]
    public void TryDecodeFragment_MalformedInput_ReturnsFalseWithoutThrowing(string? badFragment)
    {
        var ok = UrlStateSerializer.TryDecodeFragment(badFragment, out var decoded);
        Assert.False(ok);
        Assert.Null(decoded);
    }

    [Fact]
    public void SerializeWithStats_CompressesPayloadBelowRawJsonSize()
    {
        var graph = new SchemaGraph { Name = "Compression Check" };
        for (var i = 0; i < 6; i++)
        {
            var t = graph.AddDefaultTable(i * 400, 100);
            t.Name = $"entity_table_{i}";
            t.Columns.Add(new ColumnDefinition { Name = "title", DataType = "VARCHAR(255)" });
            t.Columns.Add(new ColumnDefinition { Name = "created_at", DataType = "TIMESTAMP", DefaultValue = "NOW()" });
        }

        var stats = UrlStateSerializer.SerializeWithStats(graph);

        Assert.True(stats.CompressedBytes < stats.RawJsonBytes);
    }
}
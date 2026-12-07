using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ShowQL.Core.Models;

namespace ShowQL.Core.Serialization;

public sealed record SerializationStats(
    string Token,
    int RawJsonBytes,
    int CompressedBytes,
    int UrlTokenLength);

public static class UrlStateSerializer
{
    private const string FragmentPrefix = "s=";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        WriteIndented = false
    };

    public static SerializationStats SerializeWithStats(SchemaGraph graph)
    {
        var dto = ToCompactDto(graph);
        var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(dto, JsonOptions);

        byte[] compressed;
        using (var output = new MemoryStream())
        {
            using (var deflate = new DeflateStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
            {
                deflate.Write(jsonBytes, 0, jsonBytes.Length);
            }
            compressed = output.ToArray();
        }

        var token = ToBase64Url(compressed);
        return new SerializationStats(token, jsonBytes.Length, compressed.Length, token.Length);
    }

    public static string EncodeFragment(SchemaGraph graph)
        => $"{FragmentPrefix}{SerializeWithStats(graph).Token}";

    public static bool TryDecodeFragment(string? fragment, out SchemaGraph? graph)
    {
        graph = null;
        if (string.IsNullOrWhiteSpace(fragment)) return false;

        var clean = fragment.Trim().TrimStart('#');
        if (clean.StartsWith(FragmentPrefix, StringComparison.Ordinal))
            clean = clean[FragmentPrefix.Length..];
        else if (clean.Contains('&'))
            return false;

        if (string.IsNullOrWhiteSpace(clean)) return false;

        try
        {
            var compressed = FromBase64Url(clean);
            using var input = new MemoryStream(compressed);
            using var deflate = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            deflate.CopyTo(output);

            var dto = JsonSerializer.Deserialize<CompactSchemaDto>(output.ToArray(), JsonOptions);
            if (dto is null) return false;

            graph = FromCompactDto(dto);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string ToBase64Url(byte[] bytes)
        => Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

    private static byte[] FromBase64Url(string token)
    {
        var padded = token.Replace('-', '+').Replace('_', '/');
        var mod = padded.Length % 4;
        if (mod == 2) padded += "==";
        else if (mod == 3) padded += "=";
        else if (mod == 1) throw new FormatException("Invalid Base64Url length.");

        return Convert.FromBase64String(padded);
    }

    private static CompactSchemaDto ToCompactDto(SchemaGraph graph)
    {
        var tableIndex = new Dictionary<Guid, int>();
        var colIndex = new Dictionary<(Guid TableId, Guid ColId), int>();
        var compactTables = new List<CompactTableDto>(graph.Tables.Count);

        for (var ti = 0; ti < graph.Tables.Count; ti++)
        {
            var t = graph.Tables[ti];
            tableIndex[t.Id] = ti;

            var compactCols = new List<CompactColumnDto>(t.Columns.Count);
            for (var ci = 0; ci < t.Columns.Count; ci++)
            {
                var c = t.Columns[ci];
                colIndex[(t.Id, c.Id)] = ci;
                compactCols.Add(new CompactColumnDto
                {
                    Name = c.Name,
                    Type = c.DataType,
                    Pk = c.IsPrimaryKey,
                    Null = c.IsNullable,
                    Uq = c.IsUnique,
                    Ai = c.IsAutoIncrement,
                    Def = c.DefaultValue
                });
            }

            compactTables.Add(new CompactTableDto
            {
                Name = t.Name,
                X = Math.Round(t.X),
                Y = Math.Round(t.Y),
                Color = t.HeaderColor,
                Collapsed = t.IsCollapsed,
                Cols = compactCols
            });
        }

        var compactEdges = new List<CompactEdgeDto>();
        foreach (var r in graph.Relationships)
        {
            if (!tableIndex.TryGetValue(r.SourceTableId, out var st) ||
                !tableIndex.TryGetValue(r.TargetTableId, out var tt) ||
                !colIndex.TryGetValue((r.SourceTableId, r.SourceColumnId), out var sc) ||
                !colIndex.TryGetValue((r.TargetTableId, r.TargetColumnId), out var tc))
                continue;

            compactEdges.Add(new CompactEdgeDto
            {
                St = st,
                Sc = sc,
                Tt = tt,
                Tc = tc,
                Card = (int)r.Cardinality,
                Del = (int)r.OnDelete,
                Upd = (int)r.OnUpdate,
                Name = r.Name
            });
        }

        return new CompactSchemaDto
        {
            Name = graph.Name,
            Dialect = (int)graph.Dialect,
            Tables = compactTables,
            Edges = compactEdges
        };
    }

    private static SchemaGraph FromCompactDto(CompactSchemaDto dto)
    {
        var graph = new SchemaGraph
        {
            Name = string.IsNullOrWhiteSpace(dto.Name) ? "Shared Schema" : dto.Name,
            Dialect = Enum.IsDefined(typeof(SqlDialect), dto.Dialect)
                ? (SqlDialect)dto.Dialect
                : SqlDialect.PostgreSql
        };

        foreach (var ct in dto.Tables ?? [])
        {
            var table = new TableNode
            {
                Name = ct.Name ?? "table",
                X = ct.X,
                Y = ct.Y,
                HeaderColor = string.IsNullOrWhiteSpace(ct.Color) ? "#6366f1" : ct.Color,
                IsCollapsed = ct.Collapsed,
                Columns = (ct.Cols ?? []).Select(cc => new ColumnDefinition
                {
                    Name = cc.Name ?? "col",
                    DataType = cc.Type ?? "VARCHAR(255)",
                    IsPrimaryKey = cc.Pk,
                    IsNullable = cc.Null,
                    IsUnique = cc.Uq,
                    IsAutoIncrement = cc.Ai,
                    DefaultValue = cc.Def
                }).ToList()
            };
            graph.Tables.Add(table);
        }

        foreach (var ce in dto.Edges ?? [])
        {
            if (ce.St < 0 || ce.St >= graph.Tables.Count ||
                ce.Tt < 0 || ce.Tt >= graph.Tables.Count)
                continue;

            var srcTable = graph.Tables[ce.St];
            var tgtTable = graph.Tables[ce.Tt];

            if (ce.Sc < 0 || ce.Sc >= srcTable.Columns.Count ||
                ce.Tc < 0 || ce.Tc >= tgtTable.Columns.Count)
                continue;

            graph.TryAddRelationship(new RelationshipEdge
            {
                SourceTableId = srcTable.Id,
                SourceColumnId = srcTable.Columns[ce.Sc].Id,
                TargetTableId = tgtTable.Id,
                TargetColumnId = tgtTable.Columns[ce.Tc].Id,
                Cardinality = Enum.IsDefined(typeof(Cardinality), ce.Card) ? (Cardinality)ce.Card : Cardinality.OneToMany,
                OnDelete = Enum.IsDefined(typeof(ReferentialAction), ce.Del) ? (ReferentialAction)ce.Del : ReferentialAction.NoAction,
                OnUpdate = Enum.IsDefined(typeof(ReferentialAction), ce.Upd) ? (ReferentialAction)ce.Upd : ReferentialAction.NoAction,
                Name = ce.Name
            });
        }

        return graph;
    }

    private sealed class CompactSchemaDto
    {
        [JsonPropertyName("n")] public string? Name { get; set; }
        [JsonPropertyName("d")] public int Dialect { get; set; }
        [JsonPropertyName("t")] public List<CompactTableDto>? Tables { get; set; }
        [JsonPropertyName("r")] public List<CompactEdgeDto>? Edges { get; set; }
    }

    private sealed class CompactTableDto
    {
        [JsonPropertyName("n")] public string? Name { get; set; }
        [JsonPropertyName("x")] public double X { get; set; }
        [JsonPropertyName("y")] public double Y { get; set; }
        [JsonPropertyName("h")] public string? Color { get; set; }
        [JsonPropertyName("k")] public bool Collapsed { get; set; }
        [JsonPropertyName("c")] public List<CompactColumnDto>? Cols { get; set; }
    }

    private sealed class CompactColumnDto
    {
        [JsonPropertyName("n")] public string? Name { get; set; }
        [JsonPropertyName("t")] public string? Type { get; set; }
        [JsonPropertyName("p")] public bool Pk { get; set; }
        [JsonPropertyName("u")] public bool Null { get; set; }
        [JsonPropertyName("q")] public bool Uq { get; set; }
        [JsonPropertyName("a")] public bool Ai { get; set; }
        [JsonPropertyName("v")] public string? Def { get; set; }
    }

    private sealed class CompactEdgeDto
    {
        [JsonPropertyName("st")] public int St { get; set; }
        [JsonPropertyName("sc")] public int Sc { get; set; }
        [JsonPropertyName("tt")] public int Tt { get; set; }
        [JsonPropertyName("tc")] public int Tc { get; set; }
        [JsonPropertyName("ca")] public int Card { get; set; }
        [JsonPropertyName("dl")] public int Del { get; set; }
        [JsonPropertyName("up")] public int Upd { get; set; }
        [JsonPropertyName("nm")] public string? Name { get; set; }
    }
}
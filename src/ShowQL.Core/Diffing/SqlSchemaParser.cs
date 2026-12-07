using System.Text;
using System.Text.RegularExpressions;
using ShowQL.Core.Models;

namespace ShowQL.Core.Diffing;

public static partial class SqlSchemaParser
{
    private static readonly HashSet<string> ConstraintKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "PRIMARY", "NOT", "NULL", "UNIQUE", "DEFAULT", "AUTO_INCREMENT",
        "AUTOINCREMENT", "IDENTITY", "GENERATED", "REFERENCES", "CHECK", "CONSTRAINT"
    };

    public static SchemaGraph Parse(string sql, SqlDialect dialect = SqlDialect.PostgreSql)
    {
        var graph = new SchemaGraph
        {
            Name = "Imported Schema",
            Dialect = dialect
        };

        if (string.IsNullOrWhiteSpace(sql))
            return graph;

        var cleaned = StripComments(sql);
        var statements = SplitTopLevelStatements(cleaned);
        var pendingForeignKeys = new List<PendingForeignKey>();

        foreach (var rawStmt in statements)
        {
            var stmt = rawStmt.Trim();
            if (string.IsNullOrWhiteSpace(stmt)) continue;

            if (stmt.StartsWith("CREATE TABLE", StringComparison.OrdinalIgnoreCase))
            {
                ParseCreateTable(stmt, graph, pendingForeignKeys);
            }
            else if (stmt.StartsWith("ALTER TABLE", StringComparison.OrdinalIgnoreCase))
            {
                ParseAlterTable(stmt, graph, pendingForeignKeys);
            }
        }

        // Link parsed foreign keys now that all tables exist
        foreach (var fk in pendingForeignKeys)
        {
            var srcTable = graph.Tables.FirstOrDefault(t => t.Name.Equals(fk.SourceTable, StringComparison.OrdinalIgnoreCase));
            var tgtTable = graph.Tables.FirstOrDefault(t => t.Name.Equals(fk.TargetTable, StringComparison.OrdinalIgnoreCase));
            var srcCol = srcTable?.Columns.FirstOrDefault(c => c.Name.Equals(fk.SourceColumn, StringComparison.OrdinalIgnoreCase));
            var tgtCol = tgtTable?.Columns.FirstOrDefault(c => c.Name.Equals(fk.TargetColumn, StringComparison.OrdinalIgnoreCase));

            if (srcTable is null || tgtTable is null || srcCol is null || tgtCol is null)
                continue;

            graph.TryAddRelationship(new RelationshipEdge
            {
                Name = fk.ConstraintName,
                SourceTableId = srcTable.Id,
                SourceColumnId = srcCol.Id,
                TargetTableId = tgtTable.Id,
                TargetColumnId = tgtCol.Id,
                Cardinality = srcCol.IsUnique || srcCol.IsPrimaryKey ? Cardinality.OneToOne : Cardinality.OneToMany,
                OnDelete = fk.OnDelete,
                OnUpdate = fk.OnUpdate
            });
        }

        // Auto-arrange tables in a tidy grid in case the user imports onto the canvas
        for (var i = 0; i < graph.Tables.Count; i++)
        {
            graph.Tables[i].X = 100 + (i % 3) * 440;
            graph.Tables[i].Y = 100 + (i / 3) * 320;
        }

        return graph;
    }

    private static void ParseCreateTable(string stmt, SchemaGraph graph, List<PendingForeignKey> pendingFks)
    {
        var openIdx = stmt.IndexOf('(');
        var closeIdx = stmt.LastIndexOf(')');
        if (openIdx < 0 || closeIdx <= openIdx) return;

        var header = stmt[..openIdx].Trim();
        var match = CreateTableHeaderRegex().Match(header);
        if (!match.Success) return;

        var tableName = ExtractObjectName(match.Groups[1].Value);
        var table = new TableNode { Name = tableName };
        var body = stmt[(openIdx + 1)..closeIdx];
        var items = SplitTopLevelCommaItems(body);

        foreach (var item in items)
        {
            var trimmed = item.Trim();
            if (string.IsNullOrWhiteSpace(trimmed)) continue;

            if (IsTableConstraint(trimmed))
            {
                ParseTableConstraint(trimmed, table, pendingFks);
            }
            else
            {
                var col = ParseColumnDefinition(trimmed, table.Name, pendingFks);
                if (col is not null) table.Columns.Add(col);
            }
        }

        graph.Tables.Add(table);
    }

    private static bool IsTableConstraint(string item)
    {
        var upper = item.TrimStart().ToUpperInvariant();
        return upper.StartsWith("CONSTRAINT ") ||
               upper.StartsWith("PRIMARY KEY") ||
               upper.StartsWith("FOREIGN KEY") ||
               upper.StartsWith("UNIQUE") ||
               upper.StartsWith("CHECK");
    }

    private static void ParseTableConstraint(string item, TableNode table, List<PendingForeignKey> pendingFks)
    {
        string? constraintName = null;
        var rest = item.Trim();

        var constraintMatch = ConstraintPrefixRegex().Match(rest);
        if (constraintMatch.Success)
        {
            constraintName = Unquote(constraintMatch.Groups[1].Value);
            rest = rest[constraintMatch.Length..].Trim();
        }

        if (rest.StartsWith("PRIMARY KEY", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var colName in ExtractParenthesizedIdentifiers(rest))
            {
                var col = table.Columns.FirstOrDefault(c => c.Name.Equals(colName, StringComparison.OrdinalIgnoreCase));
                if (col is not null)
                {
                    col.IsPrimaryKey = true;
                    col.IsNullable = false;
                }
            }
        }
        else if (rest.StartsWith("UNIQUE", StringComparison.OrdinalIgnoreCase))
        {
            var cols = ExtractParenthesizedIdentifiers(rest);
            if (cols.Count == 1)
            {
                var col = table.Columns.FirstOrDefault(c => c.Name.Equals(cols[0], StringComparison.OrdinalIgnoreCase));
                if (col is not null) col.IsUnique = true;
            }
        }
        else if (rest.StartsWith("FOREIGN KEY", StringComparison.OrdinalIgnoreCase))
        {
            var fkMatch = ForeignKeyClauseRegex().Match(rest);
            if (fkMatch.Success)
            {
                pendingFks.Add(new PendingForeignKey(
                    constraintName,
                    table.Name,
                    Unquote(fkMatch.Groups[1].Value),
                    ExtractObjectName(fkMatch.Groups[2].Value),
                    Unquote(fkMatch.Groups[3].Value),
                    ParseReferentialAction(rest, "ON DELETE"),
                    ParseReferentialAction(rest, "ON UPDATE")));
            }
        }
    }

    private static ColumnDefinition? ParseColumnDefinition(string item, string tableName, List<PendingForeignKey> pendingFks)
    {
        var tokens = Tokenize(item);
        if (tokens.Count < 2) return null;

        var colName = Unquote(tokens[0]);
        var typeTokens = new List<string>();
        var idx = 1;

        while (idx < tokens.Count && !ConstraintKeywords.Contains(tokens[idx]))
        {
            // Keep parenthesized args attached to type name (e.g. VARCHAR(255), NUMERIC(10,2))
            if (tokens[idx].StartsWith('(') && typeTokens.Count > 0)
                typeTokens[^1] += tokens[idx];
            else
                typeTokens.Add(tokens[idx]);
            idx++;
        }

        if (typeTokens.Count == 0) return null;

        var dataType = string.Join(" ", typeTokens);
        var restText = string.Join(" ", tokens.Skip(idx));
        var restUpper = restText.ToUpperInvariant();

        var isPk = restUpper.Contains("PRIMARY KEY");
        var isNotNull = restUpper.Contains("NOT NULL") || isPk;
        var isUnique = restUpper.Contains("UNIQUE");
        var isAutoInc = restUpper.Contains("AUTO_INCREMENT") ||
                        restUpper.Contains("AUTOINCREMENT") ||
                        restUpper.Contains("IDENTITY") ||
                        restUpper.Contains("AS IDENTITY") ||
                        dataType.Equals("SERIAL", StringComparison.OrdinalIgnoreCase) ||
                        dataType.Equals("BIGSERIAL", StringComparison.OrdinalIgnoreCase);

        string? defaultVal = null;
        var defaultIdx = tokens.FindIndex(idx, t => t.Equals("DEFAULT", StringComparison.OrdinalIgnoreCase));
        if (defaultIdx >= 0 && defaultIdx + 1 < tokens.Count)
        {
            defaultVal = tokens[defaultIdx + 1];
            if (defaultVal.StartsWith('(') && defaultVal.EndsWith(')') && defaultVal.Length > 2)
            {
                defaultVal = defaultVal[1..^1].Trim();
            }
        }

        var inlineRefMatch = InlineReferencesRegex().Match(restText);
        if (inlineRefMatch.Success)
        {
            pendingFks.Add(new PendingForeignKey(
                null,
                tableName,
                colName,
                ExtractObjectName(inlineRefMatch.Groups[1].Value),
                Unquote(inlineRefMatch.Groups[2].Value),
                ParseReferentialAction(restText, "ON DELETE"),
                ParseReferentialAction(restText, "ON UPDATE")));
        }

        return new ColumnDefinition
        {
            Name = colName,
            DataType = dataType,
            IsPrimaryKey = isPk,
            IsNullable = !isNotNull,
            IsUnique = isUnique,
            IsAutoIncrement = isAutoInc,
            DefaultValue = defaultVal
        };
    }

    private static void ParseAlterTable(string stmt, SchemaGraph graph, List<PendingForeignKey> pendingFks)
    {
        var alterMatch = AlterTableAddConstraintRegex().Match(stmt);
        if (!alterMatch.Success) return;

        var tableName = ExtractObjectName(alterMatch.Groups[1].Value);
        var constraintName = alterMatch.Groups[2].Success ? Unquote(alterMatch.Groups[2].Value) : null;
        var clause = alterMatch.Groups[3].Value.Trim();

        if (clause.StartsWith("FOREIGN KEY", StringComparison.OrdinalIgnoreCase))
        {
            var fkMatch = ForeignKeyClauseRegex().Match(clause);
            if (fkMatch.Success)
            {
                pendingFks.Add(new PendingForeignKey(
                    constraintName,
                    tableName,
                    Unquote(fkMatch.Groups[1].Value),
                    ExtractObjectName(fkMatch.Groups[2].Value),
                    Unquote(fkMatch.Groups[3].Value),
                    ParseReferentialAction(clause, "ON DELETE"),
                    ParseReferentialAction(clause, "ON UPDATE")));
            }
        }
        else if (clause.StartsWith("UNIQUE", StringComparison.OrdinalIgnoreCase))
        {
            var table = graph.Tables.FirstOrDefault(t => t.Name.Equals(tableName, StringComparison.OrdinalIgnoreCase));
            var cols = ExtractParenthesizedIdentifiers(clause);
            if (table is not null && cols.Count == 1)
            {
                var col = table.Columns.FirstOrDefault(c => c.Name.Equals(cols[0], StringComparison.OrdinalIgnoreCase));
                if (col is not null) col.IsUnique = true;
            }
        }
    }

    private static ReferentialAction ParseReferentialAction(string text, string clause)
    {
        var match = Regex.Match(text, $@"{clause}\s+(CASCADE|SET\s+NULL|RESTRICT|NO\s+ACTION)", RegexOptions.IgnoreCase);
        if (!match.Success) return ReferentialAction.NoAction;

        var action = Regex.Replace(match.Groups[1].Value.ToUpperInvariant(), @"\s+", " ");
        return action switch
        {
            "CASCADE" => ReferentialAction.Cascade,
            "SET NULL" => ReferentialAction.SetNull,
            "RESTRICT" => ReferentialAction.Restrict,
            _ => ReferentialAction.NoAction
        };
    }

    private static List<string> ExtractParenthesizedIdentifiers(string text)
    {
        var open = text.IndexOf('(');
        var close = text.IndexOf(')', open + 1);
        if (open < 0 || close <= open) return [];

        return text[(open + 1)..close]
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => Unquote(s.Trim()))
            .ToList();
    }

    private static string ExtractObjectName(string raw)
    {
        var parts = raw.Split('.');
        return Unquote(parts[^1].Trim());
    }

    private static string Unquote(string identifier)
    {
        var s = identifier.Trim();
        if (s.Length >= 2 &&
            ((s.StartsWith('"') && s.EndsWith('"')) ||
             (s.StartsWith('`') && s.EndsWith('`')) ||
             (s.StartsWith('[') && s.EndsWith(']'))))
        {
            return s[1..^1];
        }
        return s;
    }

    private static string StripComments(string sql)
    {
        var noBlock = Regex.Replace(sql, @"/\*[\s\S]*?\*/", " ");
        return Regex.Replace(noBlock, @"--[^\r\n]*", " ");
    }

    private static List<string> SplitTopLevelStatements(string sql)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        var inSingleQuote = false;

        for (var i = 0; i < sql.Length; i++)
        {
            var ch = sql[i];
            if (ch == '\'')
            {
                inSingleQuote = !inSingleQuote;
                sb.Append(ch);
            }
            else if (ch == ';' && !inSingleQuote)
            {
                result.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(ch);
            }
        }

        if (sb.Length > 0) result.Add(sb.ToString());
        return result;
    }

    private static List<string> SplitTopLevelCommaItems(string body)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        var depth = 0;
        var inSingleQuote = false;

        foreach (var ch in body)
        {
            if (ch == '\'') inSingleQuote = !inSingleQuote;
            else if (!inSingleQuote)
            {
                if (ch == '(') depth++;
                else if (ch == ')') depth = Math.Max(0, depth - 1);
                else if (ch == ',' && depth == 0)
                {
                    result.Add(sb.ToString());
                    sb.Clear();
                    continue;
                }
            }
            sb.Append(ch);
        }

        if (sb.Length > 0) result.Add(sb.ToString());
        return result;
    }

    private static List<string> Tokenize(string input)
    {
        var tokens = new List<string>();
        var sb = new StringBuilder();
        var depth = 0;
        var inSingleQuote = false;

        foreach (var ch in input)
        {
            if (ch == '\'')
            {
                inSingleQuote = !inSingleQuote;
                sb.Append(ch);
                continue;
            }

            if (!inSingleQuote)
            {
                if (ch == '(')
                {
                    if (depth == 0 && sb.Length > 0)
                    {
                        tokens.Add(sb.ToString());
                        sb.Clear();
                    }
                    depth++;
                    sb.Append(ch);
                    continue;
                }
                if (ch == ')')
                {
                    sb.Append(ch);
                    depth = Math.Max(0, depth - 1);
                    if (depth == 0 && sb.Length > 0)
                    {
                        tokens.Add(sb.ToString());
                        sb.Clear();
                    }
                    continue;
                }
                if (char.IsWhiteSpace(ch) && depth == 0)
                {
                    if (sb.Length > 0)
                    {
                        tokens.Add(sb.ToString());
                        sb.Clear();
                    }
                    continue;
                }
            }

            sb.Append(ch);
        }

        if (sb.Length > 0) tokens.Add(sb.ToString());
        return tokens;
    }

    [GeneratedRegex(@"^CREATE\s+TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?([^\s(]+)", RegexOptions.IgnoreCase)]
    private static partial Regex CreateTableHeaderRegex();

    [GeneratedRegex(@"^CONSTRAINT\s+([^\s]+)\s+", RegexOptions.IgnoreCase)]
    private static partial Regex ConstraintPrefixRegex();

    [GeneratedRegex(@"^FOREIGN\s+KEY\s*\(([^)]+)\)\s*REFERENCES\s+([^\s(]+)\s*\(([^)]+)\)", RegexOptions.IgnoreCase)]
    private static partial Regex ForeignKeyClauseRegex();

    [GeneratedRegex(@"REFERENCES\s+([^\s(]+)\s*\(([^)]+)\)", RegexOptions.IgnoreCase)]
    private static partial Regex InlineReferencesRegex();

    [GeneratedRegex(@"^ALTER\s+TABLE\s+([^\s]+)\s+ADD\s+(?:CONSTRAINT\s+([^\s]+)\s+)?(.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex AlterTableAddConstraintRegex();

    private sealed record PendingForeignKey(
        string? ConstraintName,
        string SourceTable,
        string SourceColumn,
        string TargetTable,
        string TargetColumn,
        ReferentialAction OnDelete,
        ReferentialAction OnUpdate);
}
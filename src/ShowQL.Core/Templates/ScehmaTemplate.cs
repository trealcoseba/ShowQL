using ShowQL.Core.Models;

namespace ShowQL.Core.Templates;

public static class SchemaTemplates
{
    public static SchemaGraph CreateBlank() => new()
    {
        Name = "Untitled Schema",
        Dialect = SqlDialect.PostgreSql
    };

    public static SchemaGraph CreateEcommerce()
    {
        var graph = new SchemaGraph { Name = "E-Commerce Starter", Dialect = SqlDialect.PostgreSql };

        var users = new TableNode
        {
            Name = "users",
            X = 100,
            Y = 120,
            HeaderColor = "#6366f1",
            Columns =
            [
                new() { Name = "id", DataType = "SERIAL", IsPrimaryKey = true, IsNullable = false, IsAutoIncrement = true },
                new() { Name = "email", DataType = "VARCHAR(255)", IsNullable = false, IsUnique = true },
                new() { Name = "created_at", DataType = "TIMESTAMP", IsNullable = false, DefaultValue = "NOW()" }
            ]
        };

        var orders = new TableNode
        {
            Name = "orders",
            X = 580,
            Y = 100,
            HeaderColor = "#10b981",
            Columns =
            [
                new() { Name = "id", DataType = "SERIAL", IsPrimaryKey = true, IsNullable = false, IsAutoIncrement = true },
                new() { Name = "user_id", DataType = "INT", IsNullable = false },
                new() { Name = "total_amount", DataType = "NUMERIC(10,2)", IsNullable = false, DefaultValue = "0.00" }
            ]
        };

        var products = new TableNode
        {
            Name = "products",
            X = 580,
            Y = 360,
            HeaderColor = "#f59e0b",
            Columns =
            [
                new() { Name = "id", DataType = "SERIAL", IsPrimaryKey = true, IsNullable = false, IsAutoIncrement = true },
                new() { Name = "sku", DataType = "VARCHAR(64)", IsNullable = false, IsUnique = true },
                new() { Name = "price", DataType = "NUMERIC(10,2)", IsNullable = false }
            ]
        };

        graph.Tables.AddRange([users, orders, products]);

        graph.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = orders.Id,
            SourceColumnId = orders.Columns[1].Id,
            TargetTableId = users.Id,
            TargetColumnId = users.Columns[0].Id,
            Cardinality = Cardinality.OneToMany,
            OnDelete = ReferentialAction.Cascade
        });

        graph.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = orders.Id,
            SourceColumnId = orders.Columns[0].Id,
            TargetTableId = products.Id,
            TargetColumnId = products.Columns[0].Id,
            Cardinality = Cardinality.ManyToMany
        });

        return graph;
    }

    public static SchemaGraph CreateSchoolEnrollment()
    {
        var graph = new SchemaGraph { Name = "University Enrollment", Dialect = SqlDialect.PostgreSql };

        var departments = new TableNode
        {
            Name = "departments",
            X = 80,
            Y = 120,
            HeaderColor = "#06b6d4",
            Columns =
            [
                new() { Name = "id", DataType = "SERIAL", IsPrimaryKey = true, IsNullable = false, IsAutoIncrement = true },
                new() { Name = "code", DataType = "VARCHAR(16)", IsNullable = false, IsUnique = true },
                new() { Name = "name", DataType = "VARCHAR(120)", IsNullable = false }
            ]
        };

        var students = new TableNode
        {
            Name = "students",
            X = 560,
            Y = 80,
            HeaderColor = "#8b5cf6",
            Columns =
            [
                new() { Name = "id", DataType = "SERIAL", IsPrimaryKey = true, IsNullable = false, IsAutoIncrement = true },
                new() { Name = "student_no", DataType = "VARCHAR(32)", IsNullable = false, IsUnique = true },
                new() { Name = "department_id", DataType = "INT", IsNullable = false }
            ]
        };

        var courses = new TableNode
        {
            Name = "courses",
            X = 560,
            Y = 340,
            HeaderColor = "#ec4899",
            Columns =
            [
                new() { Name = "id", DataType = "SERIAL", IsPrimaryKey = true, IsNullable = false, IsAutoIncrement = true },
                new() { Name = "title", DataType = "VARCHAR(150)", IsNullable = false },
                new() { Name = "units", DataType = "INT", IsNullable = false, DefaultValue = "3" }
            ]
        };

        graph.Tables.AddRange([departments, students, courses]);

        graph.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = students.Id,
            SourceColumnId = students.Columns[2].Id,
            TargetTableId = departments.Id,
            TargetColumnId = departments.Columns[0].Id,
            Cardinality = Cardinality.OneToMany,
            OnDelete = ReferentialAction.Restrict
        });

        graph.TryAddRelationship(new RelationshipEdge
        {
            SourceTableId = students.Id,
            SourceColumnId = students.Columns[0].Id,
            TargetTableId = courses.Id,
            TargetColumnId = courses.Columns[0].Id,
            Cardinality = Cardinality.ManyToMany
        });

        return graph;
    }
}
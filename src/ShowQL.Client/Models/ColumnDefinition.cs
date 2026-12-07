namespace ShowQL.Core.Models;

public sealed class ColumnDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "column_name";
    public string DataType { get; set; } = "VARCHAR(255)";
    public bool IsPrimaryKey { get; set; }
    public bool IsNullable { get; set; } = true;
    public bool IsUnique { get; set; }
    public bool IsAutoIncrement { get; set; }
    public string? DefaultValue { get; set; }

    public ColumnDefinition Clone() => new()
    {
        Id = Id,
        Name = Name,
        DataType = DataType,
        IsPrimaryKey = IsPrimaryKey,
        IsNullable = IsNullable,
        IsUnique = IsUnique,
        IsAutoIncrement = IsAutoIncrement,
        DefaultValue = DefaultValue
    };
}
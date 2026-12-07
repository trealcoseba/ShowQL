namespace ShowQL.Core.Models;

public sealed class TableNode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "new_table";
    public double X { get; set; } = 100;
    public double Y { get; set; } = 100;
    public string HeaderColor { get; set; } = "#6366f1";
    public bool IsCollapsed { get; set; }
    public List<ColumnDefinition> Columns { get; set; } = [];

    public ColumnDefinition? FindColumn(Guid columnId)
        => Columns.FirstOrDefault(c => c.Id == columnId);

    public TableNode Clone() => new()
    {
        Id = Id,
        Name = Name,
        X = X,
        Y = Y,
        HeaderColor = HeaderColor,
        IsCollapsed = IsCollapsed,
        Columns = Columns.Select(c => c.Clone()).ToList()
    };
}
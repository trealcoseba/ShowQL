using ShowQL.Core.Models;

namespace ShowQL.Client.Services;

public sealed class InteractionService
{
    public double PanX { get; private set; }
    public double PanY { get; private set; }
    public double Zoom { get; private set; } = 1.0;
    public bool IsDarkMode { get; private set; } = true;

    public bool IsPanning { get; private set; }
    public Guid? DraggingTableId { get; private set; }
    public PendingConnection? ActiveConnection { get; private set; }

    private double _lastClientX;
    private double _lastClientY;

    public event Action? OnChange;

    public void ToggleDarkMode()
    {
        IsDarkMode = !IsDarkMode;
        NotifyChanged();
    }

    public void StartPan(double clientX, double clientY)
    {
        IsPanning = true;
        DraggingTableId = null;
        _lastClientX = clientX;
        _lastClientY = clientY;
    }

    public void StartTableDrag(Guid tableId, double clientX, double clientY)
    {
        DraggingTableId = tableId;
        IsPanning = false;
        _lastClientX = clientX;
        _lastClientY = clientY;
    }

    public (double DeltaX, double DeltaY) StepDrag(double clientX, double clientY)
    {
        var dx = clientX - _lastClientX;
        var dy = clientY - _lastClientY;
        _lastClientX = clientX;
        _lastClientY = clientY;

        if (IsPanning)
        {
            PanX += dx;
            PanY += dy;
            NotifyChanged();
            return (dx, dy);
        }

        return (dx / Zoom, dy / Zoom);
    }

    public void EndInteraction()
    {
        IsPanning = false;
        DraggingTableId = null;
    }

    public void StartConnection(Guid sourceTableId, Guid sourceColumnId, double startX, double startY)
    {
        IsPanning = false;
        DraggingTableId = null;
        ActiveConnection = new PendingConnection(sourceTableId, sourceColumnId, startX, startY, startX, startY);
        NotifyChanged();
    }

    public void UpdateConnectionTarget(double logicalX, double logicalY)
    {
        if (ActiveConnection is null) return;
        ActiveConnection = ActiveConnection with { CurrentX = logicalX, CurrentY = logicalY };
        NotifyChanged();
    }

    public void CancelConnection()
    {
        if (ActiveConnection is null) return;
        ActiveConnection = null;
        NotifyChanged();
    }

    public void ZoomAt(double deltaFactor, double localX, double localY)
    {
        var oldZoom = Zoom;
        var newZoom = Math.Clamp(Math.Round(oldZoom + deltaFactor, 2), 0.35, 2.0);
        if (Math.Abs(newZoom - oldZoom) < 0.001) return;

        var logicalX = (localX - PanX) / oldZoom;
        var logicalY = (localY - PanY) / oldZoom;

        Zoom = newZoom;
        PanX = localX - logicalX * newZoom;
        PanY = localY - logicalY * newZoom;
        NotifyChanged();
    }

    public void SetZoom(double newZoom)
    {
        Zoom = Math.Clamp(Math.Round(newZoom, 2), 0.35, 2.0);
        NotifyChanged();
    }

    public void ResetView()
    {
        PanX = 0;
        PanY = 0;
        Zoom = 1.0;
        NotifyChanged();
    }

    public (double X, double Y) GetViewportCenterLogical(double viewportWidth, double viewportHeight)
    {
        var cx = (viewportWidth / 2.0 - PanX) / Zoom;
        var cy = (viewportHeight / 2.0 - PanY) / Zoom;
        return (Math.Round(cx - 130), Math.Round(cy - 80));
    }

    public static IReadOnlyList<string> GetSuggestedTypes(SqlDialect dialect) => dialect switch
    {
        SqlDialect.PostgreSql => ["INT", "BIGINT", "SERIAL", "BIGSERIAL", "VARCHAR(255)", "TEXT", "BOOLEAN", "TIMESTAMP", "TIMESTAMPTZ", "UUID", "NUMERIC(10,2)", "JSONB"],
        SqlDialect.SqlServer => ["INT", "BIGINT", "NVARCHAR(255)", "NVARCHAR(MAX)", "BIT", "DATETIME2", "UNIQUEIDENTIFIER", "DECIMAL(10,2)"],
        SqlDialect.MySql => ["INT", "BIGINT", "VARCHAR(255)", "TEXT", "TINYINT(1)", "DATETIME", "TIMESTAMP", "DECIMAL(10,2)", "JSON"],
        SqlDialect.Sqlite => ["INTEGER", "TEXT", "REAL", "BLOB", "NUMERIC"],
        _ => ["INT", "VARCHAR(255)", "TEXT", "BOOLEAN"]
    };

    private void NotifyChanged() => OnChange?.Invoke();

    public bool IsSqlDrawerOpen { get; private set; }

    public void ToggleSqlDrawer()
    {
        IsSqlDrawerOpen = !IsSqlDrawerOpen;
        NotifyChanged();
    }

    public bool IsMigrationModalOpen { get; private set; }

    public void ToggleMigrationModal()
    {
        IsMigrationModalOpen = !IsMigrationModalOpen;
        NotifyChanged();
    }

    public bool IsShareModalOpen { get; private set; }

    public void ToggleShareModal()
    {
        IsShareModalOpen = !IsShareModalOpen;
        NotifyChanged();
    }
}

public sealed record PendingConnection(
    Guid SourceTableId,
    Guid SourceColumnId,
    double StartX,
    double StartY,
    double CurrentX,
    double CurrentY);
@inject SchemaStateService SchemaState

<div class="@CardClass"
     style="@PositionStyle"
     @onpointerdown="() => SchemaState.SelectTable(Table.Id)"
     @onpointerdown:stopPropagation="true">

    @* Color Accent Bar *@
    <div class="h-1.5 w-full rounded-t-xl" style="background-color: @Table.HeaderColor;"></div>

    @* Draggable Table Header *@
    <div class="flex items-center justify-between gap-2 px-3 py-2 bg-slate-100/90 dark:bg-slate-800/80 border-b border-slate-200 dark:border-slate-700/80 cursor-move"
         @onpointerdown="HandleHeaderPointerDown"
         @onpointerdown:stopPropagation="true">

        <div class="flex items-center gap-2 min-w-0 flex-1">
            @* Color Dot Cycle *@
            <button type="button"
                    title="Cycle header color"
                    @onclick="CycleColor"
                    @onpointerdown:stopPropagation="true"
                    class="h-3 w-3 shrink-0 rounded-full ring-1 ring-black/20 dark:ring-white/20 cursor-pointer"
                    style="background-color: @Table.HeaderColor;"></button>

            @* Table Name Input *@
            <input type="text"
                   value="@Table.Name"
                   @onchange="OnTableRenamed"
                   @onpointerdown:stopPropagation="true"
                   aria-label="Table name"
                   class="w-full min-w-0 bg-transparent font-mono text-sm font-bold text-slate-800 dark:text-slate-100 focus:outline-none focus:bg-white dark:focus:bg-slate-950 focus:ring-1 focus:ring-indigo-500 rounded px-1 py-0.5" />
        </div>

        <div class="flex items-center gap-1 shrink-0">
            <button type="button"
                    title="Delete table"
                    @onclick="() => SchemaState.DeleteTable(Table.Id)"
                    @onpointerdown:stopPropagation="true"
                    class="rounded px-1.5 py-0.5 text-xs text-slate-400 hover:bg-rose-500/15 hover:text-rose-500 cursor-pointer">
                ×
            </button>
        </div>
    </div>

    @* Column List *@
    <div class="divide-y divide-slate-200 dark:divide-slate-800">
        @foreach (var col in Table.Columns)
        {
            <ColumnRow @key="col.Id" TableId="Table.Id" Column="col" />
        }
    </div>

    @* Footer: Add Column *@
    <div class="px-2.5 py-1.5 bg-slate-50/70 dark:bg-slate-900/80 rounded-b-xl border-t border-slate-200 dark:border-slate-800">
        <button type="button"
                @onclick="() => SchemaState.AddColumn(Table.Id)"
                @onpointerdown:stopPropagation="true"
                class="w-full rounded-md py-1 text-xs font-medium text-slate-500 dark:text-slate-400 hover:bg-indigo-500/10 hover:text-indigo-600 dark:hover:text-indigo-400 transition-colors cursor-pointer">
            + Add Column
        </button>
    </div>
</div>

@code {
    [Parameter, EditorRequired] public TableNode Table { get; set; } = default!;
    [Parameter] public EventCallback<(TableNode Table, PointerEventArgs Args)> OnHeaderPointerDown { get; set; }

    private static readonly string[] Palette = ["#6366f1", "#10b981", "#f59e0b", "#ec4899", "#06b6d4", "#8b5cf6"];

    private bool IsSelected => SchemaState.SelectedTableId == Table.Id;

    private string CardClass =>
        $"pointer-events-auto absolute w-[340px] rounded-xl bg-white dark:bg-slate-900 shadow-xl transition-shadow " +
        (IsSelected
            ? "ring-2 ring-indigo-500 border border-indigo-400/50 z-20"
            : "border border-slate-300 dark:border-slate-700/80 z-10");

    private string PositionStyle =>
        $"left: {Table.X.ToString("0.###", CultureInfo.InvariantCulture)}px; top: {Table.Y.ToString("0.###", CultureInfo.InvariantCulture)}px;";

    private Task HandleHeaderPointerDown(PointerEventArgs e)
        => OnHeaderPointerDown.InvokeAsync((Table, e));

    private void OnTableRenamed(ChangeEventArgs e)
    {
        var val = e.Value?.ToString();
        if (!string.IsNullOrWhiteSpace(val))
            SchemaState.RenameTable(Table.Id, val);
    }

    private void CycleColor()
    {
        var idx = Array.IndexOf(Palette, Table.HeaderColor);
        var next = Palette[(idx + 1) % Palette.Length];
        Table.HeaderColor = next;
    }
}
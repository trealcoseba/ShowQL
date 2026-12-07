using ShowQL.Core.Models;

namespace ShowQL.Core.State;

public sealed class SchemaHistory
{
    private readonly Stack<SchemaGraph> _undoStack = new();
    private readonly Stack<SchemaGraph> _redoStack = new();
    private const int MaxHistory = 50;

    public SchemaGraph Current { get; private set; }

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    public SchemaHistory(SchemaGraph? initial = null)
    {
        Current = initial ?? new SchemaGraph();
    }

    /// <summary>
    /// Captures a snapshot and runs a discrete mutation (Add/Delete/Update).
    /// </summary>
    public void Apply(Action<SchemaGraph> mutate)
    {
        SaveCheckpoint();
        mutate(Current);
    }

    /// <summary>
    /// Captures a single undo checkpoint (useful at the start of a continuous drag).
    /// </summary>
    public void SaveCheckpoint()
    {
        _undoStack.Push(Current.Clone());
        _redoStack.Clear();

        if (_undoStack.Count > MaxHistory)
        {
            var trimmed = _undoStack.Take(MaxHistory).Reverse().ToList();
            _undoStack.Clear();
            foreach (var item in trimmed)
                _undoStack.Push(item);
        }
    }

    public void MutateWithoutHistory(Action<SchemaGraph> mutate) => mutate(Current);

    public bool Undo()
    {
        if (!CanUndo) return false;
        _redoStack.Push(Current.Clone());
        Current = _undoStack.Pop();
        return true;
    }

    public bool Redo()
    {
        if (!CanRedo) return false;
        _undoStack.Push(Current.Clone());
        Current = _redoStack.Pop();
        return true;
    }

    public void Load(SchemaGraph graph)
    {
        _undoStack.Clear();
        _redoStack.Clear();
        Current = graph;
    }
}
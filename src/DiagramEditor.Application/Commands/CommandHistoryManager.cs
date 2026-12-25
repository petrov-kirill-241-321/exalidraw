using DiagramEditor.Domain;

namespace DiagramEditor.Application.Commands;

public sealed class CommandHistoryManager
{
    private readonly Stack<IEditorCommand> _undo = new();
    private readonly Stack<IEditorCommand> _redo = new();
    public IReadOnlyCollection<IEditorCommand> UndoStack => _undo;
    public IReadOnlyCollection<IEditorCommand> RedoStack => _redo;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Execute(IEditorCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.Execute();
        _undo.Push(command);
        _redo.Clear();
    }

    public void Undo()
    {
        if (!_undo.TryPeek(out var command)) return;
        command.Undo();
        _undo.Pop();
        _redo.Push(command);
    }

    public void Redo()
    {
        if (!_redo.TryPeek(out var command)) return;
        command.Execute();
        _redo.Pop();
        _undo.Push(command);
    }
    public void Clear() { _undo.Clear(); _redo.Clear(); }
}

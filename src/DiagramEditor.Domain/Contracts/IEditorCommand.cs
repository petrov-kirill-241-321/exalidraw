namespace DiagramEditor.Domain;

public interface IEditorCommand
{
    void Execute();
    void Undo();
}

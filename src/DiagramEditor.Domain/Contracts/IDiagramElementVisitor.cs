namespace DiagramEditor.Domain;

public interface IDiagramElementVisitor
{
    void Visit(RectangleShape shape);
    void Visit(EllipseShape shape);
    void Visit(DiamondShape shape);
    void Visit(TextBlockShape shape);
    void Visit(Connector connector);
    void EnterGroup(ShapeGroup group);
    void LeaveGroup(ShapeGroup group);
}

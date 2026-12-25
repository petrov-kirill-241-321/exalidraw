using System.Text.Json.Serialization;

namespace DiagramEditor.Domain;

public sealed class ShapeGroup : DiagramElement
{
    private readonly List<DiagramElement> _children;
    public IReadOnlyList<DiagramElement> Children { get; }

    public ShapeGroup(IReadOnlyList<DiagramElement> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        if (children.Count == 0)
            throw new ArgumentException("Группа не может быть пустой.", nameof(children));
        _children = new(children);
        Children = _children.AsReadOnly();
    }

    [JsonIgnore]
    public override Rect2D Bounds =>
        _children.Select(child => child.Bounds).Aggregate((a, b) => a.Union(b));

    public override void Move(Point2D delta)
    {
        foreach (var child in _children)
            child.Move(delta);
    }

    public override void Resize(Rect2D target)
    {
        target.RequireArea();
        var original = Bounds;
        foreach (var child in _children)
            child.Resize(child.Bounds.MapFrom(original, target));
    }

    public override void ChangeStyle(Func<ShapeStyle, ShapeStyle> change)
    {
        foreach (var child in _children)
            child.ChangeStyle(change);
    }

    public override void Accept(IDiagramElementVisitor visitor)
    {
        visitor.EnterGroup(this);
        foreach (var child in _children)
            child.Accept(visitor);
        visitor.LeaveGroup(this);
    }
}

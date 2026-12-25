using System.Text.Json.Serialization;

namespace DiagramEditor.Domain;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(RectangleShape), "rectangle")]
[JsonDerivedType(typeof(EllipseShape), "ellipse")]
[JsonDerivedType(typeof(DiamondShape), "diamond")]
[JsonDerivedType(typeof(TextBlockShape), "text")]
[JsonDerivedType(typeof(ShapeGroup), "group")]
public abstract class DiagramElement
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public bool IsLocked { get; set; }
    [JsonIgnore] public abstract Rect2D Bounds { get; }
    public abstract void Move(Point2D delta);
    public abstract void Resize(Rect2D target);
    public abstract void ChangeStyle(Func<ShapeStyle, ShapeStyle> change);
    public abstract void Accept(IDiagramElementVisitor visitor);

    public Point2D GetPort(PortSide side)
    {
        var b = Bounds;
        return side switch
        {
            PortSide.Top => new(b.Center.X, b.Y),
            PortSide.Right => new(b.Right, b.Center.Y),
            PortSide.Bottom => new(b.Center.X, b.Bottom),
            PortSide.Left => new(b.X, b.Center.Y),
            _ => throw new ArgumentOutOfRangeException(nameof(side))
        };
    }
}

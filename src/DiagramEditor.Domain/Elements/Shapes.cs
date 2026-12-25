using System.Text.Json.Serialization;

namespace DiagramEditor.Domain;

public abstract class Shape(Rect2D frame) : DiagramElement
{
    public Rect2D Frame { get; private set; } = frame.RequireArea();
    [JsonIgnore] public override Rect2D Bounds => Frame;
    public ShapeStyle Style { get; set; } = new();
    public string Text { get; set; } = "";

    public override void Move(Point2D delta) => Frame = Frame.Translate(delta);
    public override void Resize(Rect2D target) => Frame = target.RequireArea();
    public override void ChangeStyle(Func<ShapeStyle, ShapeStyle> change) => Style = change(Style);
}

public sealed class RectangleShape(Rect2D frame) : Shape(frame)
{
    public double CornerRadius { get; set; }
    public override void Accept(IDiagramElementVisitor visitor) => visitor.Visit(this);
}

public sealed class EllipseShape(Rect2D frame) : Shape(frame)
{
    public override void Accept(IDiagramElementVisitor visitor) => visitor.Visit(this);
}

public sealed class DiamondShape(Rect2D frame) : Shape(frame)
{
    public override void Accept(IDiagramElementVisitor visitor) => visitor.Visit(this);
}

public sealed class TextBlockShape : Shape
{
    public TextBlockShape(Rect2D frame) : base(frame)
    {
        Style = new() { Fill = 0, Stroke = new(0, 0) };
    }

    public override void Accept(IDiagramElementVisitor visitor) => visitor.Visit(this);
}

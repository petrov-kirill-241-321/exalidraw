using DiagramEditor.Domain;

namespace DiagramEditor.Application.Services;

public enum ShapeKind { Rectangle, Rounded, Ellipse, Diamond, Text }
public sealed class ShapeFactory
{
    public Shape Create(ShapeKind kind, Rect2D bounds) => kind switch
    {
        ShapeKind.Rectangle => new RectangleShape(bounds),
        ShapeKind.Rounded => new RectangleShape(bounds) { CornerRadius = 16 },
        ShapeKind.Ellipse => new EllipseShape(bounds),
        ShapeKind.Diamond => new DiamondShape(bounds),
        ShapeKind.Text => new TextBlockShape(bounds) { Text = "Текст" },
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}

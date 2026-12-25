namespace DiagramEditor.Domain;

public enum LinePattern { Solid, Dashed }
public enum ArrowHead { None, Open, Triangle, Diamond }
public enum RoutingKind { Straight, Bezier, Orthogonal }

// Colors are stored as 0xAARRGGBB, independent of the rendering engine.
public sealed record StrokeStyle(uint Color = 0xFF25334A, double Width = 2,
    LinePattern Pattern = LinePattern.Solid);

public sealed record ShapeStyle
{
    public uint Fill { get; init; } = 0xFFFFFFFF;
    public StrokeStyle Stroke { get; init; } = new();
    public uint TextColor { get; init; } = 0xFF162034;
    public double FontSize { get; init; } = 16;
}

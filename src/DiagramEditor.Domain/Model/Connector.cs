namespace DiagramEditor.Domain;

// Порядок значений соответствует обходу по часовой стрелке.
public enum PortSide { Top, Right, Bottom, Left }

public readonly record struct PortRef(Guid ElementId, PortSide Side);

// Сохраняются ссылки, а не вычисленные координаты или маршрут.
public sealed class Connector(PortRef source, PortRef target)
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public PortRef Source { get; set; } = source;
    public PortRef Target { get; set; } = target;
    public RoutingKind Routing { get; set; } = RoutingKind.Orthogonal;
    public ArrowHead StartHead { get; set; } = ArrowHead.None;
    public ArrowHead EndHead { get; set; } = ArrowHead.Triangle;
    public StrokeStyle Stroke { get; set; } = new();
    public bool IsLocked { get; set; }
}

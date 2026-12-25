namespace DiagramEditor.Domain;

public readonly record struct RouteEndpoint(Point2D Position, PortSide Side, Rect2D OwnerBounds);

public abstract record PathSegment(Point2D End);
public sealed record LineTo(Point2D End) : PathSegment(End);
public sealed record CubicTo(Point2D Control1, Point2D Control2, Point2D End) : PathSegment(End);
public sealed record ConnectorPath(Point2D Start, IReadOnlyList<PathSegment> Segments);

public interface IConnectorRoutingStrategy
{
    RoutingKind Kind { get; }
    ConnectorPath Route(RouteEndpoint source, RouteEndpoint target, IReadOnlyList<Rect2D> obstacles);
}

using DiagramEditor.Domain;

namespace DiagramEditor.Application.Routing;

public static class Routes
{
    private static readonly IConnectorRoutingStrategy[] Strategies =
        [new StraightRouting(), new BezierRouting(), new OrthogonalRouting()];

    public static Point2D Outward(this RouteEndpoint e, double distance) => e.Position + (e.Side switch
    {
        PortSide.Top => new Point2D(0, -distance),
        PortSide.Bottom => new Point2D(0, distance),
        PortSide.Left => new Point2D(-distance, 0),
        _ => new Point2D(distance, 0)
    });

    public static ConnectorPath For(DiagramDocument document, Connector connector)
    {
        var elements = document.EnumerateElements().ToDictionary(x => x.Id);
        RouteEndpoint End(PortRef p) => new(elements[p.ElementId].GetPort(p.Side), p.Side, elements[p.ElementId].Bounds);
        var a = End(connector.Source);
        var b = End(connector.Target);
        var obstacles = elements.Values.OfType<Shape>().Select(x => x.Bounds)
            .Where(r => !r.Contains(a.Position) && !r.Contains(b.Position)).ToArray();
        return Strategies.First(s => s.Kind == connector.Routing).Route(a, b, obstacles);
    }

    public static IEnumerable<Point2D> Flatten(this ConnectorPath path)
    {
        var p = path.Start;
        yield return p;
        foreach (var segment in path.Segments)
        {
            if (segment is CubicTo curve)
                for (int i = 1; i < 32; i++)
                {
                    var t = i / 32d;
                    var u = 1 - t;
                    yield return p * (u*u*u) + curve.Control1 * (3*u*u*t)
                        + curve.Control2 * (3*u*t*t) + curve.End * (t*t*t);
                }
            yield return p = segment.End;
        }
    }
}

public sealed class StraightRouting : IConnectorRoutingStrategy
{
    public RoutingKind Kind => RoutingKind.Straight;
    public ConnectorPath Route(RouteEndpoint source, RouteEndpoint target, IReadOnlyList<Rect2D> obstacles)
        => new(source.Position, [new LineTo(target.Position)]);
}

public sealed class BezierRouting : IConnectorRoutingStrategy
{
    public RoutingKind Kind => RoutingKind.Bezier;
    public ConnectorPath Route(RouteEndpoint source, RouteEndpoint target, IReadOnlyList<Rect2D> obstacles)
    {
        var reach = Math.Max(32, (source.Position - target.Position).Length() / 2);
        return new(source.Position, [new CubicTo(source.Outward(reach), target.Outward(reach), target.Position)]);
    }
}

public sealed class OrthogonalRouting : IConnectorRoutingStrategy
{
    public RoutingKind Kind => RoutingKind.Orthogonal;

    public ConnectorPath Route(RouteEndpoint source, RouteEndpoint target, IReadOnlyList<Rect2D> obstacles)
    {
        var a = source.Outward(12);
        var b = target.Outward(12);
        var blocks = obstacles.Select(r => new Rect2D(r.X-6, r.Y-6, r.Width+12, r.Height+12))
            .Append(source.OwnerBounds).Append(target.OwnerBounds).ToArray();
        bool Clear(Point2D p, Point2D q) => !blocks.Any(r => p.X == q.X
            ? p.X > r.X && p.X < r.Right && Math.Max(p.Y,q.Y) > r.Y && Math.Min(p.Y,q.Y) < r.Bottom
            : p.Y > r.Y && p.Y < r.Bottom && Math.Max(p.X,q.X) > r.X && Math.Min(p.X,q.X) < r.Right);

        // Only obstacle edges and port coordinates can improve a Manhattan path.
        var xs = blocks.SelectMany(r => new[] { r.X, r.Right }).Append(a.X).Append(b.X).Distinct().Order().ToArray();
        var ys = blocks.SelectMany(r => new[] { r.Y, r.Bottom }).Append(a.Y).Append(b.Y).Distinct().Order().ToArray();
        var queue = new PriorityQueue<Point2D, double>();
        var cost = new Dictionary<Point2D,double> { [a] = 0 };
        var previous = new Dictionary<Point2D,Point2D>();
        queue.Enqueue(a, 0);
        while (queue.TryDequeue(out var p, out var distance))
        {
            if (distance > cost[p]) continue;
            if (p == b) break;
            var x = Array.BinarySearch(xs, p.X);
            var y = Array.BinarySearch(ys, p.Y);
            void Relax(Point2D q)
            {
                var next = distance + (q - p).Length();
                if (cost.TryGetValue(q, out var best) && best <= next || !Clear(p,q)) return;
                cost[q] = next;
                previous[q] = p;
                queue.Enqueue(q, next);
            }
            if (x > 0) Relax(new(xs[x-1], p.Y));
            if (x+1 < xs.Length) Relax(new(xs[x+1], p.Y));
            if (y > 0) Relax(new(p.X, ys[y-1]));
            if (y+1 < ys.Length) Relax(new(p.X, ys[y+1]));
        }

        var points = new List<Point2D> { target.Position, b };
        if (cost.ContainsKey(b))
        {
            for (var p = b; p != a;) points.Add(p = previous[p]);
        }
        else // Overlapping nodes can enclose an exit.
        {
            points.Add(new(b.X, a.Y));
            points.Add(a);
        }
        points.Add(source.Position);
        points.Reverse();
        var line = new List<Point2D>();
        foreach (var p in points)
        {
            if (line.Count > 0 && line[^1] == p) continue;
            if (line.Count > 1 && (line[^2].X == line[^1].X && p.X == line[^1].X ||
                                   line[^2].Y == line[^1].Y && p.Y == line[^1].Y))
                line.RemoveAt(line.Count-1);
            line.Add(p);
        }
        return new(source.Position, line.Skip(1).Select(p => (PathSegment)new LineTo(p)).ToArray());
    }
}

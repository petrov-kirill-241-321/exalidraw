using DiagramEditor.Domain;

namespace DiagramEditor.Application.Services;

public sealed record SnapResult(Point2D Position, IReadOnlyList<double> VerticalGuides, IReadOnlyList<double> HorizontalGuides);

public sealed class SnappingService
{
    public static Point2D Grid(Point2D p, CanvasSettings settings)
    {
        var step = settings.GridStep;
        return settings.SnapToGrid && step > 0
            ? new(Math.Round(p.X / step) * step, Math.Round(p.Y / step) * step) : p;
    }

    public SnapResult Snap(Rect2D moving, IReadOnlyCollection<DiagramElement> others, CanvasSettings settings, double tolerance = 5)
    {
        var pos = Grid(new(moving.X, moving.Y), settings);
        if (!settings.SmartGuides) return new(pos, [], []);
        var boxes = others.Select(e => e.Bounds).ToArray();
        (double, double[]) Align(double start, double size, double grid, IEnumerable<double> targets)
        {
            double best = tolerance, result = grid;
            double[] guides = [];
            foreach (var target in targets)
                foreach (var offset in new[] { 0, size/2, size })
                {
                    var diff = Math.Abs(target - offset - start);
                    if (diff > best) continue;
                    best = diff;
                    result = target - offset;
                    guides = [target];
                }
            return (result, guides);
        }
        var (x, vertical) = Align(moving.X, moving.Width, pos.X, boxes.SelectMany(b => new[] { b.X, b.Center.X, b.Right }));
        var (y, horizontal) = Align(moving.Y, moving.Height, pos.Y, boxes.SelectMany(b => new[] { b.Y, b.Center.Y, b.Bottom }));
        return new(new(x, y), vertical, horizontal);
    }
}

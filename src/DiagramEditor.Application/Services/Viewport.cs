using DiagramEditor.Domain;

namespace DiagramEditor.Application.Services;

public sealed class Viewport
{
    public double Zoom { get; private set; } = 1;
    public Point2D Offset { get; private set; }
    public Point2D WorldToScreen(Point2D p) => new(p.X * Zoom + Offset.X, p.Y * Zoom + Offset.Y);
    public Point2D ScreenToWorld(Point2D p) => new((p.X - Offset.X) / Zoom, (p.Y - Offset.Y) / Zoom);
    public void Pan(Point2D delta) => Offset += delta;
    public void ZoomAt(double factor, Point2D screenPoint)
    {
        var world = ScreenToWorld(screenPoint); Zoom = Math.Clamp(Zoom * factor, .1, 8); var after = WorldToScreen(world); Offset += screenPoint - after;
    }
}

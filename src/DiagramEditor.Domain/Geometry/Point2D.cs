namespace DiagramEditor.Domain;

public readonly record struct Point2D(double X, double Y)
{
    public double Length() => Math.Sqrt(X * X + Y * Y);
    public static Point2D operator *(Point2D p, double scale) => new(p.X * scale, p.Y * scale);
    public static Point2D operator +(Point2D a, Point2D b) => new(a.X + b.X, a.Y + b.Y);
    public static Point2D operator -(Point2D a, Point2D b) => new(a.X - b.X, a.Y - b.Y);
}

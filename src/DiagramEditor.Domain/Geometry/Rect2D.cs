using System.Text.Json.Serialization;

namespace DiagramEditor.Domain;

// Замкнутый прямоугольник в мировых координатах. Нулевой размер допустим для рамки выделения.
public readonly record struct Rect2D
{
    [JsonConstructor]
    public Rect2D(double x, double y, double width, double height)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) ||
            !double.IsFinite(x + width) || !double.IsFinite(y + height) ||
            width < 0 || height < 0)
            throw new ArgumentException("Ожидаются конечные координаты и неотрицательные размеры.");

        (X, Y, Width, Height) = (x, y, width, height);
    }

    public double X { get; }
    public Rect2D RequireArea() => Width > 0 && Height > 0
        ? this : throw new ArgumentException("Shape dimensions must be positive.");

    public double Y { get; }
    public double Width { get; }
    public double Height { get; }
    [JsonIgnore] public double Right => X + Width;
    [JsonIgnore] public double Bottom => Y + Height;
    [JsonIgnore] public Point2D Center => new(X + Width / 2, Y + Height / 2);

    public static Rect2D FromCorners(Point2D a, Point2D b) =>
        new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    public Rect2D Translate(Point2D delta) => new(X + delta.X, Y + delta.Y, Width, Height);

    public bool Contains(Point2D p) => p.X >= X && p.X <= Right && p.Y >= Y && p.Y <= Bottom;

    public bool Intersects(Rect2D other) =>
        X <= other.Right && Right >= other.X && Y <= other.Bottom && Bottom >= other.Y;

    public Rect2D Union(Rect2D other) =>
        FromCorners(new(Math.Min(X, other.X), Math.Min(Y, other.Y)),
                    new(Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom)));

    public Rect2D MapFrom(Rect2D source, Rect2D target)
    {
        if (source.Width == 0 || source.Height == 0)
            throw new ArgumentException("Нельзя масштабировать вырожденную область.", nameof(source));

        var sx = target.Width / source.Width;
        var sy = target.Height / source.Height;
        return new(target.X + (X - source.X) * sx, target.Y + (Y - source.Y) * sy,
                   Width * sx, Height * sy);
    }
}

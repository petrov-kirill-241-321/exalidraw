using DiagramEditor.Application.Routing;
using DiagramEditor.Domain;

namespace DiagramEditor.Infrastructure.Export;

public abstract class SceneVisitor(DiagramDocument document) : IDiagramElementVisitor
{
    public virtual void EnterGroup(ShapeGroup group) { }
    public virtual void LeaveGroup(ShapeGroup group) { }
    public void Visit(RectangleShape shape) => Draw(shape);
    public void Visit(EllipseShape shape) => Draw(shape);
    public void Visit(DiamondShape shape) => Draw(shape);
    public void Visit(TextBlockShape shape) => Draw(shape);
    protected abstract void Draw(Shape shape);
    protected abstract void Path(ConnectorPath path, StrokeStyle stroke, uint fill, bool close);

    public void Visit(Connector connector)
    {
        var path = Routes.For(document, connector);
        var pen = connector.Stroke;
        Path(path, pen, 0, false);
        var points = path.Flatten().ToArray();
        if (points.Length < 2) return;
        Head(points[0], points[1], connector.StartHead, pen);
        Head(points[^1], points[^2], connector.EndHead, pen);
    }

    private void Head(Point2D tip, Point2D previous, ArrowHead kind, StrokeStyle stroke)
    {
        var v = previous - tip;
        if (kind == ArrowHead.None || v.Length() < 1e-8) return;
        var axis = v * ((9 + stroke.Width) / v.Length());
        var wing = new Point2D(-axis.Y, axis.X) * .45;
        var edges = new List<PathSegment> { new LineTo(tip), new LineTo(tip+axis-wing) };
        if (kind == ArrowHead.Diamond) edges.Add(new LineTo(tip+axis*2));
        bool solid = kind != ArrowHead.Open;
        Path(new(tip+axis+wing,edges),stroke with { Pattern = LinePattern.Solid },solid ? stroke.Color : 0,solid);
    }

    public static Rect2D Extents(DiagramDocument doc)
    {
        var boxes = doc.Elements.Select(x => x.Bounds).ToList();
        double margin = 24;
        foreach (var s in doc.EnumerateElements().OfType<Shape>()) margin = Math.Max(margin,s.Style.Stroke.Width+8);
        foreach (var c in doc.Connectors)
        {
            margin = Math.Max(margin, 24 + 3*c.Stroke.Width);
            foreach (var p in Routes.For(doc,c).Flatten()) boxes.Add(new(p.X,p.Y,0,0));
        }
        if (boxes.Count == 0) return new(0,0,800,600);
        var b = boxes.Aggregate((x,y) => x.Union(y));
        return new(b.X-margin,b.Y-margin,b.Width+2*margin,b.Height+2*margin);
    }

    protected static string[] Lines(Shape s) => s.Text.Replace("\r","").Split('\n');
    protected static double FontSize(Shape s, string[] lines)
    {
        var b = s.Bounds;
        double scale = s is DiamondShape ? .55 : .9;
        return Math.Min(s.Style.FontSize,scale * Math.Min(b.Height/(1.2*lines.Length),
            b.Width/Math.Max(1,lines.Max(x => x.Length)*.68)));
    }
}

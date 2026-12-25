using System.Globalization;
using System.Xml.Linq;
using DiagramEditor.Domain;

namespace DiagramEditor.Infrastructure.Export;

public sealed class SvgExportStrategy : IExportStrategy
{
    public ExportFormat Format => ExportFormat.Svg;
    public Task ExportAsync(DiagramDocument document, Stream destination, CancellationToken cancellationToken = default)
    {
        var visitor = new SvgExportVisitor(document);
        document.Accept(visitor);
        return visitor.Root.SaveAsync(destination,SaveOptions.DisableFormatting,cancellationToken);
    }
}

public sealed class SvgExportVisitor : SceneVisitor
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    public XElement Root { get; }
    private XElement parent;
    private static string F(double n) => n.ToString("0.#####",CultureInfo.InvariantCulture);
    private static string P(Point2D p) => F(p.X)+" "+F(p.Y);
    private static XAttribute A(string key, object value) => new(key,value);

    public SvgExportVisitor(DiagramDocument document) : base(document)
    {
        var b = Extents(document);
        parent = Root = new XElement(Svg+"svg",A("viewBox",$"{F(b.X)} {F(b.Y)} {F(b.Width)} {F(b.Height)}"),
            A("width",b.Width),A("height",b.Height),
            new XElement(Svg+"rect",A("x",b.X),A("y",b.Y),A("width",b.Width),A("height",b.Height),A("fill","white")));
    }

    public override void EnterGroup(ShapeGroup group)
    {
        var node = new XElement(Svg+"g");
        parent.Add(node);
        parent = node;
    }
    public override void LeaveGroup(ShapeGroup group) => parent = parent.Parent!;

    private static void Color(XElement node,string key,uint color)
    {
        node.SetAttributeValue(key,$"#{color & 0xFFFFFF:X6}");
        node.SetAttributeValue(key+"-opacity",F((color >> 24)/255d));
    }

    private void Paint(XElement node, uint fill, StrokeStyle stroke)
    {
        Color(node,"fill",fill);
        Color(node,"stroke",stroke.Color);
        node.SetAttributeValue("stroke-width",F(stroke.Width));
        node.SetAttributeValue("stroke-linejoin","round");
        if (stroke.Pattern == LinePattern.Dashed) node.SetAttributeValue("stroke-dasharray","7 5");
        parent.Add(node);
    }

    protected override void Path(ConnectorPath path, StrokeStyle stroke, uint fill, bool close)
    {
        var data = "M "+P(path.Start)+string.Concat(path.Segments.Select(s => s is CubicTo c
            ? $" C {P(c.Control1)} {P(c.Control2)} {P(c.End)}" : " L "+P(s.End)));
        Paint(new XElement(Svg+"path",A("d",data+(close ? " Z" : ""))),fill,stroke);
    }

    protected override void Draw(Shape shape)
    {
        var b = shape.Bounds;
        XElement node = shape switch
        {
            EllipseShape => new(Svg+"ellipse",A("cx",b.Center.X),A("cy",b.Center.Y),A("rx",b.Width/2),A("ry",b.Height/2)),
            DiamondShape => new(Svg+"polygon",A("points",string.Join(" ",Enum.GetValues<PortSide>().Select(side => P(shape.GetPort(side)))))),
            _ => new(Svg+"rect",A("x",b.X),A("y",b.Y),A("width",b.Width),A("height",b.Height),
                A("rx",shape is RectangleShape r ? r.CornerRadius : 0))
        };
        Paint(node,shape.Style.Fill,shape.Style.Stroke);
        if (string.IsNullOrEmpty(shape.Text)) return;
        var lines = Lines(shape);
        var size = FontSize(shape,lines);
        var y = b.Center.Y - (lines.Length-1)*size*.6;
        foreach (var line in lines)
        {
            var text = new XElement(Svg+"text",A("x",b.Center.X),A("y",y),A("font-family","sans-serif"),
                A("text-anchor","middle"),A("dominant-baseline","central"),A("font-size",size),line);
            Color(text,"fill",shape.Style.TextColor);
            parent.Add(text);
            y += size*1.2;
        }
    }
}

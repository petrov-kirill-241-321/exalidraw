namespace DiagramEditor.Domain;

public sealed class DiagramDocument
{
    public int FormatVersion { get; init; } = 1;
    public CanvasSettings Canvas { get; set; } = new();
    public List<DiagramElement> Elements { get; init; } = [];
    public List<Connector> Connectors { get; init; } = [];

    public IEnumerable<DiagramElement> EnumerateElements() => Traverse(Elements);

    private static IEnumerable<DiagramElement> Traverse(IEnumerable<DiagramElement> elements)
    {
        foreach (var element in elements)
        {
            yield return element;
            if (element is ShapeGroup group)
                foreach (var descendant in Traverse(group.Children))
                    yield return descendant;
        }
    }

    public Point2D ResolvePort(PortRef port)
    {
        var element = EnumerateElements().SingleOrDefault(e => e.Id == port.ElementId)
            ?? throw new KeyNotFoundException($"Элемент {port.ElementId} не найден.");
        return element.GetPort(port.Side);
    }

    public void Accept(IDiagramElementVisitor visitor)
    {
        foreach (var connector in Connectors)
            visitor.Visit(connector);
        foreach (var element in Elements)
            element.Accept(visitor);
    }
}

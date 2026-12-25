using DiagramEditor.Application.Commands;
using DiagramEditor.Domain;

namespace DiagramEditor.Application.Services;

public sealed class ClipboardService
{
    private DiagramDocument? buffer;
    private int count;

    public void Copy(DiagramDocument document, IReadOnlyList<DiagramElement> selection)
    {
        if (selection.Count == 0) return;
        buffer = Clone(document.Elements.Where(selection.Contains), document.Connectors);
        count = 0;
    }

    public DiagramDocument? Paste()
    {
        if (buffer == null) return null;
        var copy = Clone(buffer.Elements,buffer.Connectors);
        var delta = new Point2D(20,20) * ++count;
        foreach (var item in copy.Elements) item.Move(delta);
        return copy;
    }

    private static DiagramDocument Clone(IEnumerable<DiagramElement> items, IEnumerable<Connector> links)
    {
        var map = new Dictionary<Guid,Guid>();
        DiagramElement CopyItem(DiagramElement item)
        {
            DiagramElement copy = item switch
            {
                ShapeGroup group => new ShapeGroup(group.Children.Select(CopyItem).ToArray()),
                RectangleShape r => new RectangleShape(r.Frame) { CornerRadius = r.CornerRadius },
                EllipseShape e => new EllipseShape(e.Frame),
                DiamondShape d => new DiamondShape(d.Frame),
                TextBlockShape t => new TextBlockShape(t.Frame),
                _ => throw new NotSupportedException()
            };
            map.Add(item.Id, copy.Id);
            copy.Name = item.Name;
            if (item is Shape source && copy is Shape target)
                (target.Text,target.Style) = (source.Text,source.Style);
            return copy;
        }
        var result = new DiagramDocument { Elements = items.Select(CopyItem).ToList() };
        foreach (var c in links)
            if (map.TryGetValue(c.Source.ElementId,out var a) && map.TryGetValue(c.Target.ElementId,out var b))
                result.Connectors.Add(new(new(a,c.Source.Side),new(b,c.Target.Side))
                    { Stroke = c.Stroke, StartHead = c.StartHead, EndHead = c.EndHead, Routing = c.Routing });
        return result;
    }
}

using DiagramEditor.Domain;

namespace DiagramEditor.Application.Commands;

public static class ElementTree
{
    public static IEnumerable<DiagramElement> Tree(this DiagramElement item)
    {
        yield return item;
        if (item is ShapeGroup group)
            foreach (var child in group.Children.SelectMany(Tree)) yield return child;
    }

    public static bool Editable(this DiagramElement item) => !item.Tree().Any(x => x.IsLocked);
}

public sealed class AddShapeCommand(DiagramDocument document, DiagramElement element) : IEditorCommand
{
    public void Execute() => document.Elements.Add(element);
    public void Undo() => document.Elements.Remove(element);
}

public sealed class AddConnectorCommand(DiagramDocument document, Connector connector) : IEditorCommand
{
    public void Execute()
    {
        document.ResolvePort(connector.Source);
        document.ResolvePort(connector.Target);
        document.Connectors.Add(connector);
    }

    public void Undo() => document.Connectors.Remove(connector);
}

// Structural snapshots retain object identity and the exact stacking order.
public abstract class LayerCommand(DiagramDocument document) : IEditorCommand
{
    private readonly DiagramElement[] before = document.Elements.ToArray();
    private readonly Connector[] links = document.Connectors.ToArray();
    protected abstract void Apply(List<DiagramElement> items, List<Connector> connectors);

    public void Execute() => Apply(document.Elements, document.Connectors);
    public virtual void Undo()
    {
        document.Elements.Clear();
        document.Elements.AddRange(before);
        document.Connectors.Clear();
        document.Connectors.AddRange(links);
    }
}

public sealed class DeleteElementsCommand(DiagramDocument document, IReadOnlyList<DiagramElement> elements,
    Connector? link = null) : LayerCommand(document)
{
    private readonly DiagramElement[] targets = elements.Where(x => x.Editable()).ToArray();

    protected override void Apply(List<DiagramElement> items, List<Connector> connectors)
    {
        var ids = targets.SelectMany(x => x.Tree()).Select(x => x.Id).ToHashSet();
        bool Attached(Connector c) => ids.Contains(c.Source.ElementId) || ids.Contains(c.Target.ElementId);
        if (connectors.Any(c => c.IsLocked && Attached(c))) return;
        connectors.RemoveAll(c => Attached(c) || c == link && !c.IsLocked);
        items.RemoveAll(targets.Contains);
    }
}

public sealed class GroupElementsCommand(DiagramDocument document, IReadOnlyList<DiagramElement> elements)
    : LayerCommand(document)
{
    public ShapeGroup Group { get; } = new(document.Elements.Where(elements.Contains).ToArray()) { Name = "Группа" };

    protected override void Apply(List<DiagramElement> items, List<Connector> connectors)
    {
        if (Group.Children.Count < 2 || !Group.Editable()) return;
        var index = items.FindLastIndex(Group.Children.Contains);
        items.Insert(index + 1, Group);
        items.RemoveAll(Group.Children.Contains);
    }
}

public sealed class UngroupElementsCommand(DiagramDocument document, ShapeGroup group) : LayerCommand(document)
{
    private readonly Dictionary<Connector, (PortRef Source, PortRef Target)> previous =
        document.Connectors.ToDictionary(c => c, c => (c.Source, c.Target));

    private PortRef Rebind(PortRef port)
    {
        if (port.ElementId != group.Id) return port;
        var original = group.GetPort(port.Side);
        var child = group.Children.MinBy(x => (x.GetPort(port.Side) - original).Length())!;
        return new(child.Id, port.Side);
    }

    protected override void Apply(List<DiagramElement> items, List<Connector> connectors)
    {
        if (!group.Editable()) return;
        var index = items.IndexOf(group);
        items.RemoveAt(index);
        items.InsertRange(index, group.Children);
        foreach (var c in connectors)
            (c.Source, c.Target) = (Rebind(c.Source), Rebind(c.Target));
    }

    public override void Undo()
    {
        base.Undo();
        foreach (var (c, ports) in previous) (c.Source, c.Target) = ports;
    }
}

public sealed class ChangeZOrderCommand(DiagramDocument document, IReadOnlyList<DiagramElement> selection,
    bool front) : LayerCommand(document)
{
    private readonly DiagramElement[] ordered = document.Elements.Where(x => selection.Contains(x) && x.Editable()).ToArray();

    protected override void Apply(List<DiagramElement> items, List<Connector> connectors)
    {
        items.RemoveAll(ordered.Contains);
        items.InsertRange(front ? items.Count : 0, ordered);
    }
}

public sealed class MoveElementsCommand(IReadOnlyList<DiagramElement> elements, Point2D delta) : IEditorCommand
{
    private readonly (Shape Shape, Rect2D Frame)[] original = elements.Where(x => x.Editable())
        .SelectMany(x => x.Tree()).OfType<Shape>().Distinct().Select(s => (s, s.Frame)).ToArray();

    public void Execute()
    {
        foreach (var (shape, frame) in original) shape.Resize(frame.Translate(delta));
    }

    public void Undo()
    {
        foreach (var (shape, frame) in original) shape.Resize(frame);
    }
}

public sealed class ResizeElementCommand(DiagramElement element, Rect2D target) : IEditorCommand
{
    private readonly Dictionary<Shape, Rect2D> original = element.Tree().OfType<Shape>().ToDictionary(s => s, s => s.Frame);
    public void Execute() { if (element.Editable()) element.Resize(target); }
    public void Undo() { foreach (var (shape, frame) in original) shape.Resize(frame); }
}

public sealed class ChangeStyleCommand(DiagramElement element, Func<ShapeStyle, ShapeStyle> change) : IEditorCommand
{
    private readonly Dictionary<Shape, ShapeStyle> original = element.Tree().OfType<Shape>().ToDictionary(s => s, s => s.Style);
    public void Execute() { if (element.Editable()) element.ChangeStyle(change); }
    public void Undo() { foreach (var (shape, style) in original) shape.Style = style; }
}

public sealed class ChangeTextCommand(Shape shape, string text) : IEditorCommand
{
    private readonly string old = shape.Text;
    public void Execute() { if (!shape.IsLocked) shape.Text = text; }
    public void Undo() => shape.Text = old;
}

public sealed class ChangeCanvasSettingsCommand(DiagramDocument document, CanvasSettings settings) : IEditorCommand
{
    private readonly CanvasSettings old = document.Canvas;
    public void Execute() => document.Canvas = settings;
    public void Undo() => document.Canvas = old;
}

public sealed class EditConnectorCommand(Connector link, StrokeStyle stroke, RoutingKind routing, ArrowHead start, ArrowHead end) : IEditorCommand
{
    private readonly (StrokeStyle, RoutingKind, ArrowHead, ArrowHead) old = (link.Stroke, link.Routing, link.StartHead, link.EndHead);
    public void Execute()
    {
        if (!link.IsLocked) (link.Stroke, link.Routing, link.StartHead, link.EndHead) = (stroke, routing, start, end);
    }
    public void Undo() => (link.Stroke, link.Routing, link.StartHead, link.EndHead) = old;
}

public sealed class ToggleLockCommand(Action<bool> set, bool previous) : IEditorCommand
{
    public void Execute() => set(!previous);
    public void Undo() => set(previous);
}

public sealed class BatchCommand(IEnumerable<IEditorCommand> commands) : IEditorCommand
{
    private readonly IEditorCommand[] steps = commands.ToArray();
    public void Execute()
    {
        int i = 0;
        try { for (; i < steps.Length; i++) steps[i].Execute(); }
        catch { while (i > 0) steps[--i].Undo(); throw; }
    }
    public void Undo() { foreach (var step in steps.Reverse()) step.Undo(); }
}

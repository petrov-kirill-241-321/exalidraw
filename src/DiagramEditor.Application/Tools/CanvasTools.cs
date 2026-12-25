using DiagramEditor.Application.Commands;
using DiagramEditor.Application.Routing;
using DiagramEditor.Application.Services;
using DiagramEditor.Domain;

namespace DiagramEditor.Application.Tools;

public enum CanvasTool { Selection, CreateShape, Connect, Pan }
public readonly record struct CanvasInput(Point2D Position, bool Shift = false);

public interface ICanvasToolState
{
    CanvasTool Tool { get; }
    void PointerPressed(CanvasInput input);
    void PointerMoved(CanvasInput input);
    void PointerReleased(CanvasInput input);
    void Cancel();
}

public sealed class ToolStateMachine
{
    public DiagramDocument Document { get; }
    public CommandHistoryManager History { get; } = new();
    public Viewport View { get; } = new();
    public List<DiagramElement> Selected { get; } = [];
    public Connector? Link { get; private set; }
    public ICanvasToolState Current { get; private set; }
    public Rect2D? Marquee { get; internal set; }
    public Shape? Draft { get; internal set; }
    public (Point2D From, Point2D To)? Wire { get; internal set; }
    public SnapResult? Guides { get; internal set; }
    public bool Dragging { get; private set; }
    private ICanvasToolState? temporary;

    public ToolStateMachine(DiagramDocument document)
    {
        Document = document;
        Current = new SelectionState(this);
    }

    public void Select(IEnumerable<DiagramElement> items, Connector? link = null)
    {
        var copy = items.ToArray();
        Selected.Clear();
        Selected.AddRange(copy);
        Link = link;
    }

    public void Set(ICanvasToolState state)
    {
        Cancel();
        Current = state;
    }

    public void Press(CanvasInput input, bool pan = false)
    {
        Cancel();
        if (pan)
        {
            temporary = Current;
            Current = new PanState(View);
        }
        Dragging = true;
        Current.PointerPressed(input);
    }

    public void Move(CanvasInput input)
    {
        if (Dragging) Current.PointerMoved(input);
    }

    public void Release(CanvasInput input)
    {
        if (!Dragging) return;
        Current.PointerReleased(input);
        Cancel();
    }

    public void Cancel()
    {
        Current.Cancel();
        Dragging = false;
        if (temporary != null) Current = temporary;
        temporary = null;
        Marquee = null;
        Draft = null;
        Wire = null;
        Guides = null;
    }

    public DiagramElement? Hit(Point2D p) => Document.Elements.LastOrDefault(x =>
    {
        var b = x.Bounds;
        if (!b.Contains(p)) return false;
        var dx = 2 * Math.Abs(p.X - b.Center.X) / b.Width;
        var dy = 2 * Math.Abs(p.Y - b.Center.Y) / b.Height;
        return x switch
        {
            EllipseShape => dx*dx + dy*dy <= 1,
            DiamondShape => dx+dy <= 1,
            _ => true
        };
    });

    public Connector? HitWire(Point2D p) => Document.Connectors.LastOrDefault(link =>
    {
        var route = Routes.For(Document, link);
        var last = route.Start;
        foreach (var q in route.Flatten().Skip(1))
        {
            var v = q - last;
            var w = p - last;
            double t = Math.Clamp((v.X*w.X + v.Y*w.Y) / Math.Max(1e-12, v.X*v.X + v.Y*v.Y), 0, 1);
            if ((w - v*t).Length() <= 6/View.Zoom + link.Stroke.Width/2) return true;
            last = q;
        }
        return false;
    });

    public static Point2D[] Handles(Rect2D b) =>
        [new(b.X,b.Y), new(b.Center.X,b.Y), new(b.Right,b.Y), new(b.Right,b.Center.Y),
         new(b.Right,b.Bottom), new(b.Center.X,b.Bottom), new(b.X,b.Bottom), new(b.X,b.Center.Y)];
}

public sealed class SelectionState(ToolStateMachine editor) : ICanvasToolState
{
    public CanvasTool Tool => CanvasTool.Selection;
    private Point2D start;
    private int handle;
    private bool lasso;
    private DiagramElement[] moving = [];
    private readonly SnappingService snapping = new();
    private IEditorCommand? preview;

    public void PointerPressed(CanvasInput input)
    {
        start = editor.View.ScreenToWorld(input.Position);
        var selected = editor.Selected;
        handle = selected.Count == 1 && selected[0].Editable()
            ? Array.FindIndex(ToolStateMachine.Handles(selected[0].Bounds), p => (p-start).Length() <= 6/editor.View.Zoom) : -1;
        if (handle >= 0) { moving = [selected[0]]; return; }
        var hit = editor.Hit(start);
        if (hit == null)
        {
            var link = editor.HitWire(start);
            if (!input.Shift || link != null) editor.Select([], link);
            lasso = link == null;
            return;
        }
        if (input.Shift && selected.Contains(hit)) { selected.Remove(hit); return; }
        if (!selected.Contains(hit)) editor.Select(input.Shift ? selected.Append(hit) : [hit]);
        moving = selected.Where(x => x.Editable()).ToArray();
    }

    public void PointerMoved(CanvasInput input)
    {
        CancelPreview();
        var p = editor.View.ScreenToWorld(input.Position);
        if (lasso) { editor.Marquee = Rect2D.FromCorners(start,p); return; }
        editor.Guides = null;
        if (moving.Length == 0 || (p-start).Length()*editor.View.Zoom < 2) return;
        var box = moving.Select(x => x.Bounds).Aggregate((a,b) => a.Union(b));
        if (handle >= 0)
        {
            var q = SnappingService.Grid(p,editor.Document.Canvas);
            var left = handle is 0 or 6 or 7 ? Math.Min(q.X,box.Right-4) : box.X;
            var top = handle is 0 or 1 or 2 ? Math.Min(q.Y,box.Bottom-4) : box.Y;
            var right = handle is 2 or 3 or 4 ? Math.Max(q.X,box.X+4) : box.Right;
            var bottom = handle is 4 or 5 or 6 ? Math.Max(q.Y,box.Y+4) : box.Bottom;
            var target = new Rect2D(left,top,right-left,bottom-top);
            if (target != box) preview = new ResizeElementCommand(moving[0],target);
        }
        else
        {
            editor.Guides = snapping.Snap(box.Translate(p-start), editor.Document.Elements.Except(moving).ToArray(),
                editor.Document.Canvas, 5/editor.View.Zoom);
            var delta = editor.Guides.Position - new Point2D(box.X,box.Y);
            if (delta != default) preview = new MoveElementsCommand(moving,delta);
        }
        preview?.Execute();
    }

    public void PointerReleased(CanvasInput input)
    {
        PointerMoved(input);
        if (editor.Marquee is { } area && area.Width+area.Height > 2/editor.View.Zoom)
            editor.Select(editor.Selected.Union(editor.Document.Elements.Where(x => area.Intersects(x.Bounds))));
        if (preview is not { } command) return;
        CancelPreview();
        editor.History.Execute(command);
    }

    private void CancelPreview() { preview?.Undo(); preview = null; }
    public void Cancel() { CancelPreview(); moving = []; lasso = false; }
}

public sealed class CreateShapeState(ToolStateMachine editor, ShapeKind kind) : ICanvasToolState
{
    public ShapeKind Kind => kind;
    public CanvasTool Tool => CanvasTool.CreateShape;
    private readonly ShapeFactory factory = new();
    private Point2D start;
    private Point2D Position(CanvasInput input) => SnappingService.Grid(editor.View.ScreenToWorld(input.Position),editor.Document.Canvas);
    public void PointerPressed(CanvasInput input) { start = Position(input); PointerMoved(input); }
    public void PointerMoved(CanvasInput input)
    {
        var box = Rect2D.FromCorners(start,Position(input));
        if (box.Width < 4 || box.Height < 4)
            box = new(start.X,start.Y,kind == ShapeKind.Diamond ? 100 : 140, kind == ShapeKind.Text ? 40 : 80);
        editor.Draft = factory.Create(kind,box);
    }
    public void PointerReleased(CanvasInput input)
    {
        PointerMoved(input);
        var shape = editor.Draft!;
        editor.History.Execute(new AddShapeCommand(editor.Document,shape));
        editor.Select([shape]);
        editor.Set(new SelectionState(editor));
    }
    public void Cancel() { editor.Draft = null; }
}

public sealed class ConnectState(ToolStateMachine editor) : ICanvasToolState
{
    public CanvasTool Tool => CanvasTool.Connect;
    private PortRef? source;

    private PortRef? Find(Point2D point)
    {
        var p = editor.View.ScreenToWorld(point);
        foreach (var item in editor.Document.Elements.AsEnumerable().Reverse())
        {
            var side = Enum.GetValues<PortSide>().MinBy(side => (item.GetPort(side)-p).Length());
            if ((item.GetPort(side)-p).Length()*editor.View.Zoom <= 12 || item.Bounds.Contains(p))
                return new(item.Id, side);
        }
        return null;
    }

    public void PointerPressed(CanvasInput input) => source = Find(input.Position);
    public void PointerMoved(CanvasInput input)
    {
        if (source is not { } from) return;
        var end = Find(input.Position) is { } to ? editor.Document.ResolvePort(to) : editor.View.ScreenToWorld(input.Position);
        editor.Wire = (editor.Document.ResolvePort(from),end);
    }
    public void PointerReleased(CanvasInput input)
    {
        if (source is not { } from || Find(input.Position) is not { } to || from.ElementId == to.ElementId) return;
        var link = new Connector(from,to);
        editor.History.Execute(new AddConnectorCommand(editor.Document,link));
        editor.Select([],link);
        editor.Set(new SelectionState(editor));
    }
    public void Cancel() => source = null;
}

public sealed class PanState(Viewport view) : ICanvasToolState
{
    private Point2D last;
    public CanvasTool Tool => CanvasTool.Pan;
    public void PointerPressed(CanvasInput input) => last = input.Position;
    public void PointerMoved(CanvasInput input)
    {
        view.Pan(input.Position-last);
        last = input.Position;
    }
    public void PointerReleased(CanvasInput input) => PointerMoved(input);
    public void Cancel() { }
}

using System.Xml.Linq;
using DiagramEditor.Application.Commands;
using DiagramEditor.Application.Routing;
using DiagramEditor.Application.Services;
using DiagramEditor.Application.Tools;
using DiagramEditor.Domain;
using DiagramEditor.Infrastructure.Export;
using DiagramEditor.Infrastructure.Persistence;
using SkiaSharp;
using Xunit;

namespace DiagramEditor.Tests;

public sealed class EditorTests
{
    [Fact]
    public void ClipboardClonesNestedIdsAndInternalEdgesOnly()
    {
        var a = new RectangleShape(new(0,0,50,40));
        var b = new DiamondShape(new(100,0,70,50));
        var third = new EllipseShape(new(200,0,60,40));
        var group = new ShapeGroup([a,b]);
        var d = new DiagramDocument { Elements = [group,third],
            Connectors = [new(new(a.Id,PortSide.Right),new(b.Id,PortSide.Left)),
                          new(new(b.Id,PortSide.Right),new(third.Id,PortSide.Left))] };
        var service = new ClipboardService();
        service.Copy(d,[group]);
        var pasted = service.Paste()!;
        var edge = Assert.Single(pasted.Connectors);
        Assert.NotEqual(a.Id,edge.Source.ElementId);
        Assert.Equal(new Point2D(70,40),pasted.ResolvePort(edge.Source));
        Assert.Equal(new Point2D(120,45),pasted.ResolvePort(edge.Target));
        Assert.Equal(0,a.Bounds.X);
    }

    [Fact]
    public void UngroupRebindsGroupPortsAndUndoRestoresThem()
    {
        var a = new RectangleShape(new(0,0,50,40));
        var b = new EllipseShape(new(100,0,60,40));
        var group = new ShapeGroup([a,b]);
        var target = new DiamondShape(new(300,0,60,40));
        var c = new Connector(new(group.Id,PortSide.Right),new(target.Id,PortSide.Left));
        var d = new DiagramDocument { Elements = [group,target], Connectors = [c] };
        var history = new CommandHistoryManager();
        history.Execute(new UngroupElementsCommand(d,group));
        Assert.Equal(b.Id,c.Source.ElementId);
        history.Undo();
        Assert.Equal(group.Id,c.Source.ElementId);
        Assert.Equal(group.GetPort(PortSide.Right),d.ResolvePort(c.Source));
    }

    [Fact]
    public void TouchCountsAsIntersectionAndGapDoesNot()
    {
        var box = new Rect2D(-10,-10,20,20);
        Assert.True(box.Intersects(new(10,10,1,1)));
        Assert.False(box.Intersects(new(10.01,0,1,1)));
    }

    [Fact]
    public void ClickCreatesVisibleTextAndDragIsOneUndoStep()
    {
        var t = new ToolStateMachine(new());
        t.Set(new CreateShapeState(t,ShapeKind.Text));
        t.Press(new(new(41,42)));
        t.Release(new(new(41,42)));
        var text = Assert.IsType<TextBlockShape>(Assert.Single(t.Document.Elements));
        Assert.NotEmpty(text.Text);
        var original = text.Frame;
        t.Press(new(original.Center));
        t.Move(new(original.Center + new Point2D(21,0)));
        Assert.Equal(60,text.Frame.X);
        t.Release(new(original.Center + new Point2D(41,0)));
        Assert.Equal(80,text.Frame.X);
        t.Select([]);
        t.History.Undo();
        Assert.Equal(original,text.Frame);
        t.History.Execute(new ChangeTextCommand(text,"Привет"));
        Assert.False(t.History.CanRedo);
    }

    [Fact]
    public void ResizePreviewCanBeCancelledAndPanPreservesTool()
    {
        var shape = new RectangleShape(new(0,0,100,80));
        var t = new ToolStateMachine(new() { Elements = [shape] });
        t.Select([shape]);
        t.Press(new(new(100,80)));
        t.Move(new(new(180,120)));
        Assert.Equal(180,shape.Frame.Width);
        t.Cancel();
        Assert.Equal(100,shape.Frame.Width);
        Assert.False(t.History.CanUndo);
        t.Press(new(new(20,30)),true);
        t.Release(new(new(30,50)));
        Assert.Equal(new Point2D(10,20),t.View.Offset);
        Assert.IsType<SelectionState>(t.Current);
        var point = t.View.ScreenToWorld(new(145,232));
        t.View.ZoomAt(2,new(145,232));
        Assert.Equal(point,t.View.ScreenToWorld(new(145,232)));
    }

    [Fact]
    public void LassoGroupUndoAndDeletePreserveOrderAndLinkIdentity()
    {
        var a = new RectangleShape(new(0,0,60,40));
        var b = new EllipseShape(new(120,0,60,40));
        var other = new DiamondShape(new(300,0,60,40));
        var d = new DiagramDocument { Elements = [a,other,b] };
        var t = new ToolStateMachine(d);
        t.Set(new ConnectState(t));
        t.Press(new(new(60,20)));
        t.Release(new(new(120,20)));
        var c = Assert.Single(d.Connectors);
        Assert.Equal(new PortRef(a.Id,PortSide.Right),c.Source);
        t.Press(new(new(-10,-10)));
        t.Release(new(new(200,60)));
        Assert.Equal(2,t.Selected.Count);
        var group = new GroupElementsCommand(d,t.Selected);
        t.History.Execute(group);
        t.History.Execute(new DeleteElementsCommand(d,[group.Group]));
        Assert.Empty(d.Connectors);
        t.History.Undo();
        Assert.Same(c,Assert.Single(d.Connectors));
        t.History.Undo();
        Assert.Equal(new DiagramElement[] { a,other,b },d.Elements);
        t.History.Redo();
        Assert.Same(group.Group,d.Elements[^1]);
    }

    [Fact]
    public void LockedChildPreventsGroupMovement()
    {
        var a = new RectangleShape(new(0,0,10,10)) { IsLocked = true };
        var group = new ShapeGroup([a,new DiamondShape(new(20,0,10,10))]);
        new MoveElementsCommand([group],new(30,20)).Execute();
        Assert.Equal(0,group.Bounds.X);
    }

    [Fact]
    public void GuideCorrectsRawEdgeOnlyOnce()
    {
        var other = new RectangleShape(new(42,72,100,50));
        var snap = new SnappingService().Snap(new(44,69,20,20),[other,other],new());
        Assert.Equal(new Point2D(42,72),snap.Position);
        Assert.Equal(42,Assert.Single(snap.VerticalGuides));
    }

    [Fact]
    public void RouteAvoidsObstacle()
    {
        var route = new OrthogonalRouting().Route(new(new(0,0),PortSide.Right,new(-20,-10,20,20)),
            new(new(150,0),PortSide.Left,new(150,-10,20,20)),[new(50,-30,50,60)]);
        var p = route.Start;
        foreach (var segment in route.Segments)
        {
            var q = segment.End;
            Assert.True(p.X == q.X || p.Y == q.Y);
            Assert.False(Rect2D.FromCorners(p,q).Intersects(new(50,-30,50,60)));
            p = q;
        }
        Assert.Equal(new Point2D(150,0),p);
    }

    [Fact]
    public async Task NestedJsonAndExportsKeepNegativeCoordinatesAndArrows()
    {
        var a = new EllipseShape(new(-500,-120,80,40)) { Text = "А & Б" };
        var b = new RectangleShape(new(-300,-120,80,40)) { CornerRadius = 12 };
        var d = new DiagramDocument { Elements = [new ShapeGroup([a,b])],
            Connectors = [new(new(a.Id,PortSide.Right),new(b.Id,PortSide.Left)) { Routing = RoutingKind.Bezier }] };
        using var buffer = new MemoryStream();
        var store = new JsonDocumentStore();
        await store.SaveAsync(d,buffer);
        buffer.Position = 0;
        var copy = await store.LoadAsync(buffer);
        Assert.Equal(a.GetPort(PortSide.Right),copy.ResolvePort(copy.Connectors.Single().Source));
        using var svg = new MemoryStream();
        await new SvgExportStrategy().ExportAsync(copy,svg);
        svg.Position = 0;
        var xml = XDocument.Load(svg);
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Equal(2,xml.Descendants(ns+"path").Count());
        Assert.Equal(a.Text,xml.Descendants(ns+"text").Single().Value);
        using var png = new MemoryStream();
        await new PngExportStrategy().ExportAsync(copy,png);
        using var bmp = SKBitmap.Decode(png.ToArray());
        Assert.True(bmp.Width >= 280);
        Assert.Equal(SKColors.White,bmp.GetPixel(0,0));
        Assert.NotEqual(SKColors.White,bmp.GetPixel(bmp.Width/2,bmp.Height/2));
        using var pdf = new MemoryStream();
        await new PdfExportStrategy().ExportAsync(copy,pdf);
        Assert.True(pdf.ToArray().AsSpan().StartsWith("%PDF"u8));
    }
}

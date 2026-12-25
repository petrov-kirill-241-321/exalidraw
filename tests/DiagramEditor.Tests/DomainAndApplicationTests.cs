using System.Text.Json;
using DiagramEditor.Application.Commands;
using DiagramEditor.Application.Routing;
using DiagramEditor.Application.Services;
using DiagramEditor.Domain;
using DiagramEditor.Infrastructure.Persistence;
using Xunit;

namespace DiagramEditor.Tests;

public sealed class DomainAndApplicationTests
{
    [Fact]
    public void History_UndoRedoRestoresShape()
    {
        var document = new DiagramDocument(); var history = new CommandHistoryManager(); var shape = new RectangleShape(new(10, 10, 100, 50));
        history.Execute(new AddShapeCommand(document, shape)); Assert.Single(document.Elements); history.Undo(); Assert.Empty(document.Elements); history.Redo(); Assert.Same(shape, document.Elements[0]);
    }

    [Fact]
    public void Group_ResizeMovesChildrenProportionally()
    {
        var a = new RectangleShape(new(0, 0, 10, 10)); var b = new EllipseShape(new(10, 10, 10, 10)); var group = new ShapeGroup([a, b]); group.Resize(new(0, 0, 40, 40)); Assert.Equal(20, a.Bounds.Width); Assert.Equal(20, b.Bounds.X);
    }

    [Fact]
    public async Task JsonStore_RoundTripsPolymorphicDocument()
    {
        var document = new DiagramDocument { Elements = [new DiamondShape(new(2, 3, 40, 20))] }; await using var stream = new MemoryStream(); var store = new JsonDocumentStore(); await store.SaveAsync(document, stream); stream.Position = 0; var copy = await store.LoadAsync(stream); Assert.IsType<DiamondShape>(copy.Elements.Single());
    }

    [Fact]
    public void Routing_ProducesOrthogonalSegments()
    {
        var route = new OrthogonalRouting().Route(new(new(0, 0), PortSide.Right, new(0, 0, 10, 10)), new(new(100, 100), PortSide.Left, new(90, 90, 10, 10)), []); Assert.NotEmpty(route.Segments); Assert.All(route.Segments, segment => Assert.IsType<LineTo>(segment)); Assert.Equal(new Point2D(100, 100), route.Segments[^1].End);
    }

    [Fact]
    public void Snapping_UsesGrid()
    {
        var result = new SnappingService().Snap(new(13, 27, 10, 10), [], new(SnapToGrid: true, GridStep: 20)); Assert.Equal(new Point2D(20, 20), result.Position);
    }
}

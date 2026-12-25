using Avalonia;
using DiagramEditor.Application.Commands;
using DiagramEditor.Application.Tools;
using DiagramEditor.Domain;
using DiagramEditor.Infrastructure.Export;
using SkiaSharp;

namespace DiagramEditor.UI;

internal static class CanvasRenderer
{
    public static void Draw(SKCanvas canvas, ToolStateMachine editor, Size size)
    {
        var view = editor.View;
        var doc = editor.Document;
        var z = (float)view.Zoom;
        var origin = view.Offset;
        using var ink = new SKPaint { IsAntialias = true, Color = new SKColor(0xFFCCD5E0) };
        if (doc.Canvas.ShowGrid)
        {
            var step = doc.Canvas.GridStep*z;
            while (step > 0 && step < 12) step *= 2;
            if (step > 0)
                for (double x = origin.X%step; x < size.Width; x += step)
                    for (double y = origin.Y%step; y < size.Height; y += step)
                        canvas.DrawCircle((float)x,(float)y,1,ink);
        }
        canvas.Translate((float)origin.X,(float)origin.Y);
        canvas.Scale(z);
        var visitor = new SkiaRenderVisitor(doc,canvas);
        doc.Accept(visitor);
        editor.Draft?.Accept(visitor);
        var blue = new SKColor(0xFF245CE4);
        ink.Color = blue;
        ink.Style = SKPaintStyle.Stroke;
        ink.StrokeWidth = 1.5f/z;

        static SKRect Box(Rect2D b) => new((float)b.X,(float)b.Y,(float)b.Right,(float)b.Bottom);
        static SKPoint Pos(Point2D p) => new((float)p.X,(float)p.Y);
        void Marker(Point2D p,bool port)
        {
            var r = 4/z;
            var center = Pos(p);
            void Paint()
            {
                if (port) canvas.DrawCircle(center,r*1.25f,ink);
                else canvas.DrawRect(center.X-r,center.Y-r,2*r,2*r,ink);
            }
            ink.Style = SKPaintStyle.Fill;
            ink.Color = SKColors.White;
            Paint();
            ink.Color = blue;
            ink.Style = SKPaintStyle.Stroke;
            Paint();
        }
        foreach (var item in editor.Selected)
        {
            ink.Color = item.Editable() ? blue : SKColors.Gray;
            canvas.DrawRect(Box(item.Bounds),ink);
            if (editor.Selected.Count == 1 && item.Editable() && editor.Current.Tool == CanvasTool.Selection)
                foreach (var p in ToolStateMachine.Handles(item.Bounds)) Marker(p,false);
        }
        if (editor.Link is { } c)
        {
            Marker(doc.ResolvePort(c.Source),true);
            Marker(doc.ResolvePort(c.Target),true);
        }
        if (editor.Current.Tool == CanvasTool.Connect)
            foreach (var item in doc.Elements)
                foreach (var side in Enum.GetValues<PortSide>()) Marker(item.GetPort(side),true);
        if (editor.Wire is { } line) canvas.DrawLine(Pos(line.From),Pos(line.To),ink);
        if (editor.Marquee is { } marquee)
        {
            ink.Color = blue;
            canvas.DrawRect(Box(marquee),ink);
            ink.Style = SKPaintStyle.Fill;
            ink.Color = blue.WithAlpha(28);
            canvas.DrawRect(Box(marquee),ink);
        }
        if (editor.Guides is { } guides)
        {
            ink.Color = new SKColor(0xFFE14586);
            ink.StrokeWidth = 1/z;
            var a = view.ScreenToWorld(default);
            var b = view.ScreenToWorld(new(size.Width,size.Height));
            foreach (var x in guides.VerticalGuides) canvas.DrawLine(Pos(new(x,a.Y)),Pos(new(x,b.Y)),ink);
            foreach (var y in guides.HorizontalGuides) canvas.DrawLine(Pos(new(a.X,y)),Pos(new(b.X,y)),ink);
        }
    }
}

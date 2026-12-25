using DiagramEditor.Domain;
using SkiaSharp;

namespace DiagramEditor.Infrastructure.Export;

public sealed class SkiaRenderVisitor(DiagramDocument document, SKCanvas canvas) : SceneVisitor(document)
{
    private static SKPoint Point(Point2D p) => new((float)p.X,(float)p.Y);
    private void Paint(SKPath path, uint fill, StrokeStyle stroke)
    {
        using var paint = new SKPaint { IsAntialias = true, Color = new SKColor(fill) };
        if (fill >> 24 != 0) canvas.DrawPath(path,paint);
        if (stroke.Width <= 0) return;
        paint.Color = new SKColor(stroke.Color);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = (float)stroke.Width;
        paint.StrokeJoin = SKStrokeJoin.Round;
        using var dash = stroke.Pattern == LinePattern.Dashed ? SKPathEffect.CreateDash([7,5],0) : null;
        paint.PathEffect = dash;
        canvas.DrawPath(path,paint);
    }

    protected override void Path(ConnectorPath path, StrokeStyle stroke, uint fill, bool close)
    {
        using var line = new SKPath();
        line.MoveTo(Point(path.Start));
        foreach (var segment in path.Segments)
            if (segment is CubicTo curve) line.CubicTo(Point(curve.Control1),Point(curve.Control2),Point(curve.End));
            else line.LineTo(Point(segment.End));
        if (close) line.Close();
        Paint(line,fill,stroke);
    }

    protected override void Draw(Shape shape)
    {
        var b = shape.Bounds;
        var rect = new SKRect((float)b.X,(float)b.Y,(float)b.Right,(float)b.Bottom);
        using var path = new SKPath();
        if (shape is EllipseShape) path.AddOval(rect);
        else if (shape is DiamondShape)
            path.AddPoly(Enum.GetValues<PortSide>().Select(side => Point(shape.GetPort(side))).ToArray(),true);
        else
        {
            float radius = shape is RectangleShape r ? (float)r.CornerRadius : 0;
            path.AddRoundRect(rect,radius,radius);
        }
        Paint(path,shape.Style.Fill,shape.Style.Stroke);
        if (string.IsNullOrEmpty(shape.Text)) return;
        var lines = Lines(shape);
        var size = (float)FontSize(shape,lines);
        using var text = new SKPaint { IsAntialias = true, Color = new SKColor(shape.Style.TextColor),
            TextSize = size, TextAlign = SKTextAlign.Center };
        float width = lines.Max(line => text.MeasureText(line));
        if (width > b.Width*.94) text.TextSize = size *= (float)(b.Width*.94 / width);
        var metrics = text.FontMetrics;
        float y = rect.MidY - (metrics.Ascent+metrics.Descent)/2 - (lines.Length-1)*size*.6f;
        foreach (var line in lines)
        {
            canvas.DrawText(line,rect.MidX,y,text);
            y += size*1.2f;
        }
    }

    internal static void Export(SKCanvas canvas, DiagramDocument doc, Rect2D bounds)
    {
        canvas.Clear(SKColors.White);
        canvas.Translate(-(float)bounds.X,-(float)bounds.Y);
        doc.Accept(new SkiaRenderVisitor(doc,canvas));
        canvas.Flush();
    }
}

public sealed class PngExportStrategy : IExportStrategy
{
    public ExportFormat Format => ExportFormat.Png;
    public async Task ExportAsync(DiagramDocument document, Stream destination, CancellationToken cancellationToken = default)
    {
        var bounds = SceneVisitor.Extents(document);
        var w = Math.Ceiling(bounds.Width);
        var h = Math.Ceiling(bounds.Height);
        if (w*h > 64000000 || w > 32768 || h > 32768)
            throw new InvalidOperationException("Схема слишком велика для PNG. Выберите SVG или PDF.");
        using var bitmap = new SKBitmap((int)w,(int)h);
        using var canvas = new SKCanvas(bitmap);
        SkiaRenderVisitor.Export(canvas,document,bounds);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png,100);
        using var source = data.AsStream();
        await source.CopyToAsync(destination,cancellationToken);
    }
}

public sealed class PdfExportStrategy : IExportStrategy
{
    public ExportFormat Format => ExportFormat.Pdf;
    public Task ExportAsync(DiagramDocument document, Stream destination, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bounds = SceneVisitor.Extents(document);
        using var stream = new SKManagedWStream(destination,false);
        using var pdf = SKDocument.CreatePdf(stream);
        var page = pdf.BeginPage((float)bounds.Width,(float)bounds.Height);
        SkiaRenderVisitor.Export(page,document,bounds);
        pdf.EndPage();
        pdf.Close();
        return Task.CompletedTask;
    }
}

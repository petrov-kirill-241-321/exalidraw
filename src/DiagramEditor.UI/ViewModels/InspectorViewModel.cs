using System.Globalization;
using DiagramEditor.Application.Commands;
using DiagramEditor.Domain;

namespace DiagramEditor.UI;

public sealed class InspectorViewModel
{
    private readonly LayerRow row;
    public bool IsElement => row.Item != null;
    public bool IsShape => row.Item is Shape;
    public bool IsLink => row.Link != null;
    public bool Editable => row.Item?.Editable() ?? !row.Link!.IsLocked;
    public string X { get; set; }
    public string Y { get; set; }
    public string Width { get; set; }
    public string Height { get; set; }
    public string Fill { get; set; }
    public string Stroke { get; set; }
    public string Thickness { get; set; }
    public string Text { get; set; }
    public string FontSize { get; set; }
    public int Pattern { get; set; }
    public int Routing { get; set; }
    public int Start { get; set; }
    public int End { get; set; }
    public string[] Patterns { get; } = ["Сплошная","Пунктир"];
    public string[] Routes { get; } = ["Прямая","Безье","Ортогональная"];
    public string[] Heads { get; } = ["Нет","Угол","Треугольник","Ромб"];

    public InspectorViewModel(LayerRow layer)
    {
        row = layer;
        var b = layer.Item?.Bounds ?? default;
        var first = layer.Item?.Tree().OfType<Shape>().First();
        var stroke = layer.Link?.Stroke ?? first!.Style.Stroke;
        X = b.X.ToString();
        Y = b.Y.ToString();
        Width = b.Width.ToString();
        Height = b.Height.ToString();
        Fill = Hex(first?.Style.Fill ?? 0);
        Stroke = Hex(stroke.Color);
        Thickness = stroke.Width.ToString();
        Pattern = (int)stroke.Pattern;
        Text = first?.Text ?? "";
        FontSize = (first?.Style.FontSize ?? 16).ToString();
        Routing = (int)(layer.Link?.Routing ?? RoutingKind.Orthogonal);
        Start = (int)(layer.Link?.StartHead ?? ArrowHead.None);
        End = (int)(layer.Link?.EndHead ?? ArrowHead.Triangle);
    }

    private static string Hex(uint color) => color >> 24 == 255 ? $"#{color & 0xFFFFFF:X6}" : $"#{color:X8}";

    private static uint Parse(string? input)
    {
        var hex = input?.Trim().TrimStart('#');
        if (hex?.Length is not (6 or 8) || !uint.TryParse(hex,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var color))
            throw new ArgumentException("Введите цвет в формате #RRGGBB или #AARRGGBB.");
        return hex.Length == 6 ? color | 0xFF000000 : color;
    }

    private static double Number(string? text,double min = -1e8,double max = 1e8)
    {
        if (!double.TryParse(text?.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out var value)
            || !double.IsFinite(value) || value < min || value > max)
            throw new ArgumentException($"Проверьте число: допустимо от {min} до {max}.");
        return value;
    }

    public IEditorCommand CreateCommand()
    {
        if (!Editable) throw new ArgumentException("Объект заблокирован.");
        var pen = new StrokeStyle(Parse(Stroke),Number(Thickness,0,200),(LinePattern)Pattern);
        if (row.Link is { } c) return new EditConnectorCommand(c,pen,(RoutingKind)Routing,(ArrowHead)Start,(ArrowHead)End);
        var item = row.Item!;
        var target = new Rect2D(Number(X),Number(Y),Number(Width,.001),Number(Height,.001));
        var fill = Parse(Fill);
        var font = Number(FontSize,1,1000);
        var old = item.Tree().OfType<Shape>().First().Style;
        var changes = new List<IEditorCommand>();
        if (target != item.Bounds) changes.Add(new ResizeElementCommand(item,target));
        changes.Add(new ChangeStyleCommand(item,s => s with
        {
            Fill = fill == old.Fill ? s.Fill : fill,
            FontSize = font == old.FontSize ? s.FontSize : font,
            Stroke = new(pen.Color == old.Stroke.Color ? s.Stroke.Color : pen.Color,
                pen.Width == old.Stroke.Width ? s.Stroke.Width : pen.Width,
                pen.Pattern == old.Stroke.Pattern ? s.Stroke.Pattern : pen.Pattern)
        }));
        if (item is Shape shape && shape.Text != Text) changes.Add(new ChangeTextCommand(shape,Text ?? ""));
        return new BatchCommand(changes);
    }
}

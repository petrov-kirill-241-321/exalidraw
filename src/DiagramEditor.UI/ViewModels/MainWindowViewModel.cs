using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DiagramEditor.Application.Commands;
using DiagramEditor.Application.Services;
using DiagramEditor.Application.Tools;
using DiagramEditor.Domain;

namespace DiagramEditor.UI;

public sealed record LayerRow(string Title, DiagramElement? Item, Connector? Link)
{
    public override string ToString() => Title;
}

public partial class MainWindowViewModel : ObservableObject
{
    private readonly ClipboardService clipboard = new();
    public ToolStateMachine Tools { get; private set; } = new(new());
    public DiagramDocument Document => Tools.Document;
    public CommandHistoryManager History => Tools.History;
    public Point2D Center { get; set; } = new(350,300);
    public event Action? Redraw;
    public event Action? FocusCanvas;
    [ObservableProperty] private string status = "Выберите фигуру слева и щёлкните на холсте";
    [ObservableProperty] private string zoomLabel = "100%";
    [ObservableProperty] private string documentName = "Без названия";
    [ObservableProperty] private InspectorViewModel? inspector;
    [ObservableProperty] private LayerRow[] layers = [];
    [ObservableProperty] private string toolName = "Выбор";
    public bool CanUndo => History.CanUndo;
    public bool CanRedo => History.CanRedo;
    public bool Grid => Document.Canvas.ShowGrid;
    public bool Snap => Document.Canvas.SnapToGrid;
    public bool Guides => Document.Canvas.SmartGuides;
    public bool HasInspector => Inspector != null;
    public bool HasSelection => Tools.Selected.Count != 0 || Tools.Link != null;
    public bool ShowOrder => Tools.Selected.Count > 0;
    public bool CanGroup => Tools.Selected.Count > 1 && Tools.Selected.All(x => x.Editable());
    public bool CanUngroup => Tools.Selected is [ShapeGroup g] && g.Editable();
    public string LockLabel => Tools.Link?.IsLocked == true || Tools.Selected.Any(x => x.IsLocked) ? "Разблокировать" : "Заблокировать";
    public string Summary => $"{Document.Elements.Count} объектов   ·   {Document.Connectors.Count} связей";
    public string[] ToolNames { get; } = ["Выбор","Рука","Прямоугольник","Скруглённый","Эллипс","Ромб","Текст","Стрелка"];
    private bool syncing;
    private int toolIndex;

    public int ToolIndex
    {
        get => toolIndex;
        set
        {
            if (value is < 0 or > 7 || syncing) return;
            Tools.Set(value switch
            {
                0 => new SelectionState(Tools),
                1 => new PanState(Tools.View),
                7 => new ConnectState(Tools),
                _ => new CreateShapeState(Tools,(ShapeKind)(value-2))
            });
            Refresh();
            FocusCanvas?.Invoke();
        }
    }

    private LayerRow? activeLayer;
    public LayerRow? ActiveLayer
    {
        get => activeLayer;
        set
        {
            if (syncing || value == null || value == activeLayer) return;
            Tools.Set(new SelectionState(Tools));
            Tools.Select(value.Item == null ? [] : [value.Item],value.Link);
            Refresh();
            FocusCanvas?.Invoke();
        }
    }

    private static string Label(DiagramElement item) => item switch
    {
        Shape s when !string.IsNullOrWhiteSpace(s.Text) => s.Text.Split('\n')[0],
        ShapeGroup g => $"Группа ({g.Children.Count})",
        RectangleShape r when r.CornerRadius > 0 => "Скруглённый",
        EllipseShape => "Эллипс",
        DiamondShape => "Ромб",
        TextBlockShape => "Текст",
        _ => "Прямоугольник"
    };

    public void Refresh()
    {
        syncing = true;
        toolIndex = Tools.Current switch { CreateShapeState state => (int)state.Kind + 2, PanState => 1, ConnectState => 7, _ => 0 };
        ToolName = ToolNames[toolIndex];
        Status = toolIndex switch
        {
            1 => "Перетащите холст мышью",
            7 => "Протяните стрелку между двумя синими портами",
            > 1 => "Щёлкните для стандартного размера или протяните мышью",
            _ when Tools.Selected.Count > 1 => $"Выбрано: {Tools.Selected.Count}   ·   Ctrl+G — сгруппировать",
            _ when HasSelection => "Измените свойства справа или нажмите Delete для удаления",
            _ => "Shift + щелчок — выбрать несколько   ·   Пробел + мышь — сдвинуть холст"
        };
        Layers = Document.Elements.AsEnumerable().Reverse().Select(e => new LayerRow((e.IsLocked ? "▣  " : "")+Label(e),e,null))
            .Concat(Document.Connectors.AsEnumerable().Reverse().Select((c,i) => new LayerRow((c.IsLocked ? "▣  " : "")+$"Стрелка {Document.Connectors.Count-i}",null,c))).ToArray();
        activeLayer = Layers.FirstOrDefault(x => x.Item != null ? Tools.Selected.Count == 1 && Tools.Selected[0] == x.Item : x.Link == Tools.Link);
        Inspector = activeLayer == null ? null : new InspectorViewModel(activeLayer);
        ZoomLabel = Tools.View.Zoom.ToString("0%");
        OnPropertyChanged(string.Empty);
        syncing = false;
        Redraw?.Invoke();
        ScheduleSnapshot();
    }

    public void Zoom(double factor, Point2D point)
    {
        Tools.View.ZoomAt(factor,point);
        ZoomLabel = Tools.View.Zoom.ToString("0%");
        Redraw?.Invoke();
    }

    private void Fit()
    {
        var b = Infrastructure.Export.SceneVisitor.Extents(Document);
        var v = Tools.View;
        v.ZoomAt(Math.Min(1,Math.Min(2*Center.X/b.Width,2*Center.Y/b.Height))/v.Zoom,Center);
        v.Pan(Center-v.WorldToScreen(b.Center));
    }

    [RelayCommand]
    public void Edit(string action)
    {
        Tools.Cancel();
        var items = Tools.Selected.ToArray();
        var link = Tools.Link;
        switch (action)
        {
            case "undo": History.Undo(); Tools.Select([]); break;
            case "redo": History.Redo(); Tools.Select([]); break;
            case "all": Tools.Select(Document.Elements); break;
            case "clear": Tools.Set(new SelectionState(Tools)); Tools.Select([]); break;
            case "delete" when HasSelection:
                if (link?.IsLocked == true || items.Any(x => !x.Editable()))
                {
                    Status = "Сначала разблокируйте объект.";
                    return;
                }
                var deleting = items.SelectMany(x => x.Tree()).Select(x => x.Id).ToHashSet();
                if (Document.Connectors.Any(c => c.IsLocked &&
                    (deleting.Contains(c.Source.ElementId) || deleting.Contains(c.Target.ElementId))))
                {
                    Status = "Сначала разблокируйте связанную стрелку.";
                    return;
                }
                History.Execute(new DeleteElementsCommand(Document,items,link));
                Tools.Select([]);
                break;
            case "group" when CanGroup:
                var group = new GroupElementsCommand(Document,items);
                History.Execute(group);
                Tools.Select([group.Group]);
                break;
            case "ungroup" when CanUngroup:
                var g = (ShapeGroup)items[0];
                History.Execute(new UngroupElementsCommand(Document,g));
                Tools.Select(g.Children);
                break;
            case "front" or "back" when items.Length > 0:
                History.Execute(new ChangeZOrderCommand(Document,items,action == "front"));
                break;
            case "lock" when link != null:
                History.Execute(new ToggleLockCommand(v => link.IsLocked = v, link.IsLocked));
                break;
            case "lock" when items.Length > 0:
                bool unlock = items.Any(x => x.IsLocked);
                History.Execute(new BatchCommand(items.Where(x => x.IsLocked == unlock)
                    .Select(x => new ToggleLockCommand(v => x.IsLocked = v,x.IsLocked))));
                break;
            case "copy": clipboard.Copy(Document,items); break;
            case "paste" when clipboard.Paste() is { } copy:
                History.Execute(new BatchCommand(copy.Elements.Select(x => (IEditorCommand)new AddShapeCommand(Document,x))
                    .Concat(copy.Connectors.Select(x => new AddConnectorCommand(Document,x)))));
                Tools.Select(copy.Elements);
                break;
            case "apply" when Inspector != null:
                try { History.Execute(Inspector.CreateCommand()); }
                catch (ArgumentException e) { Status = e.Message; return; }
                break;
            case "grid" or "snap" or "guides":
                var settings = Document.Canvas;
                History.Execute(new ChangeCanvasSettingsCommand(Document,action switch
                {
                    "grid" => settings with { ShowGrid = !Grid },
                    "snap" => settings with { SnapToGrid = !Snap },
                    _ => settings with { SmartGuides = !Guides }
                }));
                break;
            case "in": Zoom(1.2,Center); break;
            case "out": Zoom(1/1.2,Center); break;
            case "fit": Fit(); break;
            case "reset": Zoom(1/Tools.View.Zoom,Center); break;
        }
        Refresh();
        FocusCanvas?.Invoke();
    }

    public bool Shortcut(Key key, KeyModifiers modifiers)
    {
        bool ctrl = (modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        var action = (ctrl,key) switch
        {
            (true,Key.Z) => modifiers.HasFlag(KeyModifiers.Shift) ? "redo" : "undo",
            (true,Key.Y) => "redo",
            (true,Key.G) => modifiers.HasFlag(KeyModifiers.Shift) ? "ungroup" : "group",
            (true,Key.C) => "copy",
            (true,Key.V) => "paste",
            (true,Key.A) => "all",
            (false,Key.Delete or Key.Back) => "delete",
            (false,Key.Escape) => "clear",
            _ => null
        };
        if (action == null) return false;
        Edit(action);
        return true;
    }
}

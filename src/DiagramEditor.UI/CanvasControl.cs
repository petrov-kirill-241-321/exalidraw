using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using DiagramEditor.Application.Tools;
using DiagramEditor.Domain;
using DiagramEditor.Infrastructure.Export;
using SkiaSharp;

namespace DiagramEditor.UI;

public sealed class CanvasControl : Control
{
    private MainWindowViewModel? editor;
    private IPointer? captured;
    private bool space;

    public CanvasControl()
    {
        Focusable = true;
        ClipToBounds = true;
        DataContextChanged += (_,_) =>
        {
            if (editor != null) editor.Redraw -= InvalidateVisual;
            editor = DataContext as MainWindowViewModel;
            if (editor != null) editor.Redraw += InvalidateVisual;
            InvalidateVisual();
        };
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (editor != null) editor.Center = new(Bounds.Width/2,Bounds.Height/2);
    }

    private CanvasInput Input(PointerEventArgs e)
    {
        var p = e.GetPosition(this);
        return new(new(p.X,p.Y),e.KeyModifiers.HasFlag(KeyModifiers.Shift) || e.KeyModifiers.HasFlag(KeyModifiers.Control));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var props = e.GetCurrentPoint(this).Properties;
        if (editor == null || captured != null || !(props.IsLeftButtonPressed || props.IsMiddleButtonPressed)) return;
        Focus();
        captured = e.Pointer;
        captured.Capture(this);
        editor.Tools.Press(Input(e),space || props.IsMiddleButtonPressed);
        e.Handled = true;
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (captured != e.Pointer) return;
        editor?.Tools.Move(Input(e));
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (captured != e.Pointer || editor == null) return;
        editor.Tools.Release(Input(e));
        captured = null;
        e.Pointer.Capture(null);
        editor.Refresh();
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        captured = null;
        editor?.Tools.Cancel();
        InvalidateVisual();
        base.OnPointerCaptureLost(e);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (editor == null || captured != null) return;
        editor.Zoom(Math.Pow(1.12,e.Delta.Y),Input(e).Position);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Space) { space = true; e.Handled = true; }
        else if (editor != null) e.Handled = editor.Shortcut(e.Key,e.KeyModifiers);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.Key == Key.Space) space = false;
    }

    protected override void OnLostFocus(Avalonia.Interactivity.RoutedEventArgs e)
    {
        space = false;
        base.OnLostFocus(e);
    }

    public override void Render(DrawingContext context)
    {
        var area = new Rect(Bounds.Size);
        // A filled rectangle also makes the empty spaces between dots hit-testable.
        context.FillRectangle(Brushes.White,area);
        if (editor == null || area.Width <= 0 || area.Height <= 0) return;
        using var recorder = new SKPictureRecorder();
        var canvas = recorder.BeginRecording(SKRect.Create((float)area.Width,(float)area.Height));
        CanvasRenderer.Draw(canvas,editor.Tools,area.Size);
        context.Custom(new PictureOperation(area,recorder.EndRecording()));
    }

    private sealed class PictureOperation(Rect bounds, SKPicture picture) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;
        public bool HitTest(Point p) => Bounds.Contains(p);
        public bool Equals(ICustomDrawOperation? other) => false;
        public void Dispose() => picture.Dispose();
        public void Render(ImmediateDrawingContext context)
        {
            var feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            using var lease = feature?.Lease();
            lease?.SkCanvas.DrawPicture(picture);
        }
    }
}

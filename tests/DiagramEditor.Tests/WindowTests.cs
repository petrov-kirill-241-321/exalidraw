using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DiagramEditor.Domain;
using DiagramEditor.UI;
using SkiaSharp;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(DiagramEditor.Tests.TestApp))]

namespace DiagramEditor.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public sealed class WindowTests
{
    [AvaloniaFact]
    public async Task DemosOpenAsCleanCopiesAndRespectUnsavedChanges()
    {
        var vm = new MainWindowViewModel(confirmDiscard: () => Task.FromResult(false));
        foreach (var action in new[] { "demo1", "demo2", "demo3" })
        {
            var previous = vm.Document;
            await vm.FileActionAsync(action);
            Assert.NotSame(previous, vm.Document);
            Assert.NotEmpty(vm.Document.Elements);
            Assert.NotEmpty(vm.Document.Connectors);
            Assert.False(vm.IsDirty);
            Assert.False(vm.CanUndo);
        }
        var edited = vm.Document;
        vm.Edit("grid");
        await vm.FileActionAsync("demo1");
        Assert.Same(edited, vm.Document);
        Assert.True(vm.IsDirty);
    }

    [AvaloniaFact]
    public async Task AutosaveRestoresAndCancelledNewKeepsDocument()
    {
        var window = new MainWindow();
        string file = Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        try
        {
            var vm = new MainWindowViewModel(window.StorageProvider,file,() => Task.FromResult(false));
            vm.ToolIndex = 3;
            vm.Tools.Press(new(new(60,40)));
            vm.Tools.Release(new(new(220,120)));
            vm.Refresh();
            Assert.True(vm.IsDirty);
            vm.FlushSnapshot();
            Assert.True(File.Exists(file));
            await vm.FileActionAsync("new");
            Assert.Single(vm.Document.Elements);
            var recovered = new MainWindowViewModel(window.StorageProvider,file);
            await recovered.FileActionAsync("recover");
            var rect = Assert.IsType<RectangleShape>(Assert.Single(recovered.Document.Elements));
            Assert.True(rect.CornerRadius > 0);
            Assert.True(recovered.IsDirty);
        }
        finally
        {
            window.Close();
            if (File.Exists(file)) File.Delete(file);
        }
    }

    [AvaloniaFact]
    public void PaletteClickEmptyCanvasInspectorAndUndo()
    {
        var window = new MainWindow();
        var vm = new MainWindowViewModel();
        window.DataContext = vm;
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var canvas = window.FindControl<CanvasControl>("CanvasView")!;
            var palette = window.FindControl<ListBox>("Palette")!;
            Assert.True(canvas.Bounds.Width > 300);
            var origin = canvas.TranslatePoint(default,window)!.Value;
            void Click(Point p)
            {
                window.MouseMove(p);
                window.MouseDown(p,MouseButton.Left);
                window.MouseUp(p,MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
            }
            var item = palette.ContainerFromIndex(2)!;
            Click(item.TranslatePoint(new Point(20,15),window)!.Value);
            Assert.Equal(2,vm.ToolIndex);
            Click(origin + new Point(85,85));
            var rect = Assert.IsType<RectangleShape>(Assert.Single(vm.Document.Elements));
            Assert.Equal(0,vm.ToolIndex);
            Assert.NotNull(vm.Inspector);
            void Pick(string name, string hex)
            {
                var button = window.FindControl<ColorPalette>(name)!.GetVisualDescendants()
                    .OfType<Button>().Single(b => b.Tag as string == hex);
                Click(button.TranslatePoint(new Point(10,10),window)!.Value);
            }
            Pick("FillPalette", "#FF8822");
            Pick("StrokePalette", "#255BDA");
            vm.Inspector.Text = "А";
            var apply = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Применить");
            Click(apply.TranslatePoint(new Point(30,14),window)!.Value);
            Assert.Equal(0xFFFF8822u,rect.Style.Fill);
            Assert.Equal(0xFF255BDAu,rect.Style.Stroke.Color);
            Assert.Equal("А",rect.Text);
            using var frame = window.CaptureRenderedFrame()!;
            using var stream = new MemoryStream();
            frame.Save(stream);
            using var image = SKBitmap.Decode(stream.ToArray());
            Assert.Equal(SKColors.White,image.GetPixel((int)origin.X+35,(int)origin.Y+35));
            Assert.Equal(new SKColor(0xFFFF8822),image.GetPixel((int)origin.X+95,(int)origin.Y+95));
            vm.Edit("undo");
            Assert.Equal(0xFFFFFFFFu,rect.Style.Fill);
            vm.Edit("undo");
            Assert.Empty(vm.Document.Elements);
        }
        finally { window.Close(); }
    }
}

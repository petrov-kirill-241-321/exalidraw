using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace DiagramEditor.UI;

public sealed class ColorPalette : StackPanel
{
    public static readonly StyledProperty<string?> ValueProperty =
        AvaloniaProperty.Register<ColorPalette, string?>(nameof(Value));

    public string? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    private readonly TextBlock label = new() { Classes = { "label" }, VerticalAlignment = VerticalAlignment.Center };
    public string? Caption { get => label.Text; set => label.Text = value; }

    private readonly Border preview = new() { Width = 20, Height = 20, CornerRadius = new(4),
        BorderThickness = new(1), BorderBrush = Brushes.LightGray };
    private readonly UniformGrid samples = new() { Columns = 8 };

    public ColorPalette()
    {
        Spacing = 3;
        var input = new TextBox { Width = 102, FontSize = 12 };
        input.Bind(TextBox.TextProperty, new Binding(nameof(Value)) { Source = this, Mode = BindingMode.TwoWay });
        var header = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(input, Dock.Right);
        DockPanel.SetDock(preview, Dock.Right);
        preview.Margin = new Thickness(0, 0, 6, 0);
        header.Children.Add(label);
        header.Children.Add(input);
        header.Children.Add(preview);
        Children.Add(header);
        Children.Add(samples);

        string[] colors =
        [
            "#FFFFFF", "#DDEBFF", "#CFFAFE", "#D1FAE5", "#FEF3C7", "#FFDFCA", "#FFE1E6", "#EDE3FF",
            "#25334A", "#255BDA", "#008CA6", "#16845B", "#EAB308", "#FF8822", "#DB3455", "#8046CC",
            "#000000", "#193875", "#155766", "#105538", "#926209", "#AD430D", "#94213C", "#00000000"
        ];
        foreach (var hex in colors)
        {
            bool clear = hex == "#00000000";
            var sample = new Button
            {
                Tag = hex, Padding = new(2), Margin = new(1), Height = 25, MinHeight = 0, MinWidth = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch, BorderThickness = new(2),
                Content = new Border
                {
                    Background = Brush.Parse(hex), CornerRadius = new(3),
                    BorderBrush = Brushes.LightGray, BorderThickness = new(0.5),
                    Child = clear ? new TextBlock { Text = "╱", Foreground = Brushes.Crimson,
                        HorizontalAlignment = HorizontalAlignment.Center } : null
                }
            };
            ToolTip.SetTip(sample, clear ? "Прозрачный" : hex);
            sample.Click += (_, _) => SetCurrentValue(ValueProperty, hex);
            samples.Children.Add(sample);
        }
        UpdatePreview();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty) UpdatePreview();
    }

    private void UpdatePreview()
    {
        string hex = "#" + Value?.Trim().TrimStart('#');
        preview.Background = hex.Length is 7 or 9 && Color.TryParse(hex, out var color)
            ? new SolidColorBrush(color) : null;
        foreach (Button sample in samples.Children)
            sample.BorderBrush = hex.Equals(sample.Tag as string, StringComparison.OrdinalIgnoreCase)
                ? Brush.Parse("#255BDA") : Brushes.Transparent;
    }
}

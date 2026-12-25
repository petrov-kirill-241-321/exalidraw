using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DiagramEditor.UI;

internal static class UnsavedDialog
{
    internal static Task<bool> ConfirmAsync(Window owner)
    {
        var dialog = new Window
        {
            Title = "Несохранённые изменения",
            Width = 430, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brushes.White
        };
        var cancel = new Button { Content = "Вернуться", IsCancel = true, IsDefault = true };
        var discard = new Button { Content = "Продолжить без сохранения" };
        cancel.Click += (_,_) => dialog.Close(false);
        discard.Click += (_,_) => dialog.Close(true);
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(22), Spacing = 18,
            Children =
            {
                new TextBlock
                {
                    Text = "В схеме есть изменения. Чтобы сохранить их в JSON, вернитесь к схеме и нажмите Ctrl+S.",
                    TextWrapping = TextWrapping.Wrap
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8, Children = { discard, cancel }
                }
            }
        };
        return dialog.ShowDialog<bool>(owner);
    }
}

using Avalonia.Controls;

namespace DiagramEditor.UI;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var vm = new MainWindowViewModel(StorageProvider,confirmDiscard: () => UnsavedDialog.ConfirmAsync(this));
        DataContext = vm;
        vm.FocusCanvas += () => CanvasView.Focus();
        Opened += (_,_) => CanvasView.Focus();
        bool approved = false;
        bool prompting = false;
        Closing += async (_,e) =>
        {
            if (approved || !vm.IsDirty || e.CloseReason == WindowCloseReason.OSShutdown) return;
            e.Cancel = true;
            if (prompting) return;
            prompting = true;
            approved = await UnsavedDialog.ConfirmAsync(this);
            prompting = false;
            if (approved) Close();
        };
        Closed += (_,_) => { vm.Tools.Cancel(); vm.FlushSnapshot(); };
    }
}

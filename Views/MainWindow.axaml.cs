using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using PassKeeper.ViewModels;

namespace PassKeeper.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerWheelChangedEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private void OnActivity(object? sender, RoutedEventArgs e) => (DataContext as MainWindowViewModel)?.NotifyActivity();

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        viewModel.Lock();
        if (!viewModel.Clipboard.HoldsSecret)
            return;

        // Nothing would clear the password once the app is gone, so clear it first.
        // Cancelling would block an OS shutdown, so there the clear is only attempted.
        var closeAfterClearing = e.CloseReason != WindowCloseReason.OSShutdown;
        e.Cancel = closeAfterClearing;
        await viewModel.Clipboard.ClearAsync();
        if (closeAfterClearing)
            Close();
    }
}

using System.Windows;

namespace TaskbarMonitor.App;

public partial class SettingsWindow : Window
{
    public SettingsWindow() => InitializeComponent();

    private async void OnCopyDiagnostics(object sender, RoutedEventArgs e) =>
        await ((SettingsViewModel)DataContext).CopyDiagnosticsAsync();
}

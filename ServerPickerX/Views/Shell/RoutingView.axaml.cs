using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ServerPickerX.ViewModels;

namespace ServerPickerX.Views.Shell;

public partial class RoutingView : UserControl
{
    public RoutingView() => InitializeComponent();

    private async void Import(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } picker || DataContext is not MainShellViewModel vm) return;
        var files = await picker.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select WireGuard profiles", AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType("WireGuard") { Patterns = ["*.conf"] }]
        });
        await vm.ImportProfilesAsync(files.Select(f => f.TryGetLocalPath()).OfType<string>());
    }
}

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ServerPickerX.Views.Shell
{
    public partial class ServersDashboardView : UserControl
    {
        public ServersDashboardView()
        {
            InitializeComponent();
        }

        private void OnPresetsFlyoutItemClick(object? sender, RoutedEventArgs e)
        {
            PresetsFlyoutButton?.Flyout?.Hide();
        }
    }
}
